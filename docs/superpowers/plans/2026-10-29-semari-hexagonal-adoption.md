# Semari Hexagonal 채택 — 1단계(로비 최소 수직 기능) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**상태: 사용자 전체 승인(A1~A9, A9=대안 루트 `Assets/_Game/Semari/`) 후 1단계 구현됨 — 보고: [`docs/implementation/semari-lobby-implementation.md`](../../implementation/semari-lobby-implementation.md). 아래 `Assets/_Game/Scripts/Semari/`·`Assets/_Game/Tests/Semari/EditMode/`·`Assets/_Game/Prefabs/Semari/`·`Assets/_Game/Scenes/Semari/` 표기는 각각 `Assets/_Game/Semari/Scripts/`·`Tests/EditMode/`·`Prefabs/`·`Scenes/`로 치환해 읽는다. 코드 예시는 참고이며 최종 구현은 보고서의 차이 목록을 따른다.** 설계 권위 문서는 [`docs/architecture/semari-hexagonal.md`](../../architecture/semari-hexagonal.md). 이 계획은 그 설계의 **1단계만** 다룬다.

**Goal:** `Semari_Lobby` 씬에서 방 코드를 입력해 호스트로 방을 만들거나 클라이언트로 참가하고 나갈 수 있으며, 현재 `SessionPhase`와 참가 인원이 화면에 표시된다 — Core → Adapters(Fusion) → Presentation(MVVM) → Composition(VContainer) 네 영역을 모두 실제로 통과하는 최소 기능.

**Architecture:** Hexagonal Clean. `Semari.Core`(Domain + UseCase + Port, 엔진 참조 없음) ← `Semari.Adapters`(Fusion 세션 어댑터) / `Semari.Presentation`(View + ViewModel, Fusion 미참조) ← `Semari.Composition`(LifetimeScope). 상태·중복 진입 게이트는 Core `SessionCoordinator`, Runner 수명·지연 완료 정리는 `FusionSessionAdapter`.

**Tech Stack:** Unity 6000.3.26f1, Photon Fusion 2.0.12(`Fusion.Unity`), UniTask, VContainer 1.17.0, UGUI + TextMeshPro, Input System(EventSystem 모듈만), NUnit EditMode.

## Global Constraints

