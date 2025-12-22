using Fusion;
using UnityEngine;

public class PlayerController : NetworkBehaviour
{
    [SerializeField] private float m_moveSpeed = 5f;

    public override void FixedUpdateNetwork()
    {
        if (GetInput(out NetworkInputData data))
        {
            data.Direction.Normalize();
            transform.Translate(data.Direction * m_moveSpeed * Runner.DeltaTime);
        }
    }
}