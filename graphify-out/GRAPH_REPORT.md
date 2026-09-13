# Graph Report - GW_Devpirot  (2026-09-06)

## Corpus Check
- cluster-only mode — file stats not available

## Summary
- 4587 nodes · 10047 edges · 222 communities (199 shown, 22 thin omitted)
- Extraction: 94% EXTRACTED · 6% INFERRED · 0% AMBIGUOUS · INFERRED: 636 edges (avg confidence: 0.82)
- Token cost: 0 input · 0 output

## Graph Freshness
- Built from commit: `2d85a085`
- Run `git rev-parse HEAD` and compare to check if the graph is stale.
- Run `graphify update .` after code changes (no API cost).

## Community Hubs (Navigation)
- Community 0
- Community 1
- Community 2
- Community 3
- Community 4
- Community 5
- Community 6
- Community 7
- Community 8
- Community 9
- Community 10
- Community 11
- Community 12
- Community 13
- Community 14
- Community 15
- Community 16
- Community 17
- Community 18
- Community 19
- Community 20
- Community 21
- Community 22
- Community 23
- Community 24
- Community 25
- Community 26
- Community 27
- Community 28
- Community 29
- Community 30
- Community 31
- Community 32
- Community 33
- Community 34
- Community 35
- Community 36
- Community 37
- Community 38
- Community 39
- Community 40
- Community 41
- Community 42
- Community 43
- Community 44
- Community 45
- Community 46
- Community 47
- Community 48
- Community 49
- Community 50
- Community 51
- Community 52
- Community 53
- Community 54
- Community 55
- Community 56
- Community 57
- Community 58
- Community 59
- Community 60
- Community 61
- Community 62
- Community 63
- Community 64
- Community 65
- Community 66
- Community 67
- Community 68
- Community 69
- Community 70
- Community 71
- Community 72
- Community 73
- Community 74
- Community 75
- Community 76
- Community 77
- Community 78
- Community 79
- Community 80
- Community 81
- Community 82
- Community 83
- Community 84
- Community 85
- Community 86
- Community 87
- Community 88
- Community 89
- Community 90
- Community 91
- Community 92
- Community 93
- Community 94
- Community 95
- Community 96
- Community 97
- Community 98
- Community 99
- Community 100
- Community 101
- Community 102
- Community 103
- Community 104
- Community 105
- Community 106
- Community 107
- Community 108
- Community 109
- Community 110
- Community 111
- Community 112
- Community 113
- Community 114
- Community 115
- Community 116
- Community 117
- Community 118
- Community 119
- Community 120
- Community 121
- Community 122
- Community 123
- Community 124
- Community 125
- Community 126
- Community 127
- Community 128
- Community 129
- Community 130
- Community 131
- Community 132
- Community 133
- Community 134
- Community 135
- Community 136
- Community 137
- Community 138
- Community 139
- Community 140
- Community 141
- Community 142
- Community 143
- Community 144
- Community 145
- Community 146
- Community 147
- Community 148
- Community 149
- Community 150
- Community 151
- Community 152
- Community 153
- Community 154
- Community 155
- Community 156
- Community 157
- Community 158
- Community 159
- Community 160
- Community 161
- Community 162
- Community 163
- Community 164
- Community 165
- Community 166
- Community 167
- Community 168
- Community 169
- Community 170
- Community 171
- Community 172
- Community 173
- Community 174
- Community 175
- Community 176
- Community 177
- Community 178
- Community 179
- Community 180
- Community 181
- Community 182
- Community 183
- Community 184
- Community 185
- Community 186
- Community 187
- Community 188
- Community 189
- Community 190
- Community 191
- Community 192
- Community 193
- Community 194
- Community 195
- Community 196
- Community 197
- Community 198
- Community 199
- Community 200
- Community 201
- Community 202
- Community 203
- Community 204
- Community 205
- Community 206
- Community 207
- Community 208
- Community 209
- Community 210
- Community 211
- Community 212
- Community 213
- Community 214
- Community 215
- Community 216
- Community 217
- Community 218
- Community 219
- Community 220

## God Nodes (most connected - your core abstractions)
1. `InventoryLogicPrecisionTest` - 115 edges
2. `NetworkManager` - 113 edges
3. `PlayerInteractionController` - 113 edges
4. `ItemPickup` - 113 edges
5. `GameManager` - 103 edges
6. `PlayerInventory` - 82 edges
7. `GW_Devpirot.UI` - 78 edges
8. `EmojiProjectile` - 75 edges
9. `GW_Devpirot.Tests` - 71 edges
10. `GW_Devpirot.Player` - 65 edges

## Surprising Connections (you probably didn't know these)
- `MockAudioService` --implements--> `IGameAudioService`  [EXTRACTED]
  Tests/EditMode/Audio/GameplayAudioTriggerTests.cs → Scripts/00_Systems/Audio/IGameAudioService.cs
- `MockAudioService` --implements--> `IGameAudioService`  [EXTRACTED]
  Tests/EditMode/Audio/MainThemeLifetimeTests.cs → Scripts/00_Systems/Audio/IGameAudioService.cs
- `InventoryUISyncTest` --references--> `SessionContextService`  [EXTRACTED]
  Tests/Tests/InventoryUISyncTest.cs → Scripts/00_Systems/SessionContextService.cs
- `NetworkManagerNicknameSyncTest` --references--> `SessionContextService`  [EXTRACTED]
  Tests/Tests/NetworkManagerNicknameSyncTest.cs → Scripts/00_Systems/SessionContextService.cs
- `NetworkRoomLockAndJoinTest` --references--> `SessionContextService`  [EXTRACTED]
  Tests/Tests/NetworkRoomLockAndJoinTest.cs → Scripts/00_Systems/SessionContextService.cs

## Import Cycles
- None detected.

## Communities (222 total, 22 thin omitted)

### Community 0 - "Community 0"
Cohesion: 0.05
Nodes (46): INetworkInput, RaycastHit, NetworkButtons, Vector2, Vector3, NetworkInputData, Camera, CancellationTokenSource (+38 more)

### Community 1 - "Community 1"
Cohesion: 0.06
Nodes (25): InputValue, Camera, Transform, LocalCameraController, Inject, InputActionAsset, PlayerInput, Vector2 (+17 more)

