# 게임 시작 이모지 미지급 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 인게임 라운드 시작 시 플레이어 핫바에 이모지가 자동 지급되지 않도록 한다.

**Architecture:** `GameManager`의 서버 틱에서 시작 로드아웃 지급 경로를 제거하고, 더 이상 사용되지 않는 지급 상태와 메서드를 함께 삭제한다. 시작 로드아웃 데이터와 스테이지 수용량 검증은 유지하며 통합 테스트의 기대값만 시작 이모지 0장으로 변경한다.

**Tech Stack:** Unity 6000.3.19f1, C#, Photon Fusion, NUnit/Unity Test Framework

## Global Constraints

- 월드 이모지 자동 획득·투척·부착·폭발 시스템은 변경하지 않는다.
- `m_startingEmojiLoadout`, `EmojiStartingLoadoutData`, 스테이지 수용량 검증은 유지한다.
- GameScene 직렬화와 HUD 첫 등장 연출을 변경하지 않는다.
- 사용자의 별도 요청 전에는 테스트, Unity 컴파일과 PlayMode 검증을 실행하지 않는다.
- 기존 더티 파일은 선택 커밋에서 제외한다.

---

### Task 1: GameManager 시작 지급 경로 제거

**Files:**
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`

**Interfaces:**
- Preserves: `public bool ValidateItemAcquisitionConfiguration(out string error)`
- Removes: `private void TryGrantStartingEmojiLoadout()`
- Removes: `private bool m_hasGrantedStartingLoadout`

- [ ] **Step 1: 서버 틱의 지급 호출 제거**

`FixedUpdateNetwork()`의 서버 분기를 다음 순서로 유지한다.

```csharp
SynchronizePlayerSpawnerState();
TryDistributeRoundClues();
UpdateGameState();
UpdateGameClock();
```

`TryGrantStartingEmojiLoadout();`만 제거한다.

- [ ] **Step 2: 지급 완료 상태 제거**

다음 필드와 라운드 시작 초기화 코드를 제거한다.

```csharp
private bool m_hasGrantedStartingLoadout;
```

```csharp
m_hasGrantedStartingLoadout = false;
```

- [ ] **Step 3: 시작 지급 메서드 전체 제거**

`TryGrantStartingEmojiLoadout()` 메서드 전체를 삭제한다. `CaptureInitialRoundPlayers()`와 이후 메서드는 유지한다.

- [ ] **Step 4: 정적 검토**

```bash
rg -n "TryGrantStartingEmojiLoadout|m_hasGrantedStartingLoadout" Assets/_Game/Scripts/01_Managers/GameManager.cs
rg -n "TryDistributeRoundClues|UpdateGameState|UpdateGameClock" Assets/_Game/Scripts/01_Managers/GameManager.cs
```

기대 결과: 첫 명령은 결과 없음, 두 번째 명령은 기존 서버 틱 호출을 포함한다.

### Task 2: 라운드 통합 테스트 계약 변경

**Files:**
- Modify: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`

**Interfaces:**
- Produces: 게임 시작 후 이모지 종류·수량 0 계약
- Preserves: `PlayerInventory.Internal_CanGrantStartingLoadout(EmojiStartingLoadoutData)`

- [ ] **Step 1: ProductionRound 기대값 변경**

`ProductionRound_UsesActualGameManagerBoundaries`의 시작 인벤토리 검증을 다음으로 변경한다.

```csharp
Assert.That(emojiTypeCount, Is.EqualTo(0), "게임 시작 시 이모지 카드는 자동 지급되지 않아야 합니다.");
Assert.That(totalEmojiCards, Is.EqualTo(0), "게임 시작 시 핫바의 이모지 카드 총 수량은 0이어야 합니다.");
```

- [ ] **Step 2: 미지급 유지 테스트로 교체**

`TryGrantStartingEmojiLoadout_IsIdempotent`를 다음 계약으로 교체한다.

```csharp
[UnityTest]
public IEnumerator StartingEmojiLoadout_RemainsEmptyAcrossNetworkTicks() => UniTask.ToCoroutine(async () =>
{
    await StartGameSceneAsync(false);
    PlayerRef localPlayer = m_runner.LocalPlayer;
    NetworkObject playerObject = await WaitForPlayerObjectAsync(localPlayer);
    PlayerInventory inventory = playerObject.GetComponentInChildren<PlayerInventory>();

    for (int frame = 0; frame < 10; frame++)
    {
        await UniTask.DelayFrame(1);
    }

    int totalCards = 0;
    for (int index = 0; index < inventory.Items.Length; index++)
    {
        if (!inventory.Items[index].IsEmpty)
        {
            totalCards += inventory.Items[index].Amount;
        }
    }

    Assert.That(totalCards, Is.EqualTo(0), "여러 네트워크 틱 이후에도 시작 아이템이 자동 지급되면 안 됩니다.");
});
```

- [ ] **Step 3: 인벤토리 사전 검증 테스트 이름 정리**

`TryGrantStartingEmojiLoadout_WithFullInventory_FailsCleanly`를 다음 이름으로 변경하고 본문은 유지한다.

```csharp
StartingLoadoutCapacityCheck_WithFullInventory_ReturnsFalse()
```

- [ ] **Step 4: 테스트 실행 보류**

사용자가 검증을 요청할 때 Unity MCP PlayMode에서 `GameManagerRoundIntegrationPlayModeTests`를 실행한다. 이번 구현에서는 테스트 코드를 작성하되 실행하지 않는다.

### Task 3: Unity Refresh, 정적 검수와 선택 커밋

**Files:**
- Review: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Review: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`
- Review unchanged: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: Unity MCP Refresh**

`refresh_unity`를 `compile=none`, `scope=all`, `wait_for_ready=true`로 실행한다.

- [ ] **Step 2: 범위 검수**

```bash
git diff --check -- Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs
git diff -- Assets/_Game/Scenes/GameScene.unity
git diff --name-only
```

GameScene의 기존 사용자 변경은 그대로 남기고 이번 작업에서 추가 변경하지 않는다.

- [ ] **Step 3: 선택 커밋**

```bash
git add -- Assets/_Game/Scripts/01_Managers/GameManager.cs \
  Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs \
  docs/superpowers/plans/2026-07-26-disable-starting-emoji-loadout.md
git commit -m "게임 시작 이모지 자동 지급 제거"
```

- [ ] **Step 4: 검증 경계 기록**

완료 보고에 정적 검토와 Unity MCP `compile=none` Refresh는 수행했고, 테스트·컴파일·PlayMode는 사용자 요청에 따라 보류했음을 명시한다.
