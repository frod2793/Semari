using System;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;

namespace Semari.Adapters.P2P.Protocol
{
    /// <summary>
    /// [기능]: SceneReady(21) / SceneLoadFailed(22) 및 LevelLoadBarrier가 구분하는 씬 종류(설계 §4: 0=레벨, 1=로비).
    /// [작성자]: 윤승종
    /// </summary>
    public enum BarrierSceneKind : byte
    {
        Level = 0,
        Lobby = 1
    }

    /// <summary>
    /// [기능]: 레벨 전환 메시지(LevelLoad, ReturnToRoom, LevelBegin) 수락 판정 상태.
    /// [작성자]: 윤승종
    /// </summary>
    public enum TransitionAcceptStatus : byte
    {
        Rejected = 0,
        AcceptedNew = 1,
        AcceptedIdempotent = 2,
        GenerationExhausted = 3
    }

    /// <summary>
    /// [기능]: 단조 증가 세대(maxIssued+1) 발급, committedGen/pendingGen 분리, 3인 고정 배열 기반 SceneReady 집계,
    ///         20초 타임아웃(시계 주입), 실패 세대 재사용 금지·RetryCount 불변, u16 소진 시 wrap 금지 및 세션 종료 신호를 관리하는 장벽(설계 §4·§5.4, 계획 §5.2).
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelLoadBarrier
    {
        #region 상수 (Constants)
        public const int MaxPlayers = 3;
        public const byte AllThreeSlotsMask = 0x07;
        public const double DefaultTimeoutSeconds = 20.0;
        public const ushort MaxGeneration = ushort.MaxValue; // 65535

        public const int LevelLoadBodyBytes = 6; // gen(u16) + levelId(u16) + retry(u16)
        public const int LevelLoadPacketBytes = WireHeader.ByteSize + LevelLoadBodyBytes; // 16 bytes

        public const int SceneStatusBodyBytes = 3; // gen(u16) + scene(u8)
        public const int SceneStatusPacketBytes = WireHeader.ByteSize + SceneStatusBodyBytes; // 13 bytes

        public const int LevelBeginBodyBytes = 6; // gen(u16) + startTick(u32)
        public const int LevelBeginPacketBytes = WireHeader.ByteSize + LevelBeginBodyBytes; // 16 bytes

        public const int ReturnToRoomBodyBytes = 4; // newRevision(i32)
        public const int ReturnToRoomPacketBytes = WireHeader.ByteSize + ReturnToRoomBodyBytes; // 14 bytes
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly int[] m_actors = new int[MaxPlayers];
        private readonly bool[] m_ready = new bool[MaxPlayers];
        private readonly double m_timeoutSeconds;

        private ushort m_maxIssuedGen;
        private ushort m_committedGen;
        private ushort m_pendingGen;
        private ushort m_committedRetryCount;
        private ushort m_pendingRetryCount;
        private ushort m_pendingLevelId;
        private BarrierSceneKind m_pendingScene;
        private bool m_hasPending;
        private bool m_isPlaying;
        private bool m_isGenerationExhausted;
        private double m_barrierStartTimeSeconds;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 지금까지 발급(또는 수신 확인)된 최대 세대 번호를 반환한다. 실패한 세대도 이 값을 낮추지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        public ushort MaxIssuedGeneration => m_maxIssuedGen;

        /// <summary>
        /// [기능]: 현재 커밋된(확정된) 세대 번호를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public ushort CommittedGeneration => m_committedGen;

        /// <summary>
        /// [기능]: 현재 진행 중인 예정(pending) 세대 번호를 반환한다(전환 중이 아니면 0).
        /// [작성자]: 윤승종
        /// </summary>
        public ushort PendingGeneration => m_hasPending ? m_pendingGen : (ushort)0;

        /// <summary>
        /// [기능]: 확정된(커밋된) 재시작 횟수(RetryCount)를 반환한다. 로드 실패나 타임아웃 시 변하지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        public ushort CommittedRetryCount => m_committedRetryCount;

        /// <summary>
        /// [기능]: 현재 예정(pending) 전환의 재시작 횟수를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public ushort PendingRetryCount => m_pendingRetryCount;

        /// <summary>
        /// [기능]: 현재 예정(pending) 전환의 대상 레벨 ID를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public ushort PendingLevelId => m_pendingLevelId;

        /// <summary>
        /// [기능]: 현재 예정(pending) 전환의 씬 종류(Level/Lobby)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public BarrierSceneKind PendingScene => m_pendingScene;

        /// <summary>
        /// [기능]: 현재 전환 장벽이 대기 중인지 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool HasPending => m_hasPending;

        /// <summary>[기능]: 현재 대기 세대의 준비 슬롯을 비트로 반환한다. [작성자]: 윤승종</summary>
        public byte ReadyMask
        {
            get
            {
                byte mask = 0;
                if (!m_hasPending) return mask;
                for (int i = 0; i < MaxPlayers; i++)
                {
                    if (m_actors[i] > 0 && m_ready[i]) mask |= (byte)(1 << i);
                }
                return mask;
            }
        }

        /// <summary>
        /// [기능]: LevelBegin 커밋 이후 인게임 플레이 중인지 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsPlaying => m_isPlaying;

        /// <summary>
        /// [기능]: u16 세대 번호(65535) 소진으로 인해 wrap 대신 세션 종료 및 재매칭이 필요한지 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsGenerationExhausted => m_isGenerationExhausted;
        #endregion

        #region 생성자 및 슬롯 설정 (Constructors and Slot Setup)
        /// <summary>
        /// [기능]: 지정한 장벽 타임아웃(기본 20초)으로 LevelLoadBarrier를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LevelLoadBarrier(double timeoutSeconds = DefaultTimeoutSeconds)
        {
            m_timeoutSeconds = timeoutSeconds > 0.0 ? timeoutSeconds : DefaultTimeoutSeconds;
        }

        /// <summary>
        /// [기능]: 3개 고정 슬롯의 점유 ActorNumber(양수=점유, 0 이하=빈 슬롯)를 설정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetActors(int actorSlot0, int actorSlot1, int actorSlot2)
        {
            m_actors[0] = actorSlot0 > 0 ? actorSlot0 : 0;
            m_actors[1] = actorSlot1 > 0 ? actorSlot1 : 0;
            m_actors[2] = actorSlot2 > 0 ? actorSlot2 : 0;
        }

        /// <summary>
        /// [기능]: 현재 설정된 3개 슬롯의 점유 비트마스크(bit 0..2)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public byte GetOccupiedMask()
        {
            byte mask = 0;
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (m_actors[i] > 0)
                {
                    mask |= (byte)(1 << i);
                }
            }

            return mask;
        }

