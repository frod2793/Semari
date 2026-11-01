# Semari P2P 구현 보고 — N5a Core 레벨 도메인 규칙·카탈로그·Roster·UseCase 및 EditMode 테스트 소스

- 작성일: 2026-10-31 · 구현자: Antigravity (Orca worker, `task_a5b57147c4f9` / `ctx_f36fcbb49e4a`) · 조율 및 독립 정적 리뷰: Codex 메인
- 물리 실행 루트: `linked_worktree` (`/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n5a`, `ProjectVersion.txt = 6000.3.19f1`)
- 근거 문서:
  - P2P 상세 설계: [`docs/architecture/semari-p2p-design.md`](../architecture/semari-p2p-design.md) (§5.3 권위·검증, §5.4 기능 프로토콜, §6.1 수명·DI)
  - P2P 실행 계획: [`docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md`](../superpowers/plans/2026-10-31-semari-p2p-implementation.md) (§5.6 N5a Core, §7 `AC-N-03`·`AC-N-14`·`AC-N-15`, §8 `V-N1`·`V-N2`)
  - 인게임 실행 계획: [`docs/superpowers/plans/2026-10-30-semari-ingame-implementation.md`](../superpowers/plans/2026-10-30-semari-ingame-implementation.md) (§5.3 T1.0 계약, §5.4 T1.1 Core, §5.8 `AC-P1-02`~`AC-P1-20`, §7 결정 `D-01`~`D-05`, `D-08`~`D-10`, `D-12`, `D-13`)
- **현재 상태: N5a 순수 C# 프로덕션 파일 4개(`AnimalCatalog`, `LevelRules`, `LevelRoster`, `LevelSessionUseCase`) 및 EditMode 테스트·더블 파일 5개(`FakeLevelStatePort`, `AnimalCatalogTests`, `LevelRulesTests`, `LevelRosterTests`, `LevelSessionUseCaseTests`) 구현 및 메인 독립 정적 리뷰 최종 승인 완료(`msg_2d08ae18d922`) / child worktree(`6000.3.19f1`) Unity 컴파일·테스트는 버전 격리(`확보 Editor 6000.3.26f1 != child 6000.3.19f1`)로 `not_run: version_mismatch` / 부모 통합 루트(`6000.3.26f1`)의 실제 Unity 컴파일 및 EditMode 테스트 실행도 현재 `not_run`(후속 IntegrationOwner 통합 단계에서 수행) / Unity 비의존 Roslyn `csc.dll -warnaserror` 구문·경고 검사(`exit 0`, 오류/경고 0건) 및 scratch `UniTask`/`NUnit` stub 기반 보조 점검(`19/19`)만 수행됨(실제 Unity/UniTask 런타임 통과 증거가 아닌 stub 보조 점검으로만 기록).**

---

## 1. 원문 목표 및 Write Scope 대조

### 1.1 생성·수정한 정확한 파일 목록 (총 19개 = C# 9개 + 신규 `.meta` 9개 + 문서 1개)

