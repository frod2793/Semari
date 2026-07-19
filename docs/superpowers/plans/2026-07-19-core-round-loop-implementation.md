# 핵심 라운드 루프 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 기존 전리품·가방·HUD를 유지하면서 개인 단서, 금고, 체포 마감, 활성 플레이어 전원 탈출로 완결되는 서버 권위 라운드를 구현한다.

**Architecture:** 기존 `GameState`는 씬 수명주기에 유지하고 `RoundObjectivePhase`를 별도 네트워크 상태로 추가한다. `GameManager`가 시간과 결과의 단일 권위 소유자가 되고, `VaultController`, `RoundClueDistributor`, `EscapeZone`은 좁은 요청 인터페이스로 협력한다. 계산과 집합 판정은 순수 C# 정책으로 분리하여 EditMode에서 먼저 검증한다.

**Tech Stack:** Unity 6000.3.19f1, C#, Fusion 2, VContainer, UniTask, NUnit, Unity Test Framework, PowerShell.

## Global Constraints

- 가방에는 손에 들고 있는 전리품만 단발 입력으로 즉시 저장한다.
- 조준 대상 저장, 가방 홀드 진행 바, 홀드 취소를 추가하지 않는다.
- 금고 열쇠는 가방 저장 불가이며 손 들기와 내려놓기는 허용한다.
- 금고 내부 고가치 전리품은 시작부터 배치하고 개방 시 새로 생성하지 않는다.
- 시작 시는 `0..23`, 시작 분은 `00`, 초기 체포 마감은 `60/90/120/150/180` 경과 분 중 하나다.
- 금고 개방 후 최종 마감은 기존 마감과 `개방 경과 분 + 30` 중 빠른 값이다.
- 오답 열쇠는 마감을 30게임 분 앞당기고 정답·오답 열쇠 모두 성공적인 판정 후 소모한다.
- 활성 플레이어 전원이 동시에 출구 안에 있어야 클리어하며 연결 해제 플레이어는 제외한다.
- 같은 틱에 체포와 탈출이 성립하면 체포를 우선한다.
- 서버 권위만 상태를 변경하며 클라이언트는 표현만 수행한다.
- 기존 `ProtocolVersion = 1` 자동화 JSON 형식을 유지하고 새 호환 경로를 추가하지 않는다.
- `GameScene.unity`의 의도된 핫바 위치를 변경하지 않는다.
- 폰트, PNG, Photon/DecalCollider meta 및 무관한 설정·세이브 JSON을 수정하지 않는다.
- 각 Task는 TDD, 독립 리뷰, 한국어 커밋 메시지로 완료한다.

---

## 파일 구조

새 파일:

- `Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs`: 순수 시간·상태·탈출 정책
- `Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs`: phase, key color, clue DTO
- `Assets/_Game/Scripts/00_Systems/RoundClueDistributor.cs`: 결정적 단서 분배
- `Assets/_Game/Scripts/03_Player/PlayerRoundClueHandler.cs`: 개인 단서 Target RPC 수신
- `Assets/_Game/Scripts/04_Items/VaultKeyData.cs`: 열쇠 ScriptableObject
- `Assets/_Game/Scripts/08_Props/VaultController.cs`: 금고 서버 판정과 문 개방
- `Assets/_Game/Scripts/08_Props/EscapeZone.cs`: 활성 플레이어 전원 진입 판정
- `Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs`: 단서 표현 문자열
- `Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs`
- `Assets/_Game/Tests/EditMode/RoundClueDistributorTests.cs`
- `Assets/_Game/Tests/EditMode/VaultItemPolicyTests.cs`
- `Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs`

주요 수정 파일:

- `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- `Assets/_Game/Scripts/04_Items/ItemData.cs`
- `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`
- `Assets/_Game/Prefabs/Player.prefab`
- `Assets/_Game/Scenes/GameScene.unity`
- `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionScenario.cs`
- `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs`
- `Assets/docs/Functional_Specification.md`

---

### Task 1: 순수 라운드 시간·결과·탈출 정책

**Files:**
- Create: `Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs`
- Create: `Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs.meta`
- Create: `Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs`
- Create: `Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs.meta`
- Test: `Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs`
- Test: `Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs.meta`

**Interfaces:**
- Produces: `RoundObjectivePhase`, `VaultKeyColor`, `RoundClueKind`, `RoundClueDTO`.
- Produces: `RoundClockRules.ResolveVaultDeadline`, `ApplyTrapPenalty`, `ToMinuteOfDay`, `HasArrestDeadlinePassed`.
- Produces: `EscapeCompletionPolicy.AreAllActivePlayersInside`.

- [ ] **Step 1: 실패하는 시간·우선순위 테스트 작성**

```csharp
[TestCase(180, 40, 70)]
[TestCase(60, 40, 60)]
public void ResolveVaultDeadline_UsesEarlierDeadline(int current, int openedAt, int expected)
{
    Assert.That(RoundClockRules.ResolveVaultDeadline(current, openedAt), Is.EqualTo(expected));
}

