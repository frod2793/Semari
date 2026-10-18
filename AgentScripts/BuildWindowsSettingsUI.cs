using System;
using GW_Devpirot.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [기능]: SettingsPanel 프리팹을 로드하여 Windows PC 환경에 필요한 리셋 버튼 및 볼륨 수치 표시 텍스트를 멱등적으로 구성하고 저장하는 빌더 스크립트입니다.
/// [작성자]: 윤승종
/// </summary>
public static class BuildWindowsSettingsUI
{
    private const string k_PrefabPath = "Assets/_Game/Prefabs/UI/SettingsPanel.prefab";

    /// <summary>
    /// [기능]: Unity 에디터 상단 메뉴에서 SettingsPanel 프리팹 빌드를 실행합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [MenuItem("Tools/Build Windows Settings UI")]
    public static void MenuBuild()
    {
        Build();
    }

    /// <summary>
    /// [기능]: SettingsPanel.prefab을 무결하게 열어 UI 컴포넌트 참조를 보완 및 연결하고 스칼라 메트릭을 반환합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static object Build()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_PrefabPath);
        if (prefab == null)
        {
            throw new InvalidOperationException($"[BuildWindowsSettingsUI] Prefab not found at path: {k_PrefabPath}");
        }

        GameObject root = PrefabUtility.LoadPrefabContents(k_PrefabPath);
        try
        {
            SettingsView view = root.GetComponentInChildren<SettingsView>(true);
            if (view == null)
            {
                throw new InvalidOperationException("[BuildWindowsSettingsUI] SettingsView component missing from root.");
            }

            SerializedObject so = new SerializedObject(view);

            // 1. 공통 한글 폰트 에셋 조회
            TMP_FontAsset fontAsset = FindExistingFontAsset(root);

            // 2. 리셋 버튼(Button_Reset) 멱등 구성 및 연결 (복제된 persistent 콜백 제거 및 targetGraphic 정상화)
            SerializedProperty propResetBtn = so.FindProperty("m_resetButton");
            Button resetBtn = propResetBtn.objectReferenceValue as Button;
            if (resetBtn == null)
            {
                resetBtn = EnsureResetButton(root, view, fontAsset);
                propResetBtn.objectReferenceValue = resetBtn;
            }

            // 3. 마스터 볼륨 수치 텍스트 연결
            SerializedProperty propMasterText = so.FindProperty("m_masterVolumeValueText");
            if (propMasterText.objectReferenceValue == null)
            {
                var sliderProp = so.FindProperty("m_masterVolumeSlider");
                Slider masterSlider = sliderProp.objectReferenceValue as Slider;
                TextMeshProUGUI valText = EnsureVolumeValueText(root, masterSlider, "Text_MasterVolumeVal", fontAsset);
                propMasterText.objectReferenceValue = valText;
            }

            // 4. BGM 볼륨 수치 텍스트 연결
            SerializedProperty propBgmText = so.FindProperty("m_bgmVolumeValueText");
            if (propBgmText.objectReferenceValue == null)
            {
                var sliderProp = so.FindProperty("m_bgmVolumeSlider");
                Slider bgmSlider = sliderProp.objectReferenceValue as Slider;
                TextMeshProUGUI valText = EnsureVolumeValueText(root, bgmSlider, "Text_BGMVolumeVal", fontAsset);
                propBgmText.objectReferenceValue = valText;
            }

            // 5. SFX 볼륨 수치 텍스트 연결
            SerializedProperty propSfxText = so.FindProperty("m_sfxVolumeValueText");
            if (propSfxText.objectReferenceValue == null)
            {
                var sliderProp = so.FindProperty("m_sfxVolumeSlider");
                Slider sfxSlider = sliderProp.objectReferenceValue as Slider;
                TextMeshProUGUI valText = EnsureVolumeValueText(root, sfxSlider, "Text_SFXVolumeVal", fontAsset);
                propSfxText.objectReferenceValue = valText;
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, k_PrefabPath);

            return new
            {
                prefabPath = k_PrefabPath,
                viewFound = true,
                resetButtonConnected = propResetBtn.objectReferenceValue != null,
                masterVolumeTextConnected = propMasterText.objectReferenceValue != null,
                bgmVolumeTextConnected = propBgmText.objectReferenceValue != null,
                sfxVolumeTextConnected = propSfxText.objectReferenceValue != null,
                status = "Success"
            };
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>
    /// [기능]: 프리팹 내부의 기존 TextMeshPro 컴포넌트로부터 유효한 TMP_FontAsset을 추출합니다.
    /// [작성자]: 윤승종
    /// </summary>
    private static TMP_FontAsset FindExistingFontAsset(GameObject root)
    {
        var tmps = root.GetComponentsInChildren<TextMeshProUGUI>(true);
        foreach (var tmp in tmps)
        {
            if (tmp.font != null)
            {
                return tmp.font;
            }
        }
        return null;
    }

    /// <summary>
    /// [기능]: 기존 닫기 버튼 스타일을 상속하여 리셋 버튼(Button_Reset)을 생성하고, 복제된 persistent 이벤트 제거 및 targetGraphic을 정상화합니다.
    /// [작성자]: 윤승종
    /// </summary>
    private static Button EnsureResetButton(GameObject root, SettingsView view, TMP_FontAsset fontAsset)
    {
        Transform existing = root.transform.Find("Button_Reset");
        if (existing == null)
        {
            var allBtns = root.GetComponentsInChildren<Button>(true);
            foreach (var b in allBtns)
            {
                if (b.gameObject.name == "Button_Reset")
                {
                    existing = b.transform;
                    break;
                }
            }
        }

        if (existing != null)
        {
            return existing.GetComponent<Button>();
        }

        SerializedObject so = new SerializedObject(view);
        Button closeBtn = so.FindProperty("m_closeButton").objectReferenceValue as Button;

        GameObject newBtnGO;
        if (closeBtn != null)
        {
            newBtnGO = UnityEngine.Object.Instantiate(closeBtn.gameObject, closeBtn.transform.parent);
            newBtnGO.name = "Button_Reset";

            // 복제된 persistent onClick 리스너 및 잘못된 상호참조 제거
            SerializedObject soBtn = new SerializedObject(newBtnGO.GetComponent<Button>());
            var callsProp = soBtn.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            if (callsProp != null)
            {
                callsProp.ClearArray();
            }

            // 호버 targetGraphic을 자기 자신의 Image 컴포넌트로 지정
            var targetGraphicProp = soBtn.FindProperty("m_TargetGraphic");
            if (targetGraphicProp != null)
            {
                targetGraphicProp.objectReferenceValue = newBtnGO.GetComponent<Graphic>();
            }
            soBtn.ApplyModifiedPropertiesWithoutUndo();

            RectTransform closeRect = closeBtn.GetComponent<RectTransform>();
            RectTransform newRect = newBtnGO.GetComponent<RectTransform>();
            if (closeRect != null && newRect != null)
            {
                // 닫기 버튼 좌측에 배치
                newRect.anchoredPosition = new Vector2(closeRect.anchoredPosition.x - (closeRect.sizeDelta.x + 15f), closeRect.anchoredPosition.y);
            }
        }
        else
        {
            newBtnGO = new GameObject("Button_Reset", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            newBtnGO.transform.SetParent(root.transform, false);
            RectTransform rt = newBtnGO.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(240f, 378f);
            rt.sizeDelta = new Vector2(120f, 60f);
        }

        // 텍스트 라벨 설정
        var label = newBtnGO.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label == null)
        {
            var textGO = new GameObject("Text_Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGO.transform.SetParent(newBtnGO.transform, false);
            label = textGO.GetComponent<TextMeshProUGUI>();
            RectTransform textRt = textGO.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.sizeDelta = Vector2.zero;
        }

        if (label != null)
        {
            label.text = "초기화";
            label.fontSize = 24;
            label.alignment = TextAlignmentOptions.Center;
            if (fontAsset != null) label.font = fontAsset;
        }

        return newBtnGO.GetComponent<Button>();
    }

    /// <summary>
    /// [기능]: 볼륨 슬라이더 옆에 수치 퍼센트를 표시할 텍스트 컴포넌트를 멱등적으로 생성하거나 검색합니다.
    /// [작성자]: 윤승종
    /// </summary>
    private static TextMeshProUGUI EnsureVolumeValueText(GameObject root, Slider slider, string name, TMP_FontAsset fontAsset)
    {
        if (slider == null) return null;

        Transform existing = slider.transform.Find(name);
        if (existing != null)
        {
            return existing.GetComponent<TextMeshProUGUI>();
        }

        var textGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textGO.transform.SetParent(slider.transform, false);

        RectTransform rt = textGO.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0.5f);
        rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(15f, 0f);
        rt.sizeDelta = new Vector2(80f, 35f);

        TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
        tmp.text = $"{Mathf.RoundToInt(slider.value * 100f)}%";
        tmp.fontSize = 20;
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        tmp.color = Color.white;
        if (fontAsset != null) tmp.font = fontAsset;

        return tmp;
    }
}