| 구분 | 파일 경로 | 상태 | 설명 |
|---|---|---|---|
| Core Domain | `Assets/_Game/Semari/Scripts/Core/Domain/AnimalCatalog.cs` (+ `.meta`) | 신규 | 햄스터(1)·고양이(2)·강아지(3) 상대 무게/밀기 등급 및 좁은 통로·탑승 특성 카탈로그 |
| Core Domain | `Assets/_Game/Semari/Scripts/Core/Domain/LevelRules.cs` (+ `.meta`) | 신규 | 상자 밀기(`CanPush`), 좁은 통로(`CanEnterNarrowGap`), 탑승(`CanBoard`), 열쇠 획득(`CanPickUpKey`), 문 개방(`CanOpenDoor`), 클리어(`IsCleared`) 순수 판정 |
| Core Domain | `Assets/_Game/Semari/Scripts/Core/Domain/LevelRoster.cs` (+ `.meta`) | 신규 | `Stage == LobbyStage.InLevel` 유효 3슬롯 스폰 배정(`Load`, `TryAssign`, `OccupiedSlotMask`) 및 중복 스폰 방지 |
| Core UseCases | `Assets/_Game/Semari/Scripts/Core/UseCases/LevelSessionUseCase.cs` (+ `.meta`) | 신규 | `SessionCoordinator.Phase == SessionPhase.InLevel` 유휴 게이트, `Restart()`, `ReturnToRoom()`, `LeaveAsync(CancellationToken)`/`Leave(CancellationToken)` |
| EditMode Double | `Assets/_Game/Semari/Tests/EditMode/FakeLevelStatePort.cs` (+ `.meta`) | 신규 | `ILevelStatePort` 수제 테스트 더블 (`Current`, `Changed`, `RestartCallCount`, `ReturnToRoomCallCount`) |
| EditMode Tests | `Assets/_Game/Semari/Tests/EditMode/AnimalCatalogTests.cs` (+ `.meta`) | 신규 | 동물 3종 등급·플래그, 상대 서열(`1 < 2 < 3`), `None`/미정의 열거형 거절 테스트 5건 |
| EditMode Tests | `Assets/_Game/Semari/Tests/EditMode/LevelRulesTests.cs` (+ `.meta`) | 신규 | `CanPush`, `CanEnterNarrowGap`, `CanBoard`, `CanPickUpKey`, `CanOpenDoor`, `IsCleared` 경계 및 거절 테스트 6건 |
| EditMode Tests | `Assets/_Game/Semari/Tests/EditMode/LevelRosterTests.cs` (+ `.meta`) | 신규 | 유효 `InLevel` 3슬롯 배정, 동일 플레이어 2회 `TryAssign` 차단, 비-`InLevel` 및 무효 슬롯 무시 테스트 3건 |
| EditMode Tests | `Assets/_Game/Semari/Tests/EditMode/LevelSessionUseCaseTests.cs` (+ `.meta`) | 신규 | 생성자 null 검증, `InLevel` 게이트, `Restart`/`ReturnToRoom` 위임, `Leave`/`LeaveAsync` 및 `CancellationToken` 수명 테스트 5건 |
| Documentation | `docs/implementation/semari-p2p-n5a.md` | 신규 | N5a 구현 보고서, 공개 API 시그니처, 원문 요구↔테스트 1:1 대응표, N6 인계 목록 |

### 1.2 보존·무변경 확인 (Scratch Baseline 대조)

- Scratch Baseline 경로: `/Users/woodenshield/.gemini/antigravity-cli/brain/bd6dfea7-6f61-4427-b4c4-287944b93dc8/scratch/scope-baseline/`
  - `git-status-before.txt`, `files-before.txt`, `semari-scripts-sha256-before.txt`
- 기존 N1 계약 파일(`AnimalTraits.cs`, `BoxSize.cs`, `LevelLoadContext.cs`, `LevelSnapshot.cs`, `LinkStatus.cs`, `ILevelStatePort.cs`, `ILevelFlowPort.cs`, `ILobbyPort.cs`, `ISessionPort.cs`), N2 Wire/Protocol 파일, 공유 Core 핫스팟(`LobbyRoster.cs`, `SessionCoordinator.cs`, `SessionStateRelay.cs`), `Composition/**`, `ProjectSettings/**`, `Packages/**`, `.agents/**` 변경 **0건** 확인.

---

## 2. N5b / N5c 소비를 위한 공개 API 및 생성자 시그니처 명세

### 2.1 `Semari.Core.Domain.AnimalCatalog` (`static class`)

```csharp
namespace Semari.Core.Domain
{
    public static class AnimalCatalog
    {
        public const int HamsterTier = 1;
        public const int CatTier = 2;
        public const int DogTier = 3;

        // 유효 3종(Dog, Cat, Hamster)은 확정 AnimalTraits 반환, None 또는 미정의 열거형은 default(AnimalTraits) 반환
        public static AnimalTraits Get(Animal animal);

        // 유효 3종이면 true 및 traits 설정, None 또는 미정의 열거형이면 false 및 default 반환
        public static bool TryGet(Animal animal, out AnimalTraits traits);
    }
}
```