[Test]
public void ApplyTrapPenalty_WhenPenaltyReachesNow_IsImmediatelyExpired()
{
    int deadline = RoundClockRules.ApplyTrapPenalty(70, 45);
    Assert.That(deadline, Is.EqualTo(45));
    Assert.That(RoundClockRules.HasArrestDeadlinePassed(45, deadline), Is.True);
}

[Test]
public void EscapePolicy_RejectsEmptyAndPartialSets()
{
    Assert.That(EscapeCompletionPolicy.AreAllActivePlayersInside(Array.Empty<int>(), Array.Empty<int>()), Is.False);
    Assert.That(EscapeCompletionPolicy.AreAllActivePlayersInside(new[] { 1, 2 }, new[] { 1 }), Is.False);
    Assert.That(EscapeCompletionPolicy.AreAllActivePlayersInside(new[] { 1, 2 }, new[] { 2, 1 }), Is.True);
}
```

- [ ] **Step 2: focused EditMode RED 실행**

```powershell
& 'E:\Unity_workSpace\Install\6000.3.19f1\Editor\Unity.exe' -batchmode -projectPath (Get-Location).Path -runTests -testPlatform EditMode -testFilter 'GW_Devpirot.Tests.RoundObjectiveLogicTests' -testResults 'Temp/TestResults/round-logic-red.xml' -logFile 'Temp/TestResults/round-logic-red.log'
```

Expected: 신규 타입이 없어 컴파일 또는 테스트 실패.

- [ ] **Step 3: 최소 순수 타입과 정책 구현**

```csharp
public enum RoundObjectivePhase : byte { Locked, VaultOpened, Cleared, Arrested }
public enum VaultKeyColor : byte { Red = 1, Blue, Green, Purple, Yellow }
public enum RoundClueKind : byte { ArrestTime = 1, CorrectKey, TrapKey }

public struct RoundClueDTO : INetworkStruct
{
    public RoundClueKind Kind;
    public int IntegerValue;
}

public static class RoundClockRules
{
    public const int VaultArrestDelayMinutes = 30;
    public const int TrapPenaltyMinutes = 30;

    public static int ResolveVaultDeadline(int currentDeadline, int openedAtElapsedMinutes) =>
        Math.Min(currentDeadline, checked(openedAtElapsedMinutes + VaultArrestDelayMinutes));

    public static int ApplyTrapPenalty(int currentDeadline, int elapsedMinutes) =>
        Math.Max(elapsedMinutes, currentDeadline - TrapPenaltyMinutes);

    public static bool HasArrestDeadlinePassed(int elapsedMinutes, int deadline) => elapsedMinutes >= deadline;

    public static int ToMinuteOfDay(int startMinuteOfDay, int elapsedMinutes)
    {
        int value = (startMinuteOfDay + elapsedMinutes) % 1440;
        return value < 0 ? value + 1440 : value;
    }
}
```

`EscapeCompletionPolicy`는 중복을 제거한 활성 ID가 한 개 이상이고 모든 ID가 내부 집합에 있을 때만 `true`를 반환한다.

- [ ] **Step 4: GREEN 및 기존 HUD 로직 테스트 실행**

Run filters: `RoundObjectiveLogicTests|InGameHUDLogicTests`.  
Expected: 모든 테스트 PASS.

- [ ] **Step 5: 커밋**

```powershell
git add -- Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs.meta Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs.meta Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs.meta
git commit -m '핵심 라운드 시간과 탈출 정책 추가'
```

---

### Task 2: 개인 단서 생성·분배·수신

**Files:**
- Create: `Assets/_Game/Scripts/00_Systems/RoundClueDistributor.cs`
- Create: `Assets/_Game/Scripts/00_Systems/RoundClueDistributor.cs.meta`
- Create: `Assets/_Game/Scripts/03_Player/PlayerRoundClueHandler.cs`
- Create: `Assets/_Game/Scripts/03_Player/PlayerRoundClueHandler.cs.meta`
- Test: `Assets/_Game/Tests/EditMode/RoundClueDistributorTests.cs`
- Modify: `Assets/_Game/Prefabs/Player.prefab`
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`

