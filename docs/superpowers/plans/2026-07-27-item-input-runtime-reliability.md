# Item Input Runtime Reliability Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 가치 아이템의 반복 B 수납과 E 카메라 정면 투척을 실제 Fusion 입력 틱과 실제 저장 트랜잭션으로 재현 가능하게 만들고, 검증할 수 없는 상태를 완료로 판정하지 않는다.

**Architecture:** `PlayerInputHandler.Update()`의 프레임 폴링에 의존하지 않고 `NetworkManager.OnInput()`이 Fusion 입력을 만들 때 활성 `StoreInBag` 액션을 직접 샘플링한다. 서버 측 반복 입력 규칙은 순수 상태 머신으로 분리하여 `수납 성공 → release 대기 → release 소비 → 새 press 허용`을 Unity Input System 장치 주입 없이 검증한다. 실제 `GameManager.TryStoreLoot()` 통합 테스트 픽스처는 NetworkObject가 Spawn된 뒤에만 Networked 프로퍼티를 읽도록 안정화한다.

**Tech Stack:** Unity 6000.3.19f1, Unity Input System, Photon Fusion 2, VContainer, Unity Test Framework, UniTask

## Global Constraints

- 작업 위치는 `/private/tmp/gw-gameplay-regression-fixes`로 고정한다.
- Unity MCP는 `gw-gameplay-regression-fixes@3ef3074f6414e99f`, `projectRoot=/private/tmp/gw-gameplay-regression-fixes`, `ready_for_tools=true`일 때만 사용한다.
- 가치 아이템은 보고 있는 것만으로 수집되지 않는다.
- 손에 든 가치 아이템은 B 새 입력으로 즉시 가방에 저장한다.
- 손에 들지 않은 가치 아이템은 B를 1.5초 유지해야 가방에 저장한다.
- 저장 성공 후 B를 실제로 놓기 전에는 다음 아이템 수집을 시작하지 않는다.
- 손에 든 가치 아이템은 E로만 던지고 네트워크 카메라 Yaw/Pitch 정면으로 나간다.
- 마우스 Throw는 손에 든 가치 아이템을 던지지 않는다.
- 이모지 아이템만 기존 자동 획득 경로를 유지한다.
- 목업 이미지를 UI로 직접 배치하지 않는다.
- Player Build와 외부 CI는 수행하지 않는다.
- 기존 Unity 자동 생성 dirty 파일은 stage하거나 수정하지 않는다.

---

### Task 1: Fusion 입력 틱에서 B 상태 직접 샘플링

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInputHandler.cs`
- Modify: `Assets/_Game/Scripts/02_Network/NetworkManager.cs`
- Test: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

**Interfaces:**
- Produces: `public bool TryReadStoreInBagPressed(out bool isPressed)`
- Consumes: `PlayerInput.currentActionMap`, `InputAction.IsPressed()`

- [ ] **Step 1: 프레임 Update 없이 현재 액션 상태를 읽는 실패 테스트 작성**

```csharp
[Test]
public void StoreInBagSample_UsesCurrentActionStateWithoutUpdateCallback()
{
    PlayerInputHandler handler = GetLocalInputHandler();
    SetPrivateField(handler, "m_playerInput", null);

    Assert.IsFalse(handler.TryReadStoreInBagPressed(out bool pressed));
    Assert.IsFalse(pressed);
}
```

이 테스트는 우선 공개 샘플링 API 부재로 실패해야 한다. Input System 가상 키보드 이벤트를 주입하는 테스트는 만들지 않는다.

- [ ] **Step 2: RED 확인**

Run:

```text
Unity Test Runner PlayMode:
GW_Devpirot.Tests.InventoryLogicPrecisionTest.StoreInBagSample_UsesCurrentActionStateWithoutUpdateCallback
```

Expected: `TryReadStoreInBagPressed`가 없어 컴파일 실패.

- [ ] **Step 3: 입력 샘플링 API 구현**

```csharp
public bool TryReadStoreInBagPressed(out bool isPressed)
{
    isPressed = false;
    if (IsInputBlocked()
        || !isActiveAndEnabled
        || m_playerInput == null
        || !m_playerInput.isActiveAndEnabled
        || m_playerInput.currentActionMap == null)
    {
        return false;
    }

    InputAction action = m_playerInput.currentActionMap.FindAction("StoreInBag", false);
    if (action == null || !action.enabled)
    {
        return false;
    }

    isPressed = action.IsPressed();
    return true;
}
```

`Update()`에 임시로 추가된 `SynchronizeStoreInBagInput()` 호출과 메서드는 제거한다. `OnDisable()`의 `StoreInBagInput=false`는 유지한다.

- [ ] **Step 4: Fusion 입력 생성 시점에 샘플 적용**

`NetworkManager.PopulateInputData`에서 B 비트를 설정하기 직전에 다음 코드를 사용한다.

```csharp
bool storeInBagPressed = LocalInput.StoreInBagInput;
if (LocalInput.TryReadStoreInBagPressed(out bool sampledStoreInBag))
{
    storeInBagPressed = sampledStoreInBag;
}