| 동물 (`Animal`) | `WeightTier` | `PushTier` | `CanEnterNarrowGap` | `CanCarryRider` | `CanRide` |
|---|---|---|---|---|---|
| `Animal.Hamster` (`3`) | `1` | `1` | `true` | `false` | `true` |
| `Animal.Cat` (`2`) | `2` | `2` | `false` | `true` | `false` |
| `Animal.Dog` (`1`) | `3` | `3` | `false` | `false` | `false` |
| `Animal.None` (`0`) / 미정의 값 | `0` | `0` | `false` | `false` | `false` |

### 2.2 `Semari.Core.Domain.LevelRules` (`static class`)

```csharp
namespace Semari.Core.Domain
{
    public static class LevelRules
    {
        public const int FullSlotMask = 0b111; // 7 (3슬롯 전원 점유/출구 마스크)

        public static bool IsValidBoxSize(BoxSize size);

        // Small: Tier>=1(전원), Medium: Tier>=2(Cat, Dog), Large: Tier>=3(Dog 전용). 미정의 enum/무효 traits 거절
        public static bool CanPush(in AnimalTraits pusher, BoxSize size);

        // 좁은 통로 진입 가능 여부 (유효 동물 중 Hamster만 true)
        public static bool CanEnterNarrowGap(in AnimalTraits animal);

        // Cat(CanCarryRider)이 Hamster(CanRide) 1마리만 태움. 중첩(riderHasRider) 또는 이미 점유(carrierHasRider) 차단
        public static bool CanBoard(
            in AnimalTraits carrier,
            in AnimalTraits rider,
            bool riderHasRider,
            bool carrierHasRider);

        // 유효 3종 동물 중 어느 동물이나 미보유(!alreadyHolding) 시 1개 보유 가능
        public static bool CanPickUpKey(in AnimalTraits animal, bool alreadyHolding);

        // Phase == LevelPhase.Playing && AbortReason == AbortReason.None && !IsDoorOpen && requesterPlayerId > 0 && KeyHolderPlayerId == requesterPlayerId
        public static bool CanOpenDoor(in LevelSnapshot s, int requesterPlayerId);

        // Phase == LevelPhase.Playing && AbortReason == AbortReason.None && IsDoorOpen && occupiedSlotMask == 0b111 && s.ExitMask == 0b111
        public static bool IsCleared(in LevelSnapshot s, int occupiedSlotMask);
    }
}
```

### 2.3 `Semari.Core.Domain.LevelRoster` (`sealed class`)

```csharp
namespace Semari.Core.Domain
{
    public sealed class LevelRoster
    {
        // 유효한 InLevel 3슬롯 로드 시 0b111(7), 미로드 시 0
        public int OccupiedSlotMask { get; }

        // lobby.Stage == LobbyStage.InLevel 이고 3슬롯 모두 유효 플레이어(>0)·유효 동물(Dog..Hamster)·중복 없음일 때만 로드.
        // 비-InLevel 또는 무효 슬롯 스냅샷은 무시한다.
        // [N5b 인계 계약]: N5b(LevelNetSync)는 레벨 로드마다 새 Scoped LevelRoster 인스턴스를 생성하여
        // 유효한 Stage == LobbyStage.InLevel 스냅샷으로 Load를 1회 호출해 사용한다.
        public void Load(in LobbySnapshot lobby);

        // 지정 playerId에 배정된 (animal, slot 0..2)를 최초 1회만 반환. 동일 playerId 재호출·미로드·빈 ID는 false 반환
        public bool TryAssign(int playerId, out Animal animal, out int slot);
    }
}
```

### 2.4 `Semari.Core.UseCases.LevelSessionUseCase` (`sealed class`)