**Interfaces:**
- Consumes: Task 1 `RoundClueDTO`.
- Produces: `RoundClueDistributor.Distribute(IReadOnlyList<int>, IReadOnlyList<RoundClueDTO>)`.
- Produces: `PlayerRoundClueHandler.RPC_ReceiveRoundClues(RoundClueDTO[])` and `CluesChanged`.

- [ ] **Step 1: 2·3·4명 결정적 분배 RED 테스트 작성**

```csharp
[Test]
public void Distribute_ThreePlayers_GivesOneUniqueCoreClueEach()
{
    var result = RoundClueDistributor.Distribute(new[] { 9, 2, 5 }, CreateCoreClues());
    CollectionAssert.AreEquivalent(new[] { 2, 5, 9 }, result.Keys);
    Assert.That(result.Values.All(x => x.Count == 1), Is.True);
    Assert.That(result.Values.SelectMany(x => x).Select(x => x.Kind).Distinct().Count(), Is.EqualTo(3));
}

[Test]
public void Distribute_TwoPlayers_AssignsTwoAndOneWithoutDroppingClues()
{
    var result = RoundClueDistributor.Distribute(new[] { 8, 3 }, CreateCoreClues());
    CollectionAssert.AreEqual(new[] { 2, 1 }, result.OrderBy(x => x.Key).Select(x => x.Value.Count));
    Assert.That(result.Values.Sum(x => x.Count), Is.EqualTo(3));
}
```

4명 테스트는 정렬된 4번째 플레이어가 첫 번째 핵심 단서의 중복을 받는지 검증한다. 입력 ID 중복, 빈 플레이어, 핵심 단서 수가 3이 아닌 경우 `ArgumentException`을 검증한다.

- [ ] **Step 2: RED 실행 후 분배기 최소 구현**

정렬·중복 제거된 ID를 순회하며 `clues[index % 3]`을 배정한다. 2명일 때 세 번째 단서는 첫 번째 정렬 플레이어에게 추가한다.

- [ ] **Step 3: Target RPC 수신기 구현**

```csharp
public sealed class PlayerRoundClueHandler : NetworkBehaviour
{
    private readonly List<RoundClueDTO> m_clues = new();
    public IReadOnlyList<RoundClueDTO> Clues => m_clues;
    public event Action<IReadOnlyList<RoundClueDTO>> CluesChanged;

    [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
    public void RPC_ReceiveRoundClues(RoundClueDTO[] clues)
    {
        m_clues.Clear();
        if (clues != null) m_clues.AddRange(clues);
        CluesChanged?.Invoke(m_clues);
    }
}
```

중복 `Kind`를 거부하고 세션 재시작 시 목록을 지우는 메서드를 포함한다.

- [ ] **Step 4: Player.prefab에 핸들러 추가 및 자산 계약 테스트 갱신**

`FeatureAssetContractPlayModeTests`가 Player prefab 자식에서 `PlayerRoundClueHandler`를 찾는지 검증한다. Unity Editor 또는 Unity MCP로 prefab을 저장하고 텍스트 직접 편집은 피한다.

- [ ] **Step 5: EditMode·PlayMode 자산 테스트와 빌드 실행**

Expected: 단서 테스트 PASS, `FeatureAssetContractPlayModeTests` PASS, 빌드 오류 0.

- [ ] **Step 6: 커밋**

```powershell
git add -- Assets/_Game/Scripts/00_Systems/RoundClueDistributor.cs Assets/_Game/Scripts/00_Systems/RoundClueDistributor.cs.meta Assets/_Game/Scripts/03_Player/PlayerRoundClueHandler.cs Assets/_Game/Scripts/03_Player/PlayerRoundClueHandler.cs.meta Assets/_Game/Tests/EditMode/RoundClueDistributorTests.cs Assets/_Game/Tests/EditMode/RoundClueDistributorTests.cs.meta Assets/_Game/Prefabs/Player.prefab Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs
git commit -m '플레이어별 핵심 단서 분배 구현'
```

---

### Task 3: 가방 저장 가능 정책과 금고 열쇠 데이터

