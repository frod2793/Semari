using Fusion;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;

/// <summary>
/// Fusion 네트워크 입력과 로컬 StarterAssets 입력 시스템을 연결합니다.
/// 유지보수성과 런타임 제로 할당(Zero Allocation)을 위해 최적화되었습니다.
/// </summary>
public class NetworkCharacterBridge : NetworkBehaviour
{
    // [설정] 클라이언트 권한 이동(Client-Side Authority) 활성화 여부
    // true: 참여자의 로컬 위치를 서버가 100% 신뢰 (보정 없음)
    // false: 서버 시뮬레이션 권한 사용 (보정 있음)
    [Tooltip("활성화 시 참여자(Client)의 로컬 이동을 서버가 100% 신뢰하여 위치 보정을 제거합니다.")]
    public bool EnableClientAuthority = true;

    // [네트워크 데이터]
    [Networked] public Vector2 NetworkedMove { get; set; }
    [Networked] public NetworkBool NetworkedJump { get; set; }
    [Networked] public NetworkBool NetworkedSprint { get; set; }
    [Networked] public NetworkBool UseClientAuth { get; set; } // 옵션 동기화

    // [Optimization] 캐싱된 컴포넌트 (매 프레임 GetComponent 방지)
    private ThirdPersonController _tpc;
    private StarterAssetsInputs _input;

    private void Awake()
    {
        _tpc = GetComponent<ThirdPersonController>();
        _input = GetComponent<StarterAssetsInputs>();
    }


    public override void Spawned()
    {
        // [설정 동기화] 호스트의 설정을 네트워크 변수에 반영
        if (HasStateAuthority)
        {
            UseClientAuth = EnableClientAuthority;
        }

        SetupNetworkTransform();

        if (HasInputAuthority)
        {
            SetupLocalPlayer();
            SetupCamera();
        }
        else
        {
            DisableRemoteInput();
        }
    }

    // [Feature] 카메라 회전값 동기화
    [Networked] public float NetworkedYaw { get; set; }

    public override void FixedUpdateNetwork()
    {
        // [설정 동기화] 런타임에 옵션 변경 지원
        if (HasStateAuthority)
        {
            UseClientAuth = EnableClientAuthority;
        }

        // [Optimization] 캐싱된 변수 사용
        var tpc = _tpc;
        var input = _input;


        if (GetInput(out NetworkInputData data))
        {
            // 입력 권한자: 최신 입력 데이터를 네트워크 프로퍼티에 저장 (상태 동기화용)
            NetworkedMove = data.move;
            NetworkedJump = data.jump;
            NetworkedSprint = data.sprint;
            NetworkedYaw = data.yaw; 

            // [Condition] 클라이언트 권한 모드인지 확인
            if (UseClientAuth)
            {
                // [Feature] Client-Side Authority (역방향 동기화) 활성화
                if (HasStateAuthority && !HasInputAuthority)
                {
                    // [Jitter Fix] 스냅 임계값을 0.05f로 상향하여 미세한 지터에 대한 과잉 대응 방지
                    if (data.clientPos != Vector3.zero && Vector3.Distance(transform.position, data.clientPos) > 0.05f)
                    {
                        // CharacterController 간섭을 피하기 위해 잠시 끄고 이동
                        if (tpc != null && tpc.GetComponent<CharacterController>() != null)
                        {
                            var cc = tpc.GetComponent<CharacterController>();
                            cc.enabled = false;
                            transform.position = data.clientPos;
                            cc.enabled = true;
                        }
                        else
                        {
                            transform.position = data.clientPos;
                        }
                    }
                }
            }
            // else: Server Auth 모드일 때는 호스트가 자신의 시뮬레이션 결과(CharacterController)를 유지

            // [Response Fix] 반응성 개선 및 Drift 제거
            if (HasInputAuthority)
            {
                // 로컬 플레이어:
                // 네트워크 지연(RTT)이 포함된 'data'로 'm_input'을 덮어쓰지 않습니다.
                // 대신 Unity Input System이 실시간으로 갱신하는 'm_input'을 그대로 사용하여 즉각 반응하게 합니다.
                // 카메라도 실시간 로컬 카메라 각도를 사용합니다.
                if (tpc != null) tpc.ViewYaw = Camera.main.transform.eulerAngles.y;
            }
            else
            {
                // 호스트(서버)가 클라이언트 캐릭터를 시뮬레이션할 때:
                // 클라이언트가 보낸 'data'를 입력에 적용하여 움직임을 재현합니다.
                if (input != null)
                {
                    input.move = data.move;
                    input.jump = data.jump;
                    input.sprint = data.sprint;
                }
                
                if (tpc != null) tpc.ViewYaw = data.yaw;
            }
        }
        else if (!HasInputAuthority)
        {
            // 프록시 (다른 클라이언트): 네트워크로 동기화된 입력 사용
            if (input != null)
            {
                input.move = NetworkedMove;
                input.jump = NetworkedJump;
                input.sprint = NetworkedSprint;
            }
            
            // [Unification] 프록시는 네트워크로 동기화된 카메라 회전값 사용
            if (tpc != null) tpc.ViewYaw = NetworkedYaw;
        }
        else
        {
            // [권한자이나 입력 없음] 
            // GetInput 실패 시 (예: 입력 버퍼 고갈, 포커스 아웃 등).
            // 하드웨어 입력이 우선이므로 강제 초기화는 하지 않으나, 비정상적인 입력 고착(Stuck)을 방지하기 위한 안전장치입니다.
            if (input != null)
            {
                 // 필요 시 여기서 입력을 강제로 0으로 초기화할 수 있습니다.
                 // 현재는 Drift 방지를 위해 로컬 상태 보존을 우선시하여 주석 처리해 두었습니다.
                 input.move = Vector2.zero;
                 input.jump = false;
                 input.sprint = false;
            }
        }
    }

