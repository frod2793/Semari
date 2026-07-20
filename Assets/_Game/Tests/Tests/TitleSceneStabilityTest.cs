using System.Collections;
using System.Reflection;
using GW_Devpirot.Network;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 타이틀 씬의 네트워크 권한 단일성과 설정 UI 직렬화 무결성을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class TitleSceneStabilityTest
    {
        #region 테스트 메서드 (Test Methods)
        /// <summary>
        /// [기능]: 타이틀 씬 진입 시 활성 NetworkManager가 하나만 존재하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-13
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 네트워크 권한 회귀 검증을 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_001_TitleScene_HasSingleNetworkManagerAuthority()
        {
            SceneManager.LoadScene("TitleScene");
            yield return null;
            yield return null;

            NetworkManager[] managers = Object.FindObjectsByType<NetworkManager>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            Assert.AreEqual(1, managers.Length, "타이틀 씬에는 전역 NetworkManager 하나만 존재해야 합니다.");
            Assert.AreEqual("DontDestroyOnLoad", managers[0].gameObject.scene.name,
                "타이틀 UI는 RootLifetimeScope의 전역 NetworkManager를 사용해야 합니다.");
        }

        /// <summary>
        /// [기능]: 타이틀 설정 View가 실제 패널과 입력 UI 참조를 보유하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-13
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 빈 SettingsView 회귀 검증을 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_002_TitleSettingsView_HasVisualHierarchyAndClosedInitialState()
        {
            SceneManager.LoadScene("TitleScene");
            yield return null;
            yield return null;

            SettingsView settingsView = Object.FindFirstObjectByType<SettingsView>(FindObjectsInactive.Include);

            Assert.IsNotNull(settingsView, "타이틀 씬에 SettingsView가 존재해야 합니다.");
            Assert.Greater(settingsView.transform.childCount, 0, "SettingsView는 실제 UI 하이어라키를 포함해야 합니다.");
            Assert.IsFalse(settingsView.IsPanelOpen, "설정 패널은 타이틀 진입 시 닫힌 상태여야 합니다.");
        }

        /// <summary>
        /// [기능]: 타이틀 테스트 모드 변경이 실제 네트워크 권한 객체와 동기화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-13
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: UI 모델과 NetworkManager 테스트 상태 불일치 회귀 검증을 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_003_TestMode_SynchronizesWithNetworkManager()
        {
            SceneManager.LoadScene("TitleScene");
            yield return null;
            yield return null;

            LobbyUIView lobbyView = Object.FindFirstObjectByType<LobbyUIView>();
            FieldInfo viewModelField = typeof(LobbyUIView).GetField(
                "m_viewModel",
                BindingFlags.Instance | BindingFlags.NonPublic);
            LobbyViewModel viewModel = (LobbyViewModel)viewModelField.GetValue(lobbyView);
            NetworkManager networkManager = Object.FindFirstObjectByType<NetworkManager>();

            viewModel.UpdateTestMode(true);

            Assert.IsTrue(networkManager.IsTestMode,
                "LobbyViewModel의 테스트 모드는 실제 NetworkManager 상태와 동기화되어야 합니다.");
        }

        /// <summary>
        /// [기능]: 사용자가 로비 진입을 요청하기 전에는 Photon Runner를 생성하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-13
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 타이틀 대기 중 불필요한 네트워크 자동 연결 회귀 검증을 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_004_TitleIdle_DoesNotStartNetworkRunner()
        {
            NetworkManager existingNetworkManager = Object.FindFirstObjectByType<NetworkManager>();
            Fusion.NetworkRunner runnerBeforeTitleLoad = existingNetworkManager != null
                ? existingNetworkManager.Runner
                : null;

            SceneManager.LoadScene("TitleScene");
            yield return null;
            yield return null;

            NetworkManager networkManager = Object.FindFirstObjectByType<NetworkManager>();

            Assert.AreSame(runnerBeforeTitleLoad, networkManager.Runner,
                "플레이 버튼을 누르기 전에는 타이틀 씬이 새 NetworkRunner를 생성하지 않아야 합니다.");
        }

        /// <summary>
        /// [기능]: 설정형 방 생성, 준비 및 잠금방 참가 UI의 필수 직렬화 참조가 연결되어 있는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네트워크 로비 신규 입력 UI의 씬 참조 회귀 검증을 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_005_NetworkLobbyViews_HaveRequiredReferences()
        {
            SceneManager.LoadScene("TitleScene");
            yield return null;
            yield return null;

            AssertViewReferencesAssigned<CreateRoomPanelView>(
                "m_roomNameInput",
                "m_passwordInput",
                "m_allowQuickJoinToggle",
                "m_maxPlayersInput",
                "m_confirmCreateButton",
                "m_cancelCreateButton");
            AssertViewReferencesAssigned<RoomWaitingPanelView>(
                "m_roomNameText",
                "m_playerCountText",
                "m_playerListContent",
                "m_playerCardPrefab",
                "m_readyButton",
                "m_readyButtonText",
                "m_startGameButton",
                "m_leaveButton");
            AssertViewReferencesAssigned<LoadingPanelView>(
                "m_rootPanel",
                "m_loadingText",
                "m_loadingIcon");
            AssertViewReferencesAssigned<RoomPasswordPanelView>(
                "m_panelRoot",
                "m_roomNameText",
                "m_passwordInput",
                "m_submitButton",
                "m_cancelButton");
        }

        /// <summary>
        /// [기능]: 지정 View의 비공개 Unity 오브젝트 참조 필드가 모두 할당되어 있는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 로비 UI 직렬화 참조 검증 공통 로직을 추가했습니다.
        /// </summary>
        private static void AssertViewReferencesAssigned<TView>(params string[] fieldNames)
            where TView : MonoBehaviour
        {
            TView view = Object.FindFirstObjectByType<TView>(FindObjectsInactive.Include);
            Assert.IsNotNull(view, $"{typeof(TView).Name}을 찾을 수 없습니다.");

            for (int index = 0; index < fieldNames.Length; index++)
            {
                FieldInfo field = typeof(TView).GetField(
                    fieldNames[index],
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(field, $"{typeof(TView).Name}.{fieldNames[index]} 필드가 없습니다.");
                Assert.IsNotNull(field.GetValue(view),
                    $"{typeof(TView).Name}.{fieldNames[index]} 참조가 비어 있습니다.");
            }
        }
        #endregion
    }
}
