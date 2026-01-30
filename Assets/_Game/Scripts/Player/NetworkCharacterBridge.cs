using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using GW_Devpirot.Network;

namespace GW_Devpirot.Player
{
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

    [Header("카메라 설정 (Camera Settings)")]
    [SerializeField] private Transform m_cameraRoot; // 1인칭 카메라가 부착될 위치 (Head)
    [SerializeField] private float m_cameraYOffset = 1.6f; // CameraRoot가 없을 경우 기본 높이

    // [네트워크 데이터]
    [Networked] public Vector2 NetworkedMove { get; set; }
    [Networked] public NetworkButtons NetworkedButtons { get; set; }
    [Networked] public float NetworkedYaw { get; set; }
    
    // [Local]
    private bool m_isLocalSetupDone = false;
    [Networked] public NetworkBool UseClientAuth { get; set; }  // 옵션 동기화

    // [Feature] 닉네임 동기화
    [Networked]
    public NetworkString<_16> Nickname { get; set; }

    // [Optimization] 캐싱된 컴포넌트
    private PlayerNameDisplay m_nameDisplay;
    private Camera m_mainCamera; // [Optimization] Camera.main 캐싱

    // [Optimization] 활성 캐릭터 목록 정적 레지스트리 (O(1) 접근)
    public static readonly System.Collections.Generic.List<NetworkCharacterBridge> ActiveInstances = new System.Collections.Generic.List<NetworkCharacterBridge>();

    // [Optimization] 변경 감지기
    private ChangeDetector m_changeDetector;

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
        m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();

