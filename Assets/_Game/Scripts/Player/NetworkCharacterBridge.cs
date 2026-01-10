using Fusion;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using Unity.Cinemachine;

/// <summary>
/// [기능]: Fusion 네트워크 입력과 로컬 StarterAssets 입력 시스템을 연결하는 브릿지 클래스입니다.
/// 로컬 플레이어의 입력을 서버로 전송하고, 서버의 상태를 로컬 캐릭터에 반영합니다.
/// 유지보수성과 런타임 최적화(Zero Allocation)를 고려하여 설계되었습니다.
/// [작성자]: 윤승종
/// </summary>
public class NetworkCharacterBridge : NetworkBehaviour
{
    [Header("권한 설정 (Authority Settings)")]
    [Tooltip("활성화 시 참여자(Client)의 로컬 이동을 서버가 100% 신뢰하여 위치 보정을 제거합니다.")]
    [FormerlySerializedAs("EnableClientAuthority")]
    public bool EnableClientAuthority = true;

    // [네트워크 데이터]
    [Networked] public Vector2 NetworkedMove { get; set; }
    [Networked] public NetworkBool NetworkedJump { get; set; }
    [Networked] public NetworkBool NetworkedSprint { get; set; }
    [Networked] public NetworkBool UseClientAuth { get; set; }  // 옵션 동기화
    [Networked] public float NetworkedYaw { get; set; }         // 카메라 회전값 동기화

    // [Feature] 닉네임 동기화
    [Networked]
    public NetworkString<_16> Nickname { get; set; }

    // [Optimization] 캐싱된 컴포넌트 (매 프레임 GetComponent 호출 방지)
    private ThirdPersonController m_tpc;
    private StarterAssetsInputs m_input;
    private PlayerNameDisplay m_nameDisplay;
    private string m_lastNickname;

    #region 유니티 생명주기 (Unity Lifecycle)
    /// <summary>
    /// [기능]: 필수 컴포넌트를 초기화합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void Awake()
    {
        m_tpc = GetComponent<ThirdPersonController>();
        m_input = GetComponent<StarterAssetsInputs>();
        m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();
    }
    #endregion

    #region 닉네임 변경 감지 (Nickname Change Detection)
    // [Feature] 닉네임 변경 알림 이벤트
    public static event System.Action<NetworkCharacterBridge> OnNicknameChanged;

    /// <summary>
    /// [기능]: 매 프레임(Render) 닉네임 변경 여부를 감지하여 UI를 갱신합니다.
    /// (Fusion Changed&lt;T&gt; 미지원 환경 대응)
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public override void Render()
    {
        if (m_lastNickname != Nickname.ToString())
        {
            m_lastNickname = Nickname.ToString();
            UpdateNameDisplay();
            OnNicknameChanged?.Invoke(this);
        }
    }

    /// <summary>
    /// [기능]: PlayerNameDisplay 컴포넌트에 현재 닉네임을 반영합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void UpdateNameDisplay()
    {
        if (m_nameDisplay == null) m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();
        
        if (m_nameDisplay != null)
        {
            m_nameDisplay.SetPlayerName(Nickname.ToString());
        }
    }
    #endregion

    /// <summary>
    /// [기능]: 닉네임 설정을 위한 RPC 메서드입니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_SetNickname(string name)
    {
        Debug.Log($"[NetworkCharacterBridge] RPC_SetNickname Received on Server: {name} (from {Object.InputAuthority})");
        Nickname = name;
    }

