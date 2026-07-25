using System;
using System.Reflection;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 대기실 카드 표시와 로딩 아이콘 애니메이션에 필요한 View 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class WaitingRoomPresentationTests
    {
        private const string k_PlayerCardPrefabPath =
            "Assets/_Game/Prefabs/Player_Text (TMP).prefab";

        /// <summary>
        /// [기능]: 단순 TMP 행 대신 전용 플레이어 카드 View가 제공되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void WaitingRoom_ProvidesDedicatedPlayerCardView()
        {
            Type cardViewType = typeof(RoomWaitingPanelView).Assembly.GetType(
                "GW_Devpirot.UI.PlayerWaitingCardView");

            Assert.IsNotNull(
                cardViewType,
                "대기 플레이어를 카드 형태로 표현할 PlayerWaitingCardView가 필요합니다.");
        }

        /// <summary>
        /// [기능]: 로딩 View가 회전시킬 아이콘 RectTransform 참조를 보유하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void LoadingPanelView_HasLoadingIconReference()
        {
            FieldInfo iconField = typeof(LoadingPanelView).GetField(
                "m_loadingIcon",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.IsNotNull(iconField, "LoadingPanelView에 m_loadingIcon 직렬화 필드가 필요합니다.");
            Assert.AreEqual(typeof(RectTransform), iconField.FieldType);
            Assert.IsNotNull(iconField.GetCustomAttribute<SerializeField>());
        }

        /// <summary>
        /// [기능]: 플레이어 카드가 닉네임, 로컬 여부, 준비 상태 및 색상을 한 번에 표시하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void PlayerWaitingCardView_AppliesPlayerPresentation()
        {
            GameObject root = new GameObject("PlayerCard", typeof(RectTransform));
            GameObject pinObject = new GameObject("Pin", typeof(RectTransform), typeof(Image));
            Type textType = Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro");
            Assert.IsNotNull(textType, "TextMeshProUGUI 타입을 찾을 수 없습니다.");
            GameObject nicknameObject = new GameObject("Nickname", typeof(RectTransform), textType);
            GameObject statusObject = new GameObject("Status", typeof(RectTransform), textType);
            pinObject.transform.SetParent(root.transform, false);
            nicknameObject.transform.SetParent(root.transform, false);
            statusObject.transform.SetParent(root.transform, false);

            PlayerWaitingCardView cardView = root.AddComponent<PlayerWaitingCardView>();
            SetPrivateField(cardView, "m_pinImage", pinObject.GetComponent<Image>());
            Component nicknameText = nicknameObject.GetComponent(textType);
            Component statusText = statusObject.GetComponent(textType);
            SetPrivateField(cardView, "m_nicknameText", nicknameText);
            SetPrivateField(cardView, "m_statusText", statusText);

            MethodInfo applyMethod = typeof(PlayerWaitingCardView).GetMethod(
                "Apply",
                BindingFlags.Instance | BindingFlags.Public);
            Assert.IsNotNull(applyMethod, "PlayerWaitingCardView.Apply 표시 API가 필요합니다.");

            Color accentColor = new Color(0.93f, 0.28f, 0.42f, 1f);
            applyMethod.Invoke(cardView, new object[] { "Guest_597b", true, true, accentColor });

            Assert.AreEqual("Guest_597b (나)", GetText(nicknameText));
            Assert.AreEqual("WANTED", GetText(statusText));
            Assert.IsTrue(statusObject.activeSelf);
            Assert.AreEqual(accentColor, pinObject.GetComponent<Image>().color);

            UnityEngine.Object.DestroyImmediate(root);
        }

        /// <summary>
        /// [기능]: 빈 카드 슬롯이 닉네임과 상태 문자열을 지우는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void PlayerWaitingCardView_ClearsEmptySlotPresentation()
        {
            GameObject root = new GameObject("PlayerCard", typeof(RectTransform));
            Type textType = Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro");
            Assert.IsNotNull(textType);
            GameObject nicknameObject = new GameObject("Nickname", typeof(RectTransform), textType);
            GameObject statusObject = new GameObject("Status", typeof(RectTransform), textType);
            nicknameObject.transform.SetParent(root.transform, false);
            statusObject.transform.SetParent(root.transform, false);

            PlayerWaitingCardView cardView = root.AddComponent<PlayerWaitingCardView>();
            Component nicknameText = nicknameObject.GetComponent(textType);
            Component statusText = statusObject.GetComponent(textType);
            SetPrivateField(cardView, "m_nicknameText", nicknameText);
            SetPrivateField(cardView, "m_statusText", statusText);

            MethodInfo applyMethod = typeof(PlayerWaitingCardView).GetMethod("Apply");
            MethodInfo setEmptyMethod = typeof(PlayerWaitingCardView).GetMethod("SetEmpty");
            Assert.IsNotNull(applyMethod);
            Assert.IsNotNull(setEmptyMethod, "빈 플레이어 슬롯을 표시할 SetEmpty API가 필요합니다.");

            applyMethod.Invoke(cardView, new object[] { "Guest", false, false, Color.red });
            setEmptyMethod.Invoke(cardView, null);

            Assert.AreEqual(string.Empty, GetText(nicknameText));
            Assert.AreEqual(string.Empty, GetText(statusText));

            UnityEngine.Object.DestroyImmediate(root);
        }

        /// <summary>
        /// [기능]: 대기실 View가 기존 TMP 행이 아닌 카드 프리팹을 참조하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void RoomWaitingPanelView_UsesPlayerCardPrefab()
        {
            FieldInfo cardPrefabField = typeof(RoomWaitingPanelView).GetField(
                "m_playerCardPrefab",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.IsNotNull(cardPrefabField, "RoomWaitingPanelView에 m_playerCardPrefab 필드가 필요합니다.");
            Assert.AreEqual(typeof(PlayerWaitingCardView), cardPrefabField.FieldType);
        }

        /// <summary>
        /// [기능]: 대기실 ViewModel이 빈 슬롯 생성을 위해 최대 인원을 별도 값으로 전달하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void RoomWaitingPanelViewModel_ReportsMaximumPlayerCount()
        {
            EventInfo roomDataEvent = typeof(RoomWaitingPanelViewModel).GetEvent("OnRoomDataUpdated");
            Assert.IsNotNull(roomDataEvent);

            Type expectedHandlerType = typeof(Action<string, string, int, bool, bool>);
            Assert.AreEqual(
                expectedHandlerType,
                roomDataEvent.EventHandlerType,
                "OnRoomDataUpdated는 maxPlayers 값을 포함해야 합니다.");
        }

        /// <summary>
        /// [기능]: 대기 플레이어 프리팹이 시안의 카드 구성 요소를 포함하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void PlayerWaitingCardPrefab_HasCardVisualHierarchy()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_PlayerCardPrefabPath);
            Assert.IsNotNull(prefab);
            Assert.IsNotNull(prefab.GetComponent<PlayerWaitingCardView>());
            Assert.IsNotNull(prefab.transform.Find("Pin"));
            Assert.IsNotNull(prefab.transform.Find("PortraitFrame"));
            Assert.IsNotNull(prefab.transform.Find("Nickname"));
            Assert.IsNotNull(prefab.transform.Find("Status"));
        }

        /// <summary>
        /// [기능]: 비공개 직렬화 필드에 테스트용 참조를 할당합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} 필드가 필요합니다.");
            field.SetValue(target, value);
        }

        /// <summary>
        /// [기능]: TMP 컴포넌트의 현재 표시 문자열을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static string GetText(Component textComponent)
        {
            PropertyInfo textProperty = textComponent.GetType().GetProperty("text");
            Assert.IsNotNull(textProperty);
            return (string)textProperty.GetValue(textComponent);
        }
    }
}
