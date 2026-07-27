# 빨간 소형 열쇠 금고 정답 고정 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 금고를 여는 유일한 정답을 `LabKeyIdentity.SmallKeyRed`로 고정하고, legacy `VaultKeyData`는 함정 페널티만 유지하며, 정답 단서를 연구소 키 식별자 기반으로 표시한다.

**Architecture:** `GameManager`가 서버 권위의 고정 연구소 정답과 함정 색상을 소유하고, `VaultController`는 접촉 아이템 타입별로 연구소 정답 또는 legacy 함정 경로만 라우팅한다. `RoundClueDTO`의 기존 3종 구조는 유지하되 `CorrectKey.IntegerValue`만 `LabKeyIdentity`로 의미를 전환하고, `RoundClueFormatter`가 종류별 enum을 명시적으로 해석한다. 씬 정리는 코드 컴파일 뒤 대상 linked worktree 전용 Unity Editor에서 재직렬화한다.

**Tech Stack:** Unity 6000.3.19f1, C#, Photon Fusion 2, NUnit, Unity Test Framework EditMode/PlayMode, Unity MCP, Git

## 실행 계약

- 구현 주체는 사용자가 지정한 **Antigravity CLI Gemini Flash medium**이다. 메인 에이전트는 구현 파일을 직접 수정하지 않고 각 Task 완료 뒤 요구사항 일치와 코드 품질을 독립적으로 정적 리뷰한다.
- Antigravity CLI 실행 전 메인 에이전트는 `.agents/AGENTS.md`, 확정 프로필, 이 계획, 적용할 Karpathy Guidelines, 허용 파일, 금지 범위, 검증 명령과 보고 형식을 전달한다.
- 실행 루트는 linked worktree `/Users/woodenshield/.codex/worktrees/beb0/GW_Devpirot`이며 Unity 버전은 `ProjectSettings/ProjectVersion.txt`의 `6000.3.19f1`이다.
- Unity 작업 전 `mcpforunity://custom-tools` → `mcpforunity://instances` → exact `Name@hash` 고정 → `project/info` → `editor/state` 순서로 확인한다.
- MCP의 물리 `projectRoot`가 `/Users/woodenshield/.codex/worktrees/beb0/GW_Devpirot`와 exact match이고 `ready_for_tools=true`인 전용 `GW_Devpirot` Editor일 때만 Unity 파일 쓰기, 컴파일과 테스트를 수행한다.
- exact match 전용 Editor/MCP가 없거나 `ready_for_tools=false`이면 구현을 시작하지 않는다. 다른 checkout, `Rabbit_Rush` Editor, 첫 번째 인스턴스, port 번호 또는 batchmode로 우회하지 않고 Unity 쓰기·컴파일·테스트를 전부 `not_run`으로 보고한다.
- 이 계획 승인 범위에는 대상 Unity 컴파일, 관련 EditMode·PlayMode·씬 계약 테스트 실행이 포함된다.
- Player Build, 외부 CI, 실제 Host/Client 별도 프로세스 멀티플레이 검증은 실행하지 않고 `not_run`으로 보고한다.
- 기존 `.DS_Store` 변경과 이 계획에 열거되지 않은 파일은 스테이징하거나 수정하지 않는다.

---

## 파일 구조

- Modify: `Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs`
  - legacy 정답/함정 쌍 선택을 함정 색상 단일 선택으로 축소하고 색상 기반 금고 개방 순수 전이를 제거한다.
- Modify: `Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs`
  - `CorrectKey`와 `TrapKey`가 서로 다른 enum을 담는 계약을 문서화한다.
- Modify: `Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs`
  - `CorrectKey`를 `LabKeyIdentity`, `TrapKey`를 `VaultKeyColor`로 포맷한다.
- Modify: `Assets/_Game/Scripts/08_Props/VaultController.cs`
  - 연구소 키만 개방 경로로 보내고 legacy 키는 함정 경로로만 보낸다.
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
  - `SmallKeyRed` 고정, 색상 정답 API 제거, 함정 색상 유지, 정답 단서 payload 전환을 담당한다.
- Modify: `Assets/_Game/Scenes/GameScene.unity`
  - 제거된 직렬화 필드를 Unity Editor 재직렬화로 정리한다.
- Modify: `Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs`
  - 함정 색상 단일 선택 규칙을 검증한다.
- Modify: `Assets/_Game/Tests/EditMode/Items/LabKeyRulesTests.cs`
  - `SmallKeyRed` 표시 이름을 명시하고 삭제되는 테스트용 정답 필드 검사를 제거한다.
- Modify: `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`
  - 연구소 정답 문구, 잘못된 정답 값 비표시, legacy 함정 문구를 검증한다.
- Modify: `Assets/_Game/Tests/EditMode/RoundClueDistributorTests.cs`
  - 3개 단서 배포에서 `CorrectKey` 값이 `SmallKeyRed`임을 명시한다.
- Modify: `Assets/_Game/Tests/EditMode/GameSceneGameClearContractTests.cs`
  - 제거된 GameManager 직렬화 필드와 기존 9종 키 배치 보존을 검증한다.
- Modify: `Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs`
  - 정답 1종, 오답 8종, legacy 비함정, legacy 함정과 중복 접촉을 검증한다.
- Modify: `Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs`
  - 색상 정답 API 의존을 연구소 키 개방 API로 교체하고 legacy 테스트를 새 정책으로 바꾼다.
- Modify: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`
  - 실제 라운드의 고정 정답과 배포 단서 payload를 검증한다.

---

### Task 1: 함정 색상 선택을 독립된 순수 규칙으로 분리

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs:81-90`
- Modify: `Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs:38-54`

- [ ] **Step 1: 함정 색상 선택 RED 테스트 작성**

`DrawDistinct_ReturnsDifferentValidColors`를 다음 세 테스트로 교체한다.

