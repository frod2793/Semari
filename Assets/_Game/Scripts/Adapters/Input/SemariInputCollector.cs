using System;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
using Semari.Core.Ports;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Semari.Adapters.Input
{
    /// <summary>[기능]: 입력 샘플 사이의 누름 카운터와 최근 3프레임 wire 기록을 소유한다. [작성자]: 윤승종</summary>
    public sealed class SemariInputStream
    {
        private readonly InputFrame[] m_recent = new InputFrame[3];
        private uint m_nextSequence = 1;
        private byte m_held;
        private byte m_actionPressed;
        private byte m_jump;
        private byte m_interact;
        private byte m_dismount;

        /// <summary>[기능]: 매 렌더 프레임의 held 및 순간 누름을 중복 없이 누적한다. [작성자]: 윤승종</summary>
        public void ObserveButtons(byte held, byte pressed = 0)
        {
            byte edges = (byte)((held & ~m_held) | pressed);
            unchecked
            {
                if ((edges & (byte)InputHeldFlags.Jump) != 0) { m_jump++; }
                if ((edges & (byte)InputHeldFlags.Interact) != 0) { m_interact++; }
                if ((edges & (byte)InputHeldFlags.Dismount) != 0) { m_dismount++; }
            }
            m_held = held;
            m_actionPressed |= (byte)(edges & (AnimalActionRules.KickBit | AnimalActionRules.PunchBit));
        }

        /// <summary>[기능]: 30Hz 샘플을 최근 3개로 직렬화하며 epoch/seq는 Hub에 맡긴다. [작성자]: 윤승종</summary>
        public bool TryWrite(byte[] packet, ushort generation, float moveX, float moveY, float yaw)
        {
            if (packet == null || packet.Length < InputFrame.PacketTotalByteSize || generation == 0 || m_nextSequence == 0) { return false; }
            m_recent[0] = m_recent[1];
            m_recent[1] = m_recent[2];
            m_recent[2] = new InputFrame(InputFrame.QuantizeAxis(moveX), InputFrame.QuantizeAxis(moveY), InputFrame.QuantizeYaw(yaw), (byte)(m_held | m_actionPressed), m_jump, m_interact, m_dismount);
            var writer = new WireWriter(packet, 0, InputFrame.PacketTotalByteSize);
            bool success = InputFrame.TryWritePacket(ref writer, 0, generation, 0, m_nextSequence, m_recent[0], m_recent[1], m_recent[2]);
            if (success) { m_nextSequence++; m_actionPressed = 0; }
            return success;
        }

        /// <summary>[기능]: 새 attempt·LevelBegin에서 inputSeq 1과 누름 카운터 0으로 돌아간다. [작성자]: 윤승종</summary>
        public void Reset()
        {
            m_nextSequence = 1;
            m_held = m_jump = m_interact = m_dismount = m_actionPressed = 0;
            Array.Clear(m_recent, 0, m_recent.Length);
        }
    }

    /// <summary>[기능]: 코드 생성 InputAction으로 30Hz 입력을 수집하며 호스트 로컬도 동일 채널을 사용한다. [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 사양서 v0.1 — Q 하차 바인딩 삭제(하차는 E). 와이어의 DismountCount는 0으로 유지.
    /// 커서 잠금(시작 시 자동, Esc 해제, 화면 클릭 재잠금), 잠금 중에만 시점 입력, 스폰 방향 초기 yaw, 1인칭 FaceLook 비트</summary>
    public sealed class SemariInputCollector : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int SemariCursor_PrepareLock();
#endif
        private readonly SemariInputStream m_stream = new SemariInputStream();
        private readonly byte[] m_packet = new byte[InputFrame.PacketTotalByteSize];
        private IGameChannel m_channel;
        private ILobbyPort m_lobby;
        private ILevelFlowPort m_flow;
        private InputAction m_move;
        private InputAction m_look;
        private InputAction m_jump;
        private InputAction m_interact;
        private InputAction m_kick;
        private InputAction m_crawl;
        private bool m_wasLockedForActions;
        private bool m_isPlaying;
        private bool m_isBound;
        private bool m_isSuspended;
        private int m_hostActor;
        private double m_nextSend;
        private float m_yaw;
        private float m_pitch;
        private bool m_isCaptureRequested = true;
        private bool m_isCaptured;
        private bool m_hasObservedLock;
        private bool m_isFirstPerson;
        public float CameraPitch => m_pitch;
        public float CameraYaw => m_yaw;

        /// <summary>[기능]: Scoped 포트를 주입하고 채널·링크 상태의 수명 구독을 만든다. [작성자]: 윤승종</summary>
        [Inject]
        public void Construct(IGameChannel channel, ILobbyPort lobby, ILevelFlowPort flow)
        {
            if (m_isBound) { return; }
            m_channel = channel;
            m_lobby = lobby;
            m_flow = flow;
            m_hostActor = lobby.Current.HostPlayerId;
            m_channel.MessageReceived += OnMessage;
            m_channel.PeerReady += OnPeerReady;
            m_flow.LinkStatusChanged += OnLinkChanged;
            m_isBound = true;
            OnLinkChanged();
        }

        /// <summary>[기능]: 공유 inputactions 자산 없이 기본 키 바인딩을 만든다. [작성자]: 윤승종</summary>
        private void Awake()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            m_isCaptureRequested = false;
            WebGLInput.stickyCursorLock = false;
#endif
            m_move = new InputAction("이동", InputActionType.Value);
            m_move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            m_look = new InputAction("시점", InputActionType.Value, "<Mouse>/delta");
            m_jump = new InputAction("점프", InputActionType.Button, "<Keyboard>/space");
            m_interact = new InputAction("상호작용", InputActionType.Button, "<Keyboard>/e");
            m_kick = new InputAction("발차기", InputActionType.Button, "<Keyboard>/f");
            m_crawl = new InputAction("기어가기", InputActionType.Button, "<Keyboard>/c");
        }

        /// <summary>[기능]: 입력 action을 활성화한다. [작성자]: 윤승종</summary>
        private void OnEnable() { SetActionsEnabled(true); }

        /// <summary>[기능]: 비활성화 시 입력 action을 정지하고 커서를 되돌린다. [작성자]: 윤승종</summary>
        private void OnDisable() { SetActionsEnabled(false); ReleaseCursor(); }

        /// <summary>[기능]: HUD의 Esc(false)·화면 클릭(true) 요청을 받는다. 같은 값 반복 요청도 브라우저 재잠금을 위해 다시 시도한다. [작성자]: 윤승종</summary>
        public void SetLookCapture(bool isRequested)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (isRequested)
            {
                if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame ||
                    !LookRules.ShouldCapture(true, m_isBound && m_isPlaying, m_isSuspended, Application.isFocused)) { return; }
                if (SemariCursor_PrepareLock() == 0) { return; }
                m_isCaptureRequested = m_isCaptured = true;
                m_hasObservedLock = false;
                Cursor.lockState = CursorLockMode.Locked;
                return;
            }