    #region 네트워크 생명주기 (Network Lifecycle)
    /// <summary>
    /// [기능]: 네트워크 오브젝트가 스폰될 때 호출됩니다.
    /// 로컬 플레이어 설정, 초기 데이터 동기화, UI 연결 등을 수행합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 닉네임 초기화 로직 보완
    /// </summary>
    public override void Spawned()
    {
        // [설정 동기화] 호스트의 설정을 네트워크 변수에 반영
        if (HasStateAuthority)
        {
            UseClientAuth = EnableClientAuthority;
        }

        SetupNetworkTransform();

        // [Feature] 닉네임 UI 자동 연결
        SetupPlayerNameDisplay();
        UpdateNameDisplay();

        if (HasInputAuthority)
        {
            SetupLocalPlayer();
            SetupCamera();

            // 내 닉네임을 서버에 알림
            if (NetworkManager.Instance != null)
            {
                string myNick = NetworkManager.Instance.LocalNickname;
                Debug.Log($"[NetworkCharacterBridge] Spawned as InputAuthority. My Nickname is: {myNick}");

                // [Fix] 내가 호스트(StateAuthority)라면 RPC를 보낼 필요 없이 직접 값을 변경합니다.
                // (RPC가 자기 자신에게는 실행되지 않거나, 불필요한 오버헤드일 수 있음)
                if (HasStateAuthority)
                {
                    Nickname = myNick;
                    Debug.Log($"[NetworkCharacterBridge] I am Host. Nickname Set Directly: {Nickname}");
                }
                else
                {
                    RPC_SetNickname(myNick);
                    Debug.Log($"[NetworkCharacterBridge] Sending RPC_SetNickname to Host: {myNick}");
                }
            }
        }
        else
        {
            DisableRemoteInput();
        }
    }
    #endregion

    #region 초기화 헬퍼 (Initialization Helpers)
    /// <summary>
    /// PlayerNameDisplay 컴포넌트가 없으면 자동으로 추가하고 설정합니다.
    /// </summary>
    private void SetupPlayerNameDisplay()
    {
        if (m_nameDisplay == null)
        {
            var tmp = GetComponentInChildren<TMPro.TMP_Text>();
            if (tmp != null)
            {
                // TMP는 있는데 컴포넌트가 없으면 추가
                if (tmp.GetComponent<PlayerNameDisplay>() == null)
                {
                    m_nameDisplay = tmp.gameObject.AddComponent<PlayerNameDisplay>();
                }
                else 
                {
                    m_nameDisplay = tmp.GetComponent<PlayerNameDisplay>();
                }
            }
        }
    }
    #endregion

    #region 네트워크 업데이트 (Network Update)
    /// <summary>
    /// [기능]: 고정 프레임마다 호출되어 네트워크 동기화를 처리합니다. (Fusion Tick)
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public override void FixedUpdateNetwork()
    {
        // [설정 동기화] 런타임에 옵션 변경 지원
        if (HasStateAuthority)
        {
            UseClientAuth = EnableClientAuthority;
        }

        // 입력 데이터 조회
        if (GetInput(out NetworkInputData data))
        {
            ProcessInputAuthority(data);
        }
        else if (!HasInputAuthority)
        {
            // 프록시 (다른 클라이언트): 네트워크로 동기화된 입력 사용
            ApplyRemoteInput();
        }
        else
        {
            // 권한은 있으나 입력이 없는 경우 (예: 포커스 아웃)
            // 필요한 경우 여기서 입력을 초기화할 수 있습니다.
            ResetInputIfNecessary();
        }
    }
    #endregion

    #region 입력 처리 (Input Processing)
    /// <summary>
    /// [기능]: 입력 권한자(Input Authority)의 데이터 처리 및 상태 동기화
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void ProcessInputAuthority(NetworkInputData data)
    {
        // 최신 입력 데이터를 네트워크 프로퍼티에 저장 (상태 동기화용)
        NetworkedMove = data.move;
        NetworkedJump = data.jump;
        NetworkedSprint = data.sprint;
        NetworkedYaw = data.yaw;

        // [Condition] 클라이언트 권한 모드인지 확인
        if (UseClientAuth)
        {
            HandleClientAuthority(data);
        }
        // else: Server Auth 모드일 때는 호스트가 자신의 시뮬레이션 결과(CharacterController)를 유지

        // [Response Fix] 로컬 플레이어의 반응성 개선 및 Drift 제거
        if (HasInputAuthority)
        {
            ApplyLocalDirectInput();
        }
        else
        {
            // 호스트(서버)가 클라이언트 캐릭터를 시뮬레이션할 때
            ApplyDataToLocals(data);
        }
    }