```csharp
namespace Semari.Core.UseCases
{
    public sealed class LevelSessionUseCase
    {
        public bool IsInLevelIdle { get; } // m_coordinator.Phase == SessionPhase.InLevel && !m_coordinator.IsTransitioning

        public LevelSessionUseCase(
            SessionCoordinator coordinator,
            ILevelStatePort levelStatePort,
            LeaveSessionUseCase leaveSession);

        // IsInLevelIdle 게이트 통과 시 m_levelStatePort.RequestRestart() 호출 후 Success, 아니면 Rejected
        public SessionOperationResult Restart();

        // IsInLevelIdle 게이트 통과 시 m_levelStatePort.RequestReturnToRoom() 호출 후 Success, 아니면 Rejected
        public SessionOperationResult ReturnToRoom();

        // 사전 취소 시 Cancelled, !IsInLevelIdle 시 Rejected, 통과 시 LeaveSessionUseCase.ExecuteAsync() 위임.
        // AttachExternalCancellationSource가 내부 RunTask(leaveTask).Forget()으로 원본 단일 소비 UniTask를 끝까지 관측하므로
        // catch(OperationCanceledException)에서 중복 Forget()을 호출하지 않는다.
        public UniTask<SessionOperationResult> LeaveAsync(CancellationToken cancellationToken = default);

        // 승인 계획(2026-10-30 §5.4)의 Leave() 표기 호환용 별칭 (LeaveAsync와 동일)
        public UniTask<SessionOperationResult> Leave(CancellationToken cancellationToken = default);
    }
}
```

---

## 3. 원문 요구사항 ↔ 구현 Source 및 EditMode 테스트 케이스 대응표