**Files:**
- Modify: `Assets/_Game/Scripts/04_Items/ItemData.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Create: `Assets/_Game/Scripts/04_Items/VaultKeyData.cs`
- Create: `Assets/_Game/Scripts/04_Items/VaultKeyData.cs.meta`
- Test: `Assets/_Game/Tests/EditMode/VaultItemPolicyTests.cs`
- Test: `Assets/_Game/Tests/EditMode/VaultItemPolicyTests.cs.meta`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

**Interfaces:**
- Consumes: `VaultKeyColor`.
- Produces: `ItemData.CanStoreInBag`.
- Produces: `VaultKeyData.Color`.
- Changes: `PlayerInventory.Internal_TryStoreInBag` rejects non-storable data before any mutation.

- [ ] **Step 1: 비저장 아이템 원자적 거부 RED 테스트 작성**

테스트용 `ItemData`의 `m_canStoreInBag=false`를 직렬화 필드로 설정하고, 저장 시 `BagItems`, `UsedBagCapacity`, `Wallet`이 모두 변하지 않는지 검증한다. 일반 아이템의 기존 성공 테스트는 유지한다.

- [ ] **Step 2: ItemData 정책 구현**

```csharp
[SerializeField, Tooltip("가방에 영구 저장할 수 있는 아이템인지 여부입니다.")]
private bool m_canStoreInBag = true;
public bool CanStoreInBag => m_canStoreInBag;
```

`Internal_TryStoreInBag`에서 데이터 조회 직후 `!itemData.CanStoreInBag`이면 `false`를 반환한다. `PlayerInteractionController`는 실패 시 held ID와 월드 오브젝트를 유지한다.

- [ ] **Step 3: VaultKeyData 구현**

```csharp
[CreateAssetMenu(fileName = "VaultKey", menuName = "GW_Devpirot/Vault Key Data")]
public sealed class VaultKeyData : ItemData
{
    [SerializeField] private VaultKeyColor m_color;
    public VaultKeyColor Color => m_color;
}
```

`OnValidate`에서 `CanStoreInBag == false`가 아니면 명확한 에디터 오류를 표시한다. 런타임에 필드를 강제 변경하지 않는다.

- [ ] **Step 4: 기존 ItemData 에셋 마이그레이션 검사**

모든 기존 비열쇠 `.asset`이 저장 가능 상태인지 EditMode 자산 테스트로 검사한다. 새 열쇠 에셋 생성은 Task 7에서 수행한다.

- [ ] **Step 5: focused 테스트와 InventoryLogicPrecisionTest 실행**

Expected: 비저장 원자성, 기존 가방 성공, held-only 저장 회귀 모두 PASS.

- [ ] **Step 6: 커밋**

```powershell
git add -- Assets/_Game/Scripts/04_Items/ItemData.cs Assets/_Game/Scripts/03_Player/PlayerInventory.cs Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs Assets/_Game/Scripts/04_Items/VaultKeyData.cs Assets/_Game/Scripts/04_Items/VaultKeyData.cs.meta Assets/_Game/Tests/EditMode/VaultItemPolicyTests.cs Assets/_Game/Tests/EditMode/VaultItemPolicyTests.cs.meta Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
git commit -m '금고 열쇠 가방 저장 차단 정책 추가'
```

---

### Task 4: GameManager 서버 권위 라운드 상태 통합

**Files:**
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify: `Assets/_Game/Scripts/01_Managers/GameState.cs` only for comments; do not add objective phases here.
- Test: `Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

**Interfaces:**
- Consumes: Tasks 1-2 policies and DTOs.
- Produces: `TryOpenVault(VaultKeyColor)`, `TryApplyTrapPenalty(VaultKeyColor)`, `TryCompleteEscape(IReadOnlyCollection<int>)`.
- Produces: networked objective/time/key properties and `OnObjectivePhaseChanged`, `OnArrestDeadlineChanged`.

- [ ] **Step 1: 상태 전이 RED 테스트 추가**

순수 helper `RoundObjectiveTransition`을 Task 1 파일에 추가하여 다음을 검증한다.

```csharp
[Test]
public void TryComplete_WhenDeadlineAlsoPassed_ArrestWins()
{
    var state = new RoundObjectiveState(RoundObjectivePhase.VaultOpened, elapsed: 30, deadline: 30);
    RoundObjectiveTransition.ResolveTick(ref state, allActiveInside: true);
    Assert.That(state.Phase, Is.EqualTo(RoundObjectivePhase.Arrested));
}
```

권위 없음, 잘못된 색상, 중복 개방, 종착 후 요청은 상태와 마감이 변하지 않는지 검증한다.

