using System;
using System.Reflection;
using NUnit.Framework;
using Semari.Adapters.Platform;
using Semari.Core.Ports;
using Semari.Core.UseCases;
using Semari.Presentation.Lobby;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Semari.Tests.EditMode
{
    /// <summary>[기능]: 실제 Root 포트 등록의 방 진입 어댑터 해석을 검증한다. [작성자]: 윤승종</summary>
    public sealed class SemariRootRoomEntryRegistrationTests
    {
        /// <summary>[기능]: 미등록 대리자 없이 동일한 싱글턴 어댑터를 해석한다. [작성자]: 윤승종</summary>
        [Test]
        public void RootPorts_ResolveRoomEntrySingleton_WithoutDelegateRegistrations()
        {
            Type scope = Type.GetType("Semari.Composition.SemariRootLifetimeScope, Semari.Composition", true);
            Type builderType = Type.GetType("VContainer.ContainerBuilder, VContainer", true);
            Type resolverType = Type.GetType("VContainer.IObjectResolver, VContainer", true);
            Scene fixture = EditorSceneManager.NewPreviewScene();
            GameObject owner = new GameObject("DI regression fixture");
            SceneManager.MoveGameObjectToScene(owner, fixture);
            owner.SetActive(false);
            try
            {
                Component lifetimeScope = owner.AddComponent(scope);
                owner.AddComponent<LoadingOverlayView>();
                object builder = Activator.CreateInstance(builderType);
                builderType.GetProperty("ApplicationOrigin").SetValue(builder, lifetimeScope);
                foreach (string name in new[] { "ConfigurePorts", "ConfigureSessionUseCases" })
                {
                    MethodInfo configure = scope.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static);
                    Assert.That(configure, Is.Not.Null);
                    configure.Invoke(null, new[] { builder });
                }
                Type extensions = Type.GetType("VContainer.ContainerBuilderExtensions, VContainer", true);
                Type builderInterface = Type.GetType("VContainer.IContainerBuilder, VContainer", true);
                Type lifetime = Type.GetType("VContainer.Lifetime, VContainer", true);
                MethodInfo register = extensions.GetMethod("Register", new[] { builderInterface, typeof(Type), lifetime });
                register.Invoke(null, new[] { builder, typeof(LobbyViewModel), Enum.Parse(lifetime, "Scoped") });
                using (var resolver = (IDisposable)builderType.GetMethod("Build").Invoke(builder, null))
                {
                    MethodInfo resolve = resolverType.GetMethod("Resolve", new[] { typeof(Type), typeof(object) });
                    object first = resolve.Invoke(resolver, new object[] { typeof(IRoomEntryPort), null });
                    object second = resolve.Invoke(resolver, new object[] { typeof(IRoomEntryPort), null });
                    Assert.That(first, Is.InstanceOf<RoomEntryAdapter>());
                    Assert.That(second, Is.SameAs(first));
                    Assert.That(resolve.Invoke(resolver, new object[] { typeof(LobbyUiUseCase), null }), Is.Not.Null);
                    Assert.That(resolve.Invoke(resolver, new object[] { typeof(LobbyViewModel), null }), Is.Not.Null);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
                EditorSceneManager.ClosePreviewScene(fixture);
            }
        }
    }
}