```csharp
[TestCase(0, VaultKeyColor.Red)]
[TestCase(1, VaultKeyColor.Blue)]
[TestCase(2, VaultKeyColor.Green)]
[TestCase(3, VaultKeyColor.Purple)]
[TestCase(4, VaultKeyColor.Yellow)]
public void DrawTrapColor_ReturnsRequestedValidColor(int index, VaultKeyColor expected)
{
    Assert.That(
        RoundKeyRules.DrawTrapColor((minimum, maximum) =>
        {
            Assert.That(minimum, Is.Zero);
            Assert.That(maximum, Is.EqualTo(5));
            return index;
        }),
        Is.EqualTo(expected));
}

[Test]
public void DrawTrapColor_NullRange_ThrowsArgumentNullException()
{
    Assert.Throws<ArgumentNullException>(() => RoundKeyRules.DrawTrapColor(null));
}

[TestCase(-1)]
[TestCase(5)]
public void DrawTrapColor_OutOfRangeIndex_ThrowsArgumentOutOfRangeException(int index)
{
    Assert.Throws<ArgumentOutOfRangeException>(
        () => RoundKeyRules.DrawTrapColor((minimum, maximum) => index));
}
```

- [ ] **Step 2: RED 테스트 실행**

정확한 Unity MCP 인스턴스에서 실행한다.

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.RoundObjectiveLogicTests.DrawTrapColor_ReturnsRequestedValidColor",
              "GW_Devpirot.Tests.RoundObjectiveLogicTests.DrawTrapColor_NullRange_ThrowsArgumentNullException",
              "GW_Devpirot.Tests.RoundObjectiveLogicTests.DrawTrapColor_OutOfRangeIndex_ThrowsArgumentOutOfRangeException"],
  include_failed_tests=true
)
```

Expected: `RoundKeyRules.DrawTrapColor`가 없어 컴파일 실패한다. 실패 원인이 새 메서드 부재인지 확인하고 다른 오류가 섞이면 구현을 중단한다.

- [ ] **Step 3: 최소 함정 선택 규칙 구현**

`RoundKeyRules`에 다음 메서드를 추가한다. 이 Task에서는 현재 `GameManager`가 사용하는 `DrawDistinct`를 아직 제거하지 않는다.

```csharp
/// <summary>
/// [기능]: [0, 5) 범위 공급자를 사용해 legacy 함정 열쇠 색상 하나를 선택합니다.
/// [작성자]: 윤승종
/// [수정 날짜]: 2026-07-27
/// [마지막 수정 작성자]: 윤승종
/// [수정 내용]: 연구소 정답 선택과 분리된 함정 색상 선택 규칙을 추가했습니다.
/// </summary>
public static VaultKeyColor DrawTrapColor(Func<int, int, int> range)
{
    if (range == null)
    {
        throw new ArgumentNullException(nameof(range));
    }

    int index = range(0, k_ColorCount);
    if (index < 0 || index >= k_ColorCount)
    {
        throw new ArgumentOutOfRangeException(
            nameof(range),
            index,
            "범위 공급자는 [0, 5) 인덱스를 반환해야 합니다.");
    }

    return (VaultKeyColor)(index + 1);
}
```

- [ ] **Step 4: GREEN 테스트 및 컴파일 확인**

Step 2의 세 테스트를 다시 실행하고 완료 후 `editor/state`가 `ready_for_tools=true`인지 확인한 뒤 Console Error를 조회한다.

Expected: 대상 테스트 모두 PASS, 컴파일 완료, Console Error 0.

- [ ] **Step 5: Task 1 커밋**

```bash
git add -- Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs
git diff --cached --check
git diff --cached --name-status
git commit -m "테스트: 함정 열쇠 색상 선택 규칙 분리"
```

Expected: 두 파일만 커밋되고 `.DS_Store`는 unstaged 상태로 남는다.

---

### Task 2: CorrectKey 단서를 LabKeyIdentity로 포맷

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs:211-244`
- Modify: `Assets/_Game/Tests/EditMode/RoundClueDistributorTests.cs:70-77`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs:1-34`
- Modify: `Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs:22-37`

- [ ] **Step 1: 연구소 정답 단서 RED 테스트 작성**

`InGameHUDLogicTests`의 `FormatKeyClue_UsesCorrectMeaning`과 `ResolveClueText_RoundCluesTakePriorityWithoutRemovingMissionClue`를 다음 코드로 교체하고 유효하지 않은 값 테스트를 추가한다.

```csharp
[Test]
public void FormatCorrectKeyClue_UsesLabKeyIdentity()
{
    Assert.That(RoundClueFormatter.Format(new RoundClueDTO
    {
        Kind = RoundClueKind.CorrectKey,
        IntegerValue = (int)LabKeyIdentity.SmallKeyRed
    }), Is.EqualTo("빨간 소형 열쇠를 가져다 대면 금고가 열림"));
}

[TestCase(LabKeyIdentity.None)]
[TestCase((LabKeyIdentity)999)]
public void FormatCorrectKeyClue_InvalidIdentity_ReturnsEmpty(LabKeyIdentity identity)
{
    Assert.That(RoundClueFormatter.Format(new RoundClueDTO
    {
        Kind = RoundClueKind.CorrectKey,
        IntegerValue = (int)identity
    }), Is.Empty);
}

[Test]
public void FormatTrapKeyClue_StillUsesVaultKeyColor()
{
    Assert.That(RoundClueFormatter.Format(new RoundClueDTO
    {
        Kind = RoundClueKind.TrapKey,
        IntegerValue = (int)VaultKeyColor.Red
    }), Is.EqualTo("빨간색 열쇠를 가져다 대면 함정이 작동함"));
}