### Community 2 - "Community 2"
Cohesion: 0.09
Nodes (24): Collider, NetworkBool, Renderer, TickTimer, Vector3, LabItemDestructible, CurrentHealth, IsDestroyed (+16 more)

### Community 3 - "Community 3"
Cohesion: 0.06
Nodes (30): RoundClockEventGate, Func, IReadOnlyList, List, PlayerRef, Rpc, Scene, TickTimer (+22 more)

### Community 4 - "Community 4"
Cohesion: 0.07
Nodes (28): ArraySegment, ConnectRequest, INetworkRunnerCallbacks, NetDisconnectReason, NetworkInput, ReliableKey, Dictionary, Inject (+20 more)

### Community 5 - "Community 5"
Cohesion: 0.08
Nodes (22): MaterialPropertyBlock, MeshRenderer, EmojiCardWorldVisuals, Collider, NetworkRunner, PlayerRef, Rigidbody, Transform (+14 more)

### Community 6 - "Community 6"
Cohesion: 0.09
Nodes (14): IOException, Color, PlayerRef, Quaternion, StringBuilder, Vector3, MultiplayerInteractionObservationDTO, MultiplayerInteractionVerifier (+6 more)

### Community 7 - "Community 7"
Cohesion: 0.10
Nodes (17): NetworkRigidbody3D, PropertyInfo, Color, BoxCollider, CancellationToken, Collider, FieldInfo, GameObject (+9 more)

### Community 8 - "Community 8"
Cohesion: 0.12
Nodes (20): RequireComponent, Animator, BoxCollider, Collider, GameMode, HashSet, IEnumerator, List (+12 more)

### Community 9 - "Community 9"
Cohesion: 0.08
Nodes (22): RoomCreateOptionsDTO, AllowQuickJoin, IsTestMode, MaxPlayers, Password, RoomName, CancellationToken, CancellationTokenSource (+14 more)

### Community 10 - "Community 10"
Cohesion: 0.10
Nodes (12): Func, RoundClockRules, ArrestDeadlineCandidates, RoundObjectiveTransition, IReadOnlyCollection, RoundObjectiveState, ArrestDeadlineMinutes, ElapsedMinutes (+4 more)

### Community 11 - "Community 11"
Cohesion: 0.09
Nodes (11): CanvasGroup, Color, GameObject, Image, Inject, RectTransform, Sequence, TMP_Text (+3 more)

### Community 12 - "Community 12"
Cohesion: 0.08
Nodes (3): GW_Devpirot.Network, GW_Devpirot.UI, GW_Devpirot.Systems

### Community 13 - "Community 13"
Cohesion: 0.05
Nodes (26): NetworkRunner, StageEndBagClearer, NetworkArray, NetworkBool, NetworkButtons, Rigidbody, StringBuilder, PlayerInventory (+18 more)

### Community 14 - "Community 14"
Cohesion: 0.07
Nodes (22): IDisposable, INetworkStruct, RoundResultAnimationSettings, Button, CanvasGroup, Color, Ease, GameObject (+14 more)

### Community 15 - "Community 15"
Cohesion: 0.11
Nodes (18): AssetSnapshot, BuildPaths, BuildResult, IDictionary, ItemDatabaseSyncResult, Match, Dictionary, HashSet (+10 more)

### Community 16 - "Community 16"
Cohesion: 0.12
Nodes (19): ItemData, IReadOnlyList, LabItemData, Availability, DropCount, DropTable, GravityScale, IsDestructible (+11 more)

### Community 17 - "Community 17"
Cohesion: 0.08
Nodes (32): InteractionActionState, Mode, Timer, InteractionInputFrame, IsCrouchHeld, IsCrouchPressed, IsCrouchReleased, IsGrabHeld (+24 more)

### Community 18 - "Community 18"
Cohesion: 0.09
Nodes (18): CanvasGroup, GameObject, Image, Inject, Sequence, SplashPanelView, IsCompleted, SplashSessionState (+10 more)

### Community 19 - "Community 19"
Cohesion: 0.07
Nodes (17): AnimatorOverrideController, Animator, LifetimeScope, Transform, Vector3, PlayerAnimationView, AudioService, Test (+9 more)

### Community 20 - "Community 20"
Cohesion: 0.07
Nodes (18): ControllerColliderHit, Vector3, IPlayerAnimationController, LayerMask, NetworkBool, NetworkButtons, Rpc, Vector3 (+10 more)

### Community 21 - "Community 21"
Cohesion: 0.08
Nodes (21): MonoBehaviour, GameObject, Material, Sprite, EmojiCardData, CanStoreInBag, CardMeshMaterial, DecalPrefab (+13 more)

### Community 22 - "Community 22"
Cohesion: 0.11
Nodes (13): BindingFlags, Collider, Component, GameObject, IDestructible, IPickable, List, NetworkObject (+5 more)

### Community 23 - "Community 23"
Cohesion: 0.07
Nodes (20): Animator, Camera, HashSet, LifetimeScope, NetworkBool, NetworkButtons, NetworkRunner, PlayerInput (+12 more)

### Community 24 - "Community 24"
Cohesion: 0.28
Nodes (4): NetworkButtons, NetworkId, Rigidbody, TickTimer

### Community 25 - "Community 25"
Cohesion: 0.06
Nodes (32): AudioClip, AudioSource, GameObject, HashSet, LayerMask, MeshRenderer, NetworkBool, NetworkRunner (+24 more)

### Community 26 - "Community 26"
Cohesion: 0.12
Nodes (9): Func, IObjectResolver, List, NetworkRunner, ScriptableObject, Test, UniTask, InventoryLogicPrecisionTest (+1 more)

### Community 27 - "Community 27"
Cohesion: 0.09
Nodes (9): DidReloadScripts, CancellationToken, CancellationTokenSource, GameObject, List, PlayModeStateChange, Transform, UniTaskVoid (+1 more)

### Community 28 - "Community 28"
Cohesion: 0.12
Nodes (15): INetworkSceneManager, RunnerSimulatePhysics3D, LobbyReturnRequestState, AttemptCount, CanAttempt, HasAcceptedRequest, NetworkOperationResult, IsSuccess (+7 more)

### Community 29 - "Community 29"
Cohesion: 0.11
Nodes (14): LayoutGroup, Button, CanvasGroup, Color, Dictionary, HashSet, List, RectTransform (+6 more)