    /// <summary>
    /// [기능]: 클라이언트 권한 모드(Client-Side Authority)에서 역방향 동기화(클라이언트 위치 -> 서버) 처리
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void HandleClientAuthority(NetworkInputData data)
    {
        // 호스트가 프록시(클라이언트)의 위치를 수신하여 보정
        if (HasStateAuthority && !HasInputAuthority)
        {
            // [Jitter Fix] 스냅 임계값을 0.05f로 설정하여 미세한 지터에 대한 과잉 대응 방지
            if (data.clientPos != Vector3.zero && Vector3.Distance(transform.position, data.clientPos) > 0.05f)
            {
                // CharacterController 간섭을 피하기 위해 잠시 끄고 이동
                if (m_tpc != null && m_tpc.GetComponent<CharacterController>() != null)
                {
                    var cc = m_tpc.GetComponent<CharacterController>();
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

    /// <summary>
    /// [기능]: 로컬 플레이어: 네트워크 지연 없이 즉각 반응하기 위해 Input System 값을 직접 사용
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void ApplyLocalDirectInput()
    {
        if (m_tpc != null) m_tpc.ViewYaw = Camera.main.transform.eulerAngles.y;
    }

    /// <summary>
    /// [기능]: 서버(호스트): 클라이언트가 보낸 입력 데이터로 시뮬레이션 수행
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void ApplyDataToLocals(NetworkInputData data)
    {
        if (m_input != null)
        {
            m_input.move = data.move;
            m_input.jump = data.jump;
            m_input.sprint = data.sprint;
        }

        if (m_tpc != null) m_tpc.ViewYaw = data.yaw;
    }

    /// <summary>
    /// [기능]: 프록시(원격 플레이어): 네트워크로 동기화된 입력값 적용
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void ApplyRemoteInput()
    {
        if (m_input != null)
        {
            m_input.move = NetworkedMove;
            m_input.jump = NetworkedJump;
            m_input.sprint = NetworkedSprint;
        }

        // [Unification] 프록시는 네트워크로 동기화된 카메라 회전값 사용
        if (m_tpc != null) m_tpc.ViewYaw = NetworkedYaw;
    }

    /// <summary>
    /// [기능]: 필요 시 입력을 초기화합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void ResetInputIfNecessary()
    {
        if (m_input != null)
        {
            // 필요 시 여기서 입력을 강제로 0으로 초기화할 수 있습니다.
            // 현재는 Drift 방지를 위해 로컬 상태 보존을 우선시하여 주석 처리해 두었습니다.
            // m_input.move = Vector2.zero;
            // m_input.jump = false;
            // m_input.sprint = false;
        }
    }
    #endregion

    #region 헬퍼 메서드 (Helper Methods)
    /// <summary>
    /// [기능]: NetworkTransform 컴포넌트를 초기화하고 보간 대상을 설정합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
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

    /// <summary>
    /// [기능]: 로컬 플레이어를 위한 입력 시스템 및 액션 맵을 초기화합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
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

    /// <summary>
    /// [기능]: 키보드/마우스 등 입력 장치를 PlayerInput에 강제 페어링합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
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

    /// <summary>
    /// [기능]: 시네머신 카메라의 타겟을 현재 캐릭터로 설정합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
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

    /// <summary>
    /// [기능]: 원격 플레이어의 입력을 비활성화합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void DisableRemoteInput()
    {
        var playerInput = GetComponent<PlayerInput>();
        if (playerInput != null)
        {
            playerInput.enabled = false;
        }
    }
    #endregion
}
