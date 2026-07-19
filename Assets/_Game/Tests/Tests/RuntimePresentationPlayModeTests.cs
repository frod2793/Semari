using System.IO;
using System.Reflection;
using Fusion;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using GW_Devpirot.Data;
using NUnit.Framework;
using UnityEngine;
using Assert = NUnit.Framework.Assert;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 설정 저장, 상호작용 UI, 플레이어 목록, 일시정지 및 애니메이션 상태 흐름을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class RuntimePresentationPlayModeTests
    {
        #region 내부 필드 (Private Fields)
        private GameObject m_testObject;
        private string m_settingsPath;
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 실제 사용자 설정과 분리된 임시 설정 관리자를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 설정 테스트 격리 환경을 추가했습니다.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            m_settingsPath = Path.Combine(Application.temporaryCachePath, $"GW_Settings_Test_{System.Guid.NewGuid():N}.json");
            m_testObject = new GameObject("RuntimePresentationPlayModeTests");
            m_testObject.SetActive(false);
        }

        /// <summary>
        /// [기능]: 임시 설정 파일과 테스트 오브젝트를 제거하고 전역 시간 배율을 복구합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트 간 상태 누수를 방지하는 정리를 추가했습니다.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1.0f;
            if (File.Exists(m_settingsPath))
            {
                File.Delete(m_settingsPath);
            }

            if (m_testObject != null)
            {
                Object.DestroyImmediate(m_testObject);
            }
        }
        #endregion

        #region 테스트 메서드 (Test Methods)
        /// <summary>
        /// [기능]: 감도 변경이 이벤트를 발생시키고 JSON 저장 후 다시 로드되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 설정 저장·로드 통합 검증을 추가했습니다.
        /// </summary>
        [Test]
        public void Settings_SensitivityPersistsAndRaisesEvents()
        {
            GameSettingsManager manager = CreateSettingsManager();
            SettingsLogic logic = new SettingsLogic(manager);
            float notifiedValue = -1.0f;
            logic.OnSensitivityChanged += value => notifiedValue = value;

            logic.SetSensitivity(2.75f);
            Assert.AreEqual(2.75f, manager.MouseSensitivity, 0.0001f);
            Assert.AreEqual(2.75f, notifiedValue, 0.0001f);
            Assert.IsTrue(File.Exists(m_settingsPath), "설정 파일이 생성되어야 합니다.");

            manager.MouseSensitivity = 0.25f;
            manager.LoadSettings();
            Assert.AreEqual(2.75f, manager.MouseSensitivity, 0.0001f, "저장된 감도가 다시 로드되어야 합니다.");
        }

        /// <summary>
        /// [기능]: 오디오 설정과 패널 열기·닫기 명령이 View 구독 이벤트로 전달되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 설정 MVVM 단방향 이벤트 흐름 검증을 추가했습니다.
        /// </summary>
        [Test]
        public void Settings_AudioAndPanelCommandsPublishViewState()
        {
            GameSettingsManager manager = CreateSettingsManager();
            SettingsLogic logic = new SettingsLogic(manager);
            int panelEventCount = 0;
            bool lastPanelState = false;
            float notifiedMaster = -1.0f;
            logic.OnPanelStateChanged += isOpen =>
            {
                panelEventCount++;
                lastPanelState = isOpen;
            };
            logic.OnAudioSettingsChanged += (master, bgm, sfx) => notifiedMaster = master;

            logic.OpenPanel();
            Assert.IsTrue(lastPanelState);
            logic.SetAudioVolume(0.6f, 0.4f, 0.2f);
            logic.ClosePanel();

            Assert.AreEqual(2, panelEventCount);
            Assert.IsFalse(lastPanelState);
            Assert.AreEqual(0.6f, manager.Audio.MasterVolume, 0.0001f);
            Assert.AreEqual(0.4f, manager.Audio.BGMVolume, 0.0001f);
            Assert.AreEqual(0.2f, manager.Audio.SFXVolume, 0.0001f);
            Assert.AreEqual(0.6f, notifiedMaster, 0.0001f);
        }

        /// <summary>
        /// [기능]: 설정 초기화가 감도, 오디오 및 그래픽 DTO를 기본값으로 되돌리는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 설정 초기화 회귀 검증을 추가했습니다.
        /// </summary>
        [Test]
        public void Settings_ResetRestoresDefaults()
        {
            GameSettingsManager manager = CreateSettingsManager();
            manager.MouseSensitivity = 4.0f;
            manager.Audio.MasterVolume = 0.1f;
            manager.Graphics.QualityIndex = 0;

            manager.ResetSettings();

            Assert.AreEqual(1.0f, manager.MouseSensitivity, 0.0001f);
            Assert.AreEqual(1.0f, manager.Audio.MasterVolume, 0.0001f);
            Assert.AreEqual(2, manager.Graphics.QualityIndex);
        }

        /// <summary>
        /// [기능]: 상호작용 ViewModel이 안내 문구와 표시 상태를 중복 없이 전달하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 상호작용 UI 상태 변경 검증을 추가했습니다.
        /// </summary>
        [Test]
        public void InteractionViewModel_ShowAndHidePublishesStateOnce()
        {
            InteractionViewModel viewModel = new InteractionViewModel();
            int textEvents = 0;
            int visibilityEvents = 0;
            viewModel.OnTextChanged += text => textEvents++;
            viewModel.OnVisibilityChanged += isVisible => visibilityEvents++;

            viewModel.Show("[E] 카드 회수");
            viewModel.Show("[E] 카드 회수");
            viewModel.Hide();

            Assert.AreEqual("[E] 카드 회수", viewModel.InteractionText);
            Assert.IsFalse(viewModel.IsVisible);
            Assert.AreEqual(1, textEvents, "동일한 문구는 중복 이벤트를 발생시키면 안 됩니다.");
            Assert.AreEqual(2, visibilityEvents, "표시와 숨김 상태 변화만 전달되어야 합니다.");
        }

        /// <summary>
        /// [기능]: 인게임 플레이어 모델이 PlayerRef 기준으로 중복을 방지하고 제거·초기화를 수행하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 플레이어 목록 모델의 생명주기 검증을 추가했습니다.
        /// </summary>
        [Test]
        public void InGamePlayerModel_AddRemoveAndClearMaintainsIdentity()
        {
            InGameUIModel model = new InGameUIModel();
            PlayerRef firstPlayer = PlayerRef.FromIndex(1);
            PlayerRef secondPlayer = PlayerRef.FromIndex(2);

            model.AddPlayer(new InGamePlayerInfo(firstPlayer, "첫 번째", true));
            model.AddPlayer(new InGamePlayerInfo(firstPlayer, "중복", false));
            model.AddPlayer(new InGamePlayerInfo(secondPlayer, "두 번째", false));
            Assert.AreEqual(2, model.PlayerList.Count);

            model.RemovePlayer(firstPlayer);
            Assert.AreEqual(1, model.PlayerList.Count);
            Assert.AreEqual(secondPlayer, model.PlayerList[0].PlayerRef);

            model.ClearPlayers();
            Assert.AreEqual(0, model.PlayerList.Count);
        }

        /// <summary>
        /// [기능]: 멀티플레이 일시정지가 Time.timeScale을 멈추지 않고 ViewModel 이벤트와 상태만 변경하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네트워크 안전 일시정지 정책 검증을 추가했습니다.
        /// </summary>
        [Test]
        public void PauseMenu_ToggleDoesNotStopNetworkSimulationTime()
        {
            PauseMenuLogic logic = new PauseMenuLogic(null);
            PauseMenuViewModel viewModel = new PauseMenuViewModel(logic);
            int eventCount = 0;
            viewModel.OnPauseStateChanged += isPaused => eventCount++;
            Time.timeScale = 1.0f;

            viewModel.TogglePause();
            Assert.IsTrue(viewModel.IsPaused);
            Assert.AreEqual(1.0f, Time.timeScale, 0.0001f);

            viewModel.Resume();
            Assert.IsFalse(viewModel.IsPaused);
            Assert.AreEqual(1.0f, Time.timeScale, 0.0001f);
            Assert.AreEqual(2, eventCount);
            viewModel.Dispose();
        }

        /// <summary>
        /// [기능]: 이동, 점프, 웅크리기 및 자유 낙하 상태가 애니메이션 ViewModel에 정확히 반영되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 플레이어 애니메이션 상태 계산 검증을 추가했습니다.
        /// </summary>
        [Test]
        public void AnimationViewModel_MapsMovementAndActionStates()
        {
            PlayerAnimationViewModel viewModel = new PlayerAnimationViewModel();
            int pickupEvents = 0;
            int kickEvents = 0;
            int strongKickEvents = 0;
            viewModel.OnPickUpTriggered += () => pickupEvents++;
            viewModel.OnKickTriggered += () => kickEvents++;
            viewModel.OnStrongKickTriggered += () => strongKickEvents++;

            viewModel.SetMoveState(4.0f, 8.0f, false, true, true, new Vector3(1.0f, -2.0f, 3.0f));
            viewModel.TriggerPickUp();
            viewModel.TriggerKick();
            viewModel.TriggerStrongKick();

            Assert.AreEqual(0.5f, viewModel.SpeedRatio, 0.0001f);
            Assert.IsTrue(viewModel.IsFreeFall);
            Assert.IsTrue(viewModel.IsCrouching);
            Assert.IsTrue(viewModel.IsJumping);
            Assert.AreEqual(1, pickupEvents);
            Assert.AreEqual(1, kickEvents);
            Assert.AreEqual(1, strongKickEvents);
        }

        /// <summary>
        /// [기능]: 탈출 마커가 잠금 단계에서는 숨고 금고 개방 단계에서만 표시되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 런타임 HUD 목표 단계 표현 회귀를 추가했습니다.
        /// </summary>
        [Test]
        public void RoundHud_ExitMarkerIsPrivateUntilVaultOpens()
        {
            Assert.IsFalse(RoundClueFormatter.ShouldShowExitMarker(RoundObjectivePhase.Locked));
            Assert.IsTrue(RoundClueFormatter.ShouldShowExitMarker(RoundObjectivePhase.VaultOpened));
            Assert.IsFalse(RoundClueFormatter.ShouldShowExitMarker(RoundObjectivePhase.Cleared));
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 비활성 오브젝트에 설정 경로를 먼저 주입하여 실제 사용자 파일을 수정하지 않는 관리자를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트 전용 설정 관리자 생성기를 추가했습니다.
        /// </summary>
        private GameSettingsManager CreateSettingsManager()
        {
            GameSettingsManager manager = m_testObject.AddComponent<GameSettingsManager>();
            FieldInfo pathField = typeof(GameSettingsManager).GetField("m_settingsPath", BindingFlags.Instance | BindingFlags.NonPublic);
            pathField.SetValue(manager, m_settingsPath);
            m_testObject.SetActive(true);
            manager.LoadSettings();
            return manager;
        }
        #endregion
    }
}