### Community 30 - "Community 30"
Cohesion: 0.09
Nodes (13): Action, InputAction, SettingsLogic, Audio, Graphics, Sensitivity, Action, InputAction (+5 more)

### Community 31 - "Community 31"
Cohesion: 0.09
Nodes (16): LabKeyIdentity, IReadOnlyList, LabKeyRules, All, BoxCollider, Dictionary, Scene, SceneSetup (+8 more)

### Community 32 - "Community 32"
Cohesion: 0.08
Nodes (13): Button, TMP_InputField, Toggle, CreateRoomPanelView, Action, Button, LobbySubViewBase, GameObject (+5 more)

### Community 33 - "Community 33"
Cohesion: 0.14
Nodes (10): NetworkedAttribute, GameObject, InvalidOperationException, MethodInfo, MonoBehaviour, NetworkRunner, SetUp, TearDown (+2 more)

### Community 34 - "Community 34"
Cohesion: 0.20
Nodes (13): Vector2, MinimapProjection, MinimapProjectionResult, AnchoredPosition, IsVisible, MinimapWorldBounds, Center, IsValid (+5 more)

### Community 35 - "Community 35"
Cohesion: 0.09
Nodes (18): MissionDistributionReadinessFailure, AuthorityMismatch, DistributionGenerationFailed, DuplicateAuthority, DuplicateHandler, MissionHandlerInvalid, MissionHandlerMissing, NoActivePlayers (+10 more)

### Community 36 - "Community 36"
Cohesion: 0.19
Nodes (6): InventoryItem, Empty, IsEmpty, IEnumerator, UnityTearDown, UnityTest

### Community 37 - "Community 37"
Cohesion: 0.12
Nodes (7): MultiplayerTestResultDTO, IsSuccessfulInteractionRun, NotSupportedException, SetUp, TearDown, Test, MultiplayerTestScenarioTests

### Community 38 - "Community 38"
Cohesion: 0.09
Nodes (6): GW_Devpirot.Player, GW_Devpirot.Tests, GW_Devpirot.Editor, Renderer, Test, MinimapMapBakerRenderCleanupTests

### Community 39 - "Community 39"
Cohesion: 0.14
Nodes (11): HorizontalLayoutGroup, Color, GameObject, Image, MethodInfo, PlayModeStateChange, Sprite, TearDown (+3 more)

### Community 40 - "Community 40"
Cohesion: 0.07
Nodes (25): IInputActionCollection2, IEnumerable, IEnumerator, InputAction, InputActionAsset, List, @DevPirot, asset (+17 more)

### Community 41 - "Community 41"
Cohesion: 0.10
Nodes (13): BagCapacityHudState, FillAmount, IsWarning, IBagCapacityPolicy, LinearBagCapacityPolicy, Color, Image, BagCapacityIndicatorView (+5 more)

### Community 42 - "Community 42"
Cohesion: 0.07
Nodes (26): LabItemAvailability, AfterVaultOpened, Default, LabKeyIdentity, Entry, AssetName, Availability, BagCapacityCost (+18 more)

### Community 43 - "Community 43"
Cohesion: 0.12
Nodes (3): CallbackContext, IPlayerActions, IUIActions

### Community 44 - "Community 44"
Cohesion: 0.11
Nodes (15): List, InGamePlayerInfo, IsLocal, Nickname, PlayerRef, InGameUIModel, IsPlayerListActive, PlayerList (+7 more)

### Community 45 - "Community 45"
Cohesion: 0.12
Nodes (8): Inject, CancellationToken, CancellationTokenSource, Dictionary, List, NetworkRunner, UniTaskVoid, RoomWaitingPanelViewModel

### Community 46 - "Community 46"
Cohesion: 0.15
Nodes (15): MinimapExitMarkerDTO, MinimapFrameDTO, MinimapMarkerDTO, BindingFlags, GameObject, Image, RectTransform, SetUp (+7 more)

### Community 47 - "Community 47"
Cohesion: 0.13
Nodes (5): GW_Devpirot.Items.Lab, GW_Devpirot.Tests.Items, GW_Devpirot.Editor.Items, GW_Devpirot.Editor.Items.Lab, GW_Devpirot.Items

### Community 48 - "Community 48"
Cohesion: 0.10
Nodes (19): Collider, GameObject, NetworkBool, TickTimer, Transform, Vector3, InteractableProp, CanCollide (+11 more)

### Community 49 - "Community 49"
Cohesion: 0.12
Nodes (15): BaseEventData, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, Outline, PointerEventData, Button (+7 more)

### Community 50 - "Community 50"
Cohesion: 0.14
Nodes (10): center, height, Quaternion, Vector2, Vector3, PlayerMovementLogic, Quaternion, Test (+2 more)

### Community 51 - "Community 51"
Cohesion: 0.15
Nodes (7): HashSet, IReadOnlyCollection, List, MissionDistributionReadiness, NetworkSceneTransitionPolicy, Test, CoreRoundLifecyclePolicyTests

### Community 52 - "Community 52"
Cohesion: 0.11
Nodes (17): IReadOnlyList, StageCapacityValidationResult, Errors, IsValid, EmojiStartingLoadoutData, Card1, Card1Count, Card2 (+9 more)

### Community 53 - "Community 53"
Cohesion: 0.10
Nodes (15): CancellationToken, CancellationTokenSource, Color, Image, Inject, TextMeshProUGUI, UniTaskVoid, MissionUIView (+7 more)

### Community 54 - "Community 54"
Cohesion: 0.13
Nodes (19): IPickable, IReadOnlyList, GrabCandidate, IsBusy, IsValid, Position, Target, PlayerGrabTargetRules (+11 more)

### Community 55 - "Community 55"
Cohesion: 0.12
Nodes (19): PreviewRenderUtility, Bounds, BoxCollider, Camera, Collider, GameObject, IReadOnlyDictionary, LabKeyIdentity (+11 more)

### Community 56 - "Community 56"
Cohesion: 0.12
Nodes (15): List, AudioSettingsDTO, GameSettingsDTO, GraphicsSettingsDTO, InputBindingDTO, GameSettingsManager, Audio, Graphics (+7 more)

### Community 57 - "Community 57"
Cohesion: 0.10
Nodes (15): Vector3, PlayerAnimationController, Action, Vector3, PlayerAnimationViewModel, AnimSpeed, IsCrouching, IsFreeFall (+7 more)

