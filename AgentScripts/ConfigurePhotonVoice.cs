using System;
using System.Collections.Generic;
using System.IO;
using GW_Devpirot.Network.Voice;
using GW_Devpirot.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>[기능]: 기존 설정 프리팹을 보존하면서 음성 UI를 추가하는 메인 전담 빌더입니다. [작성자]: 윤승종</summary>
public static class ConfigurePhotonVoice
{
    private const string m_prefabPath = "Assets/_Game/Prefabs/UI/SettingsPanel.prefab";

    /// <summary>[기능]: 설정 빌더 이후 실행하며 기존 필드와 패널을 수정하지 않고 Voice 자식만 추가합니다. [작성자]: 윤승종</summary>
    public static object Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("PlayMode에서는 설정 프리팹을 저장하지 않습니다.");
        var root = PrefabUtility.LoadPrefabContents(m_prefabPath);
        try
        {
            var settings = root.GetComponentInChildren<SettingsView>(true);
            if (settings == null) throw new InvalidOperationException("SettingsView가 없습니다.");
            var existing = root.GetComponentInChildren<VoiceSettingsBinding>(true);
            if (existing != null)
            {
                var existingView = existing.GetComponent<VoiceSettingsView>();
                if (existingView == null) throw new InvalidOperationException("기존 VoiceSettingsView가 없습니다.");
                EnsureVoiceUi(existingView, root.GetComponentInChildren<TMP_Text>(true));
                PrefabUtility.SaveAsPrefabAsset(root, m_prefabPath);
                return new { prefab = m_prefabPath, created = false, state = "기존 Voice UI 보존 및 감도·슬라이더 텍스트·버튼 배치 보완" };
            }
            var original = new SerializedObject(settings);
            var buttonSeed = original.FindProperty("m_closeButton").objectReferenceValue as Button;
            var sliderSeed = original.FindProperty("m_masterVolumeSlider").objectReferenceValue as Slider;
            var toggleSeed = original.FindProperty("m_fullScreenToggle").objectReferenceValue as Toggle;
            var dropdownSeed = original.FindProperty("m_resolutionDropdown").objectReferenceValue as TMP_Dropdown;
            var textSeed = root.GetComponentInChildren<TMP_Text>(true);
            if (buttonSeed == null || sliderSeed == null || toggleSeed == null || dropdownSeed == null || textSeed == null)
                throw new InvalidOperationException("기존 UI 스타일 재사용에 필요한 컴포넌트가 없습니다.");
            var existingPanel = original.FindProperty("m_settingPanel").objectReferenceValue as GameObject;
            var parent = existingPanel != null ? existingPanel.transform : settings.transform;
            var voiceRoot = Rect("VoiceSettings", parent);
            Stretch(voiceRoot);
            var view = voiceRoot.gameObject.AddComponent<VoiceSettingsView>();
            var binding = voiceRoot.gameObject.AddComponent<VoiceSettingsBinding>();
            var open = Clone(buttonSeed, "Voice_Open", voiceRoot, "m_OnClick");
            Label(open, "마이크 / 음성", textSeed);
            var panel = Rect("VoicePanel", voiceRoot);
            Stretch(panel);
            var background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.06f, 0.07f, 0.10f, 0.98f);
            background.raycastTarget = true;
            var heading = Text("Voice_Title", panel, "근접 음성 설정", textSeed);
            Place(heading.rectTransform, 35, 25, 400, 45);
            var close = Clone(buttonSeed, "Voice_Close", panel, "m_OnClick");
            Place((RectTransform)close.transform, 35, 25, 125, 42, new Vector2(1f, 1f));
            Label(close, "돌아가기", textSeed);
            var status = Text("Voice_Status", panel, "음성 서비스 설정 대기 · 마이크 OFF", textSeed);
            Place(status.rectTransform, 35, 85, 630, 60);
            var microphone = Clone(buttonSeed, "Voice_Microphone", panel, "m_OnClick");
            Place((RectTransform)microphone.transform, 35, 160, 180, 44);
            var microphoneText = Label(microphone, "마이크 켜기", textSeed);
            var ptt = Clone(toggleSeed, "Voice_PTT", panel, "onValueChanged");
            Place((RectTransform)ptt.transform, 250, 160, 330, 44);
            Label(ptt, "V키를 누를 때만 송신", textSeed);
            var deviceLabel = Text("Voice_DeviceLabel", panel, "마이크 장치", textSeed);
            Place(deviceLabel.rectTransform, 35, 225, 200, 35);
            var devices = Clone(dropdownSeed, "Voice_Microphones", panel, "m_OnValueChanged");
            Place((RectTransform)devices.transform, 35, 267, 420, 44);
            devices.ClearOptions(); devices.AddOptions(new List<string> { "시스템 기본 마이크" });
            var refresh = Clone(buttonSeed, "Voice_Refresh", panel, "m_OnClick");
            Place((RectTransform)refresh.transform, 480, 267, 150, 44);
            Label(refresh, "새로고침", textSeed);
            var volumeLabel = Text("Voice_VolumeLabel", panel, "상대 음성 볼륨", textSeed);
            Place(volumeLabel.rectTransform, 35, 335, 300, 35);
            var volume = Clone(sliderSeed, "Voice_RemoteVolume", panel, "m_OnValueChanged");
            Place((RectTransform)volume.transform, 35, 382, 560, 36);
            volume.minValue = 0f; volume.maxValue = 1f; volume.wholeNumbers = false;
            var note = Text("Voice_Help", panel, "기본 마이크 OFF · 포커스가 사라지면 송신 중단\n가까울수록 크게 들리고 기본 20m 밖에서는 무음", textSeed);
            Place(note.rectTransform, 35, 445, 630, 80);
            var viewFields = new SerializedObject(view);
            Assign(viewFields, "m_microphoneButton", microphone);
            Assign(viewFields, "m_microphoneButtonText", microphoneText);
            Assign(viewFields, "m_pushToTalkToggle", ptt);
            Assign(viewFields, "m_microphoneDropdown", devices);
            Assign(viewFields, "m_remoteVolumeSlider", volume);
            Assign(viewFields, "m_refreshButton", refresh);
            Assign(viewFields, "m_statusText", status);
            Assign(viewFields, "m_panel", panel.gameObject);
            Assign(viewFields, "m_openButton", open);
            Assign(viewFields, "m_closeButton", close);
            viewFields.ApplyModifiedPropertiesWithoutUndo();
            EnsureVoiceUi(view, textSeed);
            var bindingFields = new SerializedObject(binding);
            Assign(bindingFields, "m_view", view);
            bindingFields.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, m_prefabPath);
            return new { prefab = m_prefabPath, created = true, binding = "VoiceSettingsBinding.Initialize(NetworkManager)", compile = "메인 확인 필요" };
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    /// <summary>[기능]: 최초 생성과 기존 UI 보완에서 음성 전용 텍스트 및 열기 버튼 배치를 동일하게 적용합니다. [작성자]: 윤승종</summary>
    private static void EnsureVoiceUi(VoiceSettingsView view, TMP_Text textSeed)
    {
        EnsureMicrophoneAmplification(view, textSeed);
        var fields = new SerializedObject(view);
        var volume = fields.FindProperty("m_remoteVolumeSlider").objectReferenceValue as Slider;
        var amplification = fields.FindProperty("m_microphoneAmplificationSlider").objectReferenceValue as Slider;
        RemoveMasterSliderTexts(volume);
        RemoveMasterSliderTexts(amplification);
        var open = fields.FindProperty("m_openButton").objectReferenceValue as Button;
        if (open == null) throw new InvalidOperationException("기존 음성 열기 버튼 참조가 없습니다.");
        Place((RectTransform)open.transform, 35, 38, 150, 42);
    }

    /// <summary>[기능]: 음성 슬라이더 복제본의 원본 마스터 라벨과 고정 값만 제거하고 fill 및 handle을 보존합니다. [작성자]: 윤승종</summary>
    private static void RemoveMasterSliderTexts(Slider slider)
    {
        if (slider == null) throw new InvalidOperationException("기존 음성 슬라이더 참조가 없습니다.");
        var texts = slider.GetComponentsInChildren<TMP_Text>(true);
        foreach (var text in texts)
        {
            if (text.text == "마스터 볼륨" || text.name == "Text_MasterVolumeVal")
                Object.DestroyImmediate(text.gameObject);
        }
    }

    /// <summary>[기능]: 이미 저장된 음성 UI에도 감도 위젯과 참조만 멱등적으로 보완합니다. [작성자]: 윤승종</summary>
    private static void EnsureMicrophoneAmplification(VoiceSettingsView view, TMP_Text textSeed)
    {
        var fields = new SerializedObject(view);
        var panel = fields.FindProperty("m_panel").objectReferenceValue as GameObject;
        var seed = fields.FindProperty("m_remoteVolumeSlider").objectReferenceValue as Slider;
        if (panel == null || seed == null || textSeed == null) throw new InvalidOperationException("감도 UI 보완에 필요한 기존 참조가 없습니다.");
        var slider = fields.FindProperty("m_microphoneAmplificationSlider").objectReferenceValue as Slider;
        if (slider == null)
        {
            var savedSlider = panel.transform.Find("Voice_MicrophoneAmplification");
            slider = savedSlider != null ? savedSlider.GetComponent<Slider>() : null;
            if (slider == null) slider = Clone(seed, "Voice_MicrophoneAmplification", panel.transform, "m_OnValueChanged");
            slider.minValue = 0f; slider.maxValue = 4f; slider.wholeNumbers = false; slider.SetValueWithoutNotify(1f);
            Place((RectTransform)slider.transform, 35, 495, 560, 36);
            Assign(fields, "m_microphoneAmplificationSlider", slider);
        }
        var label = fields.FindProperty("m_microphoneAmplificationText").objectReferenceValue as TMP_Text;
        if (label == null)
        {
            var savedText = panel.transform.Find("Voice_MicrophoneAmplificationText");
            label = savedText != null ? savedText.GetComponent<TMP_Text>() : null;
            if (label == null) label = Text("Voice_MicrophoneAmplificationText", panel.transform, "마이크 감도 100%", textSeed);
            Place(label.rectTransform, 35, 445, 400, 35);
            Assign(fields, "m_microphoneAmplificationText", label);
        }
        var help = panel.transform.Find("Voice_Help") as RectTransform;
        if (help != null) Place(help, 35, 550, 630, 80);
        fields.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>[기능]: 메인 SDK 임포트 및 참조 구성 후 Standalone의 실제 SDK 분기를 활성화합니다. [작성자]: 윤승종</summary>
    public static object EnableSdk()
    {
        if (!File.Exists("Assets/Photon/PhotonVoice/Code/Fusion/FusionVoiceClient.cs")
            || !File.Exists("Assets/Photon/PhotonRealtime/Code/PhotonRealtime.asmdef"))
            throw new InvalidOperationException("검토한 공식 Photon Voice SDK와 Realtime4가 아직 설치되지 않았습니다.");
        var target = NamedBuildTarget.Standalone;
        var symbols = new List<string>(PlayerSettings.GetScriptingDefineSymbols(target).Split(';'));
        if (symbols.Contains("PHOTON_VOICE_R5")) throw new InvalidOperationException("Fusion2.0.12에서는 Realtime5 분기를 활성화하지 않습니다.");
        if (!symbols.Contains("PHOTON_VOICE_R4")) symbols.Add("PHOTON_VOICE_R4");
        if (!symbols.Contains("GW_PHOTON_VOICE")) symbols.Add("GW_PHOTON_VOICE");
        PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", symbols));
        return new { target = "Standalone", enabled = new[] { "PHOTON_VOICE_R4", "GW_PHOTON_VOICE" }, compile = "not_run: 메인 후속 컴파일" };
    }

    /// <summary>[기능]: 신규 RectTransform 자식을 생성합니다. [작성자]: 윤승종</summary>
    private static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false); return rect;
    }

    /// <summary>[기능]: 신규 음성 컨테이너만 부모 영역에 맞춥니다. [작성자]: 윤승종</summary>
    private static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; }

    /// <summary>[기능]: 신규 위젯을 지정한 모서리에서 배치합니다. [작성자]: 윤승종</summary>
    private static void Place(RectTransform rect, float x, float y, float width, float height, Vector2? anchor = null)
    {
        var origin = anchor ?? new Vector2(0f, 1f);
        rect.anchorMin = origin; rect.anchorMax = origin; rect.pivot = origin;
        rect.anchoredPosition = new Vector2(origin.x == 1f ? -x : x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    /// <summary>[기능]: 기존 스타일을 복제하면서 기존 persistent 콜백을 제거합니다. [작성자]: 윤승종</summary>
    private static T Clone<T>(T seed, string name, Transform parent, string eventField) where T : Selectable
    {
        var clone = Object.Instantiate(seed, parent);
        clone.name = name;
        var serialized = new SerializedObject(clone);
        var calls = serialized.FindProperty(eventField + ".m_PersistentCalls.m_Calls");
        if (calls == null) throw new InvalidOperationException("위젯 이벤트 필드를 찾을 수 없습니다: " + eventField);
        calls.ClearArray(); serialized.ApplyModifiedPropertiesWithoutUndo();
        clone.navigation = new Navigation { mode = Navigation.Mode.None };
        return clone;
    }

    /// <summary>[기능]: 기존 버튼이나 토글의 텍스트 스타일을 재사용합니다. [작성자]: 윤승종</summary>
    private static TMP_Text Label(Component widget, string label, TMP_Text seed)
    {
        var text = widget.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
        {
            text = Text("Label", widget.transform, label, seed);
            Stretch(text.rectTransform);
        }
        text.text = label; text.fontSize = 22f; text.raycastTarget = false; return text;
    }

    /// <summary>[기능]: 기존 폰트와 공유 재질을 재사용하며 원본 폰트는 수정하지 않습니다. [작성자]: 윤승종</summary>
    private static TextMeshProUGUI Text(string name, Transform parent, string value, TMP_Text seed)
    {
        var rect = Rect(name, parent);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = seed.font; text.fontSharedMaterial = seed.fontSharedMaterial;
        text.text = value; text.fontSize = 24f; text.color = seed.color; text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.MidlineLeft; return text;
    }

    /// <summary>[기능]: 신규 Voice 컴포넌트 필드만 직렬화 연결합니다. [작성자]: 윤승종</summary>
    private static void Assign(SerializedObject target, string field, Object value)
    {
        var property = target.FindProperty(field);
        if (property == null) throw new InvalidOperationException("신규 Voice 필드 누락: " + field);
        property.objectReferenceValue = value;
    }
}