| 원문 요구 / 결정 ID | 요구사항 요약 | 구현 Source (`Semari.Core`) | EditMode 테스트 케이스 (`Semari.Tests.EditMode`) |
|---|---|---|---|
| `G-05`, `A-01`, `A-05`, `A-09`, 인게임 계획 §5.3 | 동물 상대 능력 등급: Hamster(1)·Cat(2)·Dog(3) 무게/밀기, Hamster `CanEnterNarrowGap=true`·`CanRide=true`, Cat `CanCarryRider=true`, 미정의 `Animal` 거절 | `AnimalCatalog.Get`, `AnimalCatalog.TryGet` | `AnimalCatalogTests.Get_Hamster_ReturnsTier1_AndNarrowGapAndRideTrue`, `Get_Cat_ReturnsTier2_AndCarryRiderTrue`, `Get_Dog_ReturnsTier3_AndAllSpecialFlagsFalse`, `Get_RelativeTierOrdering_IsHamsterLessThanCatLessThanDog`, `Get_NoneOrUnknownAnimal_ReturnsDefaultAndTryGetFalse` |
| `G-13`, `G-16`, `G-17`, `A-02`, `A-12`, `D-08`, `AC-P1-03` | 상자 크기별 밀기: Small 전원, Medium 고양이·강아지, Large 강아지 전용, 미정의 `Animal`/`BoxSize` 거절 | `LevelRules.CanPush`, `LevelRules.IsValidBoxSize` | `LevelRulesTests.CanPush_ByBoxSizeAndAnimal_MatchesTierRules_AndRejectsInvalidEnums` |
| `G-12`, `G-16`, `A-10`, `D-09`, `AC-P1-06` | 좁은 통로 진입 판정: 유효 동물 중 햄스터만 `true` | `LevelRules.CanEnterNarrowGap` | `LevelRulesTests.CanEnterNarrowGap_OnlyHamsterReturnsTrue` |
| `G-14`, `D-01`, `AC-P1-05` | 탑승 규칙: 고양이(`carrier`)가 햄스터(`rider`) 1마리만 태움, 중첩 탑승(`riderHasRider`) 및 이미 점유된 `carrierHasRider` 차단, 위조 특성/무효 열거형 차단 | `LevelRules.CanBoard` | `LevelRulesTests.CanBoard_CatCarriesHamsterOnly_AndBlocksStackingOrOccupied` |
| `G-15`, `A-11`, `A-22`, `D-02`, `AC-P1-07` | 열쇠 획득: 유효 3종 동물 중 어느 동물이나 미보유 시 1개 보유 가능, 중복 보유 및 무효 동물 차단 | `LevelRules.CanPickUpKey` | `LevelRulesTests.CanPickUpKey_AnyValidAnimalWhenNotHolding_ReturnsTrue_OtherwiseFalse` |
| `G-07`, `D-03`, `AC-P1-07` | 출구 문 개방: `Playing` 단계, 닫힌 문, 유효 플레이어(`>0`)가 현재 `KeyHolderPlayerId`일 때만 개방 허용 (`0` 바닥, `-1` 소모 상태 및 `Aborted` 거절) | `LevelRules.CanOpenDoor` | `LevelRulesTests.CanOpenDoor_RequiresPlayingPhase_ClosedDoor_AndValidKeyHolder` |
| `G-07`, `G-12`, `D-05`, `D-12`, `AC-P1-08`, `AC-P1-12` | 레벨 클리어: `Playing` 단계, `AbortReason.None`, `IsDoorOpen == true`, 점유 3명(`0b111`) 전원 출구(`ExitMask == 0b111`)일 때만 클리어 (2인 잔류 `0b011` 또는 `Aborted` 클리어 금지) | `LevelRules.IsCleared` | `LevelRulesTests.IsCleared_RequiresDoorOpen_Playing_AndAllThreeOccupiedInExit` |
| `G-04`, `AC-P1-01`, `AC-P1-02`, 인게임 계획 §5.3/§5.4 | 레벨 스폰 배정: `Stage == InLevel` 유효 3슬롯 로드, 플레이어별 동물·슬롯 배정, 동일 `playerId` 2회 `TryAssign` `false`로 중복 스폰 차단, 비-`InLevel`·무효 슬롯·빈 플레이어 무시 | `LevelRoster.Load`, `LevelRoster.TryAssign`, `LevelRoster.OccupiedSlotMask` | `LevelRosterTests.Load_ValidInLevelSnapshot_AssignsEachPlayerOnce_AndPreventsDuplicateSpawn`, `Load_NonInLevelStage_IsIgnored`, `Load_InvalidSlots_OrTryAssignEmptyPlayer_IsRejected` |
| `D-04`, `D-12`, `D-13`, `AC-P1-10`, `AC-P1-11`, `AC-P1-13`, 인게임 계획 §3.4/§5.4 | 레벨 세션 명령 중재: `SessionCoordinator.Phase == InLevel && !IsTransitioning` 게이트, `Restart`/`ReturnToRoom`은 `ILevelStatePort` 요청, `Leave`/`LeaveAsync`는 `LeaveSessionUseCase` 위임 및 `CancellationToken` 대기 취소·기저 종료 완주 | `LevelSessionUseCase.Restart`, `ReturnToRoom`, `LeaveAsync`, `Leave` | `LevelSessionUseCaseTests.Constructor_NullArguments_ThrowsArgumentNullException`, `RestartAndReturnToRoom_WhenInLevelIdle_ForwardsToLevelStatePort`, `Commands_WhenNotInLevelOrTransitioning_AreRejectedWithoutPortCalls`, `Leave_WhenInLevelIdle_DelegatesToLeaveSessionUseCase_AndEntersOffline`, `LeaveAsync_RespectsCancellationToken_WhileAllowingUnderlyingLeaveToComplete` |

---

## 4. N6 IntegrationOwner 인계 항목 (공유 핫스팟 역의존성 방지)

인게임 계획 §5.4의 테스트 목록 중 아래 2개 테스트 파일은 공유 핫스팟(`LobbyRoster.cs`, `SessionCoordinator.cs`, `SessionStateRelay.cs`)에 N6 IntegrationOwner가 추가할 복귀 메서드를 직접 호출하므로, N5a에서 선행 작성할 경우 미정의 심볼로 인해 컴파일 역의존성이 발생한다. 따라서 수용 조건을 삭제하지 않고 **N6 IntegrationOwner 인계 목록**으로 명시한다.

