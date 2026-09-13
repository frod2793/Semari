using System;
using System.IO;
using System.Reflection;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GW_Devpirot.Tests
{
    public sealed class InventoryUIEditorPreviewTests
    {
        private GameObject m_inventoryObject;
        private GameObject m_slotParentObject;
        private GameObject m_slotPrefab;
        private Sprite m_defaultSprite;
        private Sprite m_selectedSprite;
        private Texture2D m_defaultTexture;
        private Texture2D m_selectedTexture;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_inventoryObject);
            Object.DestroyImmediate(m_slotParentObject);
            Object.DestroyImmediate(m_slotPrefab);
            Object.DestroyImmediate(m_defaultSprite);
            Object.DestroyImmediate(m_selectedSprite);
            Object.DestroyImmediate(m_defaultTexture);
            Object.DestroyImmediate(m_selectedTexture);
        }

        [Test]
        public void InventoryUI_HasNoPeriodicGlobalPreviewPolling()
        {
            Assert.That(typeof(InventoryUI).GetMethod("EnsureAllEditorPreviews", BindingFlags.Static | BindingFlags.NonPublic), Is.Null);
            Assert.That(typeof(InventoryUI).GetField("s_nextEditorPreviewCheckTime", BindingFlags.Static | BindingFlags.NonPublic), Is.Null);
            Assert.That(typeof(InventoryUI).GetField("k_EditorPreviewCheckInterval", BindingFlags.Static | BindingFlags.NonPublic), Is.Null);

            m_inventoryObject = new GameObject("Inventory UI");
            InventoryUI inventoryUI = m_inventoryObject.AddComponent<InventoryUI>();
            string source = ReadSource(inventoryUI);
            Assert.That(source, Does.Not.Contain("EditorApplication.update"));
        }

        [Test]
        public void HierarchyChangeHandler_CoalescesDelayedAllPreviewRefresh()
        {
            InventoryUIEditorPreviewSpy spy = CreateSpy();
            ResetScheduledRefreshes(spy);

            InvokeStatic("OnEditorHierarchyChanged");
            InvokeStatic("OnEditorHierarchyChanged");
            InvokeStatic("OnEditorHierarchyChanged");

            Assert.That(spy.RefreshCount, Is.Zero, "Hierarchy changes must use the delayed refresh path.");
            InvokeStatic("RunScheduledAllEditorPreviewRefresh");
            Assert.That(spy.RefreshCount, Is.EqualTo(1), "Repeated notifications before delayCall must coalesce.");
            InvokeStatic("RunScheduledAllEditorPreviewRefresh");
            Assert.That(spy.RefreshCount, Is.EqualTo(1), "A consumed delayed callback must not refresh twice.");
        }

        [Test]
        public void RegisterEditorCallbacks_RepeatedRegistrationLeavesOneHierarchyHandler()
        {
            InventoryUIEditorPreviewSpy spy = CreateSpy();
            ResetScheduledRefreshes(spy);

            MethodInfo register = GetStaticMethod("RegisterEditorCallbacks");
            register.Invoke(null, null);
            register.Invoke(null, null);
            Assert.That(CountInventoryHierarchyHandlers(), Is.EqualTo(1));

            InvokeStatic("OnEditorHierarchyChanged");
            Assert.That(IsAllPreviewRefreshScheduled(), Is.True,
                "The registered hierarchy callback must schedule the all-preview path.");
            InvokeStatic("RunScheduledAllEditorPreviewRefresh");
            Assert.That(spy.RefreshCount, Is.EqualTo(1));
        }

        [Test]
        public void OnValidate_SchedulesDelayedPreviewRefresh()
        {
            InventoryUIEditorPreviewSpy spy = CreateSpy();
            ResetScheduledRefreshes(spy);

            MethodInfo onValidate = typeof(InventoryUI).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(onValidate, Is.Not.Null);
            onValidate.Invoke(spy, null);

            Assert.That(spy.RefreshCount, Is.Zero);
            InvokeInstance(spy, "RunScheduledEditorPreviewRefresh");
            Assert.That(spy.RefreshCount, Is.EqualTo(1));
        }

        [Test]
        public void ScriptReloadCallback_SchedulesSameDelayedPreviewRefresh()
        {
            InventoryUIEditorPreviewSpy spy = CreateSpy();
            ResetScheduledRefreshes(spy);

            InvokeStatic("ScheduleAllEditorPreviewsAfterScriptReload");

            Assert.That(spy.RefreshCount, Is.Zero);
            InvokeStatic("RunScheduledAllEditorPreviewRefresh");
            Assert.That(spy.RefreshCount, Is.EqualTo(1));
        }

        [Test]
        public void RefreshEditorPreview_CreatesSixTransientSlotsWithFirstSelected()
        {
            m_inventoryObject = new GameObject("Inventory UI");
            InventoryUI inventoryUI = m_inventoryObject.AddComponent<InventoryUI>();
            m_slotParentObject = new GameObject("Slot Parent", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            HorizontalLayoutGroup layout = m_slotParentObject.GetComponent<HorizontalLayoutGroup>();
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            m_slotPrefab = CreateSlotPrefab();

            GameObject authoredChild = new GameObject("Authored (Preview)", typeof(RectTransform));
            authoredChild.transform.SetParent(m_slotParentObject.transform);

            SetField(inventoryUI, "m_slotParent", m_slotParentObject.transform);
            SetField(inventoryUI, "m_slotPrefab", m_slotPrefab);

            InvokeRefreshEditorPreview(inventoryUI);
            int firstPreviewInstanceId = m_slotParentObject.transform.GetChild(1).gameObject.GetInstanceID();
            InvokeRefreshEditorPreview(inventoryUI);

            Assert.That(m_slotParentObject.transform.childCount, Is.EqualTo(7), "사용자 자식 1개와 미리보기 6개가 있어야 합니다.");
            Assert.That(m_slotParentObject.transform.GetChild(1).gameObject.GetInstanceID(), Is.EqualTo(firstPreviewInstanceId), "정상 미리보기는 재생성하지 않아 Inspector 선택을 보존해야 합니다.");
            for (int i = 0; i < 6; i++)
            {
                Transform child = m_slotParentObject.transform.GetChild(i + 1);
                Assert.That(child.name, Is.EqualTo($"Hotbar Slot {i + 1} (Preview)"));
                Assert.That(child.gameObject.hideFlags & HideFlags.DontSaveInEditor, Is.Not.EqualTo(0));
                Assert.That(child.gameObject.hideFlags & HideFlags.DontSaveInBuild, Is.Not.EqualTo(0));

                Image background = child.GetComponent<Image>();
                Assert.That(background.preserveAspect, Is.True);
                string expectedBackgroundSprite = i <= 1
                    ? "Bottom Icons Container_normal"
                    : $"Bottom Icons Container_{i}";
                Assert.That(background.sprite.name, Is.EqualTo(expectedBackgroundSprite));
                Assert.That(background.rectTransform.sizeDelta, Is.EqualTo(background.sprite.rect.size));

                Transform overlayTransform = child.Find("SelectionOverlay");
                if (i == 0)
                {
                    Assert.That(overlayTransform, Is.Not.Null);
                    Image overlay = overlayTransform.GetComponent<Image>();
                    Assert.That(overlay.enabled, Is.True);
                    Assert.That(overlay.sprite.name, Is.EqualTo("Bottom Icons Container_select"));
                }
                else
                {
                    Assert.That(overlayTransform, Is.Null);
                }
            }

            InvokePlayModeStateChange(inventoryUI, PlayModeStateChange.ExitingEditMode);
            Assert.That(m_slotParentObject.transform.childCount, Is.EqualTo(1), "Play Mode 진입 직전에는 미리보기만 제거해야 합니다.");
            Assert.That(m_slotParentObject.transform.GetChild(0).name, Is.EqualTo("Authored (Preview)"));

            InvokePlayModeStateChange(inventoryUI, PlayModeStateChange.EnteredEditMode);
            Assert.That(m_slotParentObject.transform.childCount, Is.EqualTo(7), "Edit Mode 복귀 시 미리보기 6개를 복원해야 합니다.");

            SetField(inventoryUI, "m_slotPrefab", null);
            InvokeRefreshEditorPreview(inventoryUI);
            Assert.That(m_slotParentObject.transform.childCount, Is.EqualTo(1), "프리팹 참조가 없어지면 기존 미리보기를 정리해야 합니다.");
        }

        [Test]
        public void RefreshEditorPreview_PreservesSceneDirtyStateAndMarksNestedPreviewObjectsDontSave()
        {
            Scene previewScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            string scenePath = "Assets/__InventoryUIEditorPreviewTests_Temporary.unity";

            try
            {
                m_inventoryObject = new GameObject("Inventory UI");
                m_slotParentObject = new GameObject("Slot Parent", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                m_slotPrefab = CreateSlotPrefab();
                SceneManager.MoveGameObjectToScene(m_inventoryObject, previewScene);
                SceneManager.MoveGameObjectToScene(m_slotParentObject, previewScene);
                SceneManager.MoveGameObjectToScene(m_slotPrefab, previewScene);

                InventoryUI inventoryUI = m_inventoryObject.AddComponent<InventoryUI>();
                SetField(inventoryUI, "m_slotParent", m_slotParentObject.transform);
                SetField(inventoryUI, "m_slotPrefab", m_slotPrefab);
                Assert.That(EditorSceneManager.SaveScene(previewScene, scenePath), Is.True);
                Assert.That(previewScene.isDirty, Is.False);

                InvokeRefreshEditorPreview(inventoryUI);
                InvokeRefreshEditorPreview(inventoryUI);
                Assert.That(previewScene.isDirty, Is.False);

                for (int i = 0; i < m_slotParentObject.transform.childCount; i++)
                {
                    Transform preview = m_slotParentObject.transform.GetChild(i);
                    Assert.That(preview.gameObject.hideFlags & HideFlags.DontSaveInEditor, Is.Not.EqualTo(0));
                    Assert.That(preview.gameObject.hideFlags & HideFlags.DontSaveInBuild, Is.Not.EqualTo(0));

                    Transform overlay = preview.Find("SelectionOverlay");
                    if (overlay != null)
                    {
                        Assert.That(overlay.gameObject.hideFlags & HideFlags.DontSaveInEditor, Is.Not.EqualTo(0));
                        Assert.That(overlay.gameObject.hideFlags & HideFlags.DontSaveInBuild, Is.Not.EqualTo(0));
                    }
                }

                EditorSceneManager.MarkSceneDirty(previewScene);
                InvokePlayModeStateChange(inventoryUI, PlayModeStateChange.ExitingEditMode);
                Assert.That(previewScene.isDirty, Is.True);
            }
            finally
            {
                EditorSceneManager.CloseScene(previewScene, true);
                AssetDatabase.DeleteAsset(scenePath);
            }
        }

        private GameObject CreateSlotPrefab()
        {
            GameObject prefab = new GameObject("Slot Prefab", typeof(RectTransform), typeof(Image));
            InventorySlotUI slot = prefab.AddComponent<InventorySlotUI>();
            Image background = prefab.GetComponent<Image>();
            background.rectTransform.sizeDelta = new Vector2(96f, 96f);

            SetField(slot, "m_Selectable", background);
            m_defaultSprite = CreateSprite(Color.blue, "Default", out m_defaultTexture);
            m_selectedSprite = CreateSprite(Color.red, "Selected", out m_selectedTexture);
            SetField(slot, "m_defaultSlotSprite", m_defaultSprite);
            SetField(slot, "m_selectedSlotSprite", m_selectedSprite);
            return prefab;
        }

        private static Sprite CreateSprite(Color color, string name, out Texture2D texture)
        {
            texture = new Texture2D(2, 2);
            texture.SetPixels(new[] { color, color, color, color });
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
            sprite.name = name;
            return sprite;
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"{fieldName} 필드가 필요합니다.");
            field.SetValue(target, value);
        }

        private static string ReadSource(InventoryUI inventoryUI)
        {
            string scriptPath = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(inventoryUI));
            return File.ReadAllText(scriptPath);
        }

        private InventoryUIEditorPreviewSpy CreateSpy()
        {
            m_inventoryObject = new GameObject("Inventory UI Spy");
            return m_inventoryObject.AddComponent<InventoryUIEditorPreviewSpy>();
        }

        private static MethodInfo GetStaticMethod(string methodName)
        {
            MethodInfo method = typeof(InventoryUI).GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return method;
        }

        private static void InvokeStatic(string methodName)
        {
            GetStaticMethod(methodName).Invoke(null, null);
        }

        private static void InvokeInstance(InventoryUI inventoryUI, string methodName)
        {
            MethodInfo method = typeof(InventoryUI).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(inventoryUI, null);
        }

        private static bool IsAllPreviewRefreshScheduled()
        {
            FieldInfo field = typeof(InventoryUI).GetField("s_allEditorPreviewRefreshScheduled", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (bool)field.GetValue(null);
        }

        private static int CountInventoryHierarchyHandlers()
        {
            FieldInfo eventStorage = typeof(EditorApplication).GetField("m_HierarchyChangedEvent", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(eventStorage, Is.Not.Null);
            object tracker = eventStorage.GetValue(null);
            FieldInfo delegateStorage = tracker.GetType().GetField("m_Delegate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(delegateStorage, Is.Not.Null);
            object delegateWithHandle = delegateStorage.GetValue(tracker);
            FieldInfo entryStorage = delegateWithHandle.GetType().GetField("m_DelegateOrList", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(entryStorage, Is.Not.Null);
            return CountInventoryHierarchyHandlersIn(entryStorage.GetValue(delegateWithHandle));
        }

        private static int CountInventoryHierarchyHandlersIn(object value)
        {
            if (value == null)
            {
                return 0;
            }

            if (value is Delegate callback)
            {
                int count = 0;
                foreach (Delegate invocation in callback.GetInvocationList())
                {
                    if (invocation.Method.DeclaringType == typeof(InventoryUI)
                        && invocation.Method.Name == "OnEditorHierarchyChanged")
                    {
                        count++;
                    }
                }

                return count;
            }

            if (value is Array values)
            {
                int count = 0;
                foreach (object item in values)
                {
                    count += CountInventoryHierarchyHandlersIn(item);
                }

                return count;
            }

            FieldInfo reference = value.GetType().GetField("Reference", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return reference == null ? 0 : CountInventoryHierarchyHandlersIn(reference.GetValue(value));
        }

        private static void ResetScheduledRefreshes(InventoryUIEditorPreviewSpy spy)
        {
            InvokeInstance(spy, "RunScheduledEditorPreviewRefresh");
            InvokeStatic("RunScheduledAllEditorPreviewRefresh");
            spy.RefreshCount = 0;
        }

        private static void InvokeRefreshEditorPreview(InventoryUI inventoryUI)
        {
            MethodInfo method = typeof(InventoryUI).GetMethod("RefreshEditorPreview", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, "에디터 미리보기 갱신 메서드가 필요합니다.");
            method.Invoke(inventoryUI, null);
        }

        private static void InvokePlayModeStateChange(InventoryUI inventoryUI, PlayModeStateChange state)
        {
            MethodInfo method = typeof(InventoryUI).GetMethod("HandleEditorPlayModeStateChange", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(inventoryUI, new object[] { state });
        }
    }

    public sealed class InventoryUIEditorPreviewSpy : InventoryUI
    {
        public int RefreshCount { get; set; }

        protected override void RefreshEditorPreview()
        {
            RefreshCount++;
        }
    }
}
