using Fusion;
using UnityEngine;

public struct NetworkInputData : INetworkInput
{
    public Vector3 Direction; // Legacy support for PlayerController
    public Vector2 move;      // For ThirdPersonController
    public NetworkBool jump;  // For ThirdPersonController
    public NetworkBool sprint;// For ThirdPersonController
}