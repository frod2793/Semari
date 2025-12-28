using Fusion;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;


public class NetworkCharacterBridge : NetworkBehaviour
{
    private StarterAssetsInputs m_input;

    // 네트워크를 통해 동기화될 데이터 (원격 플레이어도 이동 애니메이션을 위해 필요함)
    [Networked] public Vector2 NetworkedMove { get; set; }
    [Networked] public NetworkBool NetworkedJump { get; set; }
    [Networked] public NetworkBool NetworkedSprint { get; set; }

    private void Awake()
    {
        m_input = GetComponent<StarterAssetsInputs>();
    }

    public override void Spawned()
    {
        if (HasInputAuthority)
        {
            // 로컬 플레이어인 경우, 입력을 NetworkManager에 등록
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.LocalInput = m_input;
                Debug.Log($"[NetworkCharacterBridge] LocalInput registered for {Object.InputAuthority}");
            }

            // 시네머신 카메라 연결 (Unity.Cinemachine 대응)
            var cinemachineCamera = FindFirstObjectByType<CinemachineCamera>();
            if (cinemachineCamera != null)
            {
                var controller = GetComponent<ThirdPersonController>();
                if (controller != null && controller.CinemachineCameraTarget != null)
                {
                    cinemachineCamera.Follow = controller.CinemachineCameraTarget.transform;
                    cinemachineCamera.LookAt = controller.CinemachineCameraTarget.transform;
                    Debug.Log($"[NetworkCharacterBridge] Cinemachine Follow/LookAt Target set to {controller.CinemachineCameraTarget.name}");
                }
            }
            else
            {
                // 하위 호환성을 위해 VirtualCamera도 체크
                var vcam = FindFirstObjectByType<CinemachineVirtualCamera>();
                if (vcam != null)
                {
                    var controller = GetComponent<ThirdPersonController>();
                    if (controller != null && controller.CinemachineCameraTarget != null)
                    {
                        vcam.Follow = controller.CinemachineCameraTarget.transform;
                        vcam.LookAt = controller.CinemachineCameraTarget.transform;
                        Debug.Log($"[NetworkCharacterBridge] CinemachineVirtualCamera Follow/LookAt Target set to {controller.CinemachineCameraTarget.name}");
                    }
                }
            }

        }
        else
        {
            // 원격 프록시인 경우, 로컬 입력(키보드/마우스)이 간섭하지 않도록 PlayerInput 비활성화
            var playerInput = GetComponent<PlayerInput>();
            if (playerInput != null)
            {
                playerInput.enabled = false;
            }
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (GetInput(out NetworkInputData data))
        {
            // 입력 권한자가 Fusion 입력을 업데이트하고, 이를 네트워크 프로퍼티에도 저장
            NetworkedMove = data.move;
            NetworkedJump = data.jump;
            NetworkedSprint = data.sprint;
        }

        // 모든 클라이언트(권한자, 서버, 원격 프록시)에서 동기화된 데이터를 로컬 입력 컴포넌트에 주입
        // 이를 통해 ThirdPersonController (FixedUpdateNetwork)가 이 값을 참조하여 이동을 처리함
        m_input.move = NetworkedMove;
        m_input.jump = NetworkedJump;
        m_input.sprint = NetworkedSprint;
    }
}