    // --- 헬퍼 메서드 ---

    private void SetupNetworkTransform()
    {
        var nt = GetComponent<NetworkTransform>();
        if (nt == null)
        {
            nt = gameObject.AddComponent<NetworkTransform>();
        }

        // [Jitter Fix] 1. InterpolationTarget (시각적 보간 대상) 설정
        // Fusion 버전에 따라 속성명이 다를 수 있어 리플렉션으로 안전하게 처리합니다.
        Transform visual = transform.Find("Geometry");
        if (visual == null) visual = transform.Find("Visuals");
        if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);

        if (visual != null)
        {
            try
            {
                // Fusion 1.x: InterpolationTarget, Fusion 2.x: RenderSource 등 시도
                var targetProp = nt.GetType().GetProperty("InterpolationTarget") ?? nt.GetType().GetProperty("RenderSource");
                if (targetProp != null)
                {
                    targetProp.SetValue(nt, visual);
                    Debug.Log($"[NetworkCharacterBridge] Reflection: Interpolation Target set to {visual.name} via {targetProp.Name}");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[NetworkCharacterBridge] Interpolation Target 설정 실패: {ex.Message}");
            }
        }

        // [Jitter Fix] 2. InterpolationDataSource 설정
        try
        {
            var prop = nt.GetType().GetProperty("InterpolationDataSource");
            if (prop != null)
            {
                var enumType = prop.PropertyType;
                // 입력 권한자(로컬 플레이어)는 Predicted(2), 그 외는 Auto(0)를 선호합니다.
                string sourceName = HasInputAuthority ? "Predicted" : "Auto";
                var value = System.Enum.Parse(enumType, sourceName);
                prop.SetValue(nt, value);
                Debug.Log($"[NetworkCharacterBridge] Reflection: InterpolationDataSource set to {sourceName}.");
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[NetworkCharacterBridge] NetworkTransform DataSource 설정 실패: {ex.Message}");
        }
    }

    private void SetupLocalPlayer()
    {
        // 1. NetworkManager에 등록
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.LocalInput = GetComponent<StarterAssetsInputs>();
            Debug.Log($"[NetworkCharacterBridge] LocalInput이 등록되었습니다. 권한: {Object.InputAuthority}");
        }

        // 2. PlayerInput 설정
        var playerInput = GetComponent<PlayerInput>();
        if (playerInput != null)
        {
            playerInput.enabled = true;

            // [Modified] Action Asset 직접 할당 로직 제거 (Inspector 자동 할당 사용)
            if (playerInput.actions == null)
            {
                Debug.LogWarning("[NetworkCharacterBridge] PlayerInput에 Actions가 할당되지 않았습니다. 인스펙터에서 확인해주세요.");
            }


            // 메시징 및 맵 설정
            playerInput.notificationBehavior = PlayerNotifications.SendMessages;
            playerInput.defaultActionMap = "Player";
            
            // 디바이스 강제 페어링 (입력 시스템 필수)
            PairInputDevices(playerInput);
            
            // 액션 맵 활성화 보장
            if (playerInput.currentActionMap == null || playerInput.currentActionMap.name != "Player")
            {
                playerInput.SwitchCurrentActionMap("Player");
            }

            Debug.Log($"[NetworkCharacterBridge] 로컬 플레이어를 위한 PlayerInput 초기화 완료.");
        }
    }

    private void PairInputDevices(PlayerInput playerInput)
    {
        playerInput.neverAutoSwitchControlSchemes = true; // 자동 전환 방지
        
        if (Keyboard.current != null && Mouse.current != null)
        {
            try 
            {
                playerInput.SwitchCurrentControlScheme("KeyboardMouse", Keyboard.current, Mouse.current);
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[NetworkCharacterBridge] 디바이스 페어링 실패: {ex.Message}");
            }
        }
        else
        {
            Debug.LogError("[NetworkCharacterBridge] 페어링할 키보드 또는 마우스를 찾을 수 없습니다!");
        }
    }

    private void SetupCamera()
    {
        var cameraHandler = GetComponent<NetworkCameraHandler>();
        if (cameraHandler == null || cameraHandler.CinemachineCameraTarget == null) return;

        // Unity.Cinemachine (신규 버전) 시도
        var cinemachineCamera = FindFirstObjectByType<CinemachineCamera>();
        if (cinemachineCamera != null)
        {
            cinemachineCamera.Follow = cameraHandler.CinemachineCameraTarget.transform;
            cinemachineCamera.LookAt = cameraHandler.CinemachineCameraTarget.transform;
            return;
        }

        // Cinemachine (구 버전) 시도
        var vcam = FindFirstObjectByType<CinemachineVirtualCamera>();
        if (vcam != null)
        {
            vcam.Follow = cameraHandler.CinemachineCameraTarget.transform;
            vcam.LookAt = cameraHandler.CinemachineCameraTarget.transform;
        }
    }

    private void DisableRemoteInput()
    {
        var playerInput = GetComponent<PlayerInput>();
        if (playerInput != null)
        {
            playerInput.enabled = false;
        }
    }
}