#endif
            m_isCaptureRequested = isRequested;
            if (isRequested && Cursor.lockState != CursorLockMode.Locked) { m_isCaptured = false; }
        }

        /// <summary>[기능]: 로컬 동물 바인딩 시 시점 yaw를 스폰 방향으로 맞춘다. [작성자]: 윤승종</summary>
        public void SetInitialYaw(float degrees) { m_yaw = LookRules.ApplyYaw(degrees, 0, 0); m_pitch = 0; }

        /// <summary>[기능]: 1인칭이면 입력 held에 FaceLook 비트를 실어 호스트가 몸을 시선 yaw로 돌리게 한다. [작성자]: 윤승종</summary>
        public void SetFirstPerson(bool isFirstPerson) { m_isFirstPerson = isFirstPerson; }

        /// <summary>[기능]: 잠금 조건이 바뀔 때만 Cursor 상태를 대입하고, 브라우저·OS가 스스로 잠금을 풀면 요청을 내린다. [작성자]: 윤승종</summary>
        private void ApplyCursor()
        {
            if (m_isCaptured && m_hasObservedLock && Cursor.lockState != CursorLockMode.Locked) { m_isCaptureRequested = false; }
            bool shouldCapture = LookRules.ShouldCapture(m_isCaptureRequested, m_isBound && m_isPlaying, m_isSuspended, Application.isFocused);
#if UNITY_WEBGL && !UNITY_EDITOR
            // Web 잠금은 클릭 처리에서만 시작하며 포커스 복귀·키 입력으로 재요청하지 않는다.
            shouldCapture &= m_isCaptured;
#endif
            if (shouldCapture != m_isCaptured)
            {
                m_isCaptured = shouldCapture; m_hasObservedLock = false;
                Cursor.lockState = shouldCapture ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !shouldCapture;
                return;
            }
            if (m_isCaptured && !m_hasObservedLock && Cursor.lockState == CursorLockMode.Locked) { m_hasObservedLock = true; }
        }

        /// <summary>[기능]: 씬을 떠나거나 비활성화될 때 커서를 풀고 보이게 한다. [작성자]: 윤승종</summary>
        private void ReleaseCursor()
        {
            if (!m_isCaptured && Cursor.lockState != CursorLockMode.Locked) { return; }
            m_isCaptured = false; m_hasObservedLock = false; m_wasLockedForActions = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        /// <summary>[기능]: 소유 action의 활성 상태를 변경한다. [작성자]: 윤승종</summary>
        private void SetActionsEnabled(bool isEnabled)
        {
            if (m_move == null) { return; }
            if (isEnabled) { m_move.Enable(); m_look.Enable(); m_jump.Enable(); m_interact.Enable(); m_kick.Enable(); m_crawl.Enable(); }
            else { m_move.Disable(); m_look.Disable(); m_jump.Disable(); m_interact.Disable(); m_kick.Disable(); m_crawl.Disable(); }
        }

        /// <summary>[기능]: 입력 에지를 매 프레임 누적하고 샘플은 30Hz로 호스트에게 송신한다. [작성자]: 윤승종</summary>
        private void Update()
        {
            ApplyCursor();
            bool wasLocked = m_wasLockedForActions;
            m_wasLockedForActions = Cursor.lockState == CursorLockMode.Locked;
            if (!m_isBound || !m_isPlaying || m_isSuspended || !Application.isFocused) { return; }
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 look = m_look.ReadValue<Vector2>();
                m_yaw = LookRules.ApplyYaw(m_yaw, look.x, LookRules.DefaultSensitivity);
                m_pitch = LookRules.ApplyPitch(m_pitch, look.y, LookRules.DefaultSensitivity);
            }
            byte held = 0, pressed = 0;
            ReadButton(m_jump, InputHeldFlags.Jump, ref held, ref pressed);
            ReadButton(m_interact, InputHeldFlags.Interact, ref held, ref pressed);
            ReadButton(m_kick, InputHeldFlags.Kick, ref held, ref pressed);
            if (m_crawl.IsPressed()) { held |= (byte)InputHeldFlags.Crawl; }
            bool overUi = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
            if (AnimalActionRules.CanPunch(wasLocked, m_wasLockedForActions, Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame, overUi))
            { pressed |= (byte)InputHeldFlags.Punch; }
            Vector2 move = Vector2.ClampMagnitude(m_move.ReadValue<Vector2>(), 1);
            if (move.sqrMagnitude > 0) { held |= (byte)InputHeldFlags.Push; }
            if (m_isFirstPerson) { held |= (byte)InputHeldFlags.FaceLook; }
            m_stream.ObserveButtons(held, pressed);
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < m_nextSend) { return; }
            m_nextSend = now + 1.0 / 30.0;
            int gen = m_flow.CurrentLevelLoad.Generation;
            if (gen <= 0 || gen > ushort.MaxValue) { return; }
            if (m_stream.TryWrite(m_packet, (ushort)gen, move.x, move.y, m_yaw))
            {
                m_channel.Send(m_hostActor, WireChannel.State, m_packet);
            }
        }

        /// <summary>[기능]: held와 샘플 사이 순간 누름을 읽는다. [작성자]: 윤승종</summary>
        private static void ReadButton(InputAction action, InputHeldFlags flag, ref byte held, ref byte pressed)
        {
            if (action.IsPressed()) { held |= (byte)flag; }
            if (action.WasPressedThisFrame()) { pressed |= (byte)flag; }
        }

        /// <summary>[기능]: 호스트 준비가 바뀌면 입력 스트림을 재시작한다. [작성자]: 윤승종</summary>
        private void OnPeerReady(int actor)
        {
            if (actor == m_hostActor) { m_stream.Reset(); m_nextSend = 0; }
        }

        /// <summary>[기능]: LevelBegin 수신 전까지 입력을 금지하고 세대 경계에서 카운터를 초기화한다. [작성자]: 윤승종</summary>
        private void OnMessage(int actor, WireChannel channel, ReadOnlySpan<byte> message)
        {
            if (channel != WireChannel.Ctrl || !WireHeader.TryRead(message, out WireHeader header)) { return; }
            if (header.MessageType == WireMessageType.LevelLoad || header.MessageType == WireMessageType.ReturnToRoom)
            {
                m_isPlaying = false;
                m_hostActor = m_lobby.Current.HostPlayerId;
            }
            else if (header.MessageType == WireMessageType.LevelBegin)
            {
                m_stream.Reset(); m_nextSend = 0; m_isPlaying = true;
            }
            else if (header.MessageType == WireMessageType.LevelState && message.Length == LevelStateRecord.PacketByteSize)
            {
                m_isPlaying = message[WireHeader.ByteSize] == (byte)LevelPhase.Playing;
            }
        }

        /// <summary>[기능]: HostPaused·Unstable·연결 재수립 중 입력을 정지하고 복귀 시 상태 재동기화를 요청한다. [작성자]: 윤승종</summary>
        private void OnLinkChanged()
        {
            LinkStatus status = m_flow.GetLinkStatus(m_hostActor);
            bool isSuspended = status == LinkStatus.HostPaused || status == LinkStatus.Unstable || status == LinkStatus.Connecting || status == LinkStatus.Failed;
            bool wasSuspended = m_isSuspended;
            m_isSuspended = isSuspended;
            if (wasSuspended && !isSuspended && m_isPlaying && !m_channel.IsHost)
            {
                var writer = new WireWriter(m_packet, 0, WireHeader.ByteSize);
                new WireHeader(WireMessageType.ResyncRequest, 0, (ushort)m_flow.CurrentLevelLoad.Generation, 0).TryWrite(ref writer);
                m_channel.Send(m_hostActor, WireChannel.Ctrl, writer.WrittenSpan);
            }
        }

        /// <summary>[기능]: 포커스 상실은 중립 입력을 송신하고 복귀는 카운터 reset 없이 원격 상태 재동기화를 요청한다. [작성자]: 윤승종</summary>
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                ReleaseCursor();
                m_stream.ObserveButtons(0);
                if (m_isBound && m_isPlaying)
                {
                    int generation = m_flow.CurrentLevelLoad.Generation;
                    if (generation > 0 && generation <= ushort.MaxValue && m_stream.TryWrite(m_packet, (ushort)generation, 0, 0, m_yaw))
                    {
                        m_channel.Send(m_hostActor, WireChannel.State, m_packet);
                    }
                }
                return;
            }
            if (!m_isBound || !m_isPlaying || m_channel.IsHost) { return; }
            int gen = m_flow.CurrentLevelLoad.Generation;
            if (gen <= 0 || gen > ushort.MaxValue) { return; }
            var writer = new WireWriter(m_packet, 0, WireHeader.ByteSize);
            new WireHeader(WireMessageType.ResyncRequest, 0, (ushort)gen, 0).TryWrite(ref writer);
            m_channel.Send(m_hostActor, WireChannel.Ctrl, writer.WrittenSpan);
        }

        /// <summary>[기능]: 채널 구독과 InputAction 자원을 해제하고 커서를 되돌린다. [작성자]: 윤승종</summary>
        private void OnDestroy()
        {
            ReleaseCursor();
            if (m_isBound)
            {
                m_channel.MessageReceived -= OnMessage;
                m_channel.PeerReady -= OnPeerReady;
                m_flow.LinkStatusChanged -= OnLinkChanged;
            }
            m_move?.Dispose(); m_look?.Dispose(); m_jump?.Dispose(); m_interact?.Dispose(); m_kick?.Dispose(); m_crawl?.Dispose();
        }
    }
}