| 인계 대상 파일 | 의존하는 N6 공유 핫스팟 메서드 | N6에서 함께 작성·검증할 필수 테스트 명세 |
|---|---|---|
| `Assets/_Game/Semari/Tests/EditMode/LobbyRosterReturnTests.cs` | `LobbyRoster.ReturnToLobby()` | 1. `Stage != LobbyStage.InLevel`일 때 `false` 반환 및 `Revision` 불변<br>2. `Stage == LobbyStage.InLevel`에서 호출 시 `Stage == LobbyStage.Lobby` 전이, 3슬롯 전원 `IsReady = false` 초기화, 기존 선택 `Animal` 및 `PlayerId` 보존, `Revision` +1 증가 |
| `Assets/_Game/Semari/Tests/EditMode/SessionCoordinatorReturnTests.cs` | `SessionCoordinator.ReturnToRoom()`, `SessionStateRelay` 복귀 연동 | 1. `Phase == SessionPhase.InLevel && !IsTransitioning`일 때 `ReturnToRoom()` 호출 시 `Phase == SessionPhase.InRoom` 전이<br>2. 전환 중(`IsTransitioning == true`)이거나 `InLevel`이 아닐 때 무시<br>3. 두 번 연속 호출 시 멱등(`PhaseChanged` 1회만 발행)<br>4. `SessionStateRelay`가 `Phase == InLevel`에서 `LobbySnapshot(Stage == LobbyStage.Lobby)` 수신 시 `Coordinator.ReturnToRoom()` 호출 |

---

## 5. 검증 및 컴파일 확인 결과

### 5.1 Child Worktree Unity 검증 (`not_run: version_mismatch`)

- **실행 루트 유형 및 물리 경로**: `linked_worktree`, `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n5a`
- **Editor 의존 여부**: `비의존: 순수 C# Core 도메인·유즈케이스 및 EditMode 테스트 소스 작성만 수행하며 씬·프리팹·직렬화 자산 변경 없음`
- **Unity 버전 격리 상태**:
  - child worktree `ProjectSettings/ProjectVersion.txt`: `6000.3.19f1` (보호 경로 정책에 따라 복사·수정 금지)
  - 로컬 설치 및 부모 통합 루트 Editor 버전: `6000.3.26f1`
  - Pipeline `pid`/`port`/`editor_status`: `N/A` (전용 Editor 없음, 타 프로젝트 `Rabbit_Rush` Editor 및 부모 Editor를 child 증거로 사용 금지)
- **판정**:
  - `V-N1` (child Unity 컴파일): `not_run: version_mismatch`
  - `V-N2` (child Unity EditMode 테스트 실행): `not_run: version_mismatch`
- **통합 후 실행 예정 명령 (부모 통합 루트 `6000.3.26f1`에서 IntegrationOwner 반영 후 메인이 수행)**:
  - 대상 EditMode 테스트 그룹 4개:
    1. `Semari.Tests.EditMode.AnimalCatalogTests`
    2. `Semari.Tests.EditMode.LevelRulesTests`
    3. `Semari.Tests.EditMode.LevelRosterTests`
    4. `Semari.Tests.EditMode.LevelSessionUseCaseTests`

### 5.2 Unity 비의존 Roslyn(`csc.dll`) 구문·경고 검사 및 Scratch `UniTask`/`NUnit` Stub 보조 점검

> **주의 (증거 경계)**: 아래 점검은 scratch 디렉터리의 `UniTask`/`NUnit` 최소 스텁(`Shims.cs`)을 사용한 **stub 기반 보조 점검**일 뿐, 실제 `Cysharp.Threading.Tasks.UniTask` 런타임이나 Unity Editor/TestRunner 통과 증거가 아니다. 실제 Unity 컴파일(`V-N1`) 및 EditMode 테스트 실행(`V-N2`)은 child(`not_run: version_mismatch`)와 부모 통합 루트(`not_run` — 후속 IntegrationOwner 수행) 모두 현재 `not_run`이다.