data.Buttons.Set(MyButtons.StoreInBag, storeInBagPressed);
```

샘플링 가능할 때는 현재 액션 상태가 권위값이고, 액션이 아직 초기화되지 않은 스폰 직후에만 기존 콜백 값을 사용한다.

- [ ] **Step 5: GREEN과 컴파일 확인**

Run:

```text
Unity script compilation
Unity Console filter: Error
```

Expected: 컴파일 완료, Error 0건.

---

### Task 2: 반복 B 입력을 순수 상태 머신으로 분리

**Files:**
- Create: `Assets/_Game/Scripts/03_Player/Logic/BagStoreInputGate.cs`
- Create: `Assets/_Game/Scripts/03_Player/Logic/BagStoreInputGate.cs.meta`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Test: `Assets/_Game/Tests/EditMode/BagStoreInputGateTests.cs`
- Create: `Assets/_Game/Tests/EditMode/BagStoreInputGateTests.cs.meta`

**Interfaces:**
- Produces: `BagStoreInputDecision BagStoreInputGate.Evaluate(bool releaseRequired, bool isPressed, bool wasPressed)`
- Consumes: 현재 B 상태와 edge 상태

- [ ] **Step 1: 두 번째 입력까지 포함하는 실패 테스트 작성**

```csharp
[Test]
public void SuccessfulStore_RequiresRelease_ThenAllowsSecondPress()
{
    bool releaseRequired = true;

    BagStoreInputDecision held = BagStoreInputGate.Evaluate(releaseRequired, true, false);
    Assert.IsTrue(held.BlockInput);
    Assert.IsTrue(held.ReleaseRequired);

    BagStoreInputDecision released = BagStoreInputGate.Evaluate(held.ReleaseRequired, false, false);
    Assert.IsTrue(released.BlockInput);
    Assert.IsFalse(released.ReleaseRequired);

    BagStoreInputDecision secondPress = BagStoreInputGate.Evaluate(released.ReleaseRequired, true, true);
    Assert.IsFalse(secondPress.BlockInput);
    Assert.IsTrue(secondPress.AllowStore);
}
```

- [ ] **Step 2: RED 확인**

Run:

```text
Unity Test Runner EditMode:
GW_Devpirot.Tests.BagStoreInputGateTests.SuccessfulStore_RequiresRelease_ThenAllowsSecondPress
```

Expected: 타입 부재로 실패.

- [ ] **Step 3: 최소 상태 머신 구현**

```csharp
namespace GW_Devpirot.Player.Logic
{
    public readonly struct BagStoreInputDecision
    {
        public BagStoreInputDecision(bool releaseRequired, bool blockInput, bool allowStore)
        {
            ReleaseRequired = releaseRequired;
            BlockInput = blockInput;
            AllowStore = allowStore;
        }

        public bool ReleaseRequired { get; }
        public bool BlockInput { get; }
        public bool AllowStore { get; }
    }

    public static class BagStoreInputGate
    {
        public static BagStoreInputDecision Evaluate(
            bool releaseRequired,
            bool isPressed,
            bool wasPressed)
        {
            if (releaseRequired)
            {
                return isPressed
                    ? new BagStoreInputDecision(true, true, false)
                    : new BagStoreInputDecision(false, true, false);
            }

            return new BagStoreInputDecision(false, false, isPressed && wasPressed);
        }
    }
}
```

- [ ] **Step 4: 서버 입력 분기를 상태 머신에 연결**

`PlayerInteractionController.ProcessPressedInput`의 release latch 블록을 `BagStoreInputGate.Evaluate` 결과로 교체한다. `BlockInput`이면 `ResetPendingBagStore()` 후 반환하고, `ReleaseRequired`를 `[Networked] m_storeInBagReleaseRequired`에 기록한다. 손에 든 아이템은 `AllowStore`일 때만 즉시 저장한다.

- [ ] **Step 5: 상태 머신 전체 GREEN 확인**

Run:

```text
Unity Test Runner EditMode:
GW_Devpirot.Tests.BagStoreInputGateTests
```

Expected: 전체 통과.

---

### Task 3: 실제 저장 트랜잭션 픽스처 안정화

**Files:**
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

**Interfaces:**
- Produces: `LoadSpawnedGameManagerForBagStoreAsync()`
- Consumes: `NetworkRunner.LoadScene`, `GameManager.Object.IsValid`, `GameManager.CurrentState`

- [ ] **Step 1: Spawn 전 Networked 프로퍼티 접근을 검출하는 실패 테스트 작성**

```csharp
[UnityTest]
public IEnumerator BagStoreFixture_DoesNotReadGameManagerBeforeSpawned() =>
    UniTask.ToCoroutine(async () =>
    {
        GameManager gameManager = await LoadSpawnedGameManagerForBagStoreAsync();
        Assert.IsNotNull(gameManager);
        Assert.IsNotNull(gameManager.Object);
        Assert.IsTrue(gameManager.Object.IsValid);
        Assert.DoesNotThrow(() => _ = gameManager.CurrentState);
    });
```

- [ ] **Step 2: 현재 픽스처로 RED 확인**

Run:

```text
Unity Test Runner PlayMode:
GW_Devpirot.Tests.InventoryLogicPrecisionTest.BagStoreFixture_DoesNotReadGameManagerBeforeSpawned
```

Expected: 수정 전에는 `GameManager.CurrentState before Spawned` 예외 또는 10초 timeout으로 실패.

- [ ] **Step 3: 준비 조건을 Spawn 상태 중심으로 재작성**

`LoadGameSceneForAuthoritativeBagStoreAsync`를 `LoadSpawnedGameManagerForBagStoreAsync`로 이름 변경하고 다음 순서를 강제한다.

```csharp
await gameSceneLoad;

GameManager gameManager = null;
await UniTask.WaitUntil(() =>
{
    gameManager = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
    return gameManager != null
        && gameManager.Object != null
        && gameManager.Object.IsValid
        && gameManager.Runner == m_runner;
}).Timeout(TimeSpan.FromSeconds(k_NetworkConditionTimeoutSeconds));

gameManager.NetworkManagerInjected = m_networkManager;
SetPrivateField(m_networkManager, "m_gameManager", gameManager);
```

VContainer entry point가 Spawn 전 `CurrentState`를 읽는다면 테스트용 additive scene load를 중단하고, 기존 실행 중인 Runner가 GameScene을 활성 scene으로 로드한 다음 fixture player를 다시 연결하는 단일 scene 경로로 바꾼다. 두 경로를 혼합하지 않는다.

- [ ] **Step 4: 실제 1회 및 반복 저장 테스트 작성**

```csharp
[UnityTest]
public IEnumerator BagStore_ReleaseThenSecondPress_StoresTwoDistinctItems() =>
    UniTask.ToCoroutine(async () =>
    {
        GameManager gameManager = await LoadSpawnedGameManagerForBagStoreAsync();
        PlayerInteractionController interaction = GetInteractionController();

        NetworkObject first = SpawnBagPickup(CreateBagItem(8301, 10, 10), ForwardPickupPosition());
        await StoreHeldItemWithB(interaction, first);
        Assert.AreEqual(8301, m_inventory.BagItems[0].ItemID);

        InvokePressedInputHandler(interaction, default, default);

        NetworkObject second = SpawnBagPickup(CreateBagItem(8302, 10, 10), ForwardPickupPosition());
        await StoreHeldItemWithB(interaction, second);
        Assert.AreEqual(8302, m_inventory.BagItems[1].ItemID);
    });