### Community 58 - "Community 58"
Cohesion: 0.09
Nodes (10): Button, Inject, InGameUIView, Button, Dictionary, GameObject, TextMeshProUGUI, Transform (+2 more)

### Community 59 - "Community 59"
Cohesion: 0.11
Nodes (11): Button, GameObject, Inject, IObjectResolver, TextMeshProUGUI, Toggle, SettingsView, IsPanelOpen (+3 more)

### Community 60 - "Community 60"
Cohesion: 0.14
Nodes (9): MarkerIconKind, Color32, MenuItem, Scene, Sprite, Transform, Vector2, MinimapMapBaker (+1 more)

### Community 61 - "Community 61"
Cohesion: 0.10
Nodes (20): NetworkConnectionState, CreatingRoom, Disconnecting, Idle, InGame, JoiningLobby, JoiningRoom, LoadingGame (+12 more)

### Community 62 - "Community 62"
Cohesion: 0.13
Nodes (17): IReadOnlyList, List, Rpc, PlayerRoundClueHandler, Clues, ReceivedCluesRevision, RoundClueDTO, RoundClueKind (+9 more)

### Community 63 - "Community 63"
Cohesion: 0.15
Nodes (9): CancellationToken, CancellationTokenSource, Func, NetworkManager, NetworkRunner, UniTask, UniTaskVoid, MultiplayerTestAgent (+1 more)

### Community 64 - "Community 64"
Cohesion: 0.16
Nodes (13): EmojiCardData, Func, IEnumerable, Entry, Card, Weight, WeightedEmojiDropTable, Entry (+5 more)

### Community 65 - "Community 65"
Cohesion: 0.12
Nodes (8): IReadOnlyList, PauseMenuLogic, IsPaused, PlayerList, IReadOnlyList, PauseMenuViewModel, IsPaused, PlayerList

### Community 66 - "Community 66"
Cohesion: 0.08
Nodes (24): FailurePoint, BuildPaths, DatabasePath, DataRoot, DropTablePath, GraphicsBasePath, GraphicsDetailPath, GraphicsFbxPath (+16 more)

### Community 67 - "Community 67"
Cohesion: 0.13
Nodes (9): IInitializable, Scene, MainThemeLifetimeHandler, Test, Vector3, MainThemeLifetimeTests, MockAudioService, PlayMainThemeCallCount (+1 more)

### Community 68 - "Community 68"
Cohesion: 0.09
Nodes (21): PlayerActions, @Collect, @Crouch, @Drop, enabled, @Fire, @Hotbar1, @Hotbar2 (+13 more)

### Community 69 - "Community 69"
Cohesion: 0.13
Nodes (15): Dictionary, IReadOnlyList, List, ItemDatabase, AllItems, Func, IEnumerable, IReadOnlyList (+7 more)

### Community 70 - "Community 70"
Cohesion: 0.13
Nodes (11): DoorType, Ease, Transform, Tween, Vector3, DoorTweenController, IsOpen, SingleDoorDirection (+3 more)

### Community 71 - "Community 71"
Cohesion: 0.13
Nodes (9): FusionMinimapWorldStateSource, IMinimapWorldStateSource, MinimapWorldPlayerState, HeadingDegrees, IsActive, IsLocalPlayer, WorldX, WorldZ (+1 more)

### Community 72 - "Community 72"
Cohesion: 0.09
Nodes (23): MissionSet, EMissionBehavior, Gaze, Jump, Kick, None, Put, EMissionConstraint (+15 more)

### Community 73 - "Community 73"
Cohesion: 0.14
Nodes (13): Collider, Dictionary, GameObject, HashSet, IReadOnlyCollection, List, TickTimer, EscapeZone (+5 more)

### Community 74 - "Community 74"
Cohesion: 0.21
Nodes (3): IReadOnlyList, Test, PropDropRulesTests

### Community 75 - "Community 75"
Cohesion: 0.21
Nodes (10): TargetInvocationException, Color, Color32, InvalidOperationException, Sprite, Test, TestCase, Texture2D (+2 more)

### Community 76 - "Community 76"
Cohesion: 0.17
Nodes (11): AspectRatioFitter, CanvasGroup, GameObject, Image, Object, RectTransform, SetUp, Test (+3 more)

### Community 77 - "Community 77"
Cohesion: 0.20
Nodes (6): BuildTarget, GW_Devpirot.Editor.MultiplayerTests, PlatformNotSupportedException, Process, MenuItem, MultiplayerTestOrchestrator

### Community 78 - "Community 78"
Cohesion: 0.11
Nodes (16): CardContract, ScenePickupContract, Sprite, Test, CardContract, BagCapacityCost, Id, MaxStack (+8 more)

### Community 79 - "Community 79"
Cohesion: 0.19
Nodes (9): GW_Devpirot.Tests.EditMode, BagSlotState, Amount, IsEmpty, ItemId, IReadOnlyList, BagStorageRules, Test (+1 more)

### Community 80 - "Community 80"
Cohesion: 0.12
Nodes (17): DummyDestructible, IDestructible, Collider, IDestructible, LayerMask, NetworkRunner, Transform, Vector3 (+9 more)

### Community 81 - "Community 81"
Cohesion: 0.15
Nodes (8): ITickable, IReadOnlyList, InGameHUDViewModel, RoundObjectivePhase, Arrested, Cleared, Locked, VaultOpened

### Community 82 - "Community 82"
Cohesion: 0.11
Nodes (17): GameObject, Sprite, ItemData, BagCapacityCost, CanStoreInBag, EquipPrefab, Icon, ID (+9 more)

### Community 83 - "Community 83"
Cohesion: 0.13
Nodes (11): CancellationToken, CancellationTokenSource, CanvasGroup, GameObject, RectTransform, Sequence, TextMeshProUGUI, Tween (+3 more)

### Community 84 - "Community 84"
Cohesion: 0.13
Nodes (7): Button, CanvasGroup, GameObject, RectTransform, Sequence, Vector2, TitlePanelView

### Community 86 - "Community 86"
Cohesion: 0.18
Nodes (8): ExpectedItem, ISet, Color32, Entry, IReadOnlyDictionary, Sprite, Test, LabItemAssetContractTests

### Community 87 - "Community 87"
Cohesion: 0.16
Nodes (11): AudioClip, AudioSource, GameObject, Vector3, GameAudioService, AttachedSettingsManager, EffectiveBgmVolume, EffectiveSfxVolume (+3 more)

