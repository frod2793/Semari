namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어 상호작용 세부 모드
    /// [작성자]: GW_Devpirot Subagent
    /// </summary>
    public enum PlayerInteractionMode
    {
        Idle,
        GrabWindup,
        Holding,
        KickWindup,
        Crouching
    }

    /// <summary>
    /// [기능]: 상호작용 상태 전이에서 발생하는 단발성 명령어
    /// [작성자]: GW_Devpirot Subagent
    /// </summary>
    public enum InteractionStateCommand
    {
        None,
        AcquireNearest,
        ReleaseHeld,
        ApplyKick
    }

    /// <summary>
    /// [기능]: 단일 프레임 상호작용 입력 데이터
    /// [작성자]: GW_Devpirot Subagent
    /// </summary>
    public readonly struct InteractionInputFrame
    {
        public bool IsGrabHeld { get; }
        public bool IsGrabPressed { get; }
        public bool IsGrabReleased { get; }

        public bool IsKickHeld { get; }
        public bool IsKickPressed { get; }
        public bool IsKickReleased { get; }

        public bool IsCrouchHeld { get; }
        public bool IsCrouchPressed { get; }
        public bool IsCrouchReleased { get; }

        public InteractionInputFrame(
            bool isGrabHeld, bool isGrabPressed, bool isGrabReleased,
            bool isKickHeld, bool isKickPressed, bool isKickReleased,
            bool isCrouchHeld, bool isCrouchPressed, bool isCrouchReleased)
        {
            IsGrabHeld = isGrabHeld;
            IsGrabPressed = isGrabPressed;
            IsGrabReleased = isGrabReleased;
            IsKickHeld = isKickHeld;
            IsKickPressed = isKickPressed;
            IsKickReleased = isKickReleased;
            IsCrouchHeld = isCrouchHeld;
            IsCrouchPressed = isCrouchPressed;
            IsCrouchReleased = isCrouchReleased;
        }
    }

    /// <summary>
    /// [기능]: 순수 C# 상호작용 동작 상태
    /// [작성자]: GW_Devpirot Subagent
    /// </summary>
    public readonly struct InteractionActionState
    {
        public PlayerInteractionMode Mode { get; }
        public float Timer { get; }

        public InteractionActionState(PlayerInteractionMode mode, float timer = 0f)
        {
            Mode = mode;
            Timer = timer;
        }
    }

    /// <summary>
    /// [기능]: 상태 전이 결과 (다음 상태, 단발성 명령, 이동 잠금 여부, 웅크리기 여부)
    /// [작성자]: GW_Devpirot Subagent
    /// </summary>
    public readonly struct InteractionStateTransition
    {
        public InteractionActionState NextState { get; }
        public InteractionStateCommand Command { get; }
        public bool MovementLocked { get; }
        public bool IsCrouching { get; }

        public InteractionStateTransition(
            InteractionActionState nextState,
            InteractionStateCommand command,
            bool movementLocked,
            bool isCrouching)
        {
            NextState = nextState;
            Command = command;
            MovementLocked = movementLocked;
            IsCrouching = isCrouching;
        }
    }

    /// <summary>
    /// [기능]: 잡기, 발차기, 웅크리기 입력에 대한 결정론적 pure C# 상태 전이 규칙
    /// [작성자]: GW_Devpirot Subagent
    /// </summary>
    public static class PlayerInteractionStateLogic
    {
        public const float WindupDuration = 0.25f; // 250ms

        public static InteractionStateTransition Evaluate(
            InteractionActionState current,
            InteractionInputFrame input,
            float deltaSeconds)
        {
            switch (current.Mode)
            {
                case PlayerInteractionMode.Holding:
                {
                    // Holding 상태에서 grab release, kick, crouch 입력 시 즉시 release
                    if (!input.IsGrabHeld || input.IsGrabReleased || input.IsKickPressed || input.IsCrouchPressed)
                    {
                        var nextMode = PlayerInteractionMode.Idle;
                        var isCrouching = false;

                        if (input.IsCrouchPressed || input.IsCrouchHeld)
                        {
                            nextMode = PlayerInteractionMode.Crouching;
                            isCrouching = true;
                        }
                        else if (input.IsKickPressed)
                        {
                            nextMode = PlayerInteractionMode.KickWindup;
                        }

                        return new InteractionStateTransition(
                            new InteractionActionState(nextMode, 0f),
                            InteractionStateCommand.ReleaseHeld,
                            movementLocked: nextMode == PlayerInteractionMode.KickWindup,
                            isCrouching: isCrouching
                        );
                    }

                    return new InteractionStateTransition(
                        current,
                        InteractionStateCommand.None,
                        movementLocked: false,
                        isCrouching: false
                    );
                }

                case PlayerInteractionMode.GrabWindup:
                {
                    if (!input.IsGrabHeld || input.IsGrabReleased)
                    {
                        // 250ms 전 조기 해제 -> Idle로 복귀, 잡기 획득 안 함
                        return new InteractionStateTransition(
                            new InteractionActionState(PlayerInteractionMode.Idle, 0f),
                            InteractionStateCommand.None,
                            movementLocked: false,
                            isCrouching: false
                        );
                    }

                    float newTimer = current.Timer + deltaSeconds;
                    if (newTimer >= WindupDuration)
                    {
                        // 250ms 도달 -> Holding 전이 및 AcquireNearest 명령 발생
                        return new InteractionStateTransition(
                            new InteractionActionState(PlayerInteractionMode.Holding, 0f),
                            InteractionStateCommand.AcquireNearest,
                            movementLocked: false,
                            isCrouching: false
                        );
                    }

                    return new InteractionStateTransition(
                        new InteractionActionState(PlayerInteractionMode.GrabWindup, newTimer),
                        InteractionStateCommand.None,
                        movementLocked: false,
                        isCrouching: false
                    );
                }

                case PlayerInteractionMode.KickWindup:
                {
                    float newTimer = current.Timer + deltaSeconds;
                    if (newTimer >= WindupDuration)
                    {
                        // 250ms windup 완료 -> ApplyKick 명령 실행 후 Idle
                        return new InteractionStateTransition(
                            new InteractionActionState(PlayerInteractionMode.Idle, 0f),
                            InteractionStateCommand.ApplyKick,
                            movementLocked: false,
                            isCrouching: false
                        );
                    }

                    return new InteractionStateTransition(
                        new InteractionActionState(PlayerInteractionMode.KickWindup, newTimer),
                        InteractionStateCommand.None,
                        movementLocked: true,
                        isCrouching: false
                    );
                }

                case PlayerInteractionMode.Crouching:
                {
                    if (input.IsKickPressed)
                    {
                        return new InteractionStateTransition(
                            new InteractionActionState(PlayerInteractionMode.KickWindup, 0f),
                            InteractionStateCommand.None,
                            movementLocked: true,
                            isCrouching: false
                        );
                    }

                    if (input.IsGrabPressed)
                    {
                        return new InteractionStateTransition(
                            new InteractionActionState(PlayerInteractionMode.GrabWindup, 0f),
                            InteractionStateCommand.None,
                            movementLocked: false,
                            isCrouching: false
                        );
                    }

                    if (!input.IsCrouchHeld || input.IsCrouchReleased)
                    {
                        return new InteractionStateTransition(
                            new InteractionActionState(PlayerInteractionMode.Idle, 0f),
                            InteractionStateCommand.None,
                            movementLocked: false,
                            isCrouching: false
                        );
                    }

                    return new InteractionStateTransition(
                        current,
                        InteractionStateCommand.None,
                        movementLocked: false,
                        isCrouching: true
                    );
                }

                case PlayerInteractionMode.Idle:
                default:
                {
                    if (input.IsKickPressed)
                    {
                        return new InteractionStateTransition(
                            new InteractionActionState(PlayerInteractionMode.KickWindup, deltaSeconds),
                            InteractionStateCommand.None,
                            movementLocked: true,
                            isCrouching: false
                        );
                    }

                    if (input.IsGrabPressed || input.IsGrabHeld)
                    {
                        return new InteractionStateTransition(
                            new InteractionActionState(PlayerInteractionMode.GrabWindup, deltaSeconds),
                            InteractionStateCommand.None,
                            movementLocked: false,
                            isCrouching: false
                        );
                    }

                    if (input.IsCrouchHeld)
                    {
                        return new InteractionStateTransition(
                            new InteractionActionState(PlayerInteractionMode.Crouching, 0f),
                            InteractionStateCommand.None,
                            movementLocked: false,
                            isCrouching: true
                        );
                    }

                    return new InteractionStateTransition(
                        new InteractionActionState(PlayerInteractionMode.Idle, 0f),
                        InteractionStateCommand.None,
                        movementLocked: false,
                        isCrouching: false
                    );
                }
            }
        }
    }
}