- 사용자 확정: Windows + macOS, Photon, UniTask, VContainer, Clean Hexagonal + MVVM. 그 외(Host Mode, D-B 등)는 §승인 항목에서 승인받는다.
- 역할 배정(사용자 배정): 계획자 Claude Fable, 구현자 Claude Opus(구현 파일 생성·수정 전담), 독립 정적 리뷰 Codex 코디네이터. 계획자는 구현 파일을 직접 수정하지 않는다.
- 허용 파일은 §파일 목록뿐. 옛 씬·프리팹·애니메이션·`Assets/Scripts/`·`ProjectSettings/**`·`Packages/**`·프로필 conf·삭제된 730건 복원 **금지**.
- 검증: **컴파일 확인만 필수**(§컴파일 방법). EditMode 테스트 실행·린트·빌드·PlayMode·2인 접속 런타임 검증은 사용자가 요청할 때만 실행하며 기본 `not_run`. 테스트 **작성**은 필수.
- **커밋·브랜치·워크트리 생성 금지**(사용자 요청 시만).
- 코딩 규칙: 클래스·메서드 XML 헤더(`[기능]`, `[작성자]: 윤승종`), private 필드 `m_`, 인터페이스 `I`, UI 콜백 `func_`, bool `is/has/can`, `#region` 한글, `Debug.Log` 한글 + `[ClassName]` 접두, `async void` 금지(`UniTaskVoid`), Update 루프 할당 금지. Unity Object는 `?.`/`??` 금지(명시 null 비교).
- Karpathy: 단일 사용 추상화 금지(Port 밖), 요청 범위만, 가정은 문서에 명시.
- Editor identity(계획 작성 시점 확인): 실행 루트 `normal_checkout`, 물리 경로 `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, `ProjectVersion.txt` `6000.3.26f1`, Pipeline 인스턴스 port `7802` pid `35589` exact match, `editor status` = `ready`, `compiling=false`. 구현 착수 시 재확인.

---

## 파일 목록 (생성·수정 허용 전체)

| 구분 | 경로 | 책임 |
|---|---|---|
| 생성 | `Assets/_Game/Scripts/Semari/Core/Semari.Core.asmdef` | Core 어셈블리 |
| 생성 | `Assets/_Game/Scripts/Semari/Core/Domain/SessionPhase.cs` | 4상태 enum |
| 생성 | `Assets/_Game/Scripts/Semari/Core/Domain/RoomState.cs` | 세션 DTO |
| 생성 | `Assets/_Game/Scripts/Semari/Core/Ports/ISessionPort.cs` | Port + `SessionResult` |
| 생성 | `Assets/_Game/Scripts/Semari/Core/UseCases/SessionCoordinator.cs` | 상태·진입 게이트 |
| 생성 | `Assets/_Game/Scripts/Semari/Core/UseCases/SessionOperationResult.cs` | UseCase 결과 enum |
| 생성 | `Assets/_Game/Scripts/Semari/Core/UseCases/CreateRoomUseCase.cs` | 호스트 생성 |
| 생성 | `Assets/_Game/Scripts/Semari/Core/UseCases/JoinRoomUseCase.cs` | 코드 참가 |
| 생성 | `Assets/_Game/Scripts/Semari/Core/UseCases/LeaveSessionUseCase.cs` | 나가기 |
| 생성 | `Assets/_Game/Scripts/Semari/Adapters/Semari.Adapters.asmdef` | Adapters 어셈블리 |
| 생성 | `Assets/_Game/Scripts/Semari/Adapters/Network/SemariRunnerCallbacks.cs` | `INetworkRunnerCallbacks` |
| 생성 | `Assets/_Game/Scripts/Semari/Adapters/Network/FusionSessionAdapter.cs` | `ISessionPort` 구현 |
| 생성 | `Assets/_Game/Scripts/Semari/Presentation/Semari.Presentation.asmdef` | Presentation 어셈블리 |
| 생성 | `Assets/_Game/Scripts/Semari/Presentation/Lobby/LobbyViewModel.cs` | 순수 C# VM |
| 생성 | `Assets/_Game/Scripts/Semari/Presentation/Lobby/LobbyView.cs` | MonoBehaviour View |
| 생성 | `Assets/_Game/Scripts/Semari/Composition/Semari.Composition.asmdef` | Composition 어셈블리 |
| 생성 | `Assets/_Game/Scripts/Semari/Composition/SemariRootLifetimeScope.cs` | Root 등록 |
| 생성 | `Assets/_Game/Scripts/Semari/Composition/SemariLobbyLifetimeScope.cs` | Lobby 등록 |
| 생성 | `Assets/_Game/Tests/Semari/EditMode/Semari.Tests.EditMode.asmdef` | 테스트 어셈블리 |
| 생성 | `Assets/_Game/Tests/Semari/EditMode/FakeSessionPort.cs` | Port 수제 더블 |
| 생성 | `Assets/_Game/Tests/Semari/EditMode/SessionCoordinatorTests.cs` | 게이트 테스트 |
| 생성 | `Assets/_Game/Tests/Semari/EditMode/SessionUseCaseTests.cs` | UseCase 테스트 |
| 생성 | `Assets/_Game/Prefabs/Semari/SemariRootLifetimeScope.prefab` | Root 프리팹 (Editor 생성) |
| 생성 | `Assets/_Game/Scenes/Semari/Semari_Lobby.unity` | 로비 씬 (Editor 생성) |
| 생성 | `AgentScripts/BuildSemariLobbyScene.cs` | 씬·프리팹 생성 Editor 자동화 (Assets 밖, `unity command script run`) |
| **수정** | `Assets/_Game/Data/VContainerSettings.asset` | `RootLifetimeScope` 참조를 새 프리팹으로 (승인 A4) |
| 위 파일의 `.meta` | Unity 임포트가 생성 | — |

**상위 폴더 `.meta` 재생성 영향 (승인 A9):** `git status`에서 `Assets/_Game/Scripts.meta`는 삭제(`D`) 상태이고 디스크에 없다(`Assets/_Game/Tests.meta`는 존재). 기본 경로 `Assets/_Game/Scripts/Semari/`를 임포트하면 Unity가 `Assets/_Game/Scripts.meta`를 **새 GUID로 재생성**한다. 이는 옛 스크립트 730건 복원이 아니라 폴더 메타 1건 신규 생성이며, git에는 "삭제 후 다른 내용으로 재추가"로 보인다(옛 GUID `63290a77…`과 다름). 옛 씬·프리팹이 옛 폴더 GUID를 참조하지 않으므로 기능 영향은 없다. 이 영향을 피하려면 **대안 루트 `Assets/_Game/Semari/`**(`Scripts/`·`Tests/EditMode/`·`Prefabs/`·`Scenes/` 하위)를 쓰면 삭제 경로와 전혀 겹치지 않는다. 승인 A9에서 택일하며, 대안 선택 시 이 문서의 `Assets/_Game/Scripts/Semari/` → `Assets/_Game/Semari/Scripts/`, `Assets/_Game/Tests/Semari/EditMode/` → `Assets/_Game/Semari/Tests/EditMode/` 치환 외 내용 변경은 없다(asmdef 이름·참조 불변).

씬·프리팹·`.asset` 변경은 **Editor 의존 작업**이므로 Task 6 착수 전 identity 게이트를 통과한다. Task 1–5는 `.cs`·`.asmdef` 생성(파일 생성이라 "Editor 비의존 변경" 정의에는 해당하지 않음)이며 컴파일 확인은 상주 Editor `script recompile`로 한다.

## 실행 순서와 컴파일 방법

순서: Task 1 → 2 → 3 (Core + 테스트) → 4 (Adapters) → 5 (Presentation) → 6 (Composition + 씬) → 7 (최종 컴파일·인계). Task 4와 5는 서로 독립이라 병렬 파견 가능(둘 다 Task 3 완료 후).

컴파일(매 Task 말미, 필수):

```bash
P=/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot
unity command editor status --project-path "$P" --format json      # status=ready, compiling=false, projectPath exact match
unity command script recompile --project-path "$P" --format json
unity command script recompile_status --project-path "$P" --format json   # completed | up_to_date 까지 폴링
unity command console status --project-path "$P" --format json     # groundTruth.compilationFailed == false
unity command console get --project-path "$P" --format json --level error --tail 50   # 새 CS 오류 0건
```

통과 기준: `compilationFailed=false`이고 `console get`의 error 항목 중 `Assets/_Game/Scripts/Semari/**`·`Assets/_Game/Tests/Semari/**`·`AgentScripts/**` 경로 오류 0건. 기존 베이스라인 오류(계획 시점 `consoleErrors: 21`, 옛 자산 Missing Script 등)는 새 실패와 구분해 기록한다. 상주 Editor가 `ready`가 아니면 `-batchmode -nographics -quit -projectPath "$P" -logFile <경로>`로 대체하고, 둘 다 불가면 `not_run`.

---

### Task 1: asmdef 5개

**Files:**
- Create: `Assets/_Game/Scripts/Semari/Core/Semari.Core.asmdef`
- Create: `Assets/_Game/Scripts/Semari/Adapters/Semari.Adapters.asmdef`
- Create: `Assets/_Game/Scripts/Semari/Presentation/Semari.Presentation.asmdef`
- Create: `Assets/_Game/Scripts/Semari/Composition/Semari.Composition.asmdef`
- Create: `Assets/_Game/Tests/Semari/EditMode/Semari.Tests.EditMode.asmdef`

**Interfaces:** Produces 어셈블리 이름 `Semari.Core`, `Semari.Adapters`, `Semari.Presentation`, `Semari.Composition`, `Semari.Tests.EditMode`. 이후 모든 Task의 `namespace`는 `Semari.Core.Domain` / `Semari.Core.Ports` / `Semari.Core.UseCases` / `Semari.Adapters.Network` / `Semari.Presentation.Lobby` / `Semari.Composition` / `Semari.Tests.EditMode`.

- [ ] **Step 1: Core asmdef 작성**

```json
{
  "name": "Semari.Core",
  "rootNamespace": "Semari.Core",
  "references": ["UniTask"],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": false,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": true
}
```

- [ ] **Step 2: Adapters asmdef 작성**

```json
{
  "name": "Semari.Adapters",
  "rootNamespace": "Semari.Adapters",
  "references": ["Semari.Core", "UniTask", "Fusion.Unity", "VContainer"],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": false,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

- [ ] **Step 3: Presentation asmdef 작성 (Fusion·Adapters 참조 없음 — D-B)**

```json
{
  "name": "Semari.Presentation",
  "rootNamespace": "Semari.Presentation",
  "references": ["Semari.Core", "UniTask", "VContainer", "UnityEngine.UI", "Unity.TextMeshPro"],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": false,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

- [ ] **Step 4: Composition asmdef 작성**

```json
{
  "name": "Semari.Composition",
  "rootNamespace": "Semari.Composition",
  "references": ["Semari.Core", "Semari.Adapters", "Semari.Presentation", "UniTask", "VContainer"],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": false,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

- [ ] **Step 5: EditMode 테스트 asmdef 작성**

```json
{
  "name": "Semari.Tests.EditMode",
  "rootNamespace": "Semari.Tests.EditMode",
  "references": ["Semari.Core", "UniTask", "UnityEngine.TestRunner", "UnityEditor.TestRunner"],
  "includePlatforms": ["Editor"],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": true,
  "precompiledReferences": ["nunit.framework.dll"],
  "autoReferenced": false,
  "defineConstraints": ["UNITY_INCLUDE_TESTS"],
  "versionDefines": [],
  "noEngineReferences": false
}
```

- [ ] **Step 6: 컴파일 확인** (§컴파일 방법). 빈 어셈블리 5개가 오류 없이 임포트되고 `.meta`가 생성되는지 확인. `Semari.Presentation`이 `Fusion.Unity`를 참조하지 않는지 파일로 재확인.

---

### Task 2: Core — Domain, Port, SessionCoordinator (TDD)

**Files:**
- Create: `Assets/_Game/Scripts/Semari/Core/Domain/SessionPhase.cs`
- Create: `Assets/_Game/Scripts/Semari/Core/Domain/RoomState.cs`
- Create: `Assets/_Game/Scripts/Semari/Core/Ports/ISessionPort.cs`
- Create: `Assets/_Game/Scripts/Semari/Core/UseCases/SessionCoordinator.cs`
- Test: `Assets/_Game/Tests/Semari/EditMode/SessionCoordinatorTests.cs`

**Interfaces (Produces):**
- `enum SessionPhase { Offline, Connecting, InRoom, InLevel }`
- `readonly struct RoomState(string roomCode, int playerCount, int maxPlayers, bool isHost)`
- `enum SessionResult { Success, Failed, Cancelled }`
- `interface ISessionPort { UniTask<SessionResult> StartHostAsync(string, CancellationToken); UniTask<SessionResult> StartClientAsync(string, CancellationToken); UniTask ShutdownAsync(); event Action<RoomState> RoomChanged; event Action SessionEnded; }`
- `sealed class SessionCoordinator { SessionPhase Phase; bool IsTransitioning; event Action<SessionPhase> PhaseChanged; bool TryBeginConnect(); void CompleteConnect(bool isSuccess); bool TryBeginLeave(); void CompleteLeave(); void ForceOffline(); }`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
using NUnit.Framework;
using Semari.Core.Domain;
using Semari.Core.UseCases;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: SessionCoordinator의 상태 전이와 중복 진입 게이트를 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SessionCoordinatorTests
    {
        /// <summary>
        /// [기능]: Offline에서 TryBeginConnect는 true를 반환하고 Connecting·전환 중 상태가 된다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBeginConnect_FromOffline_EntersConnecting()
        {
            SessionCoordinator coordinator = new SessionCoordinator();

            bool isAccepted = coordinator.TryBeginConnect();

            Assert.IsTrue(isAccepted);
            Assert.AreEqual(SessionPhase.Connecting, coordinator.Phase);
            Assert.IsTrue(coordinator.IsTransitioning);
        }

        /// <summary>
        /// [기능]: 전환 중에는 두 번째 TryBeginConnect가 거절된다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBeginConnect_WhileTransitioning_IsRejected()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();

            bool isAccepted = coordinator.TryBeginConnect();

            Assert.IsFalse(isAccepted);
        }

        /// <summary>
        /// [기능]: CompleteConnect(true)는 InRoom, CompleteConnect(false)는 Offline으로 돌아가며 PhaseChanged를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CompleteConnect_SuccessEntersInRoom_FailureReturnsOffline()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            SessionPhase lastPhase = SessionPhase.Offline;
            coordinator.PhaseChanged += phase => lastPhase = phase;

            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
            Assert.AreEqual(SessionPhase.InRoom, lastPhase);
            Assert.IsFalse(coordinator.IsTransitioning);

            coordinator.TryBeginLeave();
            coordinator.CompleteLeave();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(false);
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.AreEqual(SessionPhase.Offline, lastPhase);
        }

        /// <summary>
        /// [기능]: Offline에서는 TryBeginLeave가 거절되고 InRoom에서는 수락된다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBeginLeave_OnlyWhenNotOffline()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            Assert.IsFalse(coordinator.TryBeginLeave());

            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);

            Assert.IsTrue(coordinator.TryBeginLeave());
            Assert.IsTrue(coordinator.IsTransitioning);
        }

        /// <summary>
        /// [기능]: ForceOffline은 어떤 상태에서도 Offline·비전환으로 되돌리며 이미 Offline이면 이벤트를 내지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ForceOffline_ResetsFromAnyState_NoEventWhenAlreadyOffline()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            int eventCount = 0;
            coordinator.PhaseChanged += _ => eventCount++;

            coordinator.ForceOffline();
            Assert.AreEqual(0, eventCount);

            coordinator.TryBeginConnect();
            coordinator.ForceOffline();

            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);
            Assert.AreEqual(2, eventCount);
        }
    }
}
```

- [ ] **Step 2: (컴파일하지 않음)** 미정의 타입의 CS0246을 RED로 대체하지 않는다. RED 실행은 사용자 미요청이라 `not_run`이며, 컴파일은 Step 5까지 관련 코드가 모두 정의된 뒤 논리적 변경 묶음 단위로 1회 수행한다.

- [ ] **Step 3: Domain 작성**

```csharp
namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 세션 생명주기 4상태. 전이 규칙은 SessionCoordinator가 소유한다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum SessionPhase
    {
        Offline,
        Connecting,
        InRoom,
        InLevel
    }
}
```

```csharp
namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 세션(방)의 현재 상태 스냅샷. Fusion 타입 없이 UI까지 전달되는 DTO.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct RoomState
    {
        #region 프로퍼티 (Properties)
        public string RoomCode { get; }
        public int PlayerCount { get; }
        public int MaxPlayers { get; }
        public bool IsHost { get; }
        #endregion

        /// <summary>
        /// [기능]: 모든 필드를 지정해 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public RoomState(string roomCode, int playerCount, int maxPlayers, bool isHost)
        {
            RoomCode = roomCode;
            PlayerCount = playerCount;
            MaxPlayers = maxPlayers;
            IsHost = isHost;
        }
    }
}
```

- [ ] **Step 4: Port 작성**

```csharp
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;

namespace Semari.Core.Ports
{
    /// <summary>
    /// [기능]: Port 호출의 외부 결과. 취소는 호출자 대기 취소를 뜻하며 원작업 중단을 보장하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum SessionResult
    {
        Success,
        Failed,
        Cancelled
    }

    /// <summary>
    /// [기능]: 네트워크 세션 외부 경계. Adapters가 구현하며 시그니처에 엔진·Fusion 타입을 두지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface ISessionPort
    {
        UniTask<SessionResult> StartHostAsync(string roomCode, CancellationToken cancellationToken);
        UniTask<SessionResult> StartClientAsync(string roomCode, CancellationToken cancellationToken);
        UniTask ShutdownAsync();
        event Action<RoomState> RoomChanged;
        event Action SessionEnded;
    }
}
```

- [ ] **Step 5: SessionCoordinator 작성**

```csharp
using System;
using Semari.Core.Domain;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: SessionPhase 전이와 중복 진입 게이트를 소유한다. 취소 토큰이 아니라 이 게이트가 중복 Start/Leave를 막는다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SessionCoordinator
    {
        #region 프로퍼티 (Properties)
        public SessionPhase Phase { get; private set; } = SessionPhase.Offline;
        public bool IsTransitioning { get; private set; }
        #endregion

        #region 이벤트 (Events)
        public event Action<SessionPhase> PhaseChanged;
        #endregion

        #region 게이트 (Gates)
        /// <summary>
        /// [기능]: Offline이고 전환 중이 아닐 때만 Connecting으로 진입한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryBeginConnect()
        {
            if (Phase != SessionPhase.Offline || IsTransitioning)
            {
                return false;
            }
            IsTransitioning = true;
            SetPhase(SessionPhase.Connecting);
            return true;
        }

        /// <summary>
        /// [기능]: 접속 결과를 반영한다. 성공이면 InRoom, 실패·취소면 Offline.
        /// [작성자]: 윤승종
        /// </summary>
        public void CompleteConnect(bool isSuccess)
        {
            IsTransitioning = false;
            SetPhase(isSuccess ? SessionPhase.InRoom : SessionPhase.Offline);
        }

        /// <summary>
        /// [기능]: Offline이 아니고 전환 중이 아닐 때만 나가기를 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryBeginLeave()
        {
            if (Phase == SessionPhase.Offline || IsTransitioning)
            {
                return false;
            }
            IsTransitioning = true;
            return true;
        }

        /// <summary>
        /// [기능]: 나가기 완료를 반영해 Offline으로 돌아간다.
        /// [작성자]: 윤승종
        /// </summary>
        public void CompleteLeave()
        {
            IsTransitioning = false;
            SetPhase(SessionPhase.Offline);
        }

        /// <summary>
        /// [기능]: 외부(호스트 이탈·연결 끊김)로 세션이 끝났을 때 상태를 Offline으로 강제한다. 멱등.
        /// [작성자]: 윤승종
        /// </summary>
        public void ForceOffline()
        {
            IsTransitioning = false;
            SetPhase(SessionPhase.Offline);
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 값이 바뀔 때만 Phase를 갱신하고 PhaseChanged를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void SetPhase(SessionPhase next)
        {
            if (Phase == next)
            {
                return;
            }
            Phase = next;
            PhaseChanged?.Invoke(next);
        }
        #endregion
    }
}
```

- [ ] **Step 6: 컴파일 확인** → 오류 0. EditMode 테스트 실행은 사용자 요청 시만(상주 Editor `unity command test run` — 모드·필터 옵션명은 계획 시점 미확인 `unknown`, 실행 전 `unity command --query "test run" --detail full`로 확인 — 또는 배치 `unity test --mode EditMode --output <xml>`), 기본 `not_run`.

---

### Task 3: Core — UseCase 3개 (TDD, FakeSessionPort)

**Files:**
- Create: `Assets/_Game/Scripts/Semari/Core/UseCases/SessionOperationResult.cs`
- Create: `Assets/_Game/Scripts/Semari/Core/UseCases/CreateRoomUseCase.cs`
- Create: `Assets/_Game/Scripts/Semari/Core/UseCases/JoinRoomUseCase.cs`
- Create: `Assets/_Game/Scripts/Semari/Core/UseCases/LeaveSessionUseCase.cs`
- Test: `Assets/_Game/Tests/Semari/EditMode/FakeSessionPort.cs`, `Assets/_Game/Tests/Semari/EditMode/SessionUseCaseTests.cs`

**Interfaces:**
- Consumes: Task 2의 `SessionCoordinator`, `ISessionPort`, `SessionResult`.
- Produces: `enum SessionOperationResult { Success, Failed, Cancelled, Rejected }`; `CreateRoomUseCase(SessionCoordinator, ISessionPort).ExecuteAsync(string roomCode, CancellationToken) : UniTask<SessionOperationResult>`; `JoinRoomUseCase` 동일 시그니처; `LeaveSessionUseCase(SessionCoordinator, ISessionPort).ExecuteAsync() : UniTask<SessionOperationResult>`.

- [ ] **Step 1: Fake Port 작성**

```csharp
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: ISessionPort 수제 더블. 다음 결과를 미리 지정하고 호출 횟수를 기록한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class FakeSessionPort : ISessionPort
    {
        #region 테스트 제어 (Test Controls)
        public SessionResult NextResult = SessionResult.Success;
        public UniTaskCompletionSource<SessionResult> PendingStart;
        public int HostStartCount;
        public int ClientStartCount;
        public int ShutdownCount;
        #endregion

        public event Action<RoomState> RoomChanged;
        public event Action SessionEnded;

        /// <summary>
        /// [기능]: 호스트 시작 호출을 기록하고 지정된 결과(또는 PendingStart)를 돌려준다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionResult> StartHostAsync(string roomCode, CancellationToken cancellationToken)
        {
            HostStartCount++;
            return PendingStart != null ? PendingStart.Task : UniTask.FromResult(NextResult);
        }

        /// <summary>
        /// [기능]: 클라이언트 시작 호출을 기록하고 지정된 결과를 돌려준다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionResult> StartClientAsync(string roomCode, CancellationToken cancellationToken)
        {
            ClientStartCount++;
            return PendingStart != null ? PendingStart.Task : UniTask.FromResult(NextResult);
        }

        /// <summary>
        /// [기능]: 종료 호출을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask ShutdownAsync()
        {
            ShutdownCount++;
            return UniTask.CompletedTask;
        }

        /// <summary>
        /// [기능]: 테스트에서 RoomChanged를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RaiseRoomChanged(RoomState state) => RoomChanged?.Invoke(state);

        /// <summary>
        /// [기능]: 테스트에서 SessionEnded를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RaiseSessionEnded() => SessionEnded?.Invoke();
    }
}
```

- [ ] **Step 2: 실패하는 테스트 작성**

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: 세션 UseCase 3개가 게이트·Port·상태 반영을 올바른 순서로 수행하는지 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SessionUseCaseTests
    {
        /// <summary>
        /// [기능]: 성공 경로 — 호스트 Port가 1회 호출되고 InRoom이 된다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CreateRoom_Success_CallsHostPortOnce_EntersInRoom()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            FakeSessionPort port = new FakeSessionPort();
            CreateRoomUseCase useCase = new CreateRoomUseCase(coordinator, port);

            SessionOperationResult result = useCase.ExecuteAsync("ABC123", CancellationToken.None).GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Success, result);
            Assert.AreEqual(1, port.HostStartCount);
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
        }

        /// <summary>
        /// [기능]: 접속 진행 중 두 번째 요청은 Port를 호출하지 않고 Rejected를 돌려준다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void JoinRoom_WhileConnecting_IsRejectedWithoutPortCall()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            FakeSessionPort port = new FakeSessionPort { PendingStart = new UniTaskCompletionSource<SessionResult>() };
            JoinRoomUseCase useCase = new JoinRoomUseCase(coordinator, port);

            UniTask<SessionOperationResult> first = useCase.ExecuteAsync("ABC123", CancellationToken.None);
            SessionOperationResult second = useCase.ExecuteAsync("ABC123", CancellationToken.None).GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Rejected, second);
            Assert.AreEqual(1, port.ClientStartCount);

            port.PendingStart.TrySetResult(SessionResult.Success);
            Assert.AreEqual(SessionOperationResult.Success, first.GetAwaiter().GetResult());
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
        }

        /// <summary>
        /// [기능]: Port가 Failed·Cancelled를 돌려주면 Offline으로 복귀하고 결과를 그대로 매핑한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CreateRoom_FailedOrCancelled_ReturnsOffline()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            FakeSessionPort port = new FakeSessionPort { NextResult = SessionResult.Cancelled };
            CreateRoomUseCase useCase = new CreateRoomUseCase(coordinator, port);

            SessionOperationResult result = useCase.ExecuteAsync("ABC123", CancellationToken.None).GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Cancelled, result);
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);
        }

        /// <summary>
        /// [기능]: InRoom에서 나가기는 Shutdown을 1회 호출하고 Offline이 되며, Offline에서는 Rejected다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void LeaveSession_InRoom_ShutsDown_OfflineIsRejected()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            FakeSessionPort port = new FakeSessionPort();
            LeaveSessionUseCase useCase = new LeaveSessionUseCase(coordinator, port);

            Assert.AreEqual(SessionOperationResult.Rejected, useCase.ExecuteAsync().GetAwaiter().GetResult());

            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);
            SessionOperationResult result = useCase.ExecuteAsync().GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Success, result);
            Assert.AreEqual(1, port.ShutdownCount);
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
        }
    }
}
```

- [ ] **Step 3: (컴파일하지 않음)** Task 2 Step 2와 같은 이유. RED는 `not_run`, 컴파일은 Step 5에서 묶음 단위 1회.

- [ ] **Step 4: 결과 enum과 UseCase 작성**

```csharp
namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: UseCase 실행 결과. Rejected는 게이트 거절(Port 미호출)을 뜻한다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum SessionOperationResult
    {
        Success,
        Failed,
        Cancelled,
        Rejected
    }
}
```

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Ports;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: 호스트로 방을 만든다. 게이트 통과 → Port 호출 → 상태 반영 순서를 지킨다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class CreateRoomUseCase
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ISessionPort m_sessionPort;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받는다.
        /// [작성자]: 윤승종
        /// </summary>
        public CreateRoomUseCase(SessionCoordinator coordinator, ISessionPort sessionPort)
        {
            m_coordinator = coordinator;
            m_sessionPort = sessionPort;
        }

        /// <summary>
        /// [기능]: 방 코드로 호스트 세션을 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask<SessionOperationResult> ExecuteAsync(string roomCode, CancellationToken cancellationToken)
        {
            if (!m_coordinator.TryBeginConnect())
            {
                return SessionOperationResult.Rejected;
            }
            SessionResult result = await m_sessionPort.StartHostAsync(roomCode, cancellationToken);
            m_coordinator.CompleteConnect(result == SessionResult.Success);
            return SessionResultMapper.ToOperationResult(result);
        }
    }

    /// <summary>
    /// [기능]: Port 결과를 UseCase 결과로 매핑한다 (Create/Join 공용).
    /// [작성자]: 윤승종
    /// </summary>
    internal static class SessionResultMapper
    {
        /// <summary>
        /// [기능]: SessionResult → SessionOperationResult 1:1 매핑.
        /// [작성자]: 윤승종
        /// </summary>
        public static SessionOperationResult ToOperationResult(SessionResult result)
        {
            switch (result)
            {
                case SessionResult.Success: return SessionOperationResult.Success;
                case SessionResult.Cancelled: return SessionOperationResult.Cancelled;
                default: return SessionOperationResult.Failed;
            }
        }
    }
}
```

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Ports;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: 방 코드로 클라이언트 참가한다. CreateRoomUseCase와 같은 게이트를 지난다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class JoinRoomUseCase
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ISessionPort m_sessionPort;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받는다.
        /// [작성자]: 윤승종
        /// </summary>
        public JoinRoomUseCase(SessionCoordinator coordinator, ISessionPort sessionPort)
        {
            m_coordinator = coordinator;
            m_sessionPort = sessionPort;
        }

        /// <summary>
        /// [기능]: 방 코드로 클라이언트 세션을 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask<SessionOperationResult> ExecuteAsync(string roomCode, CancellationToken cancellationToken)
        {
            if (!m_coordinator.TryBeginConnect())
            {
                return SessionOperationResult.Rejected;
            }
            SessionResult result = await m_sessionPort.StartClientAsync(roomCode, cancellationToken);
            m_coordinator.CompleteConnect(result == SessionResult.Success);
            return SessionResultMapper.ToOperationResult(result);
        }
    }
}
```

```csharp
using Cysharp.Threading.Tasks;
using Semari.Core.Ports;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: 현재 세션을 떠난다. Offline이거나 전환 중이면 거절한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LeaveSessionUseCase
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ISessionPort m_sessionPort;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받는다.
        /// [작성자]: 윤승종
        /// </summary>
        public LeaveSessionUseCase(SessionCoordinator coordinator, ISessionPort sessionPort)
        {
            m_coordinator = coordinator;
            m_sessionPort = sessionPort;
        }

        /// <summary>
        /// [기능]: Port Shutdown 후 Offline으로 돌아간다. 취소 토큰을 받지 않는다 — 나가기는 중단하지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask<SessionOperationResult> ExecuteAsync()
        {
            if (!m_coordinator.TryBeginLeave())
            {
                return SessionOperationResult.Rejected;
            }
            await m_sessionPort.ShutdownAsync();
            m_coordinator.CompleteLeave();
            return SessionOperationResult.Success;
        }
    }
}
```

- [ ] **Step 5: 컴파일 확인** → 오류 0. 테스트 실행은 `not_run`(요청 시).

---

### Task 4: Adapters — FusionSessionAdapter (`ISessionPort` 구현)

**Files:**
- Create: `Assets/_Game/Scripts/Semari/Adapters/Network/SemariRunnerCallbacks.cs`
- Create: `Assets/_Game/Scripts/Semari/Adapters/Network/FusionSessionAdapter.cs`

**Interfaces:**
- Consumes: `ISessionPort`, `SessionResult`, `RoomState` (Task 2). Fusion 2.0.12: `NetworkRunner.StartGame(StartGameArgs) : Task<StartGameResult>`, `StartGameArgs { GameMode, SessionName, PlayerCount, SceneManager, ObjectProvider }`, `NetworkRunner.Shutdown()`, `AddCallbacks`, `ActivePlayers`, `IsServer`, `INetworkRunnerCallbacks`.
- Produces: `sealed class FusionSessionAdapter : ISessionPort, IDisposable` (public 생성자 무인자). Composition이 `Lifetime.Singleton`으로 등록.

**가정(승인 시 확인):** Photon AppId는 `Assets/ThirdParty/Photon/Fusion/Resources/PhotonAppSettings.asset`에 이미 설정되어 있음(파일 확인, 값은 기록하지 않음). `NetworkProjectConfig.fusion` 기본값 사용. 토폴로지 Host Mode(승인 A3).

- [ ] **Step 1: 콜백 클래스 작성**

`INetworkRunnerCallbacks`의 멤버 전체를 구현해야 한다. 아래는 2.0.12 설치본 기준 목록이며(참고: `Assets/Photon/PhotonVoice/Code/Fusion/FusionVoiceClient.cs` 구현부), 컴파일러가 누락을 알려주면 빈 본문으로 추가한다.

```csharp
using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace Semari.Adapters.Network
{
    /// <summary>
    /// [기능]: Fusion Runner 콜백을 받아 Adapter에 두 가지 신호(플레이어 수 변화, 종료)만 전달한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SemariRunnerCallbacks : INetworkRunnerCallbacks
    {
        #region 내부 필드 (Private Fields)
        private readonly Action m_onPlayersChanged;
        private readonly Action<ShutdownReason> m_onShutdown;
        #endregion

        /// <summary>
        /// [기능]: 전달 대상 콜백을 받는다.
        /// [작성자]: 윤승종
        /// </summary>
        public SemariRunnerCallbacks(Action onPlayersChanged, Action<ShutdownReason> onShutdown)
        {
            m_onPlayersChanged = onPlayersChanged;
            m_onShutdown = onShutdown;
        }

        #region 네트워크 콜백 (Network Callbacks)
        /// <summary>[기능]: 플레이어 접속 → 인원 재집계. [작성자]: 윤승종</summary>
        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            Debug.Log($"[SemariRunnerCallbacks] 플레이어가 접속했습니다: {player}");
            m_onPlayersChanged();
        }

        /// <summary>[기능]: 플레이어 이탈 → 인원 재집계. [작성자]: 윤승종</summary>
        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            Debug.Log($"[SemariRunnerCallbacks] 플레이어가 나갔습니다: {player}");
            m_onPlayersChanged();
        }

        /// <summary>[기능]: Runner 종료 → Adapter에 통지. [작성자]: 윤승종</summary>
        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            Debug.Log($"[SemariRunnerCallbacks] Runner가 종료되었습니다: {shutdownReason}");
            m_onShutdown(shutdownReason);
        }

        /// <summary>[기능]: 서버 연결 끊김 → Fusion이 이어서 OnShutdown을 호출하므로 로그만. [작성자]: 윤승종</summary>
        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
            Debug.Log($"[SemariRunnerCallbacks] 서버와 연결이 끊어졌습니다: {reason}");
        }

        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnInput(NetworkRunner runner, NetworkInput input) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnConnectedToServer(NetworkRunner runner) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnSceneLoadDone(NetworkRunner runner) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnSceneLoadStart(NetworkRunner runner) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
        /// <summary>[기능]: 1단계 미사용 콜백(빈 구현). [작성자]: 윤승종</summary>
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        #endregion
    }
}
```

- [ ] **Step 2: Adapter 작성**

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Fusion;
using Semari.Core.Domain;
using Semari.Core.Ports;
using UnityEngine;

namespace Semari.Adapters.Network
{
    /// <summary>
    /// [기능]: ISessionPort의 Photon Fusion 구현. Runner 생성·시작·종료와 Task→UniTask 변환은 이 클래스 한 곳에서만 일어난다.
    ///         중복 진입 게이트는 Core SessionCoordinator가 담당하고, 여기서는 Runner 수명과 취소 뒤 지연 완료 정리만 책임진다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class FusionSessionAdapter : ISessionPort, IDisposable
    {
        #region 상수 (Constants)
        private const int MaxPlayers = 3;
        private const string RunnerObjectName = "SemariNetworkRunner";
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly CancellationTokenSource m_lifetimeCts = new CancellationTokenSource();
        private NetworkRunner m_runner;
        private string m_roomCode = string.Empty;
        private bool m_isDisposed;
        #endregion

        #region 이벤트 (Events)
        public event Action<RoomState> RoomChanged;
        public event Action SessionEnded;
        #endregion

        #region Port 구현 (Port Implementation)
        /// <summary>
        /// [기능]: 호스트로 세션을 시작한다. 토폴로지 Host Mode는 승인 항목 A3.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionResult> StartHostAsync(string roomCode, CancellationToken cancellationToken)
        {
            return StartAsync(GameMode.Host, roomCode, cancellationToken);
        }

        /// <summary>
        /// [기능]: 클라이언트로 세션에 참가한다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionResult> StartClientAsync(string roomCode, CancellationToken cancellationToken)
        {
            return StartAsync(GameMode.Client, roomCode, cancellationToken);
        }

        /// <summary>
        /// [기능]: 살아 있는 Runner를 종료한다. Runner가 없으면 즉시 반환. Runner.Shutdown이 GameObject를 파괴한다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask ShutdownAsync()
        {
            NetworkRunner runner = m_runner;
            m_runner = null;
            if (runner == null)
            {
                return;
            }
            await runner.Shutdown().AsUniTask();
        }
        #endregion

        #region 수명 (Lifetime)
        /// <summary>
        /// [기능]: Root 스코프 파괴 시 VContainer가 호출. 자기 CTS를 취소·해제하고 살아 있는 Runner를 종료한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }
            m_isDisposed = true;
            m_lifetimeCts.Cancel();
            m_lifetimeCts.Dispose();
            ShutdownAsync().Forget();
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: Runner를 만들고 StartGame을 UniTask로 대기한다. 취소는 대기만 끊으며 원작업은 CleanupLateStartAsync가 정리한다.
        /// [작성자]: 윤승종
        /// </summary>
        private async UniTask<SessionResult> StartAsync(GameMode mode, string roomCode, CancellationToken cancellationToken)
        {
            if (m_isDisposed || m_runner != null)
            {
                Debug.LogWarning("[FusionSessionAdapter] 이미 Runner가 존재하거나 해제된 상태라 시작을 거부합니다.");
                return SessionResult.Failed;
            }

            m_roomCode = roomCode;
            m_runner = CreateRunner();
            Task<StartGameResult> startTask = m_runner.StartGame(new StartGameArgs
            {
                GameMode = mode,
                SessionName = roomCode,
                PlayerCount = MaxPlayers,
                SceneManager = m_runner.GetComponent<NetworkSceneManagerDefault>(),
            });

            StartGameResult result;
            try
            {
                using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, m_lifetimeCts.Token))
                {
                    result = await startTask.AsUniTask().AttachExternalCancellation(linked.Token);
                }
            }
            catch (OperationCanceledException)
            {
                Debug.Log("[FusionSessionAdapter] 세션 시작 대기가 취소되었습니다. 원작업 완료 후 정리합니다.");
                CleanupLateStartAsync(startTask).Forget();
                return SessionResult.Cancelled;
            }

            if (!result.Ok)
            {
                Debug.LogWarning($"[FusionSessionAdapter] 세션 시작 실패: {result.ShutdownReason}");
                await ShutdownAsync();
                return SessionResult.Failed;
            }

            Debug.Log($"[FusionSessionAdapter] 세션 시작 성공: 모드={mode}, 방 코드={roomCode}");
            PublishRoomState();
            return SessionResult.Success;
        }

        /// <summary>
        /// [기능]: Runner GameObject를 생성하고 씬 매니저·콜백을 붙인다. 씬 전환을 견디도록 DontDestroyOnLoad.
        /// [작성자]: 윤승종
        /// </summary>
        private NetworkRunner CreateRunner()
        {
            GameObject runnerObject = new GameObject(RunnerObjectName);
            UnityEngine.Object.DontDestroyOnLoad(runnerObject);
            NetworkRunner runner = runnerObject.AddComponent<NetworkRunner>();
            runnerObject.AddComponent<NetworkSceneManagerDefault>();
            runner.AddCallbacks(new SemariRunnerCallbacks(PublishRoomState, HandleRunnerShutdown));
            return runner;
        }

        /// <summary>
        /// [기능]: 취소 뒤 늦게 끝난 StartGame을 관찰해, 성공했다면 Runner를 종료한다 (대기 취소 ≠ 원작업 중단).
        /// [작성자]: 윤승종
        /// </summary>
        private async UniTaskVoid CleanupLateStartAsync(Task<StartGameResult> startTask)
        {
            try
            {
                await startTask.AsUniTask();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[FusionSessionAdapter] 지연 완료된 StartGame이 예외로 끝났습니다: {exception.Message}");
            }
            await ShutdownAsync();
        }

        /// <summary>
        /// [기능]: ActivePlayers를 세어 RoomState DTO를 발행한다 (LINQ 없음).
        /// [작성자]: 윤승종
        /// </summary>
        private void PublishRoomState()
        {
            NetworkRunner runner = m_runner;
            if (runner == null)
            {
                return;
            }
            int playerCount = 0;
            foreach (PlayerRef _ in runner.ActivePlayers)
            {
                playerCount++;
            }
            RoomChanged?.Invoke(new RoomState(m_roomCode, playerCount, MaxPlayers, runner.IsServer));
        }

        /// <summary>
        /// [기능]: Fusion OnShutdown → 참조를 끊고 SessionEnded를 발행한다. 자발적 Shutdown과 외부 종료 모두 이 경로를 지난다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleRunnerShutdown(ShutdownReason reason)
        {
            m_runner = null;
            SessionEnded?.Invoke();
        }
        #endregion
    }
}
```

- [ ] **Step 3: 컴파일 확인** → 오류 0. `INetworkRunnerCallbacks` 멤버 누락(CS0535)이 나오면 그 멤버를 빈 본문으로 추가한다. (`StartGameResult`의 확인된 멤버는 `Ok`·`ShutdownReason`뿐이라 로그에 그 둘만 쓴다.)

---

### Task 5: Presentation — LobbyViewModel + LobbyView (Fusion 미참조)

**Files:**
- Create: `Assets/_Game/Scripts/Semari/Presentation/Lobby/LobbyViewModel.cs`
- Create: `Assets/_Game/Scripts/Semari/Presentation/Lobby/LobbyView.cs`

**Interfaces:**
- Consumes: `SessionCoordinator`, `ISessionPort`, `CreateRoomUseCase`, `JoinRoomUseCase`, `LeaveSessionUseCase`, `SessionOperationResult`, `RoomState`, `SessionPhase` (Task 2–3).
- Produces: `sealed class LobbyViewModel : IDisposable { event Action<string> StatusTextChanged; event Action<bool> CanConnectChanged; event Action<bool> CanLeaveChanged; UniTask CreateRoomAsync(string, CancellationToken); UniTask JoinRoomAsync(string, CancellationToken); UniTask LeaveAsync(); void PublishCurrent(); }`; `sealed class LobbyView : MonoBehaviour` with `[Inject] void Construct(LobbyViewModel)`.

- [ ] **Step 1: ViewModel 작성**

```csharp
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;

namespace Semari.Presentation.Lobby
{
    /// <summary>
    /// [기능]: 로비 화면 상태. UseCase와 Port 이벤트만 보며 Fusion 타입을 알지 못한다 (Semari.Presentation asmdef가 Fusion을 참조하지 않음).
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LobbyViewModel : IDisposable
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ISessionPort m_sessionPort;
        private readonly CreateRoomUseCase m_createRoom;
        private readonly JoinRoomUseCase m_joinRoom;
        private readonly LeaveSessionUseCase m_leaveSession;
        private RoomState m_lastRoom;
        private string m_lastError = string.Empty;
        #endregion

        #region 이벤트 (Events)
        public event Action<string> StatusTextChanged;
        public event Action<bool> CanConnectChanged;
        public event Action<bool> CanLeaveChanged;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받고 Port·Coordinator 이벤트를 구독한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LobbyViewModel(SessionCoordinator coordinator, ISessionPort sessionPort,
            CreateRoomUseCase createRoom, JoinRoomUseCase joinRoom, LeaveSessionUseCase leaveSession)
        {
            m_coordinator = coordinator;
            m_sessionPort = sessionPort;
            m_createRoom = createRoom;
            m_joinRoom = joinRoom;
            m_leaveSession = leaveSession;
            m_coordinator.PhaseChanged += HandlePhaseChanged;
            m_sessionPort.RoomChanged += HandleRoomChanged;
            m_sessionPort.SessionEnded += HandleSessionEnded;
        }

        #region 명령 (Commands)
        /// <summary>
        /// [기능]: 호스트로 방을 만든다. 결과는 상태 문자열로만 알린다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask CreateRoomAsync(string roomCode, CancellationToken cancellationToken)
        {
            SessionOperationResult result = await m_createRoom.ExecuteAsync(NormalizeCode(roomCode), cancellationToken);
            RecordResult(result);
        }

        /// <summary>
        /// [기능]: 방 코드로 참가한다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask JoinRoomAsync(string roomCode, CancellationToken cancellationToken)
        {
            SessionOperationResult result = await m_joinRoom.ExecuteAsync(NormalizeCode(roomCode), cancellationToken);
            RecordResult(result);
        }

        /// <summary>
        /// [기능]: 세션을 떠난다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask LeaveAsync()
        {
            SessionOperationResult result = await m_leaveSession.ExecuteAsync();
            RecordResult(result);
        }

        /// <summary>
        /// [기능]: View가 활성화될 때 현재 상태를 한 번 밀어 준다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PublishCurrent()
        {
            Publish();
        }
        #endregion

        #region 수명 (Lifetime)
        /// <summary>
        /// [기능]: Lobby 스코프 파괴 시 구독을 해제한다 (Root 수명 객체가 Scoped VM을 붙들지 않도록).
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            m_coordinator.PhaseChanged -= HandlePhaseChanged;
            m_sessionPort.RoomChanged -= HandleRoomChanged;
            m_sessionPort.SessionEnded -= HandleSessionEnded;
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>[기능]: 코드 공백 제거·대문자화. [작성자]: 윤승종</summary>
        private static string NormalizeCode(string roomCode)
        {
            return (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        }

        /// <summary>[기능]: 실패·거절 결과를 오류 문자열로 남긴다. [작성자]: 윤승종</summary>
        private void RecordResult(SessionOperationResult result)
        {
            m_lastError = result == SessionOperationResult.Success ? string.Empty : result.ToString();
            Publish();
        }

        /// <summary>[기능]: Phase 변화 → 갱신. [작성자]: 윤승종</summary>
        private void HandlePhaseChanged(SessionPhase phase)
        {
            Publish();
        }

        /// <summary>[기능]: 인원 변화 → 갱신. [작성자]: 윤승종</summary>
        private void HandleRoomChanged(RoomState state)
        {
            m_lastRoom = state;
            Publish();
        }

        /// <summary>[기능]: 외부 종료 → Coordinator를 Offline으로 강제. [작성자]: 윤승종</summary>
        private void HandleSessionEnded()
        {
            m_coordinator.ForceOffline();
        }

        /// <summary>[기능]: 상태 문자열과 버튼 가능 여부를 발행한다. [작성자]: 윤승종</summary>
        private void Publish()
        {
            SessionPhase phase = m_coordinator.Phase;
            bool isBusy = m_coordinator.IsTransitioning;
            string text = phase == SessionPhase.InRoom
                ? $"{phase} {m_lastRoom.RoomCode} {m_lastRoom.PlayerCount}/{m_lastRoom.MaxPlayers}{(m_lastRoom.IsHost ? " (호스트)" : string.Empty)}"
                : phase.ToString();
            if (m_lastError.Length > 0)
            {
                text += $" — {m_lastError}";
            }
            StatusTextChanged?.Invoke(text);
            CanConnectChanged?.Invoke(phase == SessionPhase.Offline && !isBusy);
            CanLeaveChanged?.Invoke(phase != SessionPhase.Offline && !isBusy);
        }
        #endregion
    }
}
```

- [ ] **Step 2: View 작성**

```csharp
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Semari.Presentation.Lobby
{
    /// <summary>
    /// [기능]: 로비 UI. 입력·표시·수명만 담당하고 모든 판단은 LobbyViewModel에 위임한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LobbyView : MonoBehaviour
    {
        #region 직렬화 필드 (Serialized Fields)
        [SerializeField] private TMP_InputField m_roomCodeInput;
        [SerializeField] private Button m_createButton;
        [SerializeField] private Button m_joinButton;
        [SerializeField] private Button m_leaveButton;
        [SerializeField] private TMP_Text m_statusText;
        #endregion

        #region 내부 필드 (Private Fields)
        private LobbyViewModel m_viewModel;
        #endregion

        /// <summary>
        /// [기능]: VContainer 주입 지점.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(LobbyViewModel viewModel)
        {
            m_viewModel = viewModel;
        }

        #region Unity 수명주기 (Unity Lifecycle)
        /// <summary>[기능]: 리스너·구독 등록 후 현재 상태를 요청한다. [작성자]: 윤승종</summary>
        private void OnEnable()
        {
            if (m_viewModel == null)
            {
                Debug.LogError("[LobbyView] LobbyViewModel이 주입되지 않았습니다. SemariLobbyLifetimeScope 아래에 배치되었는지 확인하세요.");
                return;
            }
            m_createButton.onClick.AddListener(func_OnCreateClicked);
            m_joinButton.onClick.AddListener(func_OnJoinClicked);
            m_leaveButton.onClick.AddListener(func_OnLeaveClicked);
            m_viewModel.StatusTextChanged += HandleStatusText;
            m_viewModel.CanConnectChanged += HandleCanConnect;
            m_viewModel.CanLeaveChanged += HandleCanLeave;
            m_viewModel.PublishCurrent();
        }

        /// <summary>[기능]: 리스너·구독 해제. [작성자]: 윤승종</summary>
        private void OnDisable()
        {
            if (m_viewModel == null)
            {
                return;
            }
            m_createButton.onClick.RemoveListener(func_OnCreateClicked);
            m_joinButton.onClick.RemoveListener(func_OnJoinClicked);
            m_leaveButton.onClick.RemoveListener(func_OnLeaveClicked);
            m_viewModel.StatusTextChanged -= HandleStatusText;
            m_viewModel.CanConnectChanged -= HandleCanConnect;
            m_viewModel.CanLeaveChanged -= HandleCanLeave;
        }
        #endregion

        #region UI 콜백 (UI Callbacks)
        /// <summary>[기능]: 방 만들기 버튼. [작성자]: 윤승종</summary>
        private void func_OnCreateClicked()
        {
            m_viewModel.CreateRoomAsync(m_roomCodeInput.text, destroyCancellationToken).Forget();
        }

        /// <summary>[기능]: 참가 버튼. [작성자]: 윤승종</summary>
        private void func_OnJoinClicked()
        {
            m_viewModel.JoinRoomAsync(m_roomCodeInput.text, destroyCancellationToken).Forget();
        }

        /// <summary>[기능]: 나가기 버튼. [작성자]: 윤승종</summary>
        private void func_OnLeaveClicked()
        {
            m_viewModel.LeaveAsync().Forget();
        }
        #endregion

        #region 표시 (Presentation)
        /// <summary>[기능]: 상태 문자열 반영. [작성자]: 윤승종</summary>
        private void HandleStatusText(string text)
        {
            m_statusText.text = text;
        }

        /// <summary>[기능]: 만들기·참가 버튼 활성. [작성자]: 윤승종</summary>
        private void HandleCanConnect(bool canConnect)
        {
            m_createButton.interactable = canConnect;
            m_joinButton.interactable = canConnect;
            m_roomCodeInput.interactable = canConnect;
        }

        /// <summary>[기능]: 나가기 버튼 활성. [작성자]: 윤승종</summary>
        private void HandleCanLeave(bool canLeave)
        {
            m_leaveButton.interactable = canLeave;
        }
        #endregion
    }
}
```

- [ ] **Step 3: 컴파일 확인** → 오류 0. `Semari.Presentation`에서 `using Fusion;`이 컴파일되지 **않는** 것이 설계대로다(검증: 임시로 추가해 CS0246 확인 후 제거해도 되고, asmdef 파일 확인만으로도 충분).

---

### Task 6: Composition — Root/Lobby 스코프, 프리팹, 씬 (Editor 의존)

**Files:**
- Create: `Assets/_Game/Scripts/Semari/Composition/SemariRootLifetimeScope.cs`
- Create: `Assets/_Game/Scripts/Semari/Composition/SemariLobbyLifetimeScope.cs`
- Create: `AgentScripts/BuildSemariLobbyScene.cs`
- Create (Editor 스크립트가 생성): `Assets/_Game/Prefabs/Semari/SemariRootLifetimeScope.prefab`, `Assets/_Game/Scenes/Semari/Semari_Lobby.unity`
- Modify (Editor 스크립트가 수정): `Assets/_Game/Data/VContainerSettings.asset` → `RootLifetimeScope` = 새 프리팹

**Interfaces:** Consumes Task 2–5 전부. Produces 실행 가능한 `Semari_Lobby.unity`.

착수 전 identity 게이트: `unity status --format json`에서 `project` exact match 후보 1개 → `unity command editor status` `ready`·`compiling=false`·`6000.3.26f1`. 실패 시 백그라운드 경로(`unity run "$P" --command script run -- …`), 그것도 불가하면 이 Task만 `not_run: editor_unavailable`로 보고.

- [ ] **Step 1: Root 스코프 작성**

```csharp
using Semari.Adapters.Network;
using Semari.Core.Ports;
using Semari.Core.UseCases;
using VContainer;
using VContainer.Unity;

namespace Semari.Composition
{
    /// <summary>
    /// [기능]: 앱 수명 Composition Root. Port 바인딩과 세션 UseCase만 등록한다. 씬 Scoped 타입을 여기 등록하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SemariRootLifetimeScope : LifetimeScope
    {
        /// <summary>
        /// [기능]: 기능별 등록 메서드를 호출한다.
        /// [작성자]: 윤승종
        /// </summary>
        protected override void Configure(IContainerBuilder builder)
        {
            ConfigurePorts(builder);
            ConfigureSessionUseCases(builder);
        }

        #region 등록 (Registrations)
        /// <summary>[기능]: Port → Adapter 바인딩 (유일한 구체 구현 인지 지점). [작성자]: 윤승종</summary>
        private static void ConfigurePorts(IContainerBuilder builder)
        {
            builder.Register<FusionSessionAdapter>(Lifetime.Singleton).As<ISessionPort>();
        }

        /// <summary>[기능]: 앱 수명 세션 규칙과 UseCase. Level Port를 받는 UseCase는 여기 두지 않는다. [작성자]: 윤승종</summary>
        private static void ConfigureSessionUseCases(IContainerBuilder builder)
        {
            builder.Register<SessionCoordinator>(Lifetime.Singleton);
            builder.Register<CreateRoomUseCase>(Lifetime.Singleton);
            builder.Register<JoinRoomUseCase>(Lifetime.Singleton);
            builder.Register<LeaveSessionUseCase>(Lifetime.Singleton);
        }
        #endregion
    }
}
```

- [ ] **Step 2: Lobby 스코프 작성**

```csharp
using Semari.Presentation.Lobby;
using VContainer;
using VContainer.Unity;

namespace Semari.Composition
{
    /// <summary>
    /// [기능]: 로비 씬 스코프. ViewModel은 Scoped, View는 RegisterComponentInHierarchy (SerializeField 등록 금지).
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SemariLobbyLifetimeScope : LifetimeScope
    {
        /// <summary>
        /// [기능]: 로비 ViewModel·View를 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<LobbyViewModel>(Lifetime.Scoped);
            builder.RegisterComponentInHierarchy<LobbyView>();
        }
    }
}
```

- [ ] **Step 3: 컴파일 확인** → 오류 0 (여기까지가 코드 전체).

- [ ] **Step 4: 씬·프리팹 생성 Editor 스크립트 작성** (`AgentScripts/`는 Assets 밖이라 asmdef 불필요, `unity command script run`으로 실행)

```csharp
using System.IO;
using Semari.Composition;
using Semari.Presentation.Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer.Unity;

/// <summary>
/// [기능]: Semari 1단계 로비 씬·Root 프리팹을 생성하고 VContainerSettings를 새 Root 프리팹으로 연결한다. 옛 자산은 건드리지 않는다.
/// [작성자]: 윤승종
/// </summary>
public static class BuildSemariLobbyScene
{
    private const string PrefabPath = "Assets/_Game/Prefabs/Semari/SemariRootLifetimeScope.prefab";
    private const string ScenePath = "Assets/_Game/Scenes/Semari/Semari_Lobby.unity";
    private const string SettingsPath = "Assets/_Game/Data/VContainerSettings.asset";

    /// <summary>
    /// [기능]: 진입점. 순서: Root 프리팹 → VContainerSettings 연결 → 씬 → 저장.
    /// [작성자]: 윤승종
    /// </summary>
    public static void Run()
    {
        Directory.CreateDirectory("Assets/_Game/Prefabs/Semari");
        Directory.CreateDirectory("Assets/_Game/Scenes/Semari");

        GameObject rootPrefab = CreateRootPrefab();
        LinkVContainerSettings(rootPrefab);
        CreateLobbyScene();
        AssetDatabase.SaveAssets();
        Debug.Log("[BuildSemariLobbyScene] 로비 씬·Root 프리팹 생성 완료");
    }

    /// <summary>[기능]: SemariRootLifetimeScope 프리팹 생성. [작성자]: 윤승종</summary>
    private static GameObject CreateRootPrefab()
    {
        GameObject temp = new GameObject("SemariRootLifetimeScope");
        temp.AddComponent<SemariRootLifetimeScope>();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath);
        Object.DestroyImmediate(temp);
        return prefab;
    }

    /// <summary>[기능]: VContainerSettings.RootLifetimeScope를 새 프리팹으로 교체 (승인 A4). [작성자]: 윤승종</summary>
    private static void LinkVContainerSettings(GameObject rootPrefab)
    {
        VContainerSettings settings = AssetDatabase.LoadAssetAtPath<VContainerSettings>(SettingsPath);
        if (settings == null)
        {
            Debug.LogError("[BuildSemariLobbyScene] VContainerSettings.asset을 찾지 못했습니다.");
            return;
        }
        settings.RootLifetimeScope = rootPrefab.GetComponent<LifetimeScope>();
        EditorUtility.SetDirty(settings);
    }

    /// <summary>[기능]: 로비 씬 — EventSystem(InputSystem 모듈), Canvas, Lobby 스코프 아래 LobbyView. [작성자]: 윤승종</summary>
    private static void CreateLobbyScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        GameObject eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<InputSystemUIInputModule>();

        GameObject scopeObject = new GameObject("SemariLobbyLifetimeScope");
        scopeObject.AddComponent<SemariLobbyLifetimeScope>();

        GameObject canvasObject = new GameObject("LobbyCanvas");
        canvasObject.transform.SetParent(scopeObject.transform);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasObject.AddComponent<CanvasScaler>();
        canvasObject.AddComponent<GraphicRaycaster>();
        LobbyView view = canvasObject.AddComponent<LobbyView>();

        TMP_InputField input = CreateInput(canvasObject.transform, new Vector2(0, 120));
        Button create = CreateButton(canvasObject.transform, "방 만들기", new Vector2(-160, 40));
        Button join = CreateButton(canvasObject.transform, "참가", new Vector2(0, 40));
        Button leave = CreateButton(canvasObject.transform, "나가기", new Vector2(160, 40));
        TMP_Text status = CreateText(canvasObject.transform, "Offline", new Vector2(0, -60), 28);

        SerializedObject so = new SerializedObject(view);
        so.FindProperty("m_roomCodeInput").objectReferenceValue = input;
        so.FindProperty("m_createButton").objectReferenceValue = create;
        so.FindProperty("m_joinButton").objectReferenceValue = join;
        so.FindProperty("m_leaveButton").objectReferenceValue = leave;
        so.FindProperty("m_statusText").objectReferenceValue = status;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ScenePath);
    }

    /// <summary>[기능]: 텍스트 생성 헬퍼. [작성자]: 윤승종</summary>
    private static TMP_Text CreateText(Transform parent, string text, Vector2 anchoredPosition, float fontSize)
    {
        GameObject go = new GameObject("Text_" + text);
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        RectTransform rect = tmp.rectTransform;
        rect.sizeDelta = new Vector2(600, 50);
        rect.anchoredPosition = anchoredPosition;
        return tmp;
    }

    /// <summary>[기능]: 버튼 생성 헬퍼. [작성자]: 윤승종</summary>
    private static Button CreateButton(Transform parent, string label, Vector2 anchoredPosition)
    {
        GameObject go = new GameObject("Button_" + label);
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.color = new Color(0.85f, 0.85f, 0.85f);
        Button button = go.AddComponent<Button>();
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(140, 44);
        rect.anchoredPosition = anchoredPosition;
        TMP_Text text = CreateText(go.transform, label, Vector2.zero, 22);
        text.color = Color.black;
        text.rectTransform.sizeDelta = rect.sizeDelta;
        return button;
    }

    /// <summary>[기능]: 방 코드 입력 필드 생성 헬퍼. [작성자]: 윤승종</summary>
    private static TMP_InputField CreateInput(Transform parent, Vector2 anchoredPosition)
    {
        GameObject go = new GameObject("Input_RoomCode");
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.color = Color.white;
        TMP_InputField field = go.AddComponent<TMP_InputField>();
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(300, 44);
        rect.anchoredPosition = anchoredPosition;
        TMP_Text text = CreateText(go.transform, string.Empty, Vector2.zero, 22);
        text.color = Color.black;
        text.rectTransform.sizeDelta = rect.sizeDelta;
        field.textComponent = text;
        field.characterLimit = 6;
        field.text = "SEMARI";
        return field;
    }
}
```

- [ ] **Step 5: Editor 스크립트 실행**

```bash
unity command script run --project-path "$P" --format json \
  --file AgentScripts/BuildSemariLobbyScene.cs --entry BuildSemariLobbyScene.Run \
  --references Semari.Composition,Semari.Presentation,VContainer,Unity.TextMeshPro,UnityEngine.UI,Unity.InputSystem
```

(`script run`의 매개변수 이름 `--file, --entry, --args, --mode, --references, --defines, --pdb, --timeout, --dry_run`은 계획 시점 `unity command --query "script run" --detail full`로 확인. `--references`의 값 형식과 Semari 어셈블리 자동 해석 여부는 **`unknown`** — 먼저 `--references` 없이 `--dry_run`을 실행하고 실패하면 지정한다. `--entry` 값 형식(`Type.Method`)도 실행 시 확인.) 결과: 프리팹·씬 파일과 `.meta` 생성, `VContainerSettings.asset` diff가 `RootLifetimeScope` guid 1줄만인지 `git diff Assets/_Game/Data/VContainerSettings.asset`으로 확인.

- [ ] **Step 6: 컴파일 확인** → 오류 0. Console에 `[BuildSemariLobbyScene] 로비 씬·Root 프리팹 생성 완료` 로그 확인.

---

### Task 7: 최종 컴파일·정적 리뷰·인계

- [ ] **Step 1: 전체 컴파일 확인** (§컴파일 방법) 결과를 명령 전문·종료코드·`compilationFailed`·새 오류 0건으로 기록.
- [ ] **Step 2: 의존 방향 재확인** — 5개 asmdef의 `references`를 파일로 재확인하고 §파일 목록 밖 변경이 없는지 `git status --porcelain`으로 대조(예상 변경: 신규 파일 + `.meta` + `VContainerSettings.asset` 1건).
- [ ] **Step 3: 독립 정적 리뷰(Codex 코디네이터)** — 요구 일치(§수용 조건), Singleton이 Scoped를 생성자로 받지 않는지, Presentation에 `Fusion` using이 없는지, `async void` 0건, Unity Object `?.` 0건, XML 헤더 전부.
- [ ] **Step 4: 인계 메모 작성** — Inspector 연결 필요 항목 없음(스크립트가 직렬화 필드를 채움), 새 직렬화 필드 5개(`LobbyView`), 이벤트 구독 위치(`LobbyViewModel` 생성자/Dispose, `LobbyView` OnEnable/OnDisable), `not_run` 목록.

---

## 수용 조건

| # | 조건 | 확인 방법 | 기본 상태 |
|---|---|---|---|
| AC1 | 5개 asmdef가 §2.1 참조 그대로이며 `Semari.Presentation`·`Semari.Core`·`Semari.Tests.EditMode`에 `Fusion.*` 참조 없음 | 파일 확인 | 필수 |
| AC2 | 프로젝트 컴파일 오류 중 `Semari/**`·`AgentScripts/**` 경로 0건, `compilationFailed=false` | §컴파일 방법 | **필수** |
| AC3 | EditMode 테스트 9개(`SessionCoordinatorTests` 5 + `SessionUseCaseTests` 4) 작성 완료 | 파일 확인 | 필수 (작성) |
| AC4 | 위 테스트 전부 통과 | `unity command test run … --mode EditMode` | `not_run` (요청 시) |
| AC5 | `Semari_Lobby` 씬 Play → "Offline" 표시, 방 만들기 → "InRoom SEMARI 1/3 (호스트)" | Editor Play | `not_run` (요청 시) |
| AC6 | 두 번째 인스턴스(Multiplayer Play Mode 또는 별도 checkout)에서 같은 코드로 참가 → 양쪽 "2/3", 나가기 → 호스트 "1/3", 클라이언트 "Offline" | 2인 런타임 | `not_run` (요청 시) |
| AC7 | 변경 파일이 §파일 목록 안에만 있고 옛 자산·`ProjectSettings`·`Packages`·conf 미변경 | `git status` | 필수 |
| AC8 | 하네스 린트 | `bash .agents/scripts/lint/check-harness.sh --project-root .` | `not_run` (요청 시) |

## 범위 외 (이 계획에서 하지 않음)

동물 선택·Ready·3명 시작·레벨 로드, `SemariLevelLifetimeScope`·`SemariNetworkObjectProvider`·`ILevelStatePort`, 동물·상자·물리·Physics Addon, 역할 게이트·클리어 규칙, 이모지·패스워드, Photon Voice, Host Migration, 옛 씬·프리팹·애니메이션 수정·삭제, 삭제된 730건 복원, `Packages`(`uwindowcapture` 제거 포함)·`ProjectSettings`(Build Settings 씬 목록 포함)·프로필 conf 변경, Player Build, 커밋·브랜치·워크트리.

## 승인 항목 (사용자 답변 필요)

| ID | 항목 | 권장 |
|---|---|---|
| A1 | 이 계획 전체(파일 목록·실행 순서·수용 조건·범위 외) | 승인 |
| A2 | D-B: `Semari.Presentation` 별도 asmdef (ViewModel의 Fusion 참조 금지를 컴파일로 강제) | **분리(기본안)** |
| A3 | Fusion 토폴로지 Host Mode. 1단계 코드에서 드러나는 것은 초기 접속 `GameMode.Host`/`Client` enum뿐이지만, Shared↔Host 전환은 권한 배치·물리 예측·동기화 컴포넌트 전체의 토폴로지 재설계이며 별도 설계·검증이 필요하다(enum 교체로 끝나지 않음). 미승인 시 1단계 보류 | Host Mode |
| A4 | `Assets/_Game/Data/VContainerSettings.asset`의 Root 참조를 새 프리팹으로 교체(옛 `RootLifetimeScope.prefab`은 Missing Script 상태로 보존) | 승인 |
| A5 | 기존 `PhotonAppSettings.asset`의 AppId 그대로 사용 | 승인 |
| A6 | 검증 권한: 컴파일만 필수, AC4·AC5·AC6·AC8은 `not_run` | 그대로 |
| A7 | 모델 배정: 계획 Fable / 구현 Opus 지속 (파견 직전 재확인 질문은 하네스 규칙대로 수행) | 그대로 |
| A8 | 방 코드 = 사용자가 입력한 최대 6자(기본 `SEMARI`), 자동 생성은 2단계 | 승인 |
| A9 | 모듈 루트: 기본 `Assets/_Game/Scripts/Semari/`(삭제된 `Assets/_Game/Scripts.meta`가 새 GUID로 재생성됨, 옛 코드 복원 아님) vs 대안 `Assets/_Game/Semari/`(삭제 경로와 무충돌) | **대안 `Assets/_Game/Semari/`** — 삭제 730건 보존 주장과 git 이력이 깔끔하게 분리됨 |

## 자체 검토 (Self-Review)

- 사양 커버리지: 설계 문서 §9 1단계 범위 전부 Task 1–6에 대응. Task 4가 설계 §4.2(지연 완료 정리), Task 6이 §4.1(Singleton ↔ Scoped 분리), Task 1·5가 §6(D-B)을 구현. Host Mode는 A3로 분리.
- 플레이스홀더: 없음. 모든 코드 단계에 전체 코드가 있다. `INetworkRunnerCallbacks` 멤버 목록만 "컴파일러가 누락을 알려주면 추가"로 두었고 이는 설치본 버전 의존 사실이라 명시했다.
- 타입 일관성: `ISessionPort` 5멤버(Task 2) = `FakeSessionPort`(Task 3) = `FusionSessionAdapter`(Task 4). `SessionOperationResult` 4값은 Task 3 정의·Task 5 사용 일치. `LobbyViewModel` 생성자 5인자는 Root 등록 5개(Task 6) + Lobby Scoped로 해결 가능. `LobbyView` 직렬화 필드 5개 이름 = Task 6 `SerializedObject.FindProperty` 5개 일치.
- 확인된 API(계획 시점 설치본): Fusion `StartGameResult.Ok`·`ShutdownReason`, `NetworkRunner.ActivePlayers`·`IsServer`·`AddCallbacks`·`SessionInfo`(DLL 심볼), `StartGameArgs { GameMode, SessionName, SceneManager, ObjectProvider, Scene }`(`FusionBootstrap.cs` 사용례; `PlayerCount`는 공식 문서 기준이며 컴파일로 확인); UniTask `UniTask.FromResult`·`UniTaskCompletionSource<T>`·`AsUniTask(Task<T>)`·`AttachExternalCancellation`(소스 확인); VContainer `VContainerSettings.RootLifetimeScope`는 `public LifetimeScope` 필드(소스 확인).
- 남은 가정: ① `MonoBehaviour.destroyCancellationToken`(Unity 2022.2+, 6000.3 OK). ② `INetworkRunnerCallbacks` 멤버 집합은 2.0.12 설치본에서 컴파일로 최종 확정. ③ `StartGameArgs.PlayerCount` 명칭(없으면 `NetworkProjectConfig`의 기본 인원 사용).
