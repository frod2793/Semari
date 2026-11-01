using System;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;

namespace Semari.Adapters.P2P.Protocol
{
    /// <summary>
    /// [기능]: 호스트가 Input(40) 패킷을 수신했을 때의 검증·수락 결과 열거형(설계 §5.3).
    /// [작성자]: 윤승종
    /// </summary>
    public enum InputPacketAcceptStatus : byte
    {
        Accepted = 0,
        RejectedNotPlaying = 1,
        RejectedUnknownActor = 2,
        RejectedStaleOrDuplicate = 3,
        RejectedJumpTooLarge = 4,
        RejectedRateLimited = 5
    }

    /// <summary>
    /// [기능]: 호스트 물리 틱(FixedUpdate)에 적용할 정규화·검증 완료 단일 입력 스텝 DTO.
    ///         버튼 에지(JumpPressed, InteractPressed, DismountPressed)는 u8 누름 카운터 증가분으로부터
    ///         프레임당 버튼별 최대 1회(bool)로 산출된다.
    ///         주의: 연속 4프레임 이상 패킷 손실 구간에 여러 번 눌린 입력은 1회로 병합되거나 지연될 수 있으며,
    ///         비신뢰(maxRetransmits=0) 채널 특성상 과장된 exactly-once 전달을 보장하지 않는다(설계 §5.3).
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct ProcessedInputStep : IEquatable<ProcessedInputStep>
    {
        #region 정적 (Statics)
        public static readonly ProcessedInputStep Zero = default;
        #endregion

        #region 필드 (Fields)
        public readonly uint InputSequence;
        public readonly float MoveX;
        public readonly float MoveY;
        public readonly float YawDegrees;
        public readonly byte HeldFlags;
        public readonly bool JumpPressed;
        public readonly bool InteractPressed;
        public readonly bool DismountPressed;
        #endregion

        #region 생성자 (Constructors)
        /// <summary>
        /// [기능]: 정규화된 단일 입력 스텝의 모든 필드를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public ProcessedInputStep(
            uint inputSequence,
            float moveX,
            float moveY,
            float yawDegrees,
            byte heldFlags,
            bool jumpPressed,
            bool interactPressed,
            bool dismountPressed)
        {
            InputSequence = inputSequence;
            MoveX = moveX;
            MoveY = moveY;
            YawDegrees = yawDegrees;
            HeldFlags = heldFlags;
            JumpPressed = jumpPressed;
            InteractPressed = interactPressed;
            DismountPressed = dismountPressed;
        }
        #endregion

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 ProcessedInputStep과 모든 필드 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(ProcessedInputStep other)
        {
            return InputSequence == other.InputSequence &&
                   MoveX.Equals(other.MoveX) &&
                   MoveY.Equals(other.MoveY) &&
                   YawDegrees.Equals(other.YawDegrees) &&
                   HeldFlags == other.HeldFlags &&
                   JumpPressed == other.JumpPressed &&
                   InteractPressed == other.InteractPressed &&
                   DismountPressed == other.DismountPressed;
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is ProcessedInputStep other && Equals(other);
        }