### Community 88 - "Community 88"
Cohesion: 0.22
Nodes (3): InGameClockLogic, Test, InGameHUDLogicTests

### Community 89 - "Community 89"
Cohesion: 0.18
Nodes (9): List, PlayerSessionDTO, Dictionary, PlayerRef, SessionContextService, LocalSession, SetUp, Test (+1 more)

### Community 90 - "Community 90"
Cohesion: 0.11
Nodes (12): BoxCollider, Dictionary, Inject, IObjectResolver, NetworkObject, Rpc, PlayerSpawner, CurrentRunner (+4 more)

### Community 91 - "Community 91"
Cohesion: 0.12
Nodes (11): Inject, LoadingPanelViewModel, GameObject, IEnumerator, IObjectResolver, Test, UniTask, UnitySetUp (+3 more)

### Community 92 - "Community 92"
Cohesion: 0.20
Nodes (9): Kind, Color, IReadOnlyDictionary, IReadOnlyList, RoundClueDistributor, ArgumentException, Test, TestCase (+1 more)

### Community 93 - "Community 93"
Cohesion: 0.16
Nodes (6): Encoding, IAtomicFileSystem, MultiplayerAutomationJsonFile, MultiplayerAutomationProtocol, PhysicalAtomicFileSystem, ProtocolVersionEnvelope

### Community 94 - "Community 94"
Cohesion: 0.25
Nodes (7): BindingFlags, IReadOnlyList, List, Test, Tween, Vector3, GameManagerStandardDoorTests

### Community 95 - "Community 95"
Cohesion: 0.12
Nodes (11): _16, List, NetworkRunner, NetworkString, Rpc, RuntimeInitializeOnLoadMethod, NetworkPlayerInfo, NetworkManagerInjected (+3 more)

### Community 97 - "Community 97"
Cohesion: 0.18
Nodes (8): ICallbacks, ITestAdaptor, ITestResultAdaptor, MenuItem, ProjectTestRunnerMenu, TestCallbacks, TestCallbacks, TestRunnerApi

### Community 98 - "Community 98"
Cohesion: 0.16
Nodes (9): MissionSet, Dictionary, List, MissionGenerator, State, SetUp, TearDown, Test (+1 more)

### Community 99 - "Community 99"
Cohesion: 0.14
Nodes (10): AudioSettingsDTO, GameSettingsManager, AudioClip, GameAudioCatalog, GameAudioService, GameSettingsManager, SetUp, TearDown (+2 more)

### Community 100 - "Community 100"
Cohesion: 0.14
Nodes (12): MinimapBakeExclude, Light, ReflectionProbe, Renderer, Scene, Test, Transform, MinimapMapBakerExclusionTests (+4 more)

### Community 101 - "Community 101"
Cohesion: 0.17
Nodes (6): CanvasGroup, Image, RectTransform, TMP_Text, Tween, InteractionUI

### Community 102 - "Community 102"
Cohesion: 0.21
Nodes (10): Button, CanvasGroup, GameObject, RectTransform, Sequence, SetUp, TearDown, Test (+2 more)

### Community 103 - "Community 103"
Cohesion: 0.18
Nodes (10): Animator, Collider, HashSet, NetworkId, NetworkObject, NetworkRunner, VaultController, IsOpen (+2 more)

### Community 104 - "Community 104"
Cohesion: 0.27
Nodes (9): ClueSubscriptionProbe, IEnumerator, NetworkObject, NetworkRunner, NetworkSceneManagerDefault, UniTask, UnityTearDown, UnityTest (+1 more)

### Community 105 - "Community 105"
Cohesion: 0.14
Nodes (11): IEquatable, IEnumerable, IReadOnlyList, EscapeCompletionPolicy, InitialRoundParticipants, RoundKeyRules, RoundKeySelection, Correct (+3 more)

### Community 106 - "Community 106"
Cohesion: 0.22
Nodes (5): IReadOnlyList, StandardDoorProximityRules, Test, TestCase, StandardDoorProximityRulesTests

### Community 107 - "Community 107"
Cohesion: 0.16
Nodes (11): Bounds, Camera, Color, GameObject, Light, Material, ReflectionProbe, Renderer (+3 more)

### Community 108 - "Community 108"
Cohesion: 0.18
Nodes (5): Collision, Collider, LifetimeScope, NetworkObject, Rigidbody

### Community 109 - "Community 109"
Cohesion: 0.16
Nodes (13): UIActions, @Cancel, @Click, enabled, @MiddleClick, @Navigate, @Point, @RightClick (+5 more)

### Community 110 - "Community 110"
Cohesion: 0.17
Nodes (8): Collider, GameObject, LifetimeScope, NetworkRunner, Rigidbody, Transform, PlayerEquipment, NetworkManagerInjected

### Community 111 - "Community 111"
Cohesion: 0.12
Nodes (11): InteractionViewModel, BagStoreHoldProgress, BagStoreTargetItemName, HasItemDetails, InteractionText, IsBagStoreHolding, IsVisible, TargetItemName (+3 more)

### Community 112 - "Community 112"
Cohesion: 0.14
Nodes (14): IReadOnlyList, Scene, Transform, ItemPickupValidationError, ConflictingDatabaseEntry, MissingDatabaseEntry, MissingIcon, MissingItemData (+6 more)

### Community 113 - "Community 113"
Cohesion: 0.18
Nodes (9): _32, IReadOnlyList, List, Rpc, PlayerMissionHandler, RevealedConditions, NetworkString, MissionComponentDTO (+1 more)

### Community 114 - "Community 114"
Cohesion: 0.20
Nodes (10): IContainerBuilder, IReadOnlyList, SessionInfo, IQuickJoinPolicy, QuickJoinPolicy, RoomPhase, InGame, LoadingGame (+2 more)

### Community 115 - "Community 115"
Cohesion: 0.19
Nodes (8): Bounds, CharacterController, MonoBehaviour, NetworkRunner, PlayerRef, UniTask, UniTaskVoid, Vector3

### Community 116 - "Community 116"
Cohesion: 0.26
Nodes (8): EmojiStageCapacityEntry, ItemId, StartingAmount, StaticWorldAmount, EmojiStageCapacityRules, Test, TestCase, EmojiStageCapacityRulesTests

