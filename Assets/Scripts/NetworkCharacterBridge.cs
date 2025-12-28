using Fusion;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;


public class NetworkCharacterBridge : NetworkBehaviour
{
    private StarterAssetsInputs m_input;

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
        // 네트워크 입력을 가져와서 캐릭터 컨트롤러에 적용
        if (GetInput(out NetworkInputData data))
        {
            m_input.move = data.move;
            m_input.jump = data.jump;
            m_input.sprint = data.sprint;
        }
    }
}