[Test]
public void ResolveClueText_RoundCluesTakePriorityWithoutRemovingMissionClue()
{
    var clues = new List<RoundClueDTO>
    {
        new RoundClueDTO
        {
            Kind = RoundClueKind.CorrectKey,
            IntegerValue = (int)LabKeyIdentity.SmallKeyRed
        }
    };

    string text = RoundClueFormatter.ResolvePriorityText(
        clues,
        "행동 미션: 카드를 수집하세요");

    Assert.That(text, Does.StartWith("빨간 소형 열쇠를 가져다 대면 금고가 열림"));
    Assert.That(text, Does.Contain("행동 미션: 카드를 수집하세요"));
}
```

`InGameHUDLogicTests.cs` using 목록에 다음을 추가한다.

```csharp
using GW_Devpirot.Items.Lab;
```

`RoundClueDistributorTests.CreateCoreClues()`의 정답 payload를 명시적으로 바꾼다.

```csharp
new RoundClueDTO
{
    Kind = RoundClueKind.CorrectKey,
    IntegerValue = (int)LabKeyIdentity.SmallKeyRed
},
```

`RoundClueDistributorTests.cs` using 목록에 다음을 추가한다.

```csharp
using GW_Devpirot.Items.Lab;
```

- [ ] **Step 2: RED 테스트 실행**

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.InGameHUDLogicTests.FormatCorrectKeyClue_UsesLabKeyIdentity",
              "GW_Devpirot.Tests.InGameHUDLogicTests.FormatCorrectKeyClue_InvalidIdentity_ReturnsEmpty",
              "GW_Devpirot.Tests.InGameHUDLogicTests.FormatTrapKeyClue_StillUsesVaultKeyColor",
              "GW_Devpirot.Tests.InGameHUDLogicTests.ResolveClueText_RoundCluesTakePriorityWithoutRemovingMissionClue"],
  include_failed_tests=true
)
```

Expected: 기존 포매터가 `CorrectKey.IntegerValue=7`을 유효한 `VaultKeyColor`로 해석하지 못해 정답 문구 테스트가 FAIL하고, `None`을 `알 수 없는 색 열쇠...`로 표시해 무효값 테스트도 FAIL한다.

- [ ] **Step 3: RoundClueFormatter 최소 구현**

using과 `CorrectKey` 분기를 다음처럼 변경한다.

```csharp
using GW_Devpirot.Items.Lab;
```

```csharp
case RoundClueKind.CorrectKey:
    LabKeyIdentity identity = (LabKeyIdentity)clue.IntegerValue;
    return LabKeyRules.IsConcrete(identity)
        ? $"{LabKeyRules.Format(identity)}를 가져다 대면 금고가 열림"
        : string.Empty;
case RoundClueKind.TrapKey:
    return $"{FormatColor((VaultKeyColor)clue.IntegerValue)} 열쇠를 가져다 대면 함정이 작동함";
```

`RoundObjectiveDTO.cs`의 enum과 DTO 문서를 다음처럼 명확히 한다.

```csharp
public enum RoundClueKind : byte
{
    ArrestTime = 1,
    CorrectKey,
    TrapKey
}

/// <summary>
/// [기능]: 네트워크 라운드 단서 종류와 정수 값을 전달합니다.
/// [작성자]: 윤승종
/// [비고]: ArrestTime은 하루 중 분, CorrectKey는 LabKeyIdentity,
/// TrapKey는 VaultKeyColor 값을 IntegerValue에 저장합니다.
/// </summary>
public struct RoundClueDTO : INetworkStruct
{
    public RoundClueKind Kind;
    public int IntegerValue;
}
```

- [ ] **Step 4: GREEN 및 분배 회귀 테스트 실행**

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.InGameHUDLogicTests",
              "GW_Devpirot.Tests.RoundClueDistributorTests",
              "GW_Devpirot.Tests.PlayerRoundClueHandlerTests"],
  include_failed_tests=true
)
```

Expected: 세 fixture 모두 PASS. `CorrectKey`는 연구소 이름, `TrapKey`는 색상 이름으로 표시되고 핵심 단서 수는 3개로 유지된다.

- [ ] **Step 5: Task 2 커밋**

```bash
git add -- Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs Assets/_Game/Tests/EditMode/RoundClueDistributorTests.cs Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs
git diff --cached --check
git diff --cached --name-status
git commit -m "기능: 정답 단서를 연구소 열쇠로 전환"
```

Expected: 열거한 네 파일만 커밋된다.

---

### Task 3: VaultController에서 legacy 개방을 차단하고 함정만 유지

**Files:**
- Modify: `Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs:205-263`
- Modify: `Assets/_Game/Scripts/08_Props/VaultController.cs:118-158`

- [ ] **Step 1: legacy 차단과 함정 유지 RED 테스트 작성**

기존 `LegacyVaultKey_StillUsesColorFlow`를 제거하고 다음 두 테스트를 추가한다.

```csharp
[UnityTest]
public IEnumerator LegacyVaultKey_NonTrap_DoesNotOpenOrDespawn() => UniTask.ToCoroutine(async () =>
{
    await StartRunnerAsync();
    GameManager gameManager = await WaitForGameManagerAsync();
    VaultController vault = CreateVault(gameManager);
    VaultKeyColor nonTrapColor = System.Enum.GetValues(typeof(VaultKeyColor))
        .Cast<VaultKeyColor>()
        .First(color => color != gameManager.TrapKeyColor);
    NetworkObject keyObject = SpawnLegacyKey(nonTrapColor);

    InvokeVaultTrigger(vault, keyObject.GetComponent<Collider>());
    await UniTask.DelayFrame(1);

    Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Locked));
    Assert.That(keyObject.IsValid, Is.True);
}