- [ ] **Step 2: 네트워크 상태와 초기화 구현**

`StartGame`에서 서버가 다음 순서로 초기화한다.

```csharp
StartMinuteOfDay = UnityEngine.Random.Range(0, 24) * 60;
ElapsedGameMinutes = 0;
ArrestDeadlineElapsedMinutes = s_deadlineCandidates[UnityEngine.Random.Range(0, s_deadlineCandidates.Length)];
(CorrectKeyColor, TrapKeyColor) = RoundKeyRules.DrawDistinct(UnityEngine.Random.Range);
ObjectivePhase = RoundObjectivePhase.Locked;
```

테스트 모드에는 직렬화된 deterministic seed 또는 명시적 override를 사용하고 production random과 분리한다.

- [ ] **Step 3: 단서 분배 구현**

서버가 플레이어 스폰 완료를 확인한 뒤 한 번만 분배한다. 활성 `PlayerRef`를 정렬하고 `RoundClueDistributor` 결과를 각 `PlayerRoundClueHandler` Target RPC로 보낸다. 단서의 체포 시각은 `RoundClockRules.ToMinuteOfDay(StartMinuteOfDay, ArrestDeadlineElapsedMinutes)`로 계산한다.

- [ ] **Step 4: 금고·패널티·탈출 API 구현**

각 API는 `Runner.IsServer`, `CurrentState == Playing`, 비종착 phase를 먼저 검사한다. `TryCompleteEscape`는 현재 마감 도달을 다시 확인하여 체포를 우선한다. 종착 phase를 기록한 뒤 기존 가방 정리와 `Ending` 타이머를 정확히 한 번 실행하도록 `EndGame(RoundObjectivePhase outcome)`으로 분리한다.

- [ ] **Step 5: 시계 표시를 networked 시작 시각으로 전환**

기존 직렬화 `m_startHour/m_startMinute`은 테스트 override로 이름을 명확히 변경하거나 제거한다. `CurrentGameHour/Minute`은 `StartMinuteOfDay`과 `ElapsedGameMinutes`에서 계산한다. 기존 `m_roundTime` 자동 종료가 체포 마감과 경쟁하지 않도록 production에서는 체포 마감만 사용하고 test mode에서만 명시적 round timeout을 허용한다.

- [ ] **Step 6: focused EditMode와 PlayMode 상태 테스트 실행**

Expected: 시간, 체포 우선, 기존 종료 가방 정리, 권위 거부가 모두 PASS.

- [ ] **Step 7: 커밋**

```powershell
git add -- Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Scripts/01_Managers/GameState.cs Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
git commit -m '서버 권위 핵심 라운드 상태 통합'
```

---

### Task 5: 금고 판정과 문 개방

**Files:**
- Create: `Assets/_Game/Scripts/08_Props/VaultController.cs`
- Create: `Assets/_Game/Scripts/08_Props/VaultController.cs.meta`
- Create: `Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs`
- Create: `Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs.meta`

**Interfaces:**
- Consumes: `GameManager.TryOpenVault`, `TryApplyTrapPenalty`, `VaultKeyData`.
- Produces: `VaultController.IsOpen`, `OpenVisuals`, server trigger behavior.

- [ ] **Step 1: PlayMode RED 테스트 작성**

네트워크 테스트 runner에 `GameManager`, `VaultController`, 정답/오답 열쇠를 생성한다. 다음을 각각 검사한다.

- 정답: phase `VaultOpened`, 마감 `min`, 문 collider disabled, 열쇠 despawn.
- 오답: phase `Locked`, 마감 30분 단축, 문 유지, 열쇠 despawn.
- 다른 색상: 아무 변화 없이 열쇠 유지.
- 이미 열린 금고: 추가 접촉 무시, 열쇠 유지.

- [ ] **Step 2: VaultController 구현**

```csharp
private void OnTriggerEnter(Collider other)
{
    if (!Object.HasStateAuthority || m_gameManager == null || m_gameManager.ObjectivePhase != RoundObjectivePhase.Locked) return;
    VaultKeyData key = ResolveSpawnedKey(other, out NetworkObject keyObject);
    if (key == null || keyObject == null) return;

    bool handled = key.Color == m_gameManager.CorrectKeyColor
        ? m_gameManager.TryOpenVault(key.Color)
        : key.Color == m_gameManager.TrapKeyColor && m_gameManager.TryApplyTrapPenalty(key.Color);

    if (handled) Runner.Despawn(keyObject);
}
```