### Community 117 - "Community 117"
Cohesion: 0.24
Nodes (3): HotbarItemPolicy, Test, HotbarItemPolicyTests

### Community 118 - "Community 118"
Cohesion: 0.15
Nodes (11): Collider, LayerMask, Vector3, DecalColliderExtensions, BoxCollider, GameObject, IEnumerator, SetUp (+3 more)

### Community 119 - "Community 119"
Cohesion: 0.24
Nodes (5): Button, Image, Sprite, TextMeshProUGUI, InventorySlotUI

### Community 120 - "Community 120"
Cohesion: 0.14
Nodes (15): List, SessionInfo, LobbyPanelType, CreateRoom, Loading, Main, RoomList, RoomWaiting (+7 more)

### Community 121 - "Community 121"
Cohesion: 0.14
Nodes (14): IReadOnlyList, MultiplayerInteractionAction, EndStage, Interact, Observe, StoreInBag, MultiplayerInteractionActor, Client (+6 more)

### Community 122 - "Community 122"
Cohesion: 0.21
Nodes (6): Dictionary, Entry, LabKeyIdentity, Test, TestCase, LabItemAssetBuilderTests

### Community 123 - "Community 123"
Cohesion: 0.12
Nodes (16): LabKeyIdentity, ExpectedItem, Availability, Collision, DataPath, Destructible, DropCount, Gravity (+8 more)

### Community 124 - "Community 124"
Cohesion: 0.24
Nodes (7): BindingFlags, GameObject, NetworkPrefabRef, SetUp, TearDown, Test, PlayerSpawnerCharacterPrefabTests

### Community 125 - "Community 125"
Cohesion: 0.16
Nodes (8): GW_Devpirot, Vector3, IDestructible, Transform, Vector3, IPickable, CanPick, IsPicked

### Community 126 - "Community 126"
Cohesion: 0.25
Nodes (8): HumanBodyBones, RuntimeAnimatorController, Animator, GameObject, MenuItem, Object, Transform, PlayerCharacterPrefabBuilder

### Community 127 - "Community 127"
Cohesion: 0.24
Nodes (4): EmojiFeedHistory, Count, EmojiCapacity, PlayerCapacity

### Community 128 - "Community 128"
Cohesion: 0.16
Nodes (10): NetworkConnectionStateModel, CurrentState, IsBusy, NetworkOperationStatus, Cancelled, Failed, Rejected, Success (+2 more)

### Community 129 - "Community 129"
Cohesion: 0.15
Nodes (9): MultiplayerTestRole, Client, Host, MultiplayerTestScenarioDTO, ExpectedPlayers, ResultPath, Role, SessionName (+1 more)

### Community 131 - "Community 131"
Cohesion: 0.14
Nodes (11): CancellationToken, GameMode, GameObject, NetworkRunner, UniTask, DevelopmentBootstrap, NetworkManagerInjected, UseScenePlayer (+3 more)

### Community 132 - "Community 132"
Cohesion: 0.16
Nodes (6): GlobalPhysicsManager, CurrentGravity, GlobalSpeedMultiplier, GravityScale, JumpHeight, Inject

### Community 133 - "Community 133"
Cohesion: 0.15
Nodes (8): Rpc, CancellationToken, NetworkArray, UniTask, InventoryViewModel, IsInitialized, Items, SelectedSlotIndex

### Community 134 - "Community 134"
Cohesion: 0.19
Nodes (10): Button, List, SessionInfo, Transform, RoomListPanelView, Action, Button, SessionInfo (+2 more)

### Community 135 - "Community 135"
Cohesion: 0.17
Nodes (8): Action, Button, GameObject, Inject, SessionInfo, TextMeshProUGUI, TMP_InputField, RoomPasswordPanelView

### Community 136 - "Community 136"
Cohesion: 0.23
Nodes (6): SerializeField, Component, GameObject, Image, Test, WaitingRoomPresentationTests

### Community 137 - "Community 137"
Cohesion: 0.23
Nodes (5): GameObject, SetUp, TearDown, Test, EscapeElevatorDoorControllerTests

### Community 138 - "Community 138"
Cohesion: 0.23
Nodes (9): GameObject, List, MonoBehaviour, Renderer, Rigidbody, Scene, Test, TestCase (+1 more)

### Community 139 - "Community 139"
Cohesion: 0.16
Nodes (13): GraphicsCardSlotMapping, IReadOnlyDictionary, IReadOnlyList, GraphicsCardSlotMapping, MaterialGroup, OriginalMaterialName, RendererPath, RendererSlot (+5 more)

### Community 140 - "Community 140"
Cohesion: 0.14
Nodes (11): NetworkId, BagStoragePlan, After, Before, FinalStageCurrency, FinalVolume, FinalWeight, PreviousStageCurrency (+3 more)

### Community 141 - "Community 141"
Cohesion: 0.20
Nodes (5): Camera, TMP_Text, Transform, Vector3, PlayerNameDisplay

### Community 142 - "Community 142"
Cohesion: 0.23
Nodes (5): Color, GameObject, Image, TextMeshProUGUI, PlayerWaitingCardView

### Community 143 - "Community 143"
Cohesion: 0.23
Nodes (8): AnimationClip, AnimatorController, AnimatorStateMachine, Motion, Action, Dictionary, MenuItem, PlayerAnimatorSystemFixer

### Community 144 - "Community 144"
Cohesion: 0.19
Nodes (6): GW_Devpirot.Editor.UI, Editor, InGameHUDViewEditor, LoadingPanelViewEditor, RoomWaitingPanelViewEditor, TitlePanelViewEditor

### Community 145 - "Community 145"
Cohesion: 0.21
Nodes (7): MenuCommand, IReadOnlyList, List, MenuItem, NetworkObject, SphereCollider, ItemPickupEditor

### Community 146 - "Community 146"
Cohesion: 0.19
Nodes (5): MonoBehaviour, TimedDestroy, ConnectionUI, EscapeElevatorDoorController, IsOpen

### Community 147 - "Community 147"
Cohesion: 0.38
Nodes (6): IReadOnlyList, MissionProgressLogic, ExpectedBehavior, TimeConstraintSeconds, Test, MissionProgressLogicTests

### Community 148 - "Community 148"
Cohesion: 0.17
Nodes (7): Inject, Rigidbody, NetworkObjectGravity, CurrentGravity, FixedGravityValue, GravityScale, UseFixedGravity

