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
    Interact = 3
}

public struct NetworkInputData : INetworkInput
{
    public Vector3 Direction; // Legacy support
    public Vector2 move;      
    public NetworkButtons buttons; // [Refactor] NetworkBool 대신 NetworkButtons 사용
    public float yaw;         
    public float pitch;       
    
    // [Feature] Client-Side Authority: 호스트에게 내 위치를 강제 동기화하기 위한 데이터
    public Vector3 clientPos; 
    }
}
