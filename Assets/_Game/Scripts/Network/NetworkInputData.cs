using Fusion;
using UnityEngine;

namespace GW_Devpirot.Network
{
    /// <summary>
    /// [기능]: 클라이언트에서 서버로 전송하는 입력 데이터 구조체입니다.
    /// [작성자]: 윤승종
    /// </summary>
/// <summary>
/// [기능]: 입력 버튼 정의 (NetworkButtons용)
/// </summary>
public enum MyButtons
{
    Jump = 0,
    Sprint = 1,
    Attack = 2,
    Interact = 3,
    Drop = 4, // [Feature] 아이템 버리기
    Throw = 5 // [Feature] 이모지 카드 투척
}

public struct NetworkInputData : INetworkInput
{
    public Vector3 Direction; // 레거시 지원
    public Vector2 Move;      // [변경됨]: move -> Move (PascalCase 준수)
    public NetworkButtons buttons; // [리팩토링] NetworkBool 대신 NetworkButtons 사용
    public float yaw;         
    public float pitch;       
    
    // [기능] 클라이언트 권한: 호스트에게 내 위치를 강제 동기화하기 위한 데이터
    public Vector3 clientPos; 
    
    // [Feature] 핫바 슬롯 선택 (0: 없음, 1~5: 슬롯 인덱스)
    public int HotbarSlot;
    }
}
