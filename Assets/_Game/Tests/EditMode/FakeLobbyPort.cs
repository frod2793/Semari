using System;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: ILobbyPort 테스트 더블.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class FakeLobbyPort : ILobbyPort
    {
        #region 프로퍼티 (Properties)
        public LobbySnapshot Current { get; set; } = LobbySnapshot.Empty;
        public int LocalPlayerId { get; set; } = 1;
        public Animal LastRequestedAnimal { get; private set; } = Animal.None;
        public bool? LastRequestedReady { get; private set; }
        public int StartLevelCallCount { get; private set; }
        public SessionResult StartLevelResult { get; set; } = SessionResult.Success;
        public UniTaskCompletionSource<SessionResult> PendingStartLevel { get; set; }
        #endregion

        #region 이벤트 (Events)
        public event Action<LobbySnapshot> LobbyChanged;
        #endregion

        #region 테스트 제어 (Test Control)
        /// <summary>
        /// [기능]: 스냅샷을 갱신하고 이벤트를 발생시킨다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PublishSnapshot(LobbySnapshot snapshot)
        {
            Current = snapshot;
            LobbyChanged?.Invoke(snapshot);
        }
        #endregion

        #region Port 구현 (Port Implementation)
        /// <summary>
        /// [기능]: 동물 선택 요청을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RequestSelectAnimal(Animal animal)
        {
            LastRequestedAnimal = animal;
        }

        /// <summary>
        /// [기능]: 준비 상태 전환 요청을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RequestSetReady(bool isReady)
        {
            LastRequestedReady = isReady;
        }

        /// <summary>
        /// [기능]: 레벨 시작을 비동기 수행한다. PendingStartLevel이 설정되어 있으면 완료를 대기한다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionResult> StartLevelAsync()
        {
            StartLevelCallCount++;
            if (PendingStartLevel != null)
            {
                return PendingStartLevel.Task;
            }
            return UniTask.FromResult(StartLevelResult);
        }
        #endregion
    }
}
