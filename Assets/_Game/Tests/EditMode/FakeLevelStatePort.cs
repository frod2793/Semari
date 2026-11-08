using System;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: ILevelStatePort 수제 테스트 더블. 스냅샷 발행과 다시하기·방 복귀 요청 횟수를 기록한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class FakeLevelStatePort : ILevelStatePort
    {
        #region 프로퍼티 (Properties)
        public LevelSnapshot Current { get; set; } = LevelSnapshot.Empty;
        public int RestartCallCount { get; private set; }
        public int ReturnToRoomCallCount { get; private set; }
        #endregion

        #region 이벤트 (Events)
        public event Action<LevelSnapshot> Changed;
        #endregion

        #region 테스트 제어 (Test Control)
        /// <summary>
        /// [기능]: 레벨 스냅샷을 갱신하고 Changed 이벤트를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Publish(LevelSnapshot snapshot)
        {
            Current = snapshot;
            Changed?.Invoke(snapshot);
        }
        #endregion

        #region Port 구현 (Port Implementation)
        /// <summary>
        /// [기능]: 다시하기 요청 호출 횟수를 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RequestRestart()
        {
            RestartCallCount++;
        }

        /// <summary>
        /// [기능]: 방 복귀 요청 호출 횟수를 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RequestReturnToRoom()
        {
            ReturnToRoomCallCount++;
        }
        #endregion
    }
}