        // [Safety] CameraRoot(Head)가 할당되지 않았을 경우 자동 검색 시도
        if (m_cameraRoot == null)
        {
            var head = transform.Find("Head");
            if (head == null) head = transform.Find("CameraRoot");
            
            if (head != null)
            {
                m_cameraRoot = head;
                Debug.Log($"[NetworkCharacterBridge] m_cameraRoot가 할당되지 않아 '{head.name}'을 자동으로 할당했습니다.");
            }
            else
            {
                Debug.LogWarning("[NetworkCharacterBridge] m_cameraRoot(Head)가 할당되지 않았습니다. 인스펙터에서 할당해주세요.");
            }
        }
    }
    #endregion

    #region 닉네임 변경 감지 (Nickname Change Detection)
    // [Feature] 닉네임 변경 알림 이벤트
    public static event System.Action<NetworkCharacterBridge> OnNicknameChanged;

    /// <summary>
    /// [기능]: 매 프레임(Render) 로컬 초기화를 수행합니다.
    /// </summary>
    public override void Render()
    {
        // [Fix] late authority assignment (especially for scene players in test mode)
        if (Object.HasInputAuthority && !m_isLocalSetupDone)
        {
            Debug.Log($"[Sequence-3] 입력 권한 감지: '{name}' 로컬 초기화 프로세스 시작");
            SetupLocalPlayer();
            SetupCamera();
            m_isLocalSetupDone = true;
            Debug.Log($"[Sequence-Final] '{name}' 로컬 수동 설정 프로세스 완료");
        }

        // [Optimization] ChangeDetector를 사용한 변경 감지 (GC Free)
        if (m_changeDetector != null)
        {
            foreach (var change in m_changeDetector.DetectChanges(this))
            {
                if (change == nameof(Nickname))
                {
                    UpdateNameDisplay();
                    OnNicknameChanged?.Invoke(this);
                }
            }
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
        // [Optimization] 레지스트리 등록
        ActiveInstances.Add(this);

        // [Optimization] ChangeDetector 초기화
        m_changeDetector = GetChangeDetector(ChangeDetector.Source.SimulationState);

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

    /// <summary>
    /// [기능]: 네트워크 오브젝트가 파괴(Despawn)될 때 호출됩니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-11
    /// [수정 내용]: 최적화 레지스트리 해제
    /// </summary>
    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        // [Optimization] 레지스트리 해제
        ActiveInstances.Remove(this);
        base.Despawned(runner, hasState);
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
        NetworkedMove = data.Move;
        NetworkedButtons = data.buttons;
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
                transform.position = data.clientPos;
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
    /// <summary>
    /// [기능]: 로컬 플레이어: 네트워크 지연 없이 즉각 반응하기 위해 Input System 값을 직접 사용
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-19
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 머리/몸통 분리 회전 로직 적용 (Yaw 보정)
    /// </summary>
    private void ApplyLocalDirectInput()
    {
        // [1인칭 시점] 로컬 입력(Pitch + Yaw Diff)을 카메라에 직접 적용하여 반응성 확보
        // [Optimization] Cached Camera.main usage
        if (m_mainCamera != null && NetworkManager.Instance != null && NetworkManager.Instance.LocalInput != null)
        {
            float pitch = NetworkManager.Instance.LocalInput.ViewPitch;
            float targetYaw = NetworkManager.Instance.LocalInput.ViewYaw;
            
            // 몸통의 현재 회전값
            float bodyYaw = transform.eulerAngles.y;

            // [Head Separation] 몸통과 시선(카메라)의 차이를 계산하여 머리만 회전
            float yawDiff = targetYaw - bodyYaw;

            // CameraRoot가 있으면 그것을 회전 (Camera는 그 자식)
            // Pitch(X), YawDiff(Y) 적용
            if (m_cameraRoot != null)
            {
                 m_cameraRoot.localRotation = Quaternion.Euler(pitch, yawDiff, 0);
            }
            else
            {
                // Root가 없으면 카메라 자체를 로컬 회전
                m_mainCamera.transform.localRotation = Quaternion.Euler(pitch, yawDiff, 0);
            }
        }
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
        // 서버 시뮬레이션 로직
    }

    /// <summary>
    /// [기능]: 프록시(원격 플레이어): 네트워크로 동기화된 입력값 적용
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    // [원격 플레이어] 1인칭 모델인 경우 머리/몸통 회전 동기화가 필요할 수 있음
    // 현재는 3인칭 -> 1인칭 전환이므로 원격 플레이어의 시각적 처리는 보류 (Yaw는 Body가 처리함)
    private void ApplyRemoteInput()
    {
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
        // 입력 초기화 로직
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
            var handler = GetComponent<PlayerInputHandler>();
            if (handler != null)
            {
                NetworkManager.Instance.LocalInput = handler;
                Debug.Log($"[Sequence-4] InputHandler 등록 완료 (NetworkManager.LocalInput)");
            }
            else
            {
                Debug.LogError($"[Sequence-E2] {name}: PlayerInputHandler를 구성 요소에서 찾을 수 없습니다!");
            }
        }
        else
        {
             Debug.LogWarning($"[NetworkCharacterBridge] {name}: NetworkManager.Instance가 없어 LocalInput을 등록하지 못했습니다.");
        }
        
        // 2. PlayerInput 디바이스 강제 페어링 및 활성화
        var playerInput = GetComponent<PlayerInput>();
        if (playerInput != null)
        {
            playerInput.enabled = true; // [Fix] 원격 플레이어 처리 시 꺼졌을 수 있으므로 다시 켬
            PairInputDevices(playerInput);
            Debug.Log($"[Sequence-5] PlayerInput 활성화 및 장치 페어링 완료");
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
                playerInput.SwitchCurrentControlScheme("Keyboard&Mouse", Keyboard.current, Mouse.current);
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
    /// <summary>
    /// [기능]: 1인칭 시점을 위해 메인 카메라를 캐릭터의 머리 위치(CameraRoot)로 이동시키고 부착합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-11
    /// </summary>
    private void SetupCamera()
    {
        // [Optimization] Cache Camera.main directly
        if (m_mainCamera == null) m_mainCamera = Camera.main;

        if (m_mainCamera != null)
        {
            // 1. CameraRoot 찾기 (없으면 생성 or 오프셋 사용)
            Transform cameraTarget = m_cameraRoot;
            if (cameraTarget == null)
            {
                // 머리 위치 짐작 (1.6m)
                Debug.Log("[NetworkCharacterBridge] CameraRoot not assigned. Using default offset.");
                GameObject rootObj = new GameObject("CameraRoot_Generated");
                rootObj.transform.SetParent(transform);
                rootObj.transform.localPosition = new Vector3(0, m_cameraYOffset, 0);
                rootObj.transform.localRotation = Quaternion.identity;
                cameraTarget = rootObj.transform;
                m_cameraRoot = cameraTarget;
            }

            // 2. 카메라 부착
            m_mainCamera.transform.SetParent(cameraTarget);
            m_mainCamera.transform.localPosition = Vector3.zero;
            m_mainCamera.transform.localRotation = Quaternion.identity;
            
            Debug.Log($"[Sequence-6] 1인칭 카메라 부착 및 설정 완료 (Camera.main -> {cameraTarget.name})");

            // 3. (Optional) 자신의 렌더러(머리 등)를 가려서 시야 가림 방지
            // Renderer[] renderers = GetComponentsInChildren<Renderer>();
            // foreach(var r in renderers) r.enabled = false; // 간단히 전체 숨김 (그림자도 사라질 수 있음 주의)
            // 더 좋은 방법: ShadowCastingMode.ShadowsOnly 설정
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
}
