using Fusion;
using UnityEngine;

/// <summary>
/// [기능]: 클라이언트에서 서버로 전송하는 입력 데이터 구조체입니다.
/// [작성자]: 윤승종
/// </summary>
public struct NetworkInputData : INetworkInput
{
    public Vector3 Direction; // Legacy support for PlayerController
    public Vector2 move;      // For ThirdPersonController
    public NetworkBool jump;  // For ThirdPersonController
    public NetworkBool sprint;// For ThirdPersonController
    public float yaw;         // [Feature] Camera Rotation (Y-axis) for correct movement direction
    
    // [Feature] Client-Side Authority: 호스트에게 내 위치를 강제 동기화하기 위한 데이터
    public Vector3 clientPos; 
}  