[UnityTest]
public IEnumerator LegacyVaultKey_Trap_AppliesPenaltyAndDespawnsOnce() => UniTask.ToCoroutine(async () =>
{
    await StartRunnerAsync();
    GameManager gameManager = await WaitForGameManagerAsync();
    VaultController vault = CreateVault(gameManager);
    int originalDeadline = gameManager.ArrestDeadlineElapsedMinutes;
    NetworkObject keyObject = SpawnLegacyKey(gameManager.TrapKeyColor);
    Collider collider = keyObject.GetComponent<Collider>();

    InvokeVaultTrigger(vault, collider);
    InvokeVaultTrigger(vault, collider);
    await UniTask.DelayFrame(3);

    Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Locked));
    Assert.That(
        gameManager.ArrestDeadlineElapsedMinutes,
        Is.EqualTo(RoundClockRules.ApplyTrapPenalty(
            originalDeadline,
            gameManager.ElapsedGameMinutes)));
    Assert.That(keyObject == null || !keyObject.IsValid, Is.True);
}
```

- [ ] **Step 2: legacy RED 테스트 실행**

```text
run_tests(
  mode="PlayMode",
  test_names=["GW_Devpirot.Tests.LabItemRuntimePlayModeTests.LegacyVaultKey_NonTrap_DoesNotOpenOrDespawn",
              "GW_Devpirot.Tests.LabItemRuntimePlayModeTests.LegacyVaultKey_Trap_AppliesPenaltyAndDespawnsOnce"],
  include_failed_tests=true
)
```

Expected: 함정 테스트는 기존 동작으로 PASS할 수 있다. 비함정 테스트는 현재 무작위 `CorrectKeyColor`와 선택값이 일치하는 실행에서 금고가 열려 정책을 만족하지 못한다. RED를 결정적으로 만들기 위해 테스트의 `nonTrapColor` 선택 직후 다음 설정을 추가한다.

```csharp
gameManager.CorrectKeyColor = nonTrapColor;
```

Expected after the deterministic setup: `LegacyVaultKey_NonTrap_DoesNotOpenOrDespawn`가 현재 legacy 정답 분기를 타서 FAIL한다.

- [ ] **Step 3: VaultController의 legacy 분기를 함정 전용으로 변경**

`OnTriggerEnter`의 `VaultKeyData` 분기를 다음 코드로 교체한다.

```csharp
else if (pickup.ItemData is VaultKeyData key)
{
    handled = key.Color == m_gameManager.TrapKeyColor
        && m_gameManager.TryApplyTrapPenalty(key.Color);
}
```

연구소 키 분기, `m_handledKeyIds.Add`, 실패 시 `Remove`, 성공 시 `OpenVisuals()`와 `Runner.Despawn`은 그대로 유지한다.

- [ ] **Step 4: GREEN 및 중복 접촉 회귀 실행**

Step 2의 두 테스트와 다음 기존 테스트를 실행한다.

```text
run_tests(
  mode="PlayMode",
  test_names=["GW_Devpirot.Tests.LabItemRuntimePlayModeTests.LegacyVaultKey_NonTrap_DoesNotOpenOrDespawn",
              "GW_Devpirot.Tests.LabItemRuntimePlayModeTests.LegacyVaultKey_Trap_AppliesPenaltyAndDespawnsOnce",
              "GW_Devpirot.Tests.LabItemRuntimePlayModeTests.CorrectLabKey_OpensVaultAndDespawnsOnlyThatKey",
              "GW_Devpirot.Tests.LabItemRuntimePlayModeTests.WrongLabKey_DoesNotOpenOrDespawn",
              "GW_Devpirot.Tests.LabItemRuntimePlayModeTests.NewLockedRound_ClearsHandledKeyIds"],
  include_failed_tests=true
)
```

Expected: 다섯 테스트 모두 PASS, legacy 비함정 키는 유지되고 legacy 함정과 연구소 정답만 성공 시 Despawn된다.

- [ ] **Step 5: Task 3 커밋**

```bash
git add -- Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs Assets/_Game/Scripts/08_Props/VaultController.cs
git diff --cached --check
git diff --cached --name-status
git commit -m "기능: legacy 금고 열쇠 개방 차단"
```

Expected: 두 파일만 커밋된다.

---

### Task 4: GameManager 정답을 SmallKeyRed로 고정하고 색상 정답 API 제거

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/Items/LabKeyRulesTests.cs:35-85`
- Modify: `Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs:205-263`
- Modify: `Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs:62-148, 220-315, 449-461`
- Modify: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs:103-177`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs:150-159, 217-227, 436-480, 800-837, 910-915`
- Modify: `Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs:38-54, 120-138`

- [ ] **Step 1: 고정 정답과 8종 오답 RED 테스트 작성**

`LabItemRuntimePlayModeTests`의 기존 정답·오답·초기화 테스트를 다음 코드로 교체한다.