`OpenVisuals`는 문 collider를 비활성화하고 Animator가 있으면 `Open=true`를 설정한다. `OnChangedRender`와 `Spawned` 양쪽에서 현재 phase를 반영하여 late join에서도 일치시킨다.

- [ ] **Step 3: 금고 내부 기존 전리품 불변 테스트 작성**

개방 전후 자식 `ItemPickup` NetworkId 집합이 동일한지 검사하여 개방 시 보상을 새로 생성하지 않음을 보장한다.

- [ ] **Step 4: PlayMode GREEN과 빌드 실행**

Expected: `RoundObjectivePlayModeTests` PASS, 오류 0.

- [ ] **Step 5: 커밋**

```powershell
git add -- Assets/_Game/Scripts/08_Props/VaultController.cs Assets/_Game/Scripts/08_Props/VaultController.cs.meta Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs.meta
git commit -m '금고 열쇠 판정과 개방 구현'
```

---

### Task 6: 출구 활성화와 전원 동시 탈출

**Files:**
- Create: `Assets/_Game/Scripts/08_Props/EscapeZone.cs`
- Create: `Assets/_Game/Scripts/08_Props/EscapeZone.cs.meta`
- Modify: `Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs`
- Modify: `Assets/_Game/Scripts/02_Network/NetworkManager.cs` only if a direct player-left notification is needed; prefer active-set reconciliation.

**Interfaces:**
- Consumes: `GameManager.ObjectivePhase`, `TryCompleteEscape`, `NetworkRunner.ActivePlayers`.
- Produces: `EscapeZone.IsActive`, `Set<int> PlayersInside` read-only diagnostic view.

- [ ] **Step 1: 전원·부분·연결 해제 RED 테스트 작성**

2인 runner에서 한 명 진입은 미종결, 두 명 동시 진입은 `Cleared`, 한 명 이탈 후 미종결을 검사한다. 연결 해제로 `ActivePlayers`에서 제거된 ID는 요구 집합에서 빠지는지 검증한다. 활성 플레이어 0명은 성공하지 않아야 한다.

- [ ] **Step 2: EscapeZone 구현**

트리거에서 `NetworkCharacterBridge`의 `Object.InputAuthority.RawEncoded`를 추적한다. 매 서버 tick에서 현재 active ID 집합을 새로 만들고 내부 집합에서 비활성 ID를 제거한다. phase가 `VaultOpened`일 때만 collider와 표시를 활성화하고 정책이 성공하면 `TryCompleteEscape`를 호출한다.

- [ ] **Step 3: 동일 틱 체포 우선 통합 테스트**

마감과 전원 진입을 같은 tick에 설정하고 결과가 `Arrested`인지 검증한다. `EscapeZone` 호출 순서에 의존하지 않도록 `GameManager.TryCompleteEscape` 내부 재검사를 확인한다.

- [ ] **Step 4: PlayMode GREEN 및 네트워크 수명주기 테스트 실행**

Filters: `RoundObjectivePlayModeTests|NetworkManagerLifecycleTests`.  
Expected: PASS.

- [ ] **Step 5: 커밋**

```powershell
git add -- Assets/_Game/Scripts/08_Props/EscapeZone.cs Assets/_Game/Scripts/08_Props/EscapeZone.cs.meta Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs Assets/_Game/Scripts/02_Network/NetworkManager.cs
git commit -m '활성 플레이어 전원 탈출 판정 구현'
```

`NetworkManager.cs`가 변경되지 않았다면 add 목록에서 제외한다.

---

### Task 7: HUD 표현과 GameScene 기능 배선

**Files:**
- Create: `Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs`
- Create: `Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs.meta`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`
- Modify: `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`
- Modify: `Assets/_Game/Tests/Tests/RuntimePresentationPlayModeTests.cs`
- Create: `Assets/_Game/Data/Items/VaultKeys/VaultKey_Red.asset` plus `.meta`
- Create: `Assets/_Game/Data/Items/VaultKeys/VaultKey_Blue.asset` plus `.meta`
- Create: `Assets/_Game/Data/Items/VaultKeys/VaultKey_Green.asset` plus `.meta`
- Create: `Assets/_Game/Data/Items/VaultKeys/VaultKey_Purple.asset` plus `.meta`
- Create: `Assets/_Game/Data/Items/VaultKeys/VaultKey_Yellow.asset` plus `.meta`
- Modify: `Assets/_Game/Scenes/GameScene.unity`

**Interfaces:**
- Consumes: `PlayerRoundClueHandler.CluesChanged`, GameManager clock/phase/deadline events.
- Produces: localized clue strings and phase presentation.

- [ ] **Step 1: 단서 formatter RED 테스트 작성**

```csharp
[TestCase(17 * 60 + 30, "경찰은 17:30에 도착함")]
public void FormatArrestTime_Uses24HourClock(int minuteOfDay, string expected)
{
    Assert.That(RoundClueFormatter.Format(new RoundClueDTO
    {
        Kind = RoundClueKind.ArrestTime,
        IntegerValue = minuteOfDay
    }), Is.EqualTo(expected));
}