### Community 149 - "Community 149"
Cohesion: 0.23
Nodes (6): Image, Sprite, TMP_Text, EmojiFeedEntryView, Sprite, EmojiFeedEntryViewState

### Community 151 - "Community 151"
Cohesion: 0.22
Nodes (9): Color, FieldInfo, GameObject, Image, Sprite, TearDown, Test, Texture2D (+1 more)

### Community 152 - "Community 152"
Cohesion: 0.23
Nodes (9): GameObject, IEnumerator, IObjectResolver, NetworkRunner, NetworkSceneManagerDefault, UnitySetUp, UnityTearDown, UnityTest (+1 more)

### Community 153 - "Community 153"
Cohesion: 0.33
Nodes (5): AggregateException, OutputTransaction, Action, OutputTransaction, Snapshot

### Community 154 - "Community 154"
Cohesion: 0.24
Nodes (6): ContextMenu, IEnumerator, List, NetworkRunner, Transform, DecalAutoTester

### Community 155 - "Community 155"
Cohesion: 0.20
Nodes (6): GW_Devpirot.Systems.Audio.Tests, GameAudioCatalog, SetUp, TearDown, Test, GameAudioCatalogTests

### Community 156 - "Community 156"
Cohesion: 0.20
Nodes (5): HostMigrationToken, NetAddress, NetConnectFailedReason, ShutdownReason, UniTaskVoid

### Community 157 - "Community 157"
Cohesion: 0.18
Nodes (9): NetworkTransform, Animator, BindingFlags, CharacterController, GameObject, NetworkObject, TestCase, Transform (+1 more)

### Community 158 - "Community 158"
Cohesion: 0.23
Nodes (7): LabKeyKind, Card, Floppy, None, SmallKey, IReadOnlyList, RoundClueFormatter

### Community 159 - "Community 159"
Cohesion: 0.17
Nodes (11): MyButtons, Attack, Crouch, Drop, Interact, Jump, Kick, Sprint (+3 more)

### Community 160 - "Community 160"
Cohesion: 0.24
Nodes (7): BagStoreInputDecision, AllowStore, BlockInput, ReleaseRequired, BagStoreInputGate, Test, BagStoreInputGateTests

### Community 161 - "Community 161"
Cohesion: 0.30
Nodes (5): Vector2, PlayerCameraLogic, Test, TestCase, PlayerCameraLogicTests

### Community 162 - "Community 162"
Cohesion: 0.20
Nodes (8): RoomPasswordLogic, RoomPasswordValidationResult, Accepted, InputRequired, NotRequired, Rejected, TestCase, RoomPasswordLogicTests

### Community 163 - "Community 163"
Cohesion: 0.23
Nodes (6): Scene, SceneSetup, SetUp, TearDown, Test, GameSceneStandardDoorContractTests

### Community 164 - "Community 164"
Cohesion: 0.20
Nodes (8): CharacterController, GameObject, Image, NetworkSceneManagerDefault, RectTransform, Transform, UnitySetUp, Vector2

### Community 165 - "Community 165"
Cohesion: 0.23
Nodes (9): GameObject, IEnumerator, NetworkObject, NetworkRunner, NetworkSceneManagerDefault, UnitySetUp, UnityTearDown, UnityTest (+1 more)

### Community 167 - "Community 167"
Cohesion: 0.18
Nodes (5): Exception, Encoding, TestAtomicFileSystem, ReplaceException, ThrowPlatformNotSupportedOnReplace

### Community 168 - "Community 168"
Cohesion: 0.20
Nodes (10): ScriptableObject, AudioClip, IReadOnlyList, GameAudioCatalog, BagStore, EmojiAttach, Footstep, MainTheme (+2 more)

### Community 169 - "Community 169"
Cohesion: 0.24
Nodes (5): PlayerCharacterSelectionLogic, NetworkPrefabRef, Test, TestCase, PlayerCharacterSelectionLogicTests

### Community 170 - "Community 170"
Cohesion: 0.18
Nodes (11): LabKeyIdentity, CardBlue, CardRed, CardYellow, FloppyBlue, FloppyRed, FloppyYellow, None (+3 more)

### Community 171 - "Community 171"
Cohesion: 0.25
Nodes (6): GameObject, NetworkRunner, SetUp, TearDown, Test, RoomWaitingPanelViewModelTest

### Community 173 - "Community 173"
Cohesion: 0.20
Nodes (10): Sprite, Vector2, MinimapMapDefinition, DefaultZoom, IsValid, MapSprite, NorthRotation, WorldBounds (+2 more)

### Community 174 - "Community 174"
Cohesion: 0.35
Nodes (5): Collider, GameObject, Object, Test, EmojiProjectileReplicatedPresentationTests

### Community 175 - "Community 175"
Cohesion: 0.24
Nodes (7): Material, Mesh, MeshFilter, Renderer, SkinnedMeshRenderer, Texture2D, Texture

### Community 176 - "Community 176"
Cohesion: 0.24
Nodes (5): ArgumentNullException, ArgumentOutOfRangeException, ProtocolVersionEnvelope, Func, Func

### Community 177 - "Community 177"
Cohesion: 0.22
Nodes (4): AssetPostprocessor, MenuItem, ItemAssetPostprocessor, TestCase

### Community 178 - "Community 178"
Cohesion: 0.22
Nodes (7): NetworkObjectProviderDefault, Inject, IObjectResolver, MonoBehaviour, NetworkObject, NetworkRunner, VContainerNetworkObjectProvider

### Community 179 - "Community 179"
Cohesion: 0.27
Nodes (3): AudioSettingsDTO, Vector3, IGameAudioService

### Community 180 - "Community 180"
Cohesion: 0.38
Nodes (4): Button, MainMenuController, UIDocument, VisualTreeAsset

### Community 181 - "Community 181"
Cohesion: 0.20
Nodes (5): ItemPickup, LifetimeScope, Renderer, Rigidbody, TextAsset

### Community 182 - "Community 182"
Cohesion: 0.47
Nodes (3): Test, Tween, DoorTweenControllerProximityTests

### Community 183 - "Community 183"
Cohesion: 0.29
Nodes (6): Bounds, BoxCollider, Collider, GameObject, NetworkObject, Rigidbody