```csharp
[UnityTest]
public IEnumerator SmallKeyRed_OpensVaultAndDespawnsOnlyThatKey() => UniTask.ToCoroutine(async () =>
{
    await StartRunnerAsync();
    GameManager gameManager = await WaitForGameManagerAsync();
    VaultController vault = CreateVault(gameManager);
    NetworkObject keyObject = SpawnLabKey(LabKeyIdentity.SmallKeyRed);

    Assert.That(gameManager.CorrectLabKeyIdentity, Is.EqualTo(LabKeyIdentity.SmallKeyRed));
    InvokeVaultTrigger(vault, keyObject.GetComponent<Collider>());
    await UniTask.DelayFrame(3);

    Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.VaultOpened));
    Assert.That(keyObject == null || !keyObject.IsValid, Is.True);
}

[UnityTest]
public IEnumerator OtherEightLabKeys_DoNotOpenOrDespawn() => UniTask.ToCoroutine(async () =>
{
    await StartRunnerAsync();
    GameManager gameManager = await WaitForGameManagerAsync();
    VaultController vault = CreateVault(gameManager);
    LabKeyIdentity[] wrongIdentities = LabKeyRules.All
        .Where(identity => identity != LabKeyIdentity.SmallKeyRed)
        .ToArray();

    Assert.That(wrongIdentities, Has.Length.EqualTo(8));
    for (int index = 0; index < wrongIdentities.Length; index++)
    {
        NetworkObject keyObject = SpawnLabKey(wrongIdentities[index]);
        InvokeVaultTrigger(vault, keyObject.GetComponent<Collider>());
        await UniTask.DelayFrame(1);

        Assert.That(
            gameManager.ObjectivePhase,
            Is.EqualTo(RoundObjectivePhase.Locked),
            wrongIdentities[index].ToString());
        Assert.That(keyObject.IsValid, Is.True, wrongIdentities[index].ToString());
    }
}

[UnityTest]
public IEnumerator InitializeRound_KeepsSmallKeyRedAcrossTicks() => UniTask.ToCoroutine(async () =>
{
    await StartRunnerAsync(true);
    GameManager gameManager = await WaitForGameManagerAsync();

    Assert.That(gameManager.CorrectLabKeyIdentity, Is.EqualTo(LabKeyIdentity.SmallKeyRed));
    await UniTask.DelayFrame(3);
    Assert.That(gameManager.CorrectLabKeyIdentity, Is.EqualTo(LabKeyIdentity.SmallKeyRed));
}
```

`StartRunnerAsync`가 테스트 모드를 선택할 수 있게 다음처럼 변경한다.

```csharp
private async UniTask StartRunnerAsync(bool testMode = false)
{
    if (SceneManager.GetActiveScene().buildIndex == 1)
    {
        await SceneManager.LoadSceneAsync(0);
    }

    GameObject runnerObject = new GameObject("LabItemRuntimeRunner");
    m_runner = runnerObject.AddComponent<NetworkRunner>();
    StartGameResult result = await m_runner.StartGame(new StartGameArgs
    {
        GameMode = GameMode.Single,
        Scene = SceneRef.FromIndex(1),
        SceneManager = runnerObject.AddComponent<NetworkSceneManagerDefault>(),
        SessionProperties = new Dictionary<string, SessionProperty>
        {
            { "TestMode", (SessionProperty)(testMode ? 1 : 0) }
        }
    });
    Assert.That(result.Ok, Is.True, result.ShutdownReason.ToString());
    await UniTask.WaitUntil(() => SceneManager.GetActiveScene().buildIndex == 1)
        .Timeout(System.TimeSpan.FromSeconds(10));
}
```

`LabKeyRulesTests.Format_ReturnsKoreanConcreteName`에 다음 케이스를 추가한다.

```csharp
[TestCase(LabKeyIdentity.SmallKeyRed, "빨간 소형 열쇠")]
```

삭제될 `m_testCorrectLabKeyIdentity`를 반사하는 `TestMode_InvalidSerializedIdentity_FailsRoundConfiguration`와 사용되지 않는 `SetPrivateField` helper를 제거한다. `TestMode_InvalidSerializedIdentity_IsRejected`는 범용 enum 유효성 계약이므로 유지한다.

- [ ] **Step 2: 고정 정답 RED 실행**

```text
run_tests(
  mode="PlayMode",
  test_names=["GW_Devpirot.Tests.LabItemRuntimePlayModeTests.SmallKeyRed_OpensVaultAndDespawnsOnlyThatKey",
              "GW_Devpirot.Tests.LabItemRuntimePlayModeTests.OtherEightLabKeys_DoNotOpenOrDespawn",
              "GW_Devpirot.Tests.LabItemRuntimePlayModeTests.InitializeRound_KeepsSmallKeyRedAcrossTicks"],
  include_failed_tests=true
)
```

Expected: 테스트 모드는 현재 씬의 `m_testCorrectLabKeyIdentity=CardRed`를 사용하므로 `InitializeRound_KeepsSmallKeyRedAcrossTicks`가 `CardRed` 대 `SmallKeyRed` 비교로 결정적으로 FAIL한다.

- [ ] **Step 3: GameManager 최소 구현**

다음 직렬화 필드를 제거하고 함정 필드만 유지한다.

```csharp
[SerializeField] private VaultKeyColor m_testTrapKeyColor = VaultKeyColor.Blue;
```

`CorrectKeyColor` 네트워크 프로퍼티를 제거하고 다음 두 프로퍼티는 유지한다.

```csharp
/// <summary>금고를 여는 올바른 연구소 열쇠 식별자를 반환합니다.</summary>
[Networked]
public LabKeyIdentity CorrectLabKeyIdentity { get; set; }

/// <summary>체포 마감을 앞당기는 함정 열쇠 색상을 반환합니다.</summary>
[Networked]
public VaultKeyColor TrapKeyColor { get; set; }
```

`TryOpenVault(VaultKeyColor usedColor)` 전체를 제거한다. `TryOpenVault(LabKeyIdentity usedIdentity)`의 비교는 다음처럼 고정 정답을 방어적으로 함께 검사한다.

```csharp
if (!RoundRequestPolicy.CanMutate(Runner.IsServer, CurrentState == GameState.Playing, ObjectivePhase)
    || ObjectivePhase != RoundObjectivePhase.Locked
    || CorrectLabKeyIdentity != LabKeyIdentity.SmallKeyRed
    || usedIdentity != LabKeyIdentity.SmallKeyRed)
{
    return false;
}
```

`InitializeRoundObjective()`를 다음 구조로 변경한다.