[TestCase(VaultKeyColor.Purple, false, "보라색 열쇠를 가져다 대면 금고가 열림")]
[TestCase(VaultKeyColor.Red, true, "빨간색 열쇠를 가져다 대면 함정이 작동함")]
public void FormatKeyClue_UsesCorrectMeaning(VaultKeyColor color, bool trap, string expected)
{
    Assert.That(RoundClueFormatter.Format(new RoundClueDTO
    {
        Kind = trap ? RoundClueKind.TrapKey : RoundClueKind.CorrectKey,
        IntegerValue = (int)color
    }), Is.EqualTo(expected));
}
```

- [ ] **Step 2: HUD ViewModel을 개인 라운드 단서에 연결**

기존 행동 미션 단서는 제거하지 않고 별도 라운드 단서 목록을 우선 표시한다. 시계 위험 강조는 `ObjectivePhase == VaultOpened` 또는 trap penalty event 이후 활성화한다. 체포 시간 단서를 받지 않은 클라이언트에게 정확한 마감을 새 UI 텍스트로 누출하지 않는다.

- [ ] **Step 3: 열쇠 데이터 에셋 생성**

Unity Editor/Unity MCP를 사용해 5색 `VaultKeyData` 에셋을 만들고 `m_canStoreInBag=false`, 고유 ID, 색상을 설정한다. 기존 ItemDatabase registry에 5개를 등록하고 ID 중복 EditMode 검사를 실행한다.

- [ ] **Step 4: GameScene 배선**

Unity Editor에서 다음 기능 오브젝트를 구성한다.

- `RoundObjectives/Vault`: state-authority NetworkObject, trigger, `VaultController`, 문 Animator(있으면 연결), 접근 차단 collider.
- `RoundObjectives/Vault/HighValueLoot`: 기존 ItemPickup 프리팹 인스턴스 최소 3개. 모두 `CanStoreInBag=true`, 일반 필드 전리품보다 높은 `SellPrice`.
- `RoundObjectives/EscapeZone`: trigger와 `EscapeZone`; 금고 개방 전 비활성 표시.
- 기존 HUD `ExitMarker`: phase event에 따라 숨김/표시.

씬 저장 전 핫바 RectTransform의 현재 `m_AnchoredPosition`을 기록하고 저장 후 동일한지 확인한다. 새 오브젝트의 실제 위치는 현재 맵의 접근 가능한 금고 방과 지정 출구 콜라이더에 맞추되, 코드가 월드 좌표 상수를 갖지 않게 한다.

- [ ] **Step 5: 표현 PlayMode·씬 계약 테스트**

GameScene에서 VaultController 1개, EscapeZone 1개, 고가치 loot 3개 이상, ExitMarker 참조, 서로 다른 5색 열쇠 registry를 검사한다. 핫바 위치는 기존 값과 같아야 한다.

- [ ] **Step 6: 커밋**

```powershell
git add -- Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs.meta Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs Assets/_Game/Tests/Tests/RuntimePresentationPlayModeTests.cs Assets/_Game/Data/Items/VaultKeys Assets/_Game/Scenes/GameScene.unity
git commit -m '핵심 라운드 HUD와 금고 출구 배선'
```

---

### Task 8: 2프로세스 라운드 자동화와 최종 문서

**Files:**
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionScenario.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerTestResultDTO.cs` only if the expected check count is derived from the new scenario list.
- Modify: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerTestScenarioTests.cs`
- Modify: `Assets/docs/Functional_Specification.md`
- Modify: `Assets/docs/03_SetupGuides/Multiplayer_Test_Automation_Guide.md`

**Interfaces:**
- Consumes: current strict JSON protocol and typed phase descriptors.
- Produces: typed round-loop smoke phases and observations without manual JSON fields.

- [ ] **Step 1: typed scenario RED 테스트 확장**

기존 10단계 가방/이모지 계약을 유지하고 다음 round phase를 뒤에 추가한다.

```text
round-host-received-private-clue
round-client-received-private-clue
round-wrong-key-penalty-applied
round-correct-key-opened-vault
round-exit-host-only-not-complete
round-exit-all-active-cleared
```

정확한 순서, actor, action, step uniqueness를 typed assertion으로 검증한다. 결과 성공 count는 `MultiplayerInteractionScenario.Phases.Count`에서 계속 파생한다.

- [ ] **Step 2: observation DTO에 현재 프로토콜 필드 추가**

필요한 필드는 `ObjectivePhase`, `ArrestDeadlineElapsedMinutes`, `LocalRoundClueCount`, `EscapeActive`, `ActivePlayerCount`, `PlayersInsideExitCount`다. 모든 필드는 version 1의 현행 producer/consumer에서 동시에 추가하고 선택적 legacy 이름은 만들지 않는다.

- [ ] **Step 3: coordinator production 경로 실행 구현**

테스트 전용 상태 직접 변경 대신 실제 Target RPC 단서, 실제 key trigger collision, 실제 exit trigger를 사용한다. Host만 출구에 있을 때 미완료, 두 프로세스가 모두 들어간 뒤 `Cleared`를 관찰한다.

- [ ] **Step 4: 관련 전체 검증 실행**

```powershell
dotnet build Assembly-CSharp-Editor.csproj --no-restore -v:minimal
dotnet build GW_Devpirot.EditMode.Tests.csproj --no-restore -v:minimal
```

Unity fixtures:

- `RoundObjectiveLogicTests`
- `RoundClueDistributorTests`
- `VaultItemPolicyTests`
- `InGameHUDLogicTests`
- `MultiplayerTestScenarioTests`
- `InventoryLogicPrecisionTest`
- `RoundObjectivePlayModeTests`
- `FeatureAssetContractPlayModeTests`
- `RuntimePresentationPlayModeTests`

Expected: 모두 PASS, 빌드 오류 0.

- [ ] **Step 5: 공식 2프로세스 smoke 실행**

Expected:

- Host/Client 결과가 모두 `ProtocolVersion=1`, `IsSuccess=true`, exact N/N.
- 서로 다른 개인 단서가 각 로컬 프로세스에서만 관찰됨.
- 오답 패널티, 정답 개방, 한 명 미완료, 전원 클리어가 순서대로 관찰됨.
- 모든 JSON parse 성공, `.tmp-*` 0개.

- [ ] **Step 6: 문서와 레거시 검색**

`Functional_Specification.md`에 확정 규칙과 비범위를 기록한다. 자동화 가이드의 phase 목록과 성공 count를 갱신한다.

```powershell
rg -n 'WriteAtomic|WriteJson|AppendString|AppendInteger|AppendFloat|AppendBoolean|legacy|Legacy' Assets/_Game/Scripts/99_Automation Assets/_Game/Tests Assets/docs
git diff --check
```

Expected: 호환 API 0건, 의도하지 않은 legacy 경로 0건, whitespace 오류 0건.

- [ ] **Step 7: 제외 자산과 씬 의도 검증**

기준 커밋과 비교해 폰트, PNG, Photon/DecalCollider meta, 설정 JSON이 변경되지 않았는지 검사한다. GameScene은 Task 7의 RoundObjectives/HUD 배선만 포함하고 핫바 위치는 동일해야 한다.

- [ ] **Step 8: 커밋**

```powershell
git add -- Assets/_Game/Scripts/99_Automation/Multiplayer Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerTestScenarioTests.cs Assets/docs/Functional_Specification.md Assets/docs/03_SetupGuides/Multiplayer_Test_Automation_Guide.md
git commit -m '핵심 라운드 멀티플레이 자동화 완성'
```

---

## Final Review Gate

- 전체 구현 범위를 설계 문서 `docs/superpowers/specs/2026-07-19-core-round-loop-design.md`와 대조해 읽기 전용 리뷰한다.
- 모든 Critical/Important 지적을 수정하고 재리뷰한다.
- 관련 EditMode·PlayMode·두 빌드·2프로세스 smoke를 현재 HEAD에서 다시 실행한다.
- `GameScene.unity` 핫바 위치와 제외 자산 무변경을 다시 확인한다.
- 단서 비공개성, 체포 우선, 연결 해제 제외, 열쇠 소모 원자성을 각각 증거로 남긴다.
- 최종 커밋 메시지는 한국어로 유지한다.