- **실행 명령**:
  ```bash
  /usr/local/share/dotnet/dotnet /usr/local/share/dotnet/sdk/8.0.424/Roslyn/bincore/csc.dll \
    -nologo -target:exe -langversion:9.0 -warnaserror \
    -out:/Users/woodenshield/.gemini/antigravity-cli/brain/bd6dfea7-6f61-4427-b4c4-287944b93dc8/scratch/n5a-verify/n5a-tests.dll \
    ... \
    Assets/_Game/Semari/Scripts/Core/Domain/*.cs \
    Assets/_Game/Semari/Scripts/Core/Ports/*.cs \
    Assets/_Game/Semari/Scripts/Core/UseCases/*.cs \
    Assets/_Game/Semari/Tests/EditMode/FakeLobbyPort.cs \
    Assets/_Game/Semari/Tests/EditMode/FakeSessionPort.cs \
    Assets/_Game/Semari/Tests/EditMode/FakeLevelStatePort.cs \
    Assets/_Game/Semari/Tests/EditMode/AnimalCatalogTests.cs \
    Assets/_Game/Semari/Tests/EditMode/LevelRulesTests.cs \
    Assets/_Game/Semari/Tests/EditMode/LevelRosterTests.cs \
    Assets/_Game/Semari/Tests/EditMode/LevelSessionUseCaseTests.cs
  /usr/local/share/dotnet/dotnet /Users/woodenshield/.gemini/antigravity-cli/brain/bd6dfea7-6f61-4427-b4c4-287944b93dc8/scratch/n5a-verify/n5a-tests.dll
  ```
- **결과**:
  - Roslyn 컴파일(`-warnaserror`): 종료 코드 `0`, 오류 `0건`, 경고 `0건` (로그: `/Users/woodenshield/.gemini/antigravity-cli/brain/bd6dfea7-6f61-4427-b4c4-287944b93dc8/scratch/n5a-verify/csc-compile.log`)
  - Scratch 테스트 실행: 종료 코드 `0`, 4개 테스트 클래스 **19/19 통과** (로그: `/Users/woodenshield/.gemini/antigravity-cli/brain/bd6dfea7-6f61-4427-b4c4-287944b93dc8/scratch/n5a-verify/runner-output.log`)

---

## 6. 구현 완료 후 안내 및 하네스 핵심 규칙 준수

- **Inspector에서 연결해야 하는 `func_` 버튼 메서드**: 없음 (`N/A` — `Semari.Core` 순수 C# 계층)
- **새로 할당해야 하는 직렬화 필드**: 없음 (`N/A` — `Semari.Core` `noEngineReferences: true`)
- **이벤트 구독·해제 위치**: 없음 (`N/A` — N5a 클래스들은 자체 이벤트 구독을 보유하지 않으며, `FakeLevelStatePort.Changed`는 테스트 더블 내부 발행용)
- **하네스 핵심 규칙 준수 여부**: `.agents/AGENTS.md` 전문 재독, `.agents/config/project-profile.conf`(`confirmation_status=pending`) 유지, Orca 오케스트레이션 채널 통신, 병렬 worktree write scope 엄수(허용 외 파일 변경 0건), Unity 버전 격리(`not_run: version_mismatch`) 정직 기록을 모두 준수함.
- **남은 위험**:
  - 부모 통합 루트(`6000.3.26f1`)로 파일 반영 후 실제 Unity `Semari.Core` 및 `Semari.Tests.EditMode` 어셈블리 컴파일(`V-N1`)과 EditMode 테스트 4개 그룹 실행(`V-N2`)을 통해 최종 확인해야 한다.
  - `LobbyRoster.ReturnToLobby()` 및 `SessionCoordinator.ReturnToRoom()`과 이에 대응하는 2개 테스트(`LobbyRosterReturnTests`, `SessionCoordinatorReturnTests`)는 N6 IntegrationOwner 단계에서 누락 없이 통합·검증되어야 한다.