### Community 184 - "Community 184"
Cohesion: 0.29
Nodes (6): Collider, GameObject, Rigidbody, Sprite, Test, TemporaryHighValueLootContractTests

### Community 185 - "Community 185"
Cohesion: 0.22
Nodes (6): GW_Devpirot.Tests.UI, BindingFlags, Component, Image, Test, InteractionUISceneContractTests

### Community 186 - "Community 186"
Cohesion: 0.28
Nodes (6): LifetimeScope, MultiplayerTestAgent, LobbyLifetimeScope, IContainerBuilder, NetworkManager, RootLifetimeScope

### Community 187 - "Community 187"
Cohesion: 0.28
Nodes (5): NetworkBehaviour, GameObject, StageManager, CurrentZoneIndex, HasRemainingGate

### Community 189 - "Community 189"
Cohesion: 0.25
Nodes (6): EmojiAttachmentLifetimeResult, NextAttachmentCount, ShouldExplode, EmojiAttachmentLifetimeRules, TestCase, EmojiAttachmentLifetimeRulesTests

### Community 190 - "Community 190"
Cohesion: 0.28
Nodes (5): BagStoreHoldState, Cancelled, Committed, Holding, Idle

### Community 191 - "Community 191"
Cohesion: 0.22
Nodes (9): MultiplayerInteractionTestSummary, ChecksPassed, ChecksTotal, Error, FailureObject, FailureStep, IsSuccess, PositionError (+1 more)

### Community 192 - "Community 192"
Cohesion: 0.44
Nodes (3): IEnumerator, UnityTest, TitleSceneStabilityTest

### Community 193 - "Community 193"
Cohesion: 0.25
Nodes (6): Action, StageEndTransition, GameState, Ending, Playing, Waiting

### Community 196 - "Community 196"
Cohesion: 0.38
Nodes (4): IStartable, IObjectResolver, MonoBehaviour, GameSceneLifecycleHandler

### Community 197 - "Community 197"
Cohesion: 0.48
Nodes (3): IContainerBuilder, InteractionViewModel, GameLifetimeScope

### Community 198 - "Community 198"
Cohesion: 0.29
Nodes (5): IGravityObject, CurrentGravity, FixedGravityValue, GravityScale, UseFixedGravity

### Community 199 - "Community 199"
Cohesion: 0.29
Nodes (7): PlayerRoomState, Connected, ProfileReady, Ready, SceneLoaded, SceneLoading, Spawned

### Community 200 - "Community 200"
Cohesion: 0.29
Nodes (3): NetworkRunner, PlayerRef, IInteractable

### Community 202 - "Community 202"
Cohesion: 0.33
Nodes (5): CanvasGroup, IEnumerator, RectTransform, UnityTest, PresentationAnimationPlayModeTests

### Community 203 - "Community 203"
Cohesion: 0.33
Nodes (5): ExpectedSource, ExpectedSource, Guid, Id, Path

### Community 204 - "Community 204"
Cohesion: 0.33
Nodes (6): VaultKeyColor, Blue, Green, Purple, Red, Yellow

### Community 206 - "Community 206"
Cohesion: 0.40
Nodes (5): TestCharacterSelection, Automatic, Cat, DefaultMonkey, Dog

### Community 210 - "Community 210"
Cohesion: 0.67
Nodes (3): List, DropEntry, DropTableWrapper

### Community 211 - "Community 211"
Cohesion: 0.50
Nodes (4): MarkerIconKind, Exit, LocalPlayer, RemotePlayer

### Community 214 - "Community 214"
Cohesion: 0.67
Nodes (3): DoorType, Double, Single

## Knowledge Gaps
- **690 isolated node(s):** `asset`, `bindingMask`, `devices`, `controlSchemes`, `bindings` (+685 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 1474 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **22 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `NetworkManager` connect `Community 4` to `Community 128`, `Community 1`, `Community 0`, `Community 3`, `Community 131`, `Community 5`, `Community 133`, `Community 9`, `Community 13`, `Community 14`, `Community 146`, `Community 23`, `Community 152`, `Community 25`, `Community 26`, `Community 156`, `Community 28`, `Community 33`, `Community 164`, `Community 165`, `Community 171`, `Community 44`, `Community 45`, `Community 48`, `Community 53`, `Community 188`, `Community 61`, `Community 192`, `Community 65`, `Community 67`, `Community 197`, `Community 71`, `Community 81`, `Community 89`, `Community 90`, `Community 91`, `Community 95`, `Community 96`, `Community 104`, `Community 110`?**
  _High betweenness centrality (0.242) - this node is a cross-community bridge._
- **Why does `ItemPickup` connect `Community 5` to `Community 0`, `Community 130`, `Community 3`, `Community 4`, `Community 2`, `Community 7`, `Community 8`, `Community 140`, `Community 145`, `Community 21`, `Community 150`, `Community 22`, `Community 24`, `Community 31`, `Community 36`, `Community 172`, `Community 52`, `Community 54`, `Community 55`, `Community 183`, `Community 184`, `Community 187`, `Community 200`, `Community 78`, `Community 82`, `Community 86`, `Community 103`, `Community 104`, `Community 108`, `Community 110`, `Community 112`?**
  _High betweenness centrality (0.126) - this node is a cross-community bridge._
- **Why does `GameManager` connect `Community 3` to `Community 0`, `Community 2`, `Community 4`, `Community 7`, `Community 8`, `Community 137`, `Community 10`, `Community 140`, `Community 13`, `Community 14`, `Community 146`, `Community 26`, `Community 28`, `Community 31`, `Community 35`, `Community 163`, `Community 47`, `Community 52`, `Community 187`, `Community 193`, `Community 197`, `Community 70`, `Community 73`, `Community 204`, `Community 81`, `Community 88`, `Community 90`, `Community 103`, `Community 104`?**
  _High betweenness centrality (0.082) - this node is a cross-community bridge._
- **What connects `asset`, `bindingMask`, `devices` to the rest of the system?**
  _690 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Community 0` be split into smaller, more focused modules?**
  _Cohesion score 0.04675846242111302 - nodes in this community are weakly interconnected._
- **Should `Community 1` be split into smaller, more focused modules?**
  _Cohesion score 0.060655737704918035 - nodes in this community are weakly interconnected._
- **Should `Community 2` be split into smaller, more focused modules?**
  _Cohesion score 0.08757062146892655 - nodes in this community are weakly interconnected._