```csharp
private void InitializeRoundObjective()
{
    if (m_isTestMode)
    {
        StartMinuteOfDay = (m_testStartHour * 60) + m_testStartMinute;
        ElapsedGameMinutes = 0;
        ArrestDeadlineElapsedMinutes = m_testArrestDeadlineElapsedMinutes;
        TrapKeyColor = m_testTrapKeyColor;
    }
    else
    {
        StartMinuteOfDay = UnityEngine.Random.Range(0, 24) * 60;
        ElapsedGameMinutes = 0;
        IReadOnlyList<int> deadlineCandidates = RoundClockRules.ArrestDeadlineCandidates;
        ArrestDeadlineElapsedMinutes =
            deadlineCandidates[UnityEngine.Random.Range(0, deadlineCandidates.Count)];
        TrapKeyColor = RoundKeyRules.DrawTrapColor(UnityEngine.Random.Range);
    }

    CorrectLabKeyIdentity = LabKeyIdentity.SmallKeyRed;
    ObjectivePhase = RoundObjectivePhase.Locked;
}
```

`ValidateRoundObjectiveConfiguration`은 테스트 정답 필드가 사라져 항상 유효하므로 메서드와 `StartGame()`의 호출 블록을 함께 제거한다.

단서 배열의 정답 값을 다음처럼 바꾼다.

```csharp
new RoundClueDTO
{
    Kind = RoundClueKind.CorrectKey,
    IntegerValue = (int)CorrectLabKeyIdentity
},
```

- [ ] **Step 4: 사용 종료된 순수 색상 정답 API 제거**

`RoundObjectiveLogic.cs`에서 `RoundKeyRules.DrawDistinct`와 `RoundObjectiveTransition.TryOpenVault(...VaultKeyColor...)`를 제거한다. Task 1의 `DrawTrapColor`와 `TryApplyTrapPenalty`는 유지한다.

- [ ] **Step 5: downstream 테스트의 색상 개방 호출을 연구소 개방으로 교체**

`RoundObjectivePlayModeTests`에서 상태를 직접 `VaultOpened`로 준비하던 모든 호출:

```csharp
gameManager.TryOpenVault(gameManager.CorrectKeyColor)
```

을 다음으로 교체한다.

```csharp
gameManager.TryOpenVault(LabKeyIdentity.SmallKeyRed)
```

파일 using에 다음을 추가한다.

```csharp
using GW_Devpirot.Items.Lab;
```

`CorrectKey_OpensVaultDisablesDoorAndDespawnsKeyOnce`는 Task 4에서 제거하고 `LabItemRuntimePlayModeTests.SmallKeyRed_OpensVaultAndDespawnsOnlyThatKey`가 해당 접촉 계약을 소유하게 한다. `UnrelatedKeyAndAlreadyOpenVault_IgnoreContactAndKeepKeys`는 `LegacyKeyAndAlreadyOpenVault_IgnoreContactAndKeepKeys`로 이름을 바꾸고 비함정 legacy 색상을 사용한다.

`FindUnrelatedColor`를 다음 helper로 교체한다.

```csharp
private static VaultKeyColor FindNonTrapColor(GameManager gameManager)
{
    foreach (VaultKeyColor color in System.Enum.GetValues(typeof(VaultKeyColor)))
    {
        if (color != gameManager.TrapKeyColor)
        {
            return color;
        }
    }

    Assert.Fail("함정이 아닌 legacy 열쇠 색상이 필요합니다.");
    return default;
}
```

모든 `FindUnrelatedColor(gameManager)` 호출을 `FindNonTrapColor(gameManager)`로 바꾼다.

`GameManagerRoundIntegrationPlayModeTests.ProductionRound_UsesActualGameManagerBoundaries`에서 색상 정답 API assertion을 제거하고 다음 assertion을 단서 수신 직후 추가한다.

```csharp
Assert.That(
    gameManager.CorrectLabKeyIdentity,
    Is.EqualTo(LabKeyIdentity.SmallKeyRed));
RoundClueDTO correctKeyClue = clueHandler.Clues.Single(
    clue => clue.Kind == RoundClueKind.CorrectKey);
Assert.That(
    correctKeyClue.IntegerValue,
    Is.EqualTo((int)LabKeyIdentity.SmallKeyRed));
```

Waiting 및 terminal 상태의 개방 거부 assertion은 다음처럼 바꾼다.

```csharp
Assert.That(gameManager.TryOpenVault(LabKeyIdentity.SmallKeyRed), Is.False);
```

파일 using에 다음을 추가한다.

```csharp
using GW_Devpirot.Items.Lab;
```

Task 3의 결정적 RED 준비를 위해 `LegacyVaultKey_NonTrap_DoesNotOpenOrDespawn`에 넣었던 다음 줄은 `CorrectKeyColor` 제거와 함께 삭제한다.

```csharp
gameManager.CorrectKeyColor = nonTrapColor;
```

- [ ] **Step 6: 정적 잔여 참조 검사**

```bash
rg -n "CorrectKeyColor|m_testCorrectKeyColor|m_testCorrectLabKeyIdentity|TryOpenVault\\(VaultKeyColor|DrawDistinct" Assets/_Game --glob '*.cs'
```

Expected: 출력 없음. `GameScene.unity`의 직렬화 잔여값은 Task 5에서 제거하므로 이 명령은 C#만 검사한다.

- [ ] **Step 7: GREEN 컴파일 및 대상 테스트 실행**

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.RoundObjectiveLogicTests",
              "GW_Devpirot.Tests.Items.LabKeyRulesTests"],
  include_failed_tests=true
)
```

```text
run_tests(
  mode="PlayMode",
  test_names=["GW_Devpirot.Tests.LabItemRuntimePlayModeTests",
              "GW_Devpirot.Tests.RoundObjectivePlayModeTests",
              "GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests"],
  include_failed_tests=true
)
```

Expected: 다섯 fixture 모두 PASS, 컴파일 완료, Console Error 0. 테스트 결과에는 `SmallKeyRed` 고정, 8종 오답 유지, legacy 개방 차단과 함정 유지가 포함된다.

- [ ] **Step 8: Task 4 커밋**

```bash
git add -- Assets/_Game/Tests/EditMode/Items/LabKeyRulesTests.cs Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs
git diff --cached --check
git diff --cached --name-status
git commit -m "기능: 빨간 소형 열쇠를 유일한 금고 정답으로 고정"
```

Expected: 열거한 여섯 파일만 커밋된다.

---

### Task 5: GameScene 직렬화 잔여값을 Unity Editor로 정리

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/GameSceneGameClearContractTests.cs:20-193`
- Modify: `Assets/_Game/Scenes/GameScene.unity:6758-6788`

