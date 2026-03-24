using Fusion;
using UnityEngine;

namespace GW_Devpirot.Network
{
    /// <summary>
    /// [기능]: 입력 버튼 정의 (NetworkButtons용)
    /// [작성자]: 윤승종
    /// </summary>
    public enum MyButtons
    {
        Jump = 0,
        Sprint = 1,
        Attack = 2,
        Interact = 3,
        Drop = 4,
        Throw = 5,
        Kick = 6,
        Crouch = 7,
        StrongKick = 8
    }

    /// <summary>
    /// [기능]: 클라이언트에서 서버로 전송하는 입력 데이터 구조체입니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-02-12
    /// [수정 내용]: 구조체 필드 정리 및 주석 추가
    /// </summary>
    public struct NetworkInputData : INetworkInput
    {
        #region 내부 필드 (Private Fields)
        public Vector2 Move;         // 이동 입력 (WASD / Joystick)
        public NetworkButtons Buttons; // 버튼 상태 (Jump, Sprint 등)
        public float Yaw;            // 가로 회전값
        public float Pitch;          // 세로 회전값
        public Vector3 ClientPos;    // 클라이언트 권한 위치 동기화용
        public int HotbarSlot;       // 활성화된 핫바 슬롯 인덱스

        [System.Obsolete("Direction 필드는 레거시입니다. Move 필드를 사용하세요.")]
        public Vector3 Direction;
        #endregion
    }
}