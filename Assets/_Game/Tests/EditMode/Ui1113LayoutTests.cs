using System.Linq;
using NUnit.Framework;
using Semari.Presentation.Lobby;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Semari.Core.Domain;
using Semari.Core.UseCases;
using System.Reflection;

namespace Semari.Tests.EditMode
{
    public sealed class Ui1113LayoutTests
    {
        [Test]
        public void SourceArtImportsAsFortyFullRectUncompressedSprites()
        {
            string[] paths = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Game/Art_2D/UI_1113" })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            Assert.AreEqual(40, paths.Length);
            foreach (string path in paths)
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.IsNotNull(sprite, path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.IsFalse(importer.mipmapEnabled, path);
                Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression, path);
                Assert.AreEqual(sprite.texture.width, sprite.rect.width, path);
                Assert.AreEqual(sprite.texture.height, sprite.rect.height, path);
            }
        }

        [Test]
        public void LobbyPreservesActionsAndBindsRoleAndReadyArtwork()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Game/Scenes/Lobby.unity");
            try
            {
                LobbyView view = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<LobbyView>(true)).Single();
                var fields = new SerializedObject(view);
                foreach (string field in new[] { "m_readyButton", "m_readyCaption", "m_readySprite", "m_readyDoneSprite", "m_roomCodeLabel", "m_swapPanel", "m_swapSurface", "m_swapIndicator", "m_swapAcceptButton", "m_swapDeclineButton", "m_nicknameInput", "m_nicknameButton" })
                    Assert.IsNotNull(fields.FindProperty(field).objectReferenceValue, field);
                foreach (string field in new[] { "m_cardArtwork", "m_animalArtwork", "m_profileSprites", "m_selfSprites", "m_swapButtons" })
                {
                    SerializedProperty array = fields.FindProperty(field);
                    Assert.AreEqual(3, array.arraySize, field);
                    for (int i = 0; i < 3; i++) Assert.IsNotNull(array.GetArrayElementAtIndex(i).objectReferenceValue, field);
                }
                foreach (string field in new[] { "m_readyButton", "m_inviteButton", "m_otherRoomButton", "m_helpButton", "m_settingsButton", "m_copyCodeButton" })
                {
                    var rect = (RectTransform)((Button)fields.FindProperty(field).objectReferenceValue).transform;
                    Assert.That(rect.anchoredPosition.x, Is.GreaterThanOrEqualTo(0), field);
                    Assert.That(rect.anchoredPosition.x + rect.sizeDelta.x, Is.LessThanOrEqualTo(1920), field);
                    Assert.That(-rect.anchoredPosition.y, Is.GreaterThanOrEqualTo(0), field);
                    Assert.That(-rect.anchoredPosition.y + rect.sizeDelta.y, Is.LessThanOrEqualTo(1080), field);
                }
                foreach (Image image in view.GetComponentsInChildren<Image>(true).Where(x => x.name.EndsWith("1113")))
                    Assert.IsFalse(image.raycastTarget, image.name);
                Assert.IsTrue(((Button)fields.FindProperty("m_readyButton").objectReferenceValue).image.raycastTarget);
                Assert.IsFalse(((Component)fields.FindProperty("m_readyLabel").objectReferenceValue).gameObject.activeSelf, "이미지 캡션과 기존 준비 글자가 중복되면 안 된다");
                Assert.IsTrue(((Component)fields.FindProperty("m_roomCodeLabel").objectReferenceValue).gameObject.activeSelf, "빌더 재실행 후 방 코드 표시 유지");
                var stage = (GameObject)fields.FindProperty("m_selectionPanel").objectReferenceValue;
                Assert.Greater(stage.transform.GetSiblingIndex(), ((Button)fields.FindProperty("m_readyButton").objectReferenceValue).transform.GetSiblingIndex(), "스테이지는 로비 장식 위를 덮어야 한다");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void RootLoadingKeepsFilledProgressAndUsesCleanIllustration()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/SemariRootLifetimeScope.prefab");
            LoadingOverlayView view = root.GetComponentInChildren<LoadingOverlayView>(true);
            var fields = new SerializedObject(view);
            Image progress = (Image)fields.FindProperty("m_progress").objectReferenceValue;
            GameObject panel = (GameObject)fields.FindProperty("m_panel").objectReferenceValue;
            Assert.AreEqual("loading_full", progress.sprite.name);
            Assert.AreEqual(Image.Type.Filled, progress.type);
            Assert.AreEqual(Image.FillMethod.Horizontal, progress.fillMethod);
            Assert.AreEqual(0, progress.fillOrigin);
            Assert.AreEqual("loading_background", panel.GetComponent<Image>().sprite.name);
            Assert.AreEqual(1000, view.GetComponent<Canvas>().sortingOrder);
        }

        [Test]
        public void UnrelatedSnapshotDoesNotOverwriteNicknameDraftBeforePencilClick()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Game/Scenes/Lobby.unity");
            try
            {
                var coordinator = new SessionCoordinator();
                var session = new FakeSessionPort();
                var lobby = new FakeLobbyPort { LocalPlayerId = 1 };
                lobby.PublishSnapshot(new LobbySnapshot(1, LobbyStage.Lobby, 1,
                    new LobbySlot(1, Animal.Dog, false, "기존 이름", 0), default, default, 0, default));
                var ui = new LobbyUiUseCase(coordinator, lobby, new FakeLobbyUiPort());
                using (var vm = new LobbyViewModel(coordinator, session, new LobbyUseCase(coordinator, lobby), lobby,
                    new CreateRoomUseCase(coordinator, session), new JoinRoomUseCase(coordinator, session),
                    new LeaveSessionUseCase(coordinator, session), new FakeLevelFlowPort(), null, null, ui))
                {
                    LobbyView view = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<LobbyView>(true)).Single();
                    var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                    typeof(LobbyView).GetField("m_viewModel", flags).SetValue(view, vm);
                    var render = typeof(LobbyView).GetMethod("HandleSlotText", flags);
                    render.Invoke(view, new object[] { 0, string.Empty });
                    Object input = new SerializedObject(view).FindProperty("m_nicknameInput").objectReferenceValue;
                    PropertyInfo text = input.GetType().GetProperty("text");
                    Assert.AreEqual("기존 이름", text.GetValue(input));
                    input.GetType().GetMethod("SetTextWithoutNotify").Invoke(input, new object[] { "수정 중인 이름" });
                    render.Invoke(view, new object[] { 0, string.Empty });
                    Assert.AreEqual("수정 중인 이름", text.GetValue(input));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