- [ ] **Step 1: 씬 직렬화 RED 계약 테스트 작성**

`GameSceneGameClearContractTests`에 다음 테스트를 추가한다.

```csharp
/// <summary>
/// [기능]: GameScene GameManager가 고정 연구소 정답 계약의 직렬화 상태만 유지하는지 검증합니다.
/// [작성자]: 윤승종
/// [수정 날짜]: 2026-07-27
/// [마지막 수정 작성자]: 윤승종
/// [수정 내용]: 제거된 색상·테스트 정답 필드와 유지할 함정 필드를 검사합니다.
/// </summary>
[Test]
public void GameScene_GameManagerSerialization_UsesFixedLabKeyContract()
{
    Scene gameScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
    try
    {
        GameManager gameManager = FindGameManagerInScene(gameScene);
        Assert.That(gameManager, Is.Not.Null);
        var serialized = new SerializedObject(gameManager);

        Assert.That(serialized.FindProperty("m_testCorrectKeyColor"), Is.Null);
        Assert.That(serialized.FindProperty("m_testCorrectLabKeyIdentity"), Is.Null);
        Assert.That(serialized.FindProperty("m_testTrapKeyColor"), Is.Not.Null);
    }
    finally
    {
        EditorSceneManager.CloseScene(gameScene, true);
    }
}
```

씬 YAML 잔여 키 자체를 검사하는 테스트를 같은 fixture에 추가한다.

```csharp
[Test]
public void GameScene_Yaml_HasNoRemovedCorrectKeyFields()
{
    string yaml = System.IO.File.ReadAllText(ScenePath);

    Assert.That(yaml, Does.Not.Contain("m_testCorrectKeyColor:"));
    Assert.That(yaml, Does.Not.Contain("m_testCorrectLabKeyIdentity:"));
    Assert.That(yaml, Does.Not.Contain("_CorrectKeyColor:"));
    Assert.That(yaml, Does.Contain("m_testTrapKeyColor:"));
    Assert.That(yaml, Does.Contain("_CorrectLabKeyIdentity:"));
    Assert.That(yaml, Does.Contain("_TrapKeyColor:"));
}
```

- [ ] **Step 2: RED 씬 계약 실행**

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.GameSceneGameClearContractTests.GameScene_GameManagerSerialization_UsesFixedLabKeyContract",
              "GW_Devpirot.Tests.GameSceneGameClearContractTests.GameScene_Yaml_HasNoRemovedCorrectKeyFields"],
  include_failed_tests=true
)
```

Expected: Unity 직렬화 API의 제거 필드 assertion은 새 스크립트 컴파일 후 PASS할 수 있지만 YAML 테스트는 기존 세 잔여 키 때문에 FAIL한다.

- [ ] **Step 3: Unity Editor에서 GameScene 재직렬화**

정확한 MCP 인스턴스에서 다음 순서로 실행한다.

```text
manage_scene(action="load", path="Assets/_Game/Scenes/GameScene.unity")
manage_scene(action="save", path="Assets/_Game/Scenes/GameScene.unity")
```

Expected: Unity가 현재 `GameManager` 직렬화 정의로 씬을 저장한다. YAML에서 `m_testCorrectKeyColor`, `m_testCorrectLabKeyIdentity`, `_CorrectKeyColor`만 사라지고 `m_testTrapKeyColor`, `_CorrectLabKeyIdentity`, `_TrapKeyColor`와 9종 연구소 키 배치는 유지된다.

- [ ] **Step 4: 씬 diff와 9종 키 보존 검사**

```bash
git diff -- Assets/_Game/Scenes/GameScene.unity
rg -n "m_testCorrectKeyColor|m_testCorrectLabKeyIdentity|_CorrectKeyColor" Assets/_Game/Scenes/GameScene.unity
rg -n "m_testTrapKeyColor|_CorrectLabKeyIdentity|_TrapKeyColor" Assets/_Game/Scenes/GameScene.unity
```

Expected: 첫 번째 `rg`는 출력 없음. 두 번째 `rg`는 유지 필드 3개를 찾는다. 씬 diff에 오브젝트 이동, 키 삭제, prefab override 변경 또는 무관한 재직렬화가 있으면 저장을 커밋하지 않고 메인 에이전트에 보고한다.

- [ ] **Step 5: GREEN 씬 계약 전체 실행**

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.GameSceneGameClearContractTests"],
  include_failed_tests=true
)
```

Expected: 새 직렬화 테스트와 기존 9종 키 구역 배치·엘리베이터 참조 테스트가 모두 PASS하고 Console Error 0.

- [ ] **Step 6: Task 5 커밋**

```bash
git add -- Assets/_Game/Tests/EditMode/GameSceneGameClearContractTests.cs Assets/_Game/Scenes/GameScene.unity
git diff --cached --check
git diff --cached --name-status
git commit -m "씬: 고정 금고 정답 직렬화 정리"
```

Expected: 테스트와 GameScene 두 파일만 커밋되고 기존 `.DS_Store`는 포함되지 않는다.

---

### Task 6: 승인 범위 최종 검증과 메인 에이전트 독립 리뷰

**Files:**
- Review: `Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs`
- Review: `Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs`
- Review: `Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs`
- Review: `Assets/_Game/Scripts/08_Props/VaultController.cs`
- Review: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Review: `Assets/_Game/Scenes/GameScene.unity`
- Review: 이 계획에서 수정한 관련 EditMode·PlayMode 테스트