        /// <summary>
        /// [기능]: 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            return HashCode.Combine(
                InputSequence,
                MoveX,
                MoveY,
                YawDegrees,
                HeldFlags,
                JumpPressed,
                InteractPressed,
                DismountPressed);
        }
        #endregion
    }

    /// <summary>
    /// [기능]: 호스트에서 actor별 inputSeq(u32) 순서 보장, 최근 3프레임 중복 제거(1회 실행),
    ///         +90 초과 점프 폐기, 초당 60메시지 레이트 리밋, 200ms 무입력 시 0(정지) 폴백,
    ///         u8 누름 카운터 증가분 기반 버튼 에지(프레임당 최대 1회) 변환을 수행하는 시퀀서(설계 §5.2·§5.3, 계획 §5.2).
    ///         주의: 연속 4프레임 이상 손실 시 복수 누름이 최대 1회로 병합될 수 있으며 exactly-once를 보장하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class InputSequencer
    {
        #region 상수 (Constants)
        public const int MaxActors = 3;
        public const uint MaxSequenceJump = 90u;
        public const int MaxMessagesPerSecond = 60;
        public const double RateWindowSeconds = 1.0;
        public const double DefaultNoInputTimeoutSeconds = 0.2; // 200 ms
        public const int StepQueueCapacity = 32;
        #endregion

        #region 내부 타입 (Private Types)
        private sealed class ActorInputState
        {
            public int ActorNumber;
            public bool HasProcessedAny;
            public uint LastProcessedSeq;
            public byte LastJumpCount;
            public byte LastInteractCount;
            public byte LastDismountCount;
            public double LastInputTimeSeconds;
            public ProcessedInputStep LastContinuousStep;

            public readonly double[] PacketTimestamps = new double[MaxMessagesPerSecond];
            public int TimestampHead;
            public int TimestampCount;

            public readonly ProcessedInputStep[] PendingSteps = new ProcessedInputStep[StepQueueCapacity];
            public int StepHead;
            public int StepCount;

            /// <summary>
            /// [기능]: 슬롯의 입력 시퀀스·카운터·큐 상태를 초기화한다.
            /// [작성자]: 윤승종
            /// </summary>
            public void Reset(int actorNumber)
            {
                ActorNumber = actorNumber;
                HasProcessedAny = false;
                LastProcessedSeq = 0u;
                LastJumpCount = 0;
                LastInteractCount = 0;
                LastDismountCount = 0;
                LastInputTimeSeconds = 0.0;
                LastContinuousStep = ProcessedInputStep.Zero;
                TimestampHead = 0;
                TimestampCount = 0;
                StepHead = 0;
                StepCount = 0;
            }
        }
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly ActorInputState[] m_actors = new ActorInputState[MaxActors];
        private readonly double m_noInputTimeoutSeconds;
        #endregion

        #region 생성자 및 초기화 (Constructors and Initialization)
        /// <summary>
        /// [기능]: 지정한 무입력 정지 타임아웃(기본 200ms)으로 InputSequencer를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public InputSequencer(double noInputTimeoutSeconds = DefaultNoInputTimeoutSeconds)
        {
            m_noInputTimeoutSeconds = noInputTimeoutSeconds > 0.0
                ? noInputTimeoutSeconds
                : DefaultNoInputTimeoutSeconds;

            for (int i = 0; i < MaxActors; i++)
            {
                m_actors[i] = new ActorInputState();
            }
        }

        /// <summary>
        /// [기능]: 추적할 3명의 플레이어 ActorNumber를 등록하고 상태를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetActors(int actor0, int actor1, int actor2)
        {
            m_actors[0].Reset(actor0 > 0 ? actor0 : 0);
            m_actors[1].Reset(actor1 > 0 ? actor1 : 0);
            m_actors[2].Reset(actor2 > 0 ? actor2 : 0);
        }

        /// <summary>
        /// [기능]: 단일 ActorNumber를 빈 슬롯(또는 기존 슬롯)에 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool RegisterActor(int actorNumber)
        {
            if (actorNumber <= 0)
            {
                return false;
            }

            int existing = FindActorIndex(actorNumber);
            if (existing >= 0)
            {
                m_actors[existing].Reset(actorNumber);
                return true;
            }

            for (int i = 0; i < MaxActors; i++)
            {
                if (m_actors[i].ActorNumber <= 0)
                {
                    m_actors[i].Reset(actorNumber);
                    return true;
                }
            }

            return false;
        }
        #endregion

        #region 입력 패킷 수신 및 검증 (Packet Reception and Validation)
        /// <summary>
        /// [기능]: 클라이언트가 전송한 Input(40) 패킷(latestInputSeq 및 최근 3프레임: seq-2, seq-1, seq)을 검증하고
        ///         새로 도착한 프레임만 순서대로 처리해 큐에 적재한다.
        ///         - phase != Playing이면 즉시 무시한다.
        ///         - 초당 60메시지 초과 시 폐기한다.
        ///         - latestInputSeq <= lastProcessedSeq이면 오래된/중복 패킷으로 폐기한다.
        ///         - latestInputSeq - lastProcessedSeq > 90이면 비정상 점프로 폐기한다.
        ///         - 최근 3프레임 중 이미 처리한 seq 이하 프레임은 건너뛰어 3프레임 중복 전송 시 정확히 1회만 적용한다.
        /// [작성자]: 윤승종
        /// </summary>
        public InputPacketAcceptStatus ReceiveInputPacket(
            int actorNumber,
            uint latestInputSeq,
            in InputFrame frameMinus2,
            in InputFrame frameMinus1,
            in InputFrame frameLatest,
            double nowSeconds,
            LevelPhase currentPhase,
            out int acceptedFrameCount)
        {
            acceptedFrameCount = 0;

            if (currentPhase != LevelPhase.Playing)
            {
                return InputPacketAcceptStatus.RejectedNotPlaying;
            }

            int actorIndex = FindActorIndex(actorNumber);
            if (actorIndex < 0)
            {
                return InputPacketAcceptStatus.RejectedUnknownActor;
            }

            ActorInputState state = m_actors[actorIndex];

            if (!TryConsumeRateLimitSlot(state, nowSeconds))
            {
                return InputPacketAcceptStatus.RejectedRateLimited;
            }

            if (latestInputSeq == 0u)
            {
                return InputPacketAcceptStatus.RejectedStaleOrDuplicate;
            }

            if (state.HasProcessedAny)
            {
                if (latestInputSeq <= state.LastProcessedSeq)
                {
                    return InputPacketAcceptStatus.RejectedStaleOrDuplicate;
                }

                uint jump = latestInputSeq - state.LastProcessedSeq;
                if (jump > MaxSequenceJump)
                {
                    return InputPacketAcceptStatus.RejectedJumpTooLarge;
                }
            }
            else
            {
                if (latestInputSeq > MaxSequenceJump)
                {
                    return InputPacketAcceptStatus.RejectedJumpTooLarge;
                }
            }

            // seq - 2
            if (latestInputSeq >= 3u)
            {
                uint seq0 = latestInputSeq - 2u;
                if (!state.HasProcessedAny || seq0 > state.LastProcessedSeq)
                {
                    ApplySingleFrame(state, seq0, in frameMinus2, nowSeconds);
                    acceptedFrameCount++;
                }
            }

            // seq - 1
            if (latestInputSeq >= 2u)
            {
                uint seq1 = latestInputSeq - 1u;
                if (!state.HasProcessedAny || seq1 > state.LastProcessedSeq)
                {
                    ApplySingleFrame(state, seq1, in frameMinus1, nowSeconds);
                    acceptedFrameCount++;
                }
            }

            // seq (latest)
            if (!state.HasProcessedAny || latestInputSeq > state.LastProcessedSeq)
            {
                ApplySingleFrame(state, latestInputSeq, in frameLatest, nowSeconds);
                acceptedFrameCount++;
            }

            return InputPacketAcceptStatus.Accepted;
        }
        #endregion

        #region 틱 소비 및 200ms 무입력 정지 판정 (Tick Consumption and Timeout)
        /// <summary>
        /// [기능]: 호스트 FixedUpdate에서 해당 actor의 다음 처리 대기 입력 스텝을 꺼낸다.
        ///         먼저 마지막 입력 수신 시각으로부터 200ms가 초과되었는지 검사하여, 만료되었으면 미소비 큐에 남아 있는
        ///         오래된 이동·버튼 입력을 모두 폐기하고 즉시 입력 0(정지, 버튼 에지 없음)을 반환한다(설계 §5.2).
        ///         200ms 이내일 때만 대기 큐에서 순서대로 꺼내거나, 큐가 비어 있으면 버튼 에지가 제거된 연속 이동 상태를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public ProcessedInputStep DequeueOrGetCurrentStep(int actorNumber, double nowSeconds)
        {
            int actorIndex = FindActorIndex(actorNumber);
            if (actorIndex < 0)
            {
                return ProcessedInputStep.Zero;
            }

            ActorInputState state = m_actors[actorIndex];
            if (!state.HasProcessedAny || (nowSeconds - state.LastInputTimeSeconds) > m_noInputTimeoutSeconds)
            {
                ClearPendingInput(state);
                return ProcessedInputStep.Zero;
            }

            if (state.StepCount > 0)
            {
                ProcessedInputStep step = state.PendingSteps[state.StepHead];
                state.StepHead = (state.StepHead + 1) % StepQueueCapacity;
                state.StepCount--;
                return step;
            }

            return state.LastContinuousStep;
        }

        /// <summary>
        /// [기능]: 시뮬레이션 대기 입력만 폐기하며 처리 시퀀스·누름 카운터·actor·레이트 리밋은 보존한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void DiscardPendingInput(int actorNumber)
        {
            int actorIndex = FindActorIndex(actorNumber);
            if (actorIndex >= 0)
            {
                ClearPendingInput(m_actors[actorIndex]);
            }
        }

        /// <summary>
        /// [기능]: timeout과 일시 정지 경로에서 대기 큐·연속 이동만 함께 비운다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void ClearPendingInput(ActorInputState state)
        {
            state.StepHead = 0;
            state.StepCount = 0;
            state.LastContinuousStep = ProcessedInputStep.Zero;
        }

        /// <summary>
        /// [기능]: 해당 actor의 대기 큐에 쌓여 있는 미소비 입력 스텝 수를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int GetPendingStepCount(int actorNumber)
        {
            int actorIndex = FindActorIndex(actorNumber);
            return actorIndex >= 0 ? m_actors[actorIndex].StepCount : 0;
        }

        /// <summary>
        /// [기능]: 해당 actor의 마지막 처리 완료 inputSeq를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public uint GetLastProcessedSeq(int actorNumber)
        {
            int actorIndex = FindActorIndex(actorNumber);
            return actorIndex >= 0 ? m_actors[actorIndex].LastProcessedSeq : 0u;
        }
        #endregion

        #region 내부 헬퍼 (Private Helpers)
        /// <summary>
        /// [기능]: 초당 최대 60메시지 레이트 리밋 윈도를 갱신하고 허용 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool TryConsumeRateLimitSlot(ActorInputState state, double nowSeconds)
        {
            while (state.TimestampCount > 0 &&
                   (nowSeconds - state.PacketTimestamps[state.TimestampHead]) >= RateWindowSeconds)
            {
                state.TimestampHead = (state.TimestampHead + 1) % MaxMessagesPerSecond;
                state.TimestampCount--;
            }

            if (state.TimestampCount >= MaxMessagesPerSecond)
            {
                return false;
            }

            int tail = (state.TimestampHead + state.TimestampCount) % MaxMessagesPerSecond;
            state.PacketTimestamps[tail] = nowSeconds;
            state.TimestampCount++;
            return true;
        }

        /// <summary>
        /// [기능]: 단일 InputFrame에서 클램프된 이동 벡터와 u8 카운터 증가분(프레임당 최대 1회 에지)을 추출해 큐에 넣는다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void ApplySingleFrame(
            ActorInputState state,
            uint frameSeq,
            in InputFrame frame,
            double nowSeconds)
        {
            frame.GetClampedMove(out float moveX, out float moveY);
            float yaw = InputFrame.DequantizeYaw(frame.Yaw);

            bool jumpEdge = ConsumeButtonEdge(ref state.LastJumpCount, frame.JumpCount);
            bool interactEdge = ConsumeButtonEdge(ref state.LastInteractCount, frame.InteractCount);
            bool dismountEdge = ConsumeButtonEdge(ref state.LastDismountCount, frame.DismountCount);

            ProcessedInputStep step = new ProcessedInputStep(
                frameSeq,
                moveX,
                moveY,
                yaw,
                frame.Held,
                jumpEdge,
                interactEdge,
                dismountEdge);

            state.HasProcessedAny = true;
            state.LastProcessedSeq = frameSeq;
            state.LastInputTimeSeconds = nowSeconds;
            state.LastContinuousStep = new ProcessedInputStep(
                frameSeq,
                moveX,
                moveY,
                yaw,
                frame.Held,
                false,
                false,
                false);

            if (state.StepCount >= StepQueueCapacity)
            {
                // 큐가 가득 찬 경우 가장 오래된 미소비 스텝을 덮어씀
                state.StepHead = (state.StepHead + 1) % StepQueueCapacity;
                state.StepCount--;
            }

            int tail = (state.StepHead + state.StepCount) % StepQueueCapacity;
            state.PendingSteps[tail] = step;
            state.StepCount++;
        }

        /// <summary>
        /// [기능]: u8 누름 카운터의 양의 증가분(1..127, wrap 포함)이 있으면 마지막 카운터를 갱신하고 true(최대 1회 실행)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool ConsumeButtonEdge(ref byte lastCount, byte incomingCount)
        {
            byte delta = unchecked((byte)(incomingCount - lastCount));
            if (delta > 0 && delta < 128)
            {
                lastCount = incomingCount;
                return true;
            }

            return false;
        }

        /// <summary>
        /// [기능]: 등록된 ActorNumber의 슬롯 인덱스를 찾는다.
        /// [작성자]: 윤승종
        /// </summary>
        private int FindActorIndex(int actorNumber)
        {
            if (actorNumber <= 0)
            {
                return -1;
            }

            for (int i = 0; i < MaxActors; i++)
            {
                if (m_actors[i].ActorNumber == actorNumber)
                {
                    return i;
                }
            }

            return -1;
        }
        #endregion
    }
}