        /// <summary>
        /// [기능]: 테스트 또는 초기 상태 복원을 위해 최대 발급 세대 번호를 설정한다(단조 감소 금지).
        /// [작성자]: 윤승종
        /// </summary>
        public void SeedMaxIssuedGeneration(ushort maxIssuedGeneration)
        {
            if (maxIssuedGeneration > m_maxIssuedGen)
            {
                m_maxIssuedGen = maxIssuedGeneration;
            }
        }
        #endregion

        #region 호스트 세대 발급 및 전환 시작 (Host Generation Issuance)
        /// <summary>
        /// [기능]: 호스트에서 새 레벨 로드(최초 시작 또는 다시하기) 장벽을 시작하고 단조 증가 세대 번호(maxIssued+1)를 발급한다.
        ///         진행 중인 장벽이 있으면 중복 요청을 거절하며, u16(65535) 소진 시 wrap하지 않고 GenerationExhausted를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public TransitionAcceptStatus TryBeginHostLevelLoad(
            ushort levelId,
            bool isRestart,
            double nowSeconds,
            out ushort issuedGeneration,
            out ushort targetRetryCount)
        {
            issuedGeneration = 0;
            targetRetryCount = m_committedRetryCount;

            if (m_isGenerationExhausted)
            {
                return TransitionAcceptStatus.GenerationExhausted;
            }

            if (m_hasPending)
            {
                return TransitionAcceptStatus.Rejected;
            }

            if (m_maxIssuedGen == MaxGeneration)
            {
                m_isGenerationExhausted = true;
                m_isPlaying = false;
                return TransitionAcceptStatus.GenerationExhausted;
            }

            ushort nextRetry = isRestart
                ? (m_committedRetryCount < ushort.MaxValue ? (ushort)(m_committedRetryCount + 1) : ushort.MaxValue)
                : (ushort)0;

            m_maxIssuedGen = (ushort)(m_maxIssuedGen + 1);
            m_pendingGen = m_maxIssuedGen;
            m_pendingLevelId = levelId;
            m_pendingRetryCount = nextRetry;
            m_pendingScene = BarrierSceneKind.Level;
            m_hasPending = true;
            m_isPlaying = false;
            m_barrierStartTimeSeconds = nowSeconds;
            ClearReadyFlags();

            issuedGeneration = m_pendingGen;
            targetRetryCount = m_pendingRetryCount;
            return TransitionAcceptStatus.AcceptedNew;
        }

        /// <summary>
        /// [기능]: 호스트에서 방 복귀(로비 씬 로드) 장벽을 시작하고 단조 증가 세대 번호(maxIssued+1)를 발급한다.
        ///         레벨 로드 실패 후 복귀 시에도 실패한 세대 번호를 재사용하지 않고 새 세대를 발급한다.
        /// [작성자]: 윤승종
        /// </summary>
        public TransitionAcceptStatus TryBeginHostReturnToRoom(
            double nowSeconds,
            out ushort issuedGeneration)
        {
            issuedGeneration = 0;

            if (m_isGenerationExhausted)
            {
                return TransitionAcceptStatus.GenerationExhausted;
            }

            if (m_hasPending)
            {
                return TransitionAcceptStatus.Rejected;
            }

            if (m_maxIssuedGen == MaxGeneration)
            {
                m_isGenerationExhausted = true;
                m_isPlaying = false;
                return TransitionAcceptStatus.GenerationExhausted;
            }

            m_maxIssuedGen = (ushort)(m_maxIssuedGen + 1);
            m_pendingGen = m_maxIssuedGen;
            m_pendingScene = BarrierSceneKind.Lobby;
            m_pendingRetryCount = m_committedRetryCount;
            m_hasPending = true;
            m_isPlaying = false;
            m_barrierStartTimeSeconds = nowSeconds;
            ClearReadyFlags();

            issuedGeneration = m_pendingGen;
            return TransitionAcceptStatus.AcceptedNew;
        }
        #endregion

        #region 전환 메시지 수신 및 멱등 처리 (Transition Message Reception)
        /// <summary>
        /// [기능]: LevelLoad(20) 수신을 처리한다.
        ///         gen > max(committedGen, pendingGen)이면 새 pendingGen으로 수락하고,
        ///         동일 pendingGen 재수신은 멱등(AcceptedIdempotent)으로 무시하며, 이전 세대는 거절한다(설계 §4).
        /// [작성자]: 윤승종
        /// </summary>
        public TransitionAcceptStatus OnReceiveLevelLoad(
            ushort generation,
            ushort levelId,
            ushort retryCount,
            double nowSeconds)
        {
            if (generation == 0 || m_isGenerationExhausted)
            {
                return TransitionAcceptStatus.Rejected;
            }

            if (m_hasPending &&
                generation == m_pendingGen &&
                m_pendingScene == BarrierSceneKind.Level &&
                m_pendingLevelId == levelId &&
                m_pendingRetryCount == retryCount)
            {
                return TransitionAcceptStatus.AcceptedIdempotent;
            }

            ushort maxKnown = GetMaxKnownGeneration();
            if (generation <= maxKnown)
            {
                return TransitionAcceptStatus.Rejected;
            }

            m_maxIssuedGen = generation;
            m_pendingGen = generation;
            m_pendingLevelId = levelId;
            m_pendingRetryCount = retryCount;
            m_pendingScene = BarrierSceneKind.Level;
            m_hasPending = true;
            m_isPlaying = false;
            m_barrierStartTimeSeconds = nowSeconds;
            ClearReadyFlags();
            return TransitionAcceptStatus.AcceptedNew;
        }

        /// <summary>
        /// [기능]: ReturnToRoom(27) 수신을 처리한다.
        ///         gen > max(committedGen, pendingGen)이면 새 로비 장벽 pendingGen으로 수락하고,
        ///         동일 pendingGen 재수신은 멱등(AcceptedIdempotent)으로 무시한다(설계 §4).
        /// [작성자]: 윤승종
        /// </summary>
        public TransitionAcceptStatus OnReceiveReturnToRoom(
            ushort generation,
            double nowSeconds)
        {
            if (generation == 0 || m_isGenerationExhausted)
            {
                return TransitionAcceptStatus.Rejected;
            }

            if (m_hasPending &&
                generation == m_pendingGen &&
                m_pendingScene == BarrierSceneKind.Lobby)
            {
                return TransitionAcceptStatus.AcceptedIdempotent;
            }

            if (!m_hasPending &&
                !m_isPlaying &&
                generation == m_committedGen &&
                m_pendingScene == BarrierSceneKind.Lobby)
            {
                return TransitionAcceptStatus.AcceptedIdempotent;
            }

            ushort maxKnown = GetMaxKnownGeneration();
            if (generation <= maxKnown)
            {
                return TransitionAcceptStatus.Rejected;
            }

            m_maxIssuedGen = generation;
            m_pendingGen = generation;
            m_pendingScene = BarrierSceneKind.Lobby;
            m_pendingRetryCount = m_committedRetryCount;
            m_hasPending = true;
            m_isPlaying = false;
            m_barrierStartTimeSeconds = nowSeconds;
            ClearReadyFlags();
            return TransitionAcceptStatus.AcceptedNew;
        }
        #endregion

        #region SceneReady 집계·완료·커밋·실패 (Ready Aggregation, Commit, and Abort)
        /// <summary>
        /// [기능]: 피어의 SceneReady(actor, gen, scene) 수신을 기록한다.
        ///         pendingGen·pendingScene과 일치하고 3인 고정 배열에 점유된 actor일 때만 수락(중복 멱등)하며,
        ///         미점유 actor나 다른 세대·씬은 무시(false)한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool RecordSceneReady(int actor, ushort generation, BarrierSceneKind scene)
        {
            if (!m_hasPending || generation == 0 || generation != m_pendingGen || scene != m_pendingScene)
            {
                return false;
            }

            int slotIndex = FindActorSlot(actor);
            if (slotIndex < 0)
            {
                return false;
            }

            m_ready[slotIndex] = true;
            return true;
        }

        /// <summary>
        /// [기능]: 피어의 SceneLoadFailed(actor, gen, scene) 수신을 처리한다.
        ///         현재 pendingGen 및 점유된 actor와 일치할 때만 예정 장벽을 실패 폐기(committedRetryCount 불변, 세대 번호 재사용 금지)한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool RecordSceneLoadFailed(int actor, ushort generation, BarrierSceneKind scene)
        {
            if (!m_hasPending || generation == 0 || generation != m_pendingGen || scene != m_pendingScene)
            {
                return false;
            }

            int slotIndex = FindActorSlot(actor);
            if (slotIndex < 0)
            {
                return false;
            }

            AbortPendingBarrier();
            return true;
        }

        /// <summary>
        /// [기능]: 지정한 점유 슬롯 마스크(bit 0..2)의 모든 슬롯이 현재 pending 장벽에 대해 SceneReady를 완료했는지 확인한다.
        ///         레벨 장벽(BarrierSceneKind.Level)은 반드시 3명 전원(0b111) 점유 및 준비 완료를 요구한다(설계 §5.4).
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsComplete(byte occupiedMask)
        {
            if (!m_hasPending)
            {
                return false;
            }

            byte effectiveMask = (byte)(occupiedMask & AllThreeSlotsMask);
            if (m_pendingScene == BarrierSceneKind.Level)
            {
                if (effectiveMask != AllThreeSlotsMask)
                {
                    return false;
                }
            }
            else if (effectiveMask == 0)
            {
                return false;
            }

            for (int i = 0; i < MaxPlayers; i++)
            {
                byte bit = (byte)(1 << i);
                if ((effectiveMask & bit) != 0)
                {
                    if (m_actors[i] <= 0 || !m_ready[i])
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// [기능]: 현재 설정된 배우 슬롯 기준 점유 마스크로 장벽 완료 여부를 확인한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsComplete()
        {
            return IsComplete(GetOccupiedMask());
        }

        /// <summary>
        /// [기능]: 주입된 현재 시각(nowSeconds)이 장벽 시작 시각으로부터 타임아웃(기본 20초) 이상 경과했는지 검사한다.
        ///         타임아웃 시 미응답 슬롯 마스크(unreadySlotMask)를 산출하고 현재 pending 장벽을 폐기(RetryCount 불변, 실패 세대 재사용 금지)한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryCheckTimeout(double nowSeconds, out byte unreadySlotMask)
        {
            unreadySlotMask = 0;
            if (!m_hasPending || IsComplete())
            {
                return false;
            }

            if ((nowSeconds - m_barrierStartTimeSeconds) < m_timeoutSeconds)
            {
                return false;
            }

            byte occupied = GetOccupiedMask();
            for (int i = 0; i < MaxPlayers; i++)
            {
                byte bit = (byte)(1 << i);
                if ((occupied & bit) != 0 && !m_ready[i])
                {
                    unreadySlotMask |= bit;
                }
            }

            AbortPendingBarrier();
            return true;
        }

        /// <summary>
        /// [기능]: 지정한 ActorNumber가 현재 pending 장벽에서 SceneReady를 기록했는지 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsActorReady(int actor)
        {
            if (!m_hasPending)
            {
                return false;
            }

            int slotIndex = FindActorSlot(actor);
            return slotIndex >= 0 && m_ready[slotIndex];
        }

        /// <summary>
        /// [기능]: 호스트에서 LevelBegin(23)을 커밋하여 pendingGen을 committedGen으로 확정한다.
        ///         - pendingScene==Level, gen==pendingGen, 그리고 3인 고정 배열 전원(0b111)의 SceneReady 완료(IsComplete)를 필수로 요구한다.
        ///         - 이미 동일 gen으로 커밋되어 Playing 상태인 경우 중복 호출을 멱등(AcceptedIdempotent)으로 처리한다(설계 §4).
        /// [작성자]: 윤승종
        /// </summary>
        public TransitionAcceptStatus TryCommitLevelBegin(ushort generation)
        {
            if (generation == 0 || m_isGenerationExhausted)
            {
                return TransitionAcceptStatus.Rejected;
            }

            if (!m_hasPending &&
                m_isPlaying &&
                m_pendingScene == BarrierSceneKind.Level &&
                generation == m_committedGen)
            {
                return TransitionAcceptStatus.AcceptedIdempotent;
            }

            if (!m_hasPending ||
                m_pendingScene != BarrierSceneKind.Level ||
                generation != m_pendingGen ||
                !IsComplete(AllThreeSlotsMask))
            {
                return TransitionAcceptStatus.Rejected;
            }

            m_committedGen = m_pendingGen;
            m_committedRetryCount = m_pendingRetryCount;
            m_pendingGen = 0;
            m_hasPending = false;
            m_isPlaying = true;
            return TransitionAcceptStatus.AcceptedNew;
        }

        /// <summary>
        /// [기능]: 클라이언트에서 호스트로부터 LevelBegin(23)을 수신했을 때 pendingGen을 committedGen으로 커밋한다.
        ///         클라이언트는 다른 피어의 SceneReady를 직접 수신하지 않으므로, 로컬 피어(localActor)가 현재 pendingGen에 대해
        ///         로컬 씬 로드 및 3 동물 등록 후 SceneReady를 기록한 상태여야만 커밋을 허용한다.
        ///         이미 동일 gen으로 커밋되어 Playing 상태인 경우 중복 수신을 멱등(AcceptedIdempotent)으로 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public TransitionAcceptStatus TryCommitClientLevelBegin(ushort generation, int localActor)
        {
            if (generation == 0 || m_isGenerationExhausted)
            {
                return TransitionAcceptStatus.Rejected;
            }

            if (!m_hasPending &&
                m_isPlaying &&
                m_pendingScene == BarrierSceneKind.Level &&
                generation == m_committedGen)
            {
                return TransitionAcceptStatus.AcceptedIdempotent;
            }

            if (!m_hasPending ||
                m_pendingScene != BarrierSceneKind.Level ||
                generation != m_pendingGen ||
                !IsActorReady(localActor))
            {
                return TransitionAcceptStatus.Rejected;
            }

            m_committedGen = m_pendingGen;
            m_committedRetryCount = m_pendingRetryCount;
            m_pendingGen = 0;
            m_hasPending = false;
            m_isPlaying = true;
            return TransitionAcceptStatus.AcceptedNew;
        }

        /// <summary>
        /// [기능]: 호스트에서 방 복귀(로비 씬) 장벽이 현재 점유 슬롯 전원의 SceneReady(IsComplete(GetOccupiedMask()))를 충족했을 때 커밋한다.
        ///         SceneReady가 완료되지 않은 상태에서의 조기 커밋은 거절(Rejected)한다.
        /// [작성자]: 윤승종
        /// </summary>
        public TransitionAcceptStatus TryCommitLobbyReturn(ushort generation)
        {
            if (generation == 0 || m_isGenerationExhausted)
            {
                return TransitionAcceptStatus.Rejected;
            }

            if (!m_hasPending &&
                !m_isPlaying &&
                m_pendingScene == BarrierSceneKind.Lobby &&
                generation == m_committedGen)
            {
                return TransitionAcceptStatus.AcceptedIdempotent;
            }

            if (!m_hasPending ||
                m_pendingScene != BarrierSceneKind.Lobby ||
                generation != m_pendingGen ||
                !IsComplete(GetOccupiedMask()))
            {
                return TransitionAcceptStatus.Rejected;
            }

            m_committedGen = m_pendingGen;
            m_pendingGen = 0;
            m_hasPending = false;
            m_isPlaying = false;
            return TransitionAcceptStatus.AcceptedNew;
        }

        /// <summary>
        /// [기능]: 클라이언트에서 자신의 로비 씬 로드 완료(localActor의 SceneReady 기록) 후 방 복귀 세대를 커밋한다.
        ///         로컬 피어가 현재 pendingGen에 대해 SceneReady를 기록하지 않았으면 거절(Rejected)하며, 동일 세대 재호출은 멱등 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public TransitionAcceptStatus TryCommitClientLobbyReturn(ushort generation, int localActor)
        {
            if (generation == 0 || m_isGenerationExhausted)
            {
                return TransitionAcceptStatus.Rejected;
            }

            if (!m_hasPending &&
                !m_isPlaying &&
                m_pendingScene == BarrierSceneKind.Lobby &&
                generation == m_committedGen)
            {
                return TransitionAcceptStatus.AcceptedIdempotent;
            }

            if (!m_hasPending ||
                m_pendingScene != BarrierSceneKind.Lobby ||
                generation != m_pendingGen ||
                !IsActorReady(localActor))
            {
                return TransitionAcceptStatus.Rejected;
            }

            m_committedGen = m_pendingGen;
            m_pendingGen = 0;
            m_hasPending = false;
            m_isPlaying = false;
            return TransitionAcceptStatus.AcceptedNew;
        }

        /// <summary>
        /// [기능]: 현재 진행 중인 예정 장벽을 실패/취소 처리하여 폐기한다.
        ///         확정된 CommittedGeneration과 CommittedRetryCount는 변경하지 않으며,
        ///         MaxIssuedGeneration을 유지하여 폐기된 세대 번호가 절대 재사용되지 않게 한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void AbortPendingBarrier()
        {
            if (m_pendingGen > m_maxIssuedGen)
            {
                m_maxIssuedGen = m_pendingGen;
            }

            m_pendingGen = 0;
            m_pendingRetryCount = m_committedRetryCount;
            m_hasPending = false;
            m_isPlaying = false;
            ClearReadyFlags();
        }

        /// <summary>
        /// [기능]: 실시간 시뮬레이션 게임 데이터(Input=40, Snapshot=41) 수락 가능 여부를 판정한다.
        ///         반드시 현재 LevelPhase를 명시적으로 전달해야 하며, 진행 중인 전환이 없고 LevelBegin이 커밋되어
        ///         currentPhase == LevelPhase.Playing 이며 messageGeneration == committedGen 일 때만 true를 반환한다(설계 §4).
        ///         종료 상태 동기화 및 다시하기/방 복귀 제어 메시지(LevelState, RequestRestart, RequestReturnToRoom, ResyncRequest)는
        ///         CanAcceptLevelControlData로 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool CanAcceptGameData(ushort messageGeneration, LevelPhase currentPhase)
        {
            if (m_isGenerationExhausted || m_hasPending || !m_isPlaying)
            {
                return false;
            }

            if (currentPhase != LevelPhase.Playing)
            {
                return false;
            }

            return m_committedGen != 0 && messageGeneration == m_committedGen;
        }

        /// <summary>
        /// [기능]: 레벨 내 제어·상태 메시지(LevelState=24, RequestRestart=25, RequestReturnToRoom=26, ResyncRequest=31) 수락 가능 여부를 판정한다.
        ///         진행 중인 씬 전환(pendingGen)이 없고 messageGeneration == committedGen 일 때,
        ///         Playing뿐 아니라 클리어/중단 이후(재시작 장벽 타임아웃·실패로 AbortPendingBarrier 호출 후 m_isPlaying=false가 된 Aborted 상태 포함)
        ///         다시하기·방 복귀·종료 표시를 위해 Cleared 및 Aborted 단계에서도 수락한다(설계 §4·§5.4, D-04, AC-P1-10).
        /// [작성자]: 윤승종
        /// </summary>
        public bool CanAcceptLevelControlData(ushort messageGeneration, LevelPhase currentPhase)
        {
            if (m_isGenerationExhausted || m_hasPending)
            {
                return false;
            }

            if (currentPhase != LevelPhase.Playing &&
                currentPhase != LevelPhase.Cleared &&
                currentPhase != LevelPhase.Aborted)
            {
                return false;
            }

            return m_committedGen != 0 && messageGeneration == m_committedGen;
        }
        #endregion

        #region 와이어 직렬화 및 역직렬화 (Wire Serialization)
        /// <summary>
        /// [기능]: LevelLoad(20) 패킷(공통 헤더 10B + gen u16 + levelId u16 + retry u16 = 16B)을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWriteLevelLoadPacket(
            ref WireWriter writer,
            uint sessionEpoch,
            ushort sequence,
            ushort generation,
            ushort levelId,
            ushort retryCount)
        {
            if (generation == 0 || writer.Remaining < LevelLoadPacketBytes)
            {
                return false;
            }

            WireHeader header = new WireHeader(WireMessageType.LevelLoad, sessionEpoch, generation, sequence);
            return header.TryWrite(ref writer) &&
                   writer.TryWriteUInt16(generation) &&
                   writer.TryWriteUInt16(levelId) &&
                   writer.TryWriteUInt16(retryCount);
        }

        /// <summary>
        /// [기능]: 공통 헤더 이후의 LevelLoad(20) 본문(6B: gen u16, levelId u16, retry u16)을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadLevelLoadBody(
            ref WireReader reader,
            out ushort generation,
            out ushort levelId,
            out ushort retryCount)
        {
            generation = 0;
            levelId = 0;
            retryCount = 0;

            if (reader.Remaining != LevelLoadBodyBytes)
            {
                return false;
            }

            if (!reader.TryReadUInt16(out generation) ||
                !reader.TryReadUInt16(out levelId) ||
                !reader.TryReadUInt16(out retryCount))
            {
                return false;
            }

            return generation != 0;
        }

        /// <summary>
        /// [기능]: SceneReady(21) 또는 SceneLoadFailed(22) 패킷(공통 헤더 10B + gen u16 + scene u8 = 13B)을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWriteSceneStatusPacket(
            ref WireWriter writer,
            bool isReady,
            uint sessionEpoch,
            ushort sequence,
            ushort generation,
            BarrierSceneKind scene)
        {
            if (generation == 0 ||
                scene > BarrierSceneKind.Lobby ||
                writer.Remaining < SceneStatusPacketBytes)
            {
                return false;
            }

            WireMessageType type = isReady ? WireMessageType.SceneReady : WireMessageType.SceneLoadFailed;
            WireHeader header = new WireHeader(type, sessionEpoch, generation, sequence);
            return header.TryWrite(ref writer) &&
                   writer.TryWriteUInt16(generation) &&
                   writer.TryWriteByte((byte)scene);
        }

        /// <summary>
        /// [기능]: 공통 헤더 이후의 SceneReady(21) / SceneLoadFailed(22) 본문(3B: gen u16, scene u8)을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadSceneStatusBody(
            ref WireReader reader,
            out ushort generation,
            out BarrierSceneKind scene)
        {
            generation = 0;
            scene = BarrierSceneKind.Level;

            if (reader.Remaining != SceneStatusBodyBytes)
            {
                return false;
            }

            if (!reader.TryReadUInt16(out generation) ||
                !reader.TryReadByte(out byte sceneByte))
            {
                return false;
            }

            if (generation == 0 || sceneByte > (byte)BarrierSceneKind.Lobby)
            {
                return false;
            }

            scene = (BarrierSceneKind)sceneByte;
            return true;
        }

        /// <summary>
        /// [기능]: LevelBegin(23) 패킷(공통 헤더 10B + gen u16 + startTick u32 = 16B)을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWriteLevelBeginPacket(
            ref WireWriter writer,
            uint sessionEpoch,
            ushort sequence,
            ushort generation,
            uint startTick)
        {
            if (generation == 0 || writer.Remaining < LevelBeginPacketBytes)
            {
                return false;
            }

            WireHeader header = new WireHeader(WireMessageType.LevelBegin, sessionEpoch, generation, sequence);
            return header.TryWrite(ref writer) &&
                   writer.TryWriteUInt16(generation) &&
                   writer.TryWriteUInt32(startTick);
        }

        /// <summary>
        /// [기능]: 공통 헤더 이후의 LevelBegin(23) 본문(6B: gen u16, startTick u32)을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadLevelBeginBody(
            ref WireReader reader,
            out ushort generation,
            out uint startTick)
        {
            generation = 0;
            startTick = 0u;

            if (reader.Remaining != LevelBeginBodyBytes)
            {
                return false;
            }

            if (!reader.TryReadUInt16(out generation) ||
                !reader.TryReadUInt32(out startTick))
            {
                return false;
            }

            return generation != 0;
        }

        /// <summary>
        /// [기능]: ReturnToRoom(27) 패킷(공통 헤더 10B + newRevision i32 = 14B)을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWriteReturnToRoomPacket(
            ref WireWriter writer,
            uint sessionEpoch,
            ushort generation,
            ushort sequence,
            int newRevision)
        {
            if (generation == 0 || newRevision < 0 || writer.Remaining < ReturnToRoomPacketBytes)
            {
                return false;
            }

            WireHeader header = new WireHeader(WireMessageType.ReturnToRoom, sessionEpoch, generation, sequence);
            return header.TryWrite(ref writer) &&
                   writer.TryWriteInt32(newRevision);
        }

        /// <summary>
        /// [기능]: 공통 헤더 이후의 ReturnToRoom(27) 본문(4B: newRevision i32)을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadReturnToRoomBody(
            ref WireReader reader,
            out int newRevision)
        {
            newRevision = 0;
            if (reader.Remaining != ReturnToRoomBodyBytes)
            {
                return false;
            }

            if (!reader.TryReadInt32(out newRevision))
            {
                return false;
            }

            return newRevision >= 0;
        }
        #endregion

        #region 내부 헬퍼 (Private Helpers)
        /// <summary>
        /// [기능]: 현재 알려진 가장 큰 세대 번호(maxIssued, committed, pending 중 최댓값)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        private ushort GetMaxKnownGeneration()
        {
            ushort max = m_maxIssuedGen;
            if (m_committedGen > max)
            {
                max = m_committedGen;
            }

            if (m_pendingGen > max)
            {
                max = m_pendingGen;
            }

            return max;
        }

        /// <summary>
        /// [기능]: 지정한 ActorNumber가 점유한 슬롯 인덱스(0..2)를 찾는다. 없으면 -1을 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        private int FindActorSlot(int actor)
        {
            if (actor <= 0)
            {
                return -1;
            }

            for (int i = 0; i < MaxPlayers; i++)
            {
                if (m_actors[i] == actor)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// [기능]: 3개 고정 슬롯의 준비 플래그를 모두 false로 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ClearReadyFlags()
        {
            for (int i = 0; i < MaxPlayers; i++)
            {
                m_ready[i] = false;
            }
        }
        #endregion
    }
}
