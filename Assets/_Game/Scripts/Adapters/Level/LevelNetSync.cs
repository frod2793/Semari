using System;
using Semari.Adapters.Input;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
using Semari.Core.Ports;
using UnityEngine;
using VContainer;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 동일 3슬롯 스폰·등록 장벽과 호스트 물리/클라이언트 복제를 Scoped 포트로 연결한다. [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 운반 동물(강아지·고양이) 탑승 지점 검사, 호스트 틱의 점프 착지 자동 탑승 호출. 무게 발판·유리 바닥 장치 비트(DeviceMask) 판정·복제, 트램폴린·시소·선풍기 호스트 틱, 안내판 2비트 복제·야간 표식 로컬 바인딩</summary>
    public sealed class LevelNetSync : MonoBehaviour
    {
        public event Action<LevelInteraction, Animal> InteractionChanged;
        #region 씬 참조
        [SerializeField] private AnimalMotor[] m_animalPrefabs;
        [SerializeField] private Transform[] m_spawnPoints;
        [SerializeField] private NetEntity[] m_sceneEntities;
        [SerializeField] private KeyItem m_key;
        [SerializeField] private KeyDoor m_door;
        [SerializeField] private ExitZone m_exit;
        [SerializeField] private RespawnVolume m_respawn;
        [SerializeField] private LocalFollowCamera m_camera;
        [SerializeField] private SemariInputCollector m_input;
        [SerializeField] private PressurePlate[] m_plates;
        [SerializeField] private GlassFloor[] m_glassFloors;
        [SerializeField] private Trampoline[] m_trampolines;
        [SerializeField] private Seesaw[] m_seesaws;
        [SerializeField] private WindTunnel[] m_windTunnels;
        [SerializeField] private SignBoard[] m_signBoards;
        [SerializeField] private NightMark[] m_nightMarks;
        #endregion

        #region 내부 상태
        private readonly NetEntity[] m_entities = new NetEntity[EntityRecord.MaxEntitiesPerSnapshot];
        private readonly AnimalMotor[] m_motors = new AnimalMotor[3];
        private readonly RiderMount[] m_mounts = new RiderMount[3];
        /// <summary>장치 비트 최대 개수(LevelStateRecord.DeviceMask u16).</summary>
        private const int MaxDevices = 16;
        private ushort m_deviceMask;
        /// <summary>안내판 하나의 도형 비트 마스크(NightVisionRules.SignBits).</summary>
        private const int SignBitMask = (1 << NightVisionRules.SignBits) - 1;
        private readonly PushableBox[] m_boxes = new PushableBox[EntityRecord.MaxEntitiesPerSnapshot];
        private readonly EntityRecord[] m_records = new EntityRecord[EntityRecord.MaxEntitiesPerSnapshot];
        private readonly byte[] m_incoming = new byte[WireHeader.MaxStateMessageBytes];
        private readonly byte[] m_snapshotPacket = new byte[EntityRecord.MaxSnapshotMessageBytes];
        private readonly byte[] m_controlPacket = new byte[LevelStateRecord.PacketByteSize];
        private IGameChannel m_channel;
        private ILobbyPort m_lobby;
        private ILevelFlowPort m_flow;
        private LevelStateBridge m_bridge;
        private HostInputBuffer m_hostInput;
        private InteractionResolver m_interactions;
        private LobbySnapshot m_frozenLobby;
        private LevelStateRecord m_lastPublished;
        private int m_entityCount;
        private int m_boxCount;
        private int m_occupiedMask;
        private int m_retry;
        private ushort m_generation;
        private uint m_hostTick;
        private LevelPhase m_phase = LevelPhase.Loading;
        private AbortReason m_abort;
        private bool m_isBound;
        private bool m_isAwake;
        private bool m_isInjected;
        private bool m_isRegistered;
        private bool m_isFailed;
        private bool m_hasPublished;
        private bool m_hasPhysicsStep;
        private bool m_isHostPaused;
        private bool m_isApplicationPaused;
        private double m_snapshotElapsed;
        private double m_nextStateAt;
        #endregion

        /// <summary>[기능]: 빌더가 스폰 프리팹(Dog/Cat/Hamster 순), 씬 엔티티와 퍼즐 참조를 지정한다. [작성자]: 윤승종</summary>
        public void Configure(AnimalMotor[] animalPrefabs, Transform[] spawnPoints, NetEntity[] sceneEntities,
            KeyItem key, KeyDoor door, ExitZone exit, RespawnVolume respawn, LocalFollowCamera camera, SemariInputCollector input)
        {
            m_animalPrefabs = animalPrefabs; m_spawnPoints = spawnPoints; m_sceneEntities = sceneEntities;
            m_key = key; m_door = door; m_exit = exit; m_respawn = respawn; m_camera = camera; m_input = input;
        }

        /// <summary>[기능]: 장치 시험 씬·장치 레벨 빌더가 무게 발판과 유리 바닥을 지정한다. 비트 순서는 발판 다음 유리. [작성자]: 윤승종</summary>
        public void ConfigureDevices(PressurePlate[] plates, GlassFloor[] glassFloors) { m_plates = plates; m_glassFloors = glassFloors; }

        /// <summary>[기능]: 장치 시험 씬·장치 레벨 빌더가 트램폴린·시소·선풍기를 지정한다. 결과는 동물 엔티티 속도로 복제되어 장치 비트를 쓰지 않는다. [작성자]: 윤승종</summary>
        public void ConfigureMotionDevices(Trampoline[] trampolines, Seesaw[] seesaws, WindTunnel[] windTunnels)
        {
            m_trampolines = trampolines; m_seesaws = seesaws; m_windTunnels = windTunnels;
        }

        /// <summary>[기능]: 장치 시험 씬·06번 레벨 빌더가 안내판(DeviceMask 2비트씩)과 야간 표식(로컬 표시)을 지정한다. [작성자]: 윤승종</summary>
        public void ConfigureSignDevices(SignBoard[] signBoards, NightMark[] nightMarks) { m_signBoards = signBoards; m_nightMarks = nightMarks; }

        /// <summary>[기능]: Root 구체 타입 없이 Scoped 채널·포트·브리지만 주입한다. [작성자]: 윤승종</summary>
        [Inject]
        public void Construct(IGameChannel channel, ILobbyPort lobby, ILevelFlowPort flow, LevelStateBridge bridge, ILocalUiStatePort localUi = null)
        {
            if (m_isInjected) { return; }
            m_channel = channel; m_lobby = lobby; m_flow = flow; m_bridge = bridge;
            if (localUi != null) ApplyCameraMode(localUi.CameraMode);
            m_isInjected = true;
            BindIfReady();
        }

        /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        public void ApplyCameraMode(CameraMode mode)
        {
            if (this != null && m_camera != null)
            {
                m_camera.SetMode(mode);
            }
            if (this != null && m_input != null) { m_input.SetFirstPerson(mode == CameraMode.FirstPerson); }
        }

        /// <summary>[기능]: Awake와 DI 주입 순서에 의존하지 않고 한 번 바인딩한다. [작성자]: 윤승종</summary>
        private void Awake() { m_isAwake = true; BindIfReady(); }

        /// <summary>[기능]: 구독을 묶고 씬 생성 전에 수신된 LevelLoad는 CurrentLevelLoad로 이어받는다. [작성자]: 윤승종</summary>
        private void BindIfReady()
        {
            if (!m_isAwake || !m_isInjected || m_isBound) { return; }
            if (m_channel == null || m_lobby == null || m_flow == null || m_bridge == null)
            {
                Debug.LogError("[LevelNetSync] 필수 Scoped 포트 주입이 누락되었습니다."); return;
            }
            m_isBound = true;
            m_channel.MessageReceived += OnMessage;
            m_channel.PeerLeft += OnPeerLeft;
            m_flow.LinkStatusChanged += OnLinkChanged;
            m_bridge.Changed += OnStateChanged;
            if (m_channel.IsHost) { m_hostInput = new HostInputBuffer(m_channel, ReadClock); }
            OnLinkChanged();
            LevelLoadContext load = m_flow.CurrentLevelLoad;
            if (load.Generation > 0 && load.Generation <= ushort.MaxValue)
            {
                BeginLoad((ushort)load.Generation, load.RetryCount);
            }
        }

        /// <summary>[기능]: 실제 로비 Stage를 발행하지 않고 내부 InLevel 복사본만 로스터에 전달한다. [작성자]: 윤승종</summary>
        public static bool LoadFrozenRoster(in LobbySnapshot lobby, LevelRoster roster)
        {
            if (roster == null || (lobby.Stage != LobbyStage.Starting && lobby.Stage != LobbyStage.InLevel) || lobby.HostPlayerId <= 0 || lobby.FindSlot(lobby.HostPlayerId) < 0) { return false; }
            var internalCopy = new LobbySnapshot(lobby.Revision, LobbyStage.InLevel, lobby.HostPlayerId, lobby.Slot0, lobby.Slot1, lobby.Slot2);
            roster.Load(internalCopy);
            return roster.OccupiedSlotMask == LevelRules.FullSlotMask;
        }

        /// <summary>[기능]: LevelLoad 시 최종 슬롯을 고정하고 같은 3동물·씬 엔티티 등록 후에만 SceneReady를 보낸다. [작성자]: 윤승종</summary>
        private void BeginLoad(ushort generation, int retry)
        {
            if (m_generation == generation || m_isFailed) { return; }
            if (m_generation != 0) { m_phase = LevelPhase.Loading; SetPlaying(false); m_isRegistered = false; return; } // 재로드는 Root가 새 Scoped 씬을 만든다.
            m_generation = generation; m_retry = retry;
            m_frozenLobby = m_lobby.Current;
            m_phase = LevelPhase.Loading;
            m_isRegistered = false;
            try
            {
                var roster = new LevelRoster();
                if (!LoadFrozenRoster(m_frozenLobby, roster) || m_frozenLobby.FindSlot(m_channel.LocalActor) < 0 || !ValidateSceneReferences())
                {
                    FailRegistration("필수 씬 참조 또는 3슬롯 배정이 유효하지 않습니다."); return;
                }
                m_occupiedMask = roster.OccupiedSlotMask;
                m_key.SetAuthority(m_channel.IsHost); m_door.SetAuthority(m_channel.IsHost);
                if (m_plates != null) { for (int i = 0; i < m_plates.Length; i++) { m_plates[i].SetAuthority(m_channel.IsHost); } }
                if (m_glassFloors != null) { for (int i = 0; i < m_glassFloors.Length; i++) { m_glassFloors[i].SetAuthority(m_channel.IsHost); } }
                if (m_trampolines != null) { for (int i = 0; i < m_trampolines.Length; i++) { m_trampolines[i].SetAuthority(m_channel.IsHost); } }
                if (m_seesaws != null) { for (int i = 0; i < m_seesaws.Length; i++) { m_seesaws[i].SetAuthority(m_channel.IsHost); } }
                if (m_windTunnels != null) { for (int i = 0; i < m_windTunnels.Length; i++) { m_windTunnels[i].SetAuthority(m_channel.IsHost); } }
                if (m_signBoards != null) { for (int i = 0; i < m_signBoards.Length; i++) { m_signBoards[i].SetAuthority(m_channel.IsHost); } }
                m_deviceMask = 0;
                for (int i = 0; i < m_sceneEntities.Length; i++)
                {
                    NetEntity entity = m_sceneEntities[i];
                    if (!RegisterEntity(entity, entity != null ? entity.EntityId : (ushort)0)) { FailRegistration("씬 엔티티 id 중복 또는 누락입니다."); return; }
                    PushableBox box = entity.GetComponent<PushableBox>();
                    if (box != null)
                    {
                        if (!box.IsConfigured) { FailRegistration("상자 참조가 누락되었습니다."); return; }
                        m_boxes[m_boxCount++] = box; box.BeginStep();
                    }
                    if (entity.GetComponent<KeyItem>() != null || entity.GetComponent<KeyDoor>() != null) { entity.SetPhysicsLock(true); }
                }
                for (int i = 0; i < 3; i++)
                {
                    LobbySlot slot = m_frozenLobby.GetSlot(i);
                    if (!roster.TryAssign(slot.PlayerId, out Animal animal, out int index)) { FailRegistration("동물 스폰 배정이 중복되었습니다."); return; }
                    AnimalMotor prefab = FindPrefab(animal);
                    if (prefab == null) { FailRegistration("동물별 프리팹이 누락되었습니다."); return; }
                    AnimalMotor motor = Instantiate(prefab, m_spawnPoints[index].position, m_spawnPoints[index].rotation);
                    m_motors[index] = motor;
                    if (!motor.Initialize(slot.PlayerId, index, animal) || !RegisterEntity(motor.Entity, (ushort)(100 + index)))
                    {
                        FailRegistration("동물 필수 컴포넌트 또는 엔티티 id가 유효하지 않습니다."); return;
                    }
                    m_mounts[index] = motor.GetComponent<RiderMount>();
                    if (motor.Traits.CanCarryRider && (m_mounts[index] == null || !m_mounts[index].IsConfigured)) { FailRegistration("운반 동물의 탑승 지점이 누락되었습니다."); return; }
                    if (slot.PlayerId == m_channel.LocalActor)
                    {
                        m_camera.Bind(motor.transform, m_input, animal);
                        if (m_nightMarks != null) { for (int m = 0; m < m_nightMarks.Length; m++) { m_nightMarks[m].Bind(motor.transform, animal); } }
                    }
                }
                m_interactions = new InteractionResolver(m_mounts, m_key, m_door, m_signBoards);
                if (m_hostInput != null) { m_hostInput.SetActors(m_frozenLobby.Slot0.PlayerId, m_frozenLobby.Slot1.PlayerId, m_frozenLobby.Slot2.PlayerId); }
                m_isRegistered = true;
                OnLinkChanged();
                SetPlaying(false);
                PublishState(true);
                SendSceneStatus(true);
            }
            catch (Exception exception) { FailRegistration("엔티티 등록 중 예외가 발생했습니다: " + exception.Message); }
        }

        /// <summary>[기능]: SceneReady 전에 빌더가 할당해야 하는 필수 참조를 검사한다. [작성자]: 윤승종</summary>
        private bool ValidateSceneReferences()
        {
            int deviceCount = (m_plates != null ? m_plates.Length : 0) + (m_glassFloors != null ? m_glassFloors.Length : 0) + (m_signBoards != null ? m_signBoards.Length * NightVisionRules.SignBits : 0);
            if (deviceCount > MaxDevices) { return false; }
            if (m_plates != null) { for (int i = 0; i < m_plates.Length; i++) { if (m_plates[i] == null || !m_plates[i].IsConfigured) { return false; } } }
            if (m_glassFloors != null) { for (int i = 0; i < m_glassFloors.Length; i++) { if (m_glassFloors[i] == null || !m_glassFloors[i].IsConfigured) { return false; } } }
            if (m_trampolines != null) { for (int i = 0; i < m_trampolines.Length; i++) { if (m_trampolines[i] == null || !m_trampolines[i].IsConfigured) { return false; } } }
            if (m_seesaws != null) { for (int i = 0; i < m_seesaws.Length; i++) { if (m_seesaws[i] == null || !m_seesaws[i].IsConfigured) { return false; } } }
            if (m_windTunnels != null) { for (int i = 0; i < m_windTunnels.Length; i++) { if (m_windTunnels[i] == null || !m_windTunnels[i].IsConfigured) { return false; } } }
            if (m_signBoards != null) { for (int i = 0; i < m_signBoards.Length; i++) { if (m_signBoards[i] == null || !m_signBoards[i].IsConfigured) { return false; } } }
            if (m_nightMarks != null) { for (int i = 0; i < m_nightMarks.Length; i++) { if (m_nightMarks[i] == null || !m_nightMarks[i].IsConfigured) { return false; } } }
            if (m_animalPrefabs == null || m_animalPrefabs.Length != 3 || m_spawnPoints == null || m_spawnPoints.Length != 3 || m_sceneEntities == null || m_sceneEntities.Length > 21 ||
                m_key == null || !m_key.IsConfigured || m_door == null || !m_door.IsConfigured || m_exit == null || !m_exit.IsConfigured || m_respawn == null || !m_respawn.IsConfigured || m_camera == null || m_input == null) { return false; }
            for (int i = 0; i < 3; i++)
            {
                if (m_spawnPoints[i] == null || m_animalPrefabs[i] == null) { return false; }
                for (int j = 0; j < i; j++) { if (m_animalPrefabs[j].Animal == m_animalPrefabs[i].Animal) { return false; } }
            }
            return true;
        }

        /// <summary>[기능]: 동물 역할로 프리팹을 선택한다. [작성자]: 윤승종</summary>
        private AnimalMotor FindPrefab(Animal animal)
        {
            for (int i = 0; i < m_animalPrefabs.Length; i++) { if (m_animalPrefabs[i] != null && m_animalPrefabs[i].Animal == animal) { return m_animalPrefabs[i]; } }
            return null;
        }

        /// <summary>[기능]: 고정 id 테이블 충돌·0·24개 초과를 fail-closed로 거절한다. [작성자]: 윤승종</summary>
        private bool RegisterEntity(NetEntity entity, ushort id)
        {
            if (entity == null || id == 0 || m_entityCount == m_entities.Length || FindEntity(id) != null || !entity.Initialize(id, m_channel.IsHost)) { return false; }
            m_entities[m_entityCount++] = entity;
            return true;
        }

        /// <summary>[기능]: 최대 24개 고정 테이블에서 엔티티를 조회한다. [작성자]: 윤승종</summary>
        private NetEntity FindEntity(ushort id)
        {
            for (int i = 0; i < m_entityCount; i++) { if (m_entities[i] != null && m_entities[i].EntityId == id) { return m_entities[i]; } }
            return null;
        }

        /// <summary>[기능]: 등록 실패 시 물리를 잠그고 호스트에게 실패 장벽을 보고한다. [작성자]: 윤승종</summary>
        private void FailRegistration(string reason)
        {
            m_isFailed = true; m_isRegistered = false; m_phase = LevelPhase.Aborted; m_abort = AbortReason.LoadFailed;
            SetPlaying(false);
            Debug.LogError("[LevelNetSync] " + reason);
            PublishState(true);
            SendSceneStatus(false);
        }

        /// <summary>[기능]: 호스트 자신의 SceneReady/Failed도 Send(LocalActor) loopback으로 전송한다. [작성자]: 윤승종</summary>
        private void SendSceneStatus(bool isReady)
        {
            var writer = new WireWriter(m_controlPacket);
            if (LevelLoadBarrier.TryWriteSceneStatusPacket(ref writer, isReady, 0, 0, m_generation, BarrierSceneKind.Level))
            {
                m_channel.Send(m_frozenLobby.HostPlayerId, WireChannel.Ctrl, writer.WrittenSpan);
            }
        }

        /// <summary>[기능]: 로컬 actor가 현재 E로 수행할 동작을 복제된 월드에서 조회한다. [작성자]: 윤승종</summary>
        public LevelInteraction LocalInteraction(out Animal animal)
        {
            animal = Animal.None;
            if (!m_isRegistered || m_interactions == null || m_phase != LevelPhase.Playing || m_isHostPaused) { return LevelInteraction.None; }
            for (int i = 0; i < m_motors.Length; i++)
            {
                AnimalMotor motor = m_motors[i];
                if (motor == null || motor.OwnerActor != m_channel.LocalActor) { continue; }
                animal = motor.Animal;
                return m_interactions.Preview(motor, new LevelSnapshot(m_phase, m_door.IsOpen, m_key.HolderActor, 0, m_retry, m_abort));
            }
            return LevelInteraction.None;
        }

        /// <summary>[기능]: 호스트 틱은 이전 Unity 물리 결과 집계 후 다음 입력을 적용하며 클라이언트 물리는 실행하지 않는다. [작성자]: 윤승종</summary>
        private void FixedUpdate()
        {
            if (!m_isBound || !m_isRegistered || !m_channel.IsHost || m_phase != LevelPhase.Playing || m_isHostPaused || m_isApplicationPaused) { return; }
            if (m_hasPhysicsStep)
            {
                for (int i = 0; i < 3; i++) { if (m_mounts[i] != null) { m_mounts[i].Follow(); } }
                m_respawn.Process(m_motors, m_mounts);
                byte exitMask = m_exit.Collect(m_motors);
                m_deviceMask = TickDevices(Time.fixedDeltaTime);
                TickMotionDevices(Time.fixedDeltaTime);
                var state = new LevelSnapshot(m_phase, m_door.IsOpen, m_key.HolderActor, exitMask, m_retry, m_abort);
                if (LevelRules.IsCleared(state, m_occupiedMask)) { m_phase = LevelPhase.Cleared; SetPlaying(false); }
                PublishState(false, exitMask);
                m_snapshotElapsed += Time.fixedDeltaTime;
                if (m_snapshotElapsed >= 0.05) { m_snapshotElapsed -= 0.05; SendSnapshot(); }
                if (m_phase != LevelPhase.Playing) { SendSnapshot(); return; }
            }
            for (int i = 0; i < m_boxCount; i++) { m_boxes[i].BeginStep(); }
            double now = ReadClock();
            for (int i = 0; i < 3; i++)
            {
                AnimalMotor motor = m_motors[i];
                if (motor == null) { continue; }
                ProcessedInputStep input = m_hostInput.Read(motor.OwnerActor, now);
                motor.Apply(input);
                var state = new LevelSnapshot(m_phase, m_door.IsOpen, m_key.HolderActor, 0, m_retry, m_abort);
                m_interactions.Resolve(motor, input, state);
            }
            // 점프 착지 자동 탑승(사양서 v0.1 7쪽): 입력 적용 뒤, 추종 앞에서 탑승 중이 아닌 탈 수 있는 동물만 검사한다.
            for (int i = 0; i < 3; i++)
            {
                if (m_mounts[i] == null) { continue; }
                for (int r = 0; r < 3; r++)
                {
                    AnimalMotor rider = m_motors[r];
                    if (rider != null && !rider.IsRiding && rider.Traits.CanRide) { m_mounts[i].TryAutoBoard(rider); }
                }
            }
            for (int i = 0; i < 3; i++) { if (m_mounts[i] != null) { m_mounts[i].Follow(); } }
            m_hostTick++; m_hasPhysicsStep = true;
        }

        /// <summary>[기능]: 플레이 종료 후에도 1초 상태 재송신을 유지하고 클라이언트 표시만 보간한다. [작성자]: 윤승종</summary>
        private void Update()
        {
            if (!m_isBound || !m_isRegistered) { return; }
            LevelInteraction interaction = LocalInteraction(out Animal localAnimal);
            InteractionChanged?.Invoke(interaction, localAnimal);
            if (m_channel.IsHost)
            {
                if (ReadClock() >= m_nextStateAt) { PublishState(true, m_bridge.Record.ExitMask); }
                // 카메라·애니메이션(LateUpdate)보다 먼저 탑승자 표시를 보간된 운반자에 맞춘다.
                for (int i = 0; i < 3; i++) { if (m_mounts[i] != null) { m_mounts[i].SnapVisual(); } }
            }
            else if (!m_isHostPaused)
            {
                double now = ReadClock();
                for (int i = 0; i < m_entityCount; i++) { m_entities[i].Render(now); }
            }
        }

        /// <summary>[기능]: LevelLoad·Begin·스냅숏·재동기화 메시지를 각 Scoped 소유자에게 연결한다. [작성자]: 윤승종</summary>
        private void OnMessage(int actor, WireChannel channel, ReadOnlySpan<byte> message)
        {
            if (!WireHeader.TryRead(message, out WireHeader header) || message.Length > m_incoming.Length) { return; }
            if (channel == WireChannel.Ctrl && header.MessageType == WireMessageType.LevelLoad)
            {
                message.CopyTo(m_incoming);
                var reader = new WireReader(m_incoming, WireHeader.ByteSize, message.Length - WireHeader.ByteSize);
                if (LevelLoadBarrier.TryReadLevelLoadBody(ref reader, out ushort generation, out _, out ushort retry)) { BeginLoad(generation, retry); }
            }
            else if (channel == WireChannel.Ctrl && header.MessageType == WireMessageType.LevelBegin && m_isRegistered)
            {
                message.CopyTo(m_incoming);
                var reader = new WireReader(m_incoming, WireHeader.ByteSize, message.Length - WireHeader.ByteSize);
                if (!LevelLoadBarrier.TryReadLevelBeginBody(ref reader, out ushort generation, out uint tick) || generation != m_generation) { return; }
                m_hostTick = tick; m_phase = LevelPhase.Playing; m_hasPhysicsStep = false;
                SetPlaying(true); PublishState(true);
            }
            else if (channel == WireChannel.Ctrl && header.MessageType == WireMessageType.ReturnToRoom)
            {
                m_phase = LevelPhase.Loading; SetPlaying(false);
            }
            else if (channel == WireChannel.Ctrl && header.MessageType == WireMessageType.ResyncRequest && m_channel.IsHost && m_isRegistered)
            {
                SendState(actor); m_snapshotElapsed = 0.05;
                if (m_phase != LevelPhase.Playing) { SendSnapshot(); }
            }
            else if (channel == WireChannel.State && header.MessageType == WireMessageType.Snapshot && !m_channel.IsHost && m_isRegistered)
            {
                message.CopyTo(m_incoming);
                var reader = new WireReader(m_incoming, WireHeader.ByteSize, message.Length - WireHeader.ByteSize);
                if (!EntityRecord.TryReadSnapshotBody(ref reader, m_records, out _, out byte count)) { return; }
                for (int i = 0; i < count; i++)
                {
                    if (FindEntity(m_records[i].EntityId) == null) { return; }
                    for (int j = 0; j < i; j++) { if (m_records[i].EntityId == m_records[j].EntityId) { return; } }
                }
                double now = ReadClock();
                for (int i = 0; i < count; i++) { FindEntity(m_records[i].EntityId).Receive(m_records[i], now); }
            }
        }

        /// <summary>[기능]: 전 동적 엔티티를 최대 24개·711B 한 메시지로 기록하고 분할하지 않는다. [작성자]: 윤승종</summary>
        private void SendSnapshot()
        {
            for (int i = 0; i < m_entityCount; i++) { m_records[i] = m_entities[i].Capture(); }
            var writer = new WireWriter(m_snapshotPacket);
            if (!EntityRecord.TryWriteSnapshotPacket(ref writer, 0, m_generation, 0, m_hostTick, new ReadOnlySpan<EntityRecord>(m_records, 0, m_entityCount))) { return; }
            m_channel.Broadcast(WireChannel.State, writer.WrittenSpan);
            for (int i = 0; i < m_entityCount; i++) { m_entities[i].AcknowledgeSnapshot(); }
        }

        /// <summary>[기능]: 호스트 필드와 탑승 슬롯을 LevelStateRecord로 묶고 변경 또는 1초마다 발행한다. [작성자]: 윤승종</summary>
        private void PublishState(bool force, byte exitMask = 0)
        {
            if (!m_channel.IsHost) { return; }
            var record = new LevelStateRecord(m_phase, m_door != null && m_door.IsOpen, m_key != null ? m_key.HolderActor : 0, exitMask, (ushort)Math.Clamp(m_retry, 0, ushort.MaxValue), m_abort, CarrierOf(0), CarrierOf(1), CarrierOf(2), m_deviceMask);
            if (!force && m_hasPublished && m_lastPublished.Equals(record)) { return; }
            m_lastPublished = record; m_hasPublished = true;
            m_bridge.Publish(record); SendState(0); m_nextStateAt = ReadClock() + 1;
        }

        /// <summary>[기능]: 현재 상태를 특정 재접속 actor 또는 전체 원격 피어에 전송한다. [작성자]: 윤승종</summary>
        private void SendState(int actor)
        {
            var writer = new WireWriter(m_controlPacket);
            if (!LevelStateRecord.TryWritePacket(ref writer, 0, m_generation, 0, m_bridge.Record)) { return; }
            if (actor > 0) { m_channel.Send(actor, WireChannel.Ctrl, writer.WrittenSpan); }
            else { m_channel.Broadcast(WireChannel.Ctrl, writer.WrittenSpan); }
        }

        /// <summary>[기능]: 호스트가 발판·유리를 한 스텝 판정하고 장치 비트(발판 다음 유리 순서)를 만든다. 장치 없는 레벨은 0. [작성자]: 윤승종</summary>
        private ushort TickDevices(float deltaTime)
        {
            int mask = 0, bit = 0;
            if (m_plates != null) { for (int i = 0; i < m_plates.Length; i++, bit++) { m_plates[i].HostTick(); if (m_plates[i].IsActive) { mask |= 1 << bit; } } }
            if (m_glassFloors != null) { for (int i = 0; i < m_glassFloors.Length; i++, bit++) { m_glassFloors[i].HostTick(deltaTime); if (m_glassFloors[i].IsBroken) { mask |= 1 << bit; } } }
            if (m_signBoards != null) { for (int i = 0; i < m_signBoards.Length; i++, bit += NightVisionRules.SignBits) { mask |= (m_signBoards[i].Shape & SignBitMask) << bit; } }
            return (ushort)mask;
        }

        /// <summary>[기능]: 호스트가 발판 결과(시소 핀) 뒤에 트램폴린·시소 발사와 선풍기 외부 속도를 다음 입력 적용 전에 지정한다. [작성자]: 윤승종</summary>
        private void TickMotionDevices(float deltaTime)
        {
            if (m_trampolines != null) { for (int i = 0; i < m_trampolines.Length; i++) { m_trampolines[i].HostTick(m_motors, deltaTime); } }
            if (m_seesaws != null) { for (int i = 0; i < m_seesaws.Length; i++) { m_seesaws[i].HostTick(m_motors); } }
            if (m_windTunnels != null) { for (int i = 0; i < m_windTunnels.Length; i++) { m_windTunnels[i].HostTick(m_motors); } }
        }

        /// <summary>[기능]: 클라이언트가 복제된 장치 비트를 발판·유리 표시에 적용한다. [작성자]: 윤승종</summary>
        private void ApplyDevices(ushort mask)
        {
            int bit = 0;
            if (m_plates != null) { for (int i = 0; i < m_plates.Length; i++, bit++) { m_plates[i].ApplyReplicated((mask & (1 << bit)) != 0); } }
            if (m_glassFloors != null) { for (int i = 0; i < m_glassFloors.Length; i++, bit++) { m_glassFloors[i].ApplyReplicated((mask & (1 << bit)) != 0); } }
            if (m_signBoards != null) { for (int i = 0; i < m_signBoards.Length; i++, bit += NightVisionRules.SignBits) { m_signBoards[i].ApplyReplicated((mask >> bit) & SignBitMask); } }
        }

        /// <summary>[기능]: 탑승자 슬롯의 carrier 슬롯을 조회한다. [작성자]: 윤승종</summary>
        private byte CarrierOf(int slot)
        {
            for (int i = 0; i < 3; i++) { if (m_mounts[i] != null && m_mounts[i].Rider == m_motors[slot] && m_motors[slot] != null) { return (byte)i; } }
            return LevelStateRecord.NoRiderSlot;
        }

        /// <summary>[기능]: 상태 포트 이벤트를 클라이언트 문·열쇠·탑승 표시와 물리 정지에 반영한다. [작성자]: 윤승종</summary>
        private void OnStateChanged(LevelSnapshot state)
        {
            m_phase = state.Phase;
            if (m_isRegistered && !m_channel.IsHost)
            {
                m_door.ApplyReplicated(state.IsDoorOpen);
                AnimalMotor holder = null;
                for (int i = 0; i < 3; i++) { if (m_motors[i] != null && m_motors[i].OwnerActor == state.KeyHolderPlayerId) { holder = m_motors[i]; } }
                m_key.ApplyReplicated(state.KeyHolderPlayerId, holder);
                ApplyDevices(state.DeviceMask);
                for (int carrier = 0; carrier < 3; carrier++)
                {
                    if (m_mounts[carrier] == null) { continue; }
                    AnimalMotor rider = null;
                    for (int slot = 0; slot < 3; slot++) { if (m_bridge.Record.GetRiderOf(slot) == carrier && m_motors[slot].Animal == Animal.Hamster) { rider = m_motors[slot]; } }
                    m_mounts[carrier].ApplyReplicatedRider(rider);
                }
            }
            SetPlaying(m_phase == LevelPhase.Playing);
        }

        /// <summary>[기능]: 레벨 단계·실제 앱 중단·호스트 링크 정지로 표현과 시뮬레이션을 전환한다. [작성자]: 윤승종</summary>
        private void SetPlaying(bool isPlaying)
        {
            bool canPresent = isPlaying && !m_isHostPaused && !m_isApplicationPaused && m_isRegistered;
            bool canSimulate = canPresent;
            for (int i = 0; i < m_entityCount; i++) { if (m_entities[i] != null) { m_entities[i].SetSimulation(canSimulate); } }
            for (int i = 0; i < 3; i++) { if (m_motors[i] != null) { m_motors[i].SetPlaying(canSimulate); m_motors[i].SetPresentationPlaying(canPresent); } }
            if (m_hostInput != null) { m_hostInput.SetPhase(canSimulate ? LevelPhase.Playing : LevelPhase.Loading); }
        }

        /// <summary>[기능]: 호스트 링크 정지는 전체 시뮬을, 개별 피어 불안정은 해당 입력만 정지한다. [작성자]: 윤승종</summary>
        private void OnLinkChanged()
        {
            int host = m_generation == 0 ? m_lobby.Current.HostPlayerId : m_frozenLobby.HostPlayerId;
            LinkStatus status = m_flow.GetLinkStatus(host);
            bool isPaused = status == LinkStatus.HostPaused || status == LinkStatus.Unstable || status == LinkStatus.Failed || status == LinkStatus.Connecting;
            if (m_isHostPaused != isPaused)
            {
                m_isHostPaused = isPaused;
                ClearInterpolation(); SetPlaying(m_phase == LevelPhase.Playing);
            }
            if (m_hostInput == null) { return; }
            for (int i = 0; i < 3; i++)
            {
                int actor = m_frozenLobby.GetSlot(i).PlayerId;
                LinkStatus peer = m_flow.GetLinkStatus(actor);
                m_hostInput.SetSuspended(actor, peer == LinkStatus.Unstable || peer == LinkStatus.Connecting || peer == LinkStatus.Failed || peer == LinkStatus.HostPaused);
            }
        }

        /// <summary>[기능]: 창 포커스는 로컬 입력기에 맡기고 복귀 시 보간 이력만 비운다. [작성자]: 윤승종</summary>
        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && m_isBound) { ClearInterpolation(); }
        }

        /// <summary>[기능]: 모바일 등 실제 앱 백그라운드 중단은 시뮬레이션과 표현을 정지한다. [작성자]: 윤승종</summary>
        private void OnApplicationPause(bool isPaused)
        {
            m_isApplicationPaused = isPaused;
            if (m_isBound) { SetPlaying(m_phase == LevelPhase.Playing); ClearInterpolation(); }
        }

        /// <summary>[기능]: 재동기화 경계에서 모든 엔티티의 보간 이력을 제거한다. [작성자]: 윤승종</summary>
        private void ClearInterpolation()
        {
            for (int i = 0; i < m_entityCount; i++) { m_entities[i].ClearInterpolation(); }
        }

        /// <summary>[기능]: 레벨 멤버 이탈 시 호스트가 인원 부족 중단을 발행한다. [작성자]: 윤승종</summary>
        private void OnPeerLeft(int actor)
        {
            if (!m_channel.IsHost || !m_isRegistered) { return; }
            int slot = m_frozenLobby.FindSlot(actor);
            if (slot < 0) { return; }
            for (int i = 0; i < 3; i++) { if (m_mounts[i] != null) { m_mounts[i].ReleaseForRespawn(m_motors[slot]); } }
            NetEntity departed = m_motors[slot] != null ? m_motors[slot].Entity : null;
            for (int i = 0; i < m_entityCount; i++)
            {
                if (m_entities[i] != departed) { continue; }
                for (int j = i + 1; j < m_entityCount; j++) { m_entities[j - 1] = m_entities[j]; }
                m_entities[--m_entityCount] = null;
                break;
            }
            if (m_motors[slot] != null) { Destroy(m_motors[slot].gameObject); }
            m_motors[slot] = null; m_mounts[slot] = null;
            m_occupiedMask &= ~(1 << slot);
            m_phase = LevelPhase.Aborted; m_abort = AbortReason.PlayerLeft;
            SetPlaying(false); PublishState(true);
        }

        /// <summary>[기능]: 테스트 주입 가능한 입력기의 단조 실시간 시각을 제공한다. [작성자]: 윤승종</summary>
        private static double ReadClock() { return Time.realtimeSinceStartupAsDouble; }

        /// <summary>[기능]: Scoped 구독과 입력 버퍼를 해제하고 직접 생성한 동물만 정리한다. [작성자]: 윤승종</summary>
        private void OnDestroy()
        {
            if (m_isBound)
            {
                m_channel.MessageReceived -= OnMessage; m_channel.PeerLeft -= OnPeerLeft;
                m_flow.LinkStatusChanged -= OnLinkChanged; m_bridge.Changed -= OnStateChanged;
            }
            if (m_hostInput != null) { m_hostInput.Dispose(); }
            for (int i = 0; i < 3; i++) { if (m_motors[i] != null) { Destroy(m_motors[i].gameObject); } }
        }
    }
}
