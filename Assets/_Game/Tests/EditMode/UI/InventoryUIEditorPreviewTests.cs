using System.IO;
using System.Reflection;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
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
        public void RegisterEditorCallbacks_RegistersSingleHierarchyChangedHandler()
        {
            MethodInfo register = typeof(InventoryUI).GetMethod("RegisterEditorCallbacks", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(register, Is.Not.Null, "Editor callback registration must be explicit and defensively repeatable.");

            register.Invoke(null, null);
            register.Invoke(null, null);

            MethodInfo hierarchyHandler = typeof(InventoryUI).GetMethod("OnEditorHierarchyChanged", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(hierarchyHandler, Is.Not.Null);

            m_inventoryObject = new GameObject("Inventory UI");
            InventoryUI inventoryUI = m_inventoryObject.AddComponent<InventoryUI>();
            string source = ReadSource(inventoryUI);
            Assert.That(CountOccurrences(source, "EditorApplication.hierarchyChanged -= OnEditorHierarchyChanged;"), Is.EqualTo(1));
            Assert.That(CountOccurrences(source, "EditorApplication.hierarchyChanged += OnEditorHierarchyChanged;"), Is.EqualTo(1));
            Assert.That(source, Does.Contain("private static void OnEditorHierarchyChanged()"));
            Assert.That(source, Does.Contain("ScheduleAllEditorPreviewRefresh();"));

            Assert.That(typeof(InventoryUI).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic), Is.Not.Null);
            Assert.That(typeof(InventoryUI).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic), Is.Not.Null);
            MethodInfo scriptReload = typeof(InventoryUI).GetMethod("ScheduleAllEditorPreviewsAfterScriptReload", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(scriptReload, Is.Not.Null);
            Assert.That(scriptReload.GetCustomAttributes(typeof(UnityEditor.Callbacks.DidReloadScripts), false), Has.Length.EqualTo(1));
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
                Assert.That(background.sprite.name, Is.EqualTo(i == 0 ? "Selected" : "Default"));
                Assert.That(background.rectTransform.sizeDelta, Is.EqualTo(new Vector2(96f, 96f)));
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

        private static int CountOccurrences(string source, string value)
        {
            return (source.Length - source.Replace(value, string.Empty).Length) / value.Length;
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
}