```

- [ ] **Step 5: 실제 수납 관련 테스트 실행**

Run:

```text
Test_09_07B_HeldItem_StoreInBagPressed_StoresImmediately
Test_09_07F_HeldItem_StoreInBagPressed_IgnoresPickupCooldown
Test_09_21_BagStoreHold_Hold1_5s_StoresLootOnce
BagStore_ReleaseThenSecondPress_StoresTwoDistinctItems
```

Expected: 4/4 통과, timeout 0, `CurrentState before Spawned` 0.

---

### Task 4: 카메라 정면 투척과 입력 전체 회귀 게이트

**Files:**
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

**Interfaces:**
- Consumes: `NetworkInputData.Yaw`, `NetworkInputData.Pitch`, `HandleThrow`
- Produces: 최종 검수 결과

- [ ] **Step 1: 투척 방향 계약 유지 확인**

제품 코드는 다음 계산을 유지한다.

```csharp
Quaternion lookRotation = Quaternion.Euler(data.Pitch, data.Yaw, 0f);
Vector3 throwDir = lookRotation * Vector3.forward;
```

`m_playerController.transform.forward`나 수평 투영으로 되돌리지 않는다.

- [ ] **Step 2: 최종 집중 테스트 실행**

Run:

```text
Test_09_07A_HeldItem_InteractPressed_ThrowsHeldItem
Test_09_07AA_HeldItem_InteractPressed_ThrowsAlongNetworkCameraForward
Test_09_07B_HeldItem_StoreInBagPressed_StoresImmediately
Test_09_07E_HeldValueItem_ThrowPressed_DoesNotThrowHeldItem
Test_09_07F_HeldItem_StoreInBagPressed_IgnoresPickupCooldown
Test_09_07G_StoreInBagLatch_RequiresReleaseBeforeAimedHoldCanStart
Test_09_07H_AimedHoldStoreSuccess_RequiresReleaseBeforeNextTargetHold
Test_09_07I_UnspawnedEmojiCandidate_DoesNotAbortRemainingNetworkTick
Test_09_21_BagStoreHold_Hold1_5s_StoresLootOnce
BagStore_ReleaseThenSecondPress_StoresTwoDistinctItems
```

Expected: 10/10 통과.

- [ ] **Step 3: 완료 게이트 확인**

```text
Unity script compilation: complete
Unity Console Error: 0
git diff --check: exit 0
Player Build: not_run
External CI: not_run
```

10개 중 하나라도 실행 불가, timeout, fixture error, 또는 실패이면 기능은 `미해결`로 판정하고 커밋·병합하지 않는다.

- [ ] **Step 4: 선택적 커밋 준비**

성공했을 때만 다음 파일을 명시적으로 stage한다.

```bash
git add \
  Assets/_Game/Scripts/02_Network/NetworkManager.cs \
  Assets/_Game/Scripts/03_Player/PlayerInputHandler.cs \
  Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs \
  Assets/_Game/Scripts/03_Player/Logic/BagStoreInputGate.cs \
  Assets/_Game/Scripts/03_Player/Logic/BagStoreInputGate.cs.meta \
  Assets/_Game/Tests/EditMode/BagStoreInputGateTests.cs \
  Assets/_Game/Tests/EditMode/BagStoreInputGateTests.cs.meta \
  Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
git diff --cached --check
```

Expected: Unity 자동 생성 파일과 ThirdParty 파일이 staged 목록에 없어야 한다.