- [ ] **Step 1: 전체 잔여 참조와 diff 범위 검사**

```bash
rg -n "CorrectKeyColor|m_testCorrectKeyColor|m_testCorrectLabKeyIdentity|TryOpenVault\\(VaultKeyColor|DrawDistinct" Assets/_Game
git diff --check origin/dev...HEAD
git diff --name-status origin/dev...HEAD
git status --short
```

Expected:

- 제거 대상 검색 결과 없음.
- `git diff --check` 출력 없음.
- 변경 파일은 이 계획의 allowlist와 승인된 설계·계획 문서뿐이다.
- `.DS_Store`는 미커밋 사용자 변경으로 남고 구현 커밋에 포함되지 않는다.

- [ ] **Step 2: Unity 컴파일과 Console 확인**

대상 exact MCP 인스턴스에서 스크립트 refresh/compile을 요청하고 `editor/state`가 다시 `ready_for_tools=true`가 될 때까지 확인한 뒤 다음을 실행한다.

```text
read_console(action="get", types=["error"], count="50", include_stacktrace=true)
```

Expected: 컴파일 완료, Console Error 0. exact match/ready 조건이 중간에 깨지면 이후 검증을 중단하고 남은 항목을 `not_run`으로 기록한다.

- [ ] **Step 3: 승인된 EditMode 회귀 묶음 실행**

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.RoundObjectiveLogicTests",
              "GW_Devpirot.Tests.Items.LabKeyRulesTests",
              "GW_Devpirot.Tests.InGameHUDLogicTests",
              "GW_Devpirot.Tests.RoundClueDistributorTests",
              "GW_Devpirot.Tests.PlayerRoundClueHandlerTests",
              "GW_Devpirot.Tests.GameSceneGameClearContractTests"],
  include_failed_tests=true
)
```

Expected: 모든 지정 fixture PASS, failed 0.

- [ ] **Step 4: 승인된 PlayMode 회귀 묶음 실행**

```text
run_tests(
  mode="PlayMode",
  test_names=["GW_Devpirot.Tests.LabItemRuntimePlayModeTests",
              "GW_Devpirot.Tests.RoundObjectivePlayModeTests",
              "GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests"],
  include_failed_tests=true
)
```

Expected: 모든 지정 fixture PASS, failed 0. `SmallKeyRed` 유일 개방, 다른 8종 유지, legacy 개방 차단, legacy 함정 페널티, 단서 payload와 중복 접촉 계약을 모두 포함한다.

- [ ] **Step 5: 메인 에이전트 독립 정적 리뷰**

메인 에이전트는 Antigravity CLI 완료 보고를 받은 뒤 다음 항목을 소스와 diff로 직접 확인한다.

```text
1. GameManager가 일반/테스트 모드 모두 SmallKeyRed를 한 번 설정하는가
2. VaultController에 legacy 개방 경로가 남지 않았는가
3. legacy TrapKeyColor 성공 시에만 penalty와 Despawn이 발생하는가
4. CorrectKey.IntegerValue가 LabKeyIdentity이고 TrapKey는 VaultKeyColor인가
5. 실패한 접촉의 NetworkId 예약이 해제되는가
6. GameScene에서 제거 필드만 정리되고 9종 키 배치가 보존됐는가
7. 관련 없는 파일과 사용자 .DS_Store 변경이 커밋에서 제외됐는가
```

Expected: 중요 지적 없음. 중요 지적이 있으면 같은 Antigravity CLI Gemini Flash medium 구현 주체에게 정확한 파일과 지적을 반환하고, 수정 뒤 해당 Task 테스트와 메인 에이전트 재리뷰를 반복한다.

- [ ] **Step 6: 최종 상태 보고**

최종 보고에는 다음 항목을 실제 실행 결과와 커밋 해시로 기록한다.

```text
변경 파일: 이 계획의 allowlist와 실제 git diff가 일치하는 파일 목록
구현 커밋: Task 1~5에서 생성된 실제 커밋 해시와 제목
컴파일: passed 또는 exact Editor/MCP 미준비로 not_run
EditMode: passed와 실행 fixture 목록 또는 exact Editor/MCP 미준비로 not_run
PlayMode: passed와 실행 fixture 목록 또는 exact Editor/MCP 미준비로 not_run
정적 리뷰: passed 또는 같은 Antigravity CLI 구현 주체가 수정한 지적과 재리뷰 결과
Player Build: not_run (범위 제외)
멀티프로세스: not_run (범위 제외)
남은 위험: Player Build 및 실제 Host/Client 별도 프로세스 동작은 검증되지 않음
git status: 기존 .DS_Store 변경과 승인 범위 밖 경로의 실제 상태
```

Expected: 실행한 증거만 `passed`로 기록한다. exact Editor/MCP가 준비되지 않은 경우 컴파일과 모든 Unity 테스트를 `not_run`으로 보고하며 완료로 과장하지 않는다.

---

## 구현 인계

이 계획을 실행할 때 메인 에이전트는 임의 실행 옵션을 다시 선택하지 않는다. 사용자가 구현 주체를 **Antigravity CLI Gemini Flash medium**으로 지정했으므로, 전체 계획 승인 뒤 해당 구현 주체에게 Task 1부터 순서대로 전달한다. 각 Task는 RED → 최소 구현 → GREEN → allowlist 커밋 순서를 지키며, 메인 에이전트가 매 Task의 diff를 독립 정적 리뷰한다.

전용 `GW_Devpirot` linked worktree Editor/MCP가 exact match 및 `ready_for_tools=true`가 아니면 Antigravity CLI 구현을 파견하지 않고 Unity 쓰기·컴파일·테스트를 모두 중단한다. Player Build와 별도 프로세스 멀티플레이는 어떤 Task에서도 실행하지 않는다.
