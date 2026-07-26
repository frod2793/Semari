# 이모지 부착 수명 개편 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 이모지 카드가 근접 자동 획득과 재투척을 반복하면서 표면 부착 횟수를 보존하고, 최대 부착 횟수의 충돌에서 피해 없이 폭발 연출 후 삭제되도록 구현한다.

**Architecture:** 부착 횟수 계산은 Unity에 의존하지 않는 `EmojiAttachmentLifetimeRules`에 둔다. `EmojiProjectile`의 Fusion State Authority가 충돌, 횟수 증가, 부착 또는 폭발 상태 전이를 결정하며 프록시는 네트워크 상태에 따라 표현만 갱신한다. `PlayerInteractionController`는 획득과 투척 사이에 `RecoveryCount`를 그대로 전달하고 월드 스폰 성공 이후에만 핫바를 소비한다.

**Tech Stack:** Unity 6000.3.19f1, C#, Photon Fusion, VContainer, NUnit/Unity Test Framework

## Global Constraints

- 벽과 지면을 포함한 모든 유효 표면 부착은 동일하게 누적 횟수를 `1` 증가시킨다.
- 최대 횟수가 `3`이면 1·2차 충돌은 부착 및 회수가 가능하고 3차 충돌에서 폭발·삭제한다.
- 폭발은 시각·사운드 표현만 가지며 데미지와 넉백은 적용하지 않는다.
- 인벤토리 추가 실패 시 월드 이모지를 유지하고 투사체 스폰 실패 시 핫바를 소비하지 않는다.
- 상태 결정과 Despawn은 Fusion State Authority만 수행한다.
- 기존 데칼 최대 12개 제한, 소유자 충돌 제외, HUD 첫 등장 연출은 변경하지 않는다.
- private 필드는 `m_`, Inspector UI 콜백은 `func_`, 로그와 응답은 한국어를 사용한다.
- 신규 및 수정 메서드는 프로젝트의 `xml_documentation_policy=all_methods`에 맞춰 XML 문서를 작성한다.
- 사용자의 별도 지시 전에는 테스트, Unity 컴파일과 PlayMode 검증을 실행하지 않고 정적 검토만 수행한다.

---

## 파일 구조

- Create: `Assets/_Game/Scripts/03_Player/Logic/EmojiAttachmentLifetimeRules.cs`
  - 누적 부착 횟수와 폭발 여부를 계산하는 Pure C# 규칙
- Create: `Assets/_Game/Tests/EditMode/EmojiAttachmentLifetimeRulesTests.cs`
  - 경계값과 잘못된 설정 보정 검증
- Modify: `Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs`
  - 권한 기반 충돌 상태 전이, 폭발 표현, 지연 Despawn
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
  - 회수 시 횟수 증가 제거, 투척 스폰 성공 후 소비
- Modify: `Assets/_Game/Scripts/04_Items/ItemPickup.cs`
  - 직접 수집 경로에서도 횟수를 증가시키지 않고 그대로 전달
- Modify: `Assets/_Game/Scripts/04_Items/EmojiCardData.cs`
  - 최대 부착 횟수의 기본값과 Inspector 최소값을 5와 1로 명확화
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
  - 기존 회수 증가 계약을 부착 증가 계약으로 교체하고 실패 원자성 유지
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`
  - 투사체 프리팹의 필수 물리·회수 계약 유지 확인

### Task 1: 순수 부착 수명 규칙

**Files:**
- Create: `Assets/_Game/Scripts/03_Player/Logic/EmojiAttachmentLifetimeRules.cs`
- Create: `Assets/_Game/Scripts/03_Player/Logic/EmojiAttachmentLifetimeRules.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/EmojiAttachmentLifetimeRulesTests.cs`
- Create: `Assets/_Game/Tests/EditMode/EmojiAttachmentLifetimeRulesTests.cs.meta`

**Interfaces:**
- Consumes: 현재 누적 횟수 `int currentAttachmentCount`, 설정 최대 횟수 `int configuredMaximum`
- Produces: `EmojiAttachmentLifetimeResult EmojiAttachmentLifetimeRules.ResolveNextAttachment(int currentAttachmentCount, int configuredMaximum)`
- Produces: `EmojiAttachmentLifetimeResult.NextAttachmentCount`, `EmojiAttachmentLifetimeResult.ShouldExplode`

- [ ] **Step 1: 실패하는 EditMode 테스트 작성**

```csharp
using GW_Devpirot.Player;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    public sealed class EmojiAttachmentLifetimeRulesTests
    {
        [TestCase(0, 3, 1, false)]
        [TestCase(1, 3, 2, false)]
        [TestCase(2, 3, 3, true)]
        [TestCase(3, 3, 4, true)]
        [TestCase(-1, 3, 1, false)]
        [TestCase(0, 0, 1, true)]
        [TestCase(0, -5, 1, true)]
        public void ResolveNextAttachment_ReturnsClampedCountAndExplosionDecision(
            int currentCount,
            int configuredMaximum,
            int expectedNextCount,
            bool expectedExplosion)
        {
            EmojiAttachmentLifetimeResult result =
                EmojiAttachmentLifetimeRules.ResolveNextAttachment(currentCount, configuredMaximum);

            Assert.AreEqual(expectedNextCount, result.NextAttachmentCount);
            Assert.AreEqual(expectedExplosion, result.ShouldExplode);
        }
    }
}
```

- [ ] **Step 2: 테스트 실행은 사용자 요청 시까지 보류**

실행 예정 방식: Unity MCP `run_tests`에서 `mode=EditMode`,
`filter=GW_Devpirot.Tests.EditMode.EmojiAttachmentLifetimeRulesTests`를 지정한다.

기대 결과: 구현 전에는 타입 미존재로 FAIL, 구현 후에는 모든 케이스 PASS.

- [ ] **Step 3: 최소 Pure C# 규칙 구현**

```csharp
namespace GW_Devpirot.Player
{
    public readonly struct EmojiAttachmentLifetimeResult
    {
        public EmojiAttachmentLifetimeResult(int nextAttachmentCount, bool shouldExplode)
        {
            NextAttachmentCount = nextAttachmentCount;
            ShouldExplode = shouldExplode;
        }

        public int NextAttachmentCount { get; }
        public bool ShouldExplode { get; }
    }

    public static class EmojiAttachmentLifetimeRules
    {
        /// <summary>
        /// [기능]: 다음 유효 표면 부착 횟수와 폭발 여부를 계산합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static EmojiAttachmentLifetimeResult ResolveNextAttachment(
            int currentAttachmentCount,
            int configuredMaximum)
        {
            int safeCurrentCount = currentAttachmentCount < 0 ? 0 : currentAttachmentCount;
            int safeMaximum = configuredMaximum < 1 ? 1 : configuredMaximum;
            int nextCount = safeCurrentCount + 1;
            return new EmojiAttachmentLifetimeResult(nextCount, nextCount >= safeMaximum);
        }
    }
}
```

- [ ] **Step 4: 정적 검토**

`EmojiAttachmentLifetimeRules.cs`가 `UnityEngine`, Fusion 또는 ScriptableObject에 의존하지 않는지 확인한다. 테스트·컴파일은 실행하지 않는다.

- [ ] **Step 5: Task 1 선택 커밋**

```bash
git add -- Assets/_Game/Scripts/03_Player/Logic/EmojiAttachmentLifetimeRules.cs \
  Assets/_Game/Scripts/03_Player/Logic/EmojiAttachmentLifetimeRules.cs.meta \
  Assets/_Game/Tests/EditMode/EmojiAttachmentLifetimeRulesTests.cs \
  Assets/_Game/Tests/EditMode/EmojiAttachmentLifetimeRulesTests.cs.meta
git commit -m "이모지 부착 수명 규칙 추가"
```

### Task 2: 투사체 부착·폭발 상태 전이

**Files:**
- Modify: `Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs`
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`

**Interfaces:**
- Consumes: `EmojiAttachmentLifetimeRules.ResolveNextAttachment(int, int)`
- Consumes: `EmojiCardData.MaxRecoveryCount`
- Produces: `[Networked] private NetworkBool IsExploding { get; set; }`
- Produces: `private bool TryResolveEmojiData(out EmojiCardData emojiData)`
- Produces: `private void BeginExplosion()`
- Produces: `private void UpdateExplosionVisuals()`

- [ ] **Step 1: 투사체 계약 테스트 보강**

`EmojiProjectilePrefab_SupportsThrowAttachAndRecovery`에 다음 정적 계약을 추가한다.

```csharp
SerializedObject serializedProjectile = new SerializedObject(projectile);
Assert.IsNotNull(serializedProjectile.FindProperty("m_explosionDuration"));
Assert.IsNotNull(serializedProjectile.FindProperty("m_explosionEffect"));
Assert.IsNotNull(serializedProjectile.FindProperty("m_explosionAudioSource"));
Assert.IsNotNull(serializedProjectile.FindProperty("m_explosionAudioClip"));
```

VFX와 Audio 참조 자체는 선택 사항이므로 `objectReferenceValue`의 null 여부는 실패 조건으로 삼지 않는다.

- [ ] **Step 2: 테스트 실행은 사용자 요청 시까지 보류**

실행 예정 방식: Unity MCP `run_tests`에서 `mode=PlayMode`,
`filter=FeatureAssetContractPlayModeTests.EmojiProjectilePrefab_SupportsThrowAttachAndRecovery`를 지정한다.

기대 결과: 새 직렬화 필드 구현 전 FAIL, 구현 후 PASS.

- [ ] **Step 3: 네트워크 상태와 선택적 연출 필드 추가**

```csharp
[Header("수명 종료 연출")]
[SerializeField, Min(0.0f)] private float m_explosionDuration = 0.35f;
[SerializeField] private GameObject m_explosionEffect;
[SerializeField] private AudioSource m_explosionAudioSource;
[SerializeField] private AudioClip m_explosionAudioClip;

[Networked] private NetworkBool IsExploding { get; set; }
[Networked] private TickTimer m_explosionDespawnTimer { get; set; }

private bool m_hasPlayedExplosionVisuals;
```

- [ ] **Step 4: 카드 데이터 안전 조회 추가**

```csharp
/// <summary>
/// [기능]: 현재 투사체의 이모지 카드 데이터를 안전하게 조회합니다.
/// [작성자]: 윤승종
/// </summary>
private bool TryResolveEmojiData(out EmojiCardData emojiData)
{
    TryRecoverDependency();
    emojiData = null;
    if (NetworkManagerInjected == null || NetworkManagerInjected.ItemDatabase == null)
    {
        return false;
    }

    emojiData = NetworkManagerInjected.ItemDatabase.GetItem(CardItemID) as EmojiCardData;
    return emojiData != null;
}
```

- [ ] **Step 5: `OnCollisionEnter`의 횟수 판정 위치 변경**

기존 유효 충돌 및 데칼 12개 제한 이후, 표면 스냅 계산 전에 다음을 실행한다.

```csharp
if (IsExploding)
{
    return;
}

if (!TryResolveEmojiData(out EmojiCardData emojiData))
{
    Debug.LogWarning($"[EmojiProjectile] 카드 데이터를 찾지 못해 투사체를 제거합니다: ItemID={CardItemID}");
    Runner.Despawn(Object);
    return;
}

EmojiAttachmentLifetimeResult lifetime =
    EmojiAttachmentLifetimeRules.ResolveNextAttachment(RecoveryCount, emojiData.MaxRecoveryCount);
RecoveryCount = lifetime.NextAttachmentCount;
if (lifetime.ShouldExplode)
{
    BeginExplosion();
    return;
}
```

`using GW_Devpirot.Player.Logic;`를 추가한다. 최대 횟수 미만일 때만 기존 표면 스냅, `HandleParenting`, `IsStuck = true`, `SetStuckState(true)`를 수행한다.

- [ ] **Step 6: 폭발 상태 전환 구현**

```csharp
/// <summary>
/// [기능]: 피해 없는 폭발 표현 상태로 전환하고 지연 Despawn을 예약합니다.
/// [작성자]: 윤승종
/// </summary>
private void BeginExplosion()
{
    if (!HasStateAuthority || IsExploding)
    {
        return;
    }

    IsExploding = true;
    IsStuck = false;
    IsTargetLocalSnapped = false;
    transform.SetParent(null, true);

    if (m_rb != null)
    {
        m_rb.linearVelocity = Vector3.zero;
        m_rb.angularVelocity = Vector3.zero;
        m_rb.isKinematic = true;
    }

    Collider[] colliders = GetComponentsInChildren<Collider>(true);
    for (int index = 0; index < colliders.Length; index++)
    {
        colliders[index].enabled = false;
    }

    float duration = Mathf.Max(0.0f, m_explosionDuration);
    m_explosionDespawnTimer = TickTimer.CreateFromSeconds(Runner, duration);
    UpdateExplosionVisuals();
}
```

- [ ] **Step 7: 모든 클라이언트의 폭발 표현과 Authority Despawn 구현**

`FixedUpdateNetwork` 시작 부분에 다음 분기를 추가한다.

```csharp
if (IsExploding)
{
    if (HasStateAuthority && m_explosionDespawnTimer.ExpiredOrNotRunning(Runner))
    {
        Runner.Despawn(Object);
    }
    return;
}
```

`Render`에서 `UpdateExplosionVisuals()`를 먼저 호출하고, 다음 메서드를 추가한다.

```csharp
/// <summary>
/// [기능]: 동기화된 폭발 상태를 로컬 시각·사운드 표현으로 한 번 반영합니다.
/// [작성자]: 윤승종
/// </summary>
private void UpdateExplosionVisuals()
{
    if (!IsExploding || m_hasPlayedExplosionVisuals)
    {
        return;
    }

    m_hasPlayedExplosionVisuals = true;
    if (m_flyingGraphic != null)
    {
        m_flyingGraphic.SetActive(false);
    }
    if (m_decalGraphic != null)
    {
        m_decalGraphic.SetActive(false);
    }
    if (m_explosionEffect != null)
    {
        m_explosionEffect.SetActive(true);
    }
    if (m_explosionAudioSource != null && m_explosionAudioClip != null)
    {
        m_explosionAudioSource.PlayOneShot(m_explosionAudioClip);
    }
}
```

별도 VFX가 없으면 비행 카드 그래픽을 `m_explosionDuration` 동안 원래 크기에서 `1.8`배까지 확대하는 로컬 대체 표현을 실행한다. 따라서 선택적 참조가 모두 비어 있어도 충돌 즉시 사라지기만 하는 상태가 되지 않는다.

`Spawned()`에서 `m_hasPlayedExplosionVisuals = false`로 초기화하고, 이미 `IsExploding`인 프록시는 표현을 즉시 갱신한다.

- [ ] **Step 8: 정적 검토**

다음을 확인한다.

- State Authority가 아닌 인스턴스는 `RecoveryCount`, `IsExploding`, Despawn을 변경하지 않는다.
- `IsExploding` 가드가 다중 충돌을 차단한다.
- 최대 횟수 충돌에서는 `SetStuckState(true)`가 호출되지 않는다.
- VFX와 Audio 참조가 null이어도 예외 경로가 없다.
- `CheckExceedsLimit()`와 `IgnoreOwnerCollisions()`는 유지된다.

- [ ] **Step 9: Task 2 선택 커밋**

```bash
git add -- Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs \
  Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs
git commit -m "이모지 최대 부착 시 폭발 처리"
```

### Task 3: 획득·재투척 횟수 보존과 원자성

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/04_Items/ItemPickup.cs`
- Modify: `Assets/_Game/Scripts/04_Items/EmojiCardData.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

**Interfaces:**
- Consumes: `InventoryItem.RecoveryCount`
- Consumes: `EmojiProjectile.Initialize(int itemID, Vector3 forward, int recoveryCount, float throwForce, float upwardForce)`
- Produces: `private bool SpawnEmojiProjectile(NetworkInputData input, EmojiCardData card, int recoveryCount)`

- [ ] **Step 1: 기존 회수 테스트의 계약 변경**

`Test_07_07_StuckEmojiRecovery_IncrementsRecoveryCount`를 다음 의미로 교체한다.

```csharp
[UnityTest]
public IEnumerator Test_07_07_StuckEmojiRecovery_PreservesAttachmentCount() => UniTask.ToCoroutine(async () =>
{
    EmojiCardData emojiCard = PrepareRecoverableEmojiCard();
    int attachedCount = emojiCard.MaxRecoveryCount - 1;
    NetworkObject pickupObject = SpawnRecoveryPickup(emojiCard, attachedCount);
    ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);

    pickup.RPC_Collect(m_runner.LocalPlayer);
    await UniTask.DelayFrame(2);

    bool foundRecoveredCard = false;
    for (int index = 0; index < m_inventory.Items.Length; index++)
    {
        InventoryItem item = m_inventory.Items[index];
        if (item.ItemID == emojiCard.ID && item.RecoveryCount == attachedCount)
        {
            foundRecoveredCard = true;
            break;
        }
    }

    Assert.IsTrue(foundRecoveredCard, "회수는 부착 횟수를 추가 증가시키지 않고 그대로 보존해야 합니다.");
    Assert.IsTrue(pickupObject == null || !pickupObject.IsValid, "회수 성공 월드 카드는 제거되어야 합니다.");
});
```

기존 `Test_07_08_RecoveryLimitExceeded_DespawnsWithoutInventoryReward`는 제거한다. 최대 횟수 카드는 회수 단계까지 존재하지 않고 충돌 단계에서 폭발하기 때문이다.

- [ ] **Step 2: 자동 획득에서 회수 증가·한도 파괴 제거**

`TryCollectNearbyEmojiCards()`의 `nextRecoveryCount` 계산과 한도 초과 Despawn 블록을 제거하고 다음처럼 현재 값을 그대로 전달한다.

```csharp
int attachmentCount = pickup.RecoveryCount;
EmojiProjectile projectile = pickup.GetComponentInParent<EmojiProjectile>();
if (projectile != null)
{
    attachmentCount = projectile.RecoveryCount;
}

bool success = m_inventory.Internal_TryAddItem(finalID, pickup.Amount, attachmentCount);
```

인벤토리 추가 성공 시에만 `Runner.Despawn(pickup.Object)`하는 기존 원자성은 유지한다.

- [ ] **Step 3: 직접 수집 경로에서도 횟수 보존**

`ItemPickup.RPC_Collect`의 이모지 분기에서 회수 시 `+1`과 한도 초과 삭제를 제거한다. 부모 `EmojiProjectile`이 있으면 그 `RecoveryCount`, 없으면 `ItemPickup.RecoveryCount`를 `Internal_TryAddItem`에 그대로 전달하고, 추가 성공 시에만 Despawn한다.

- [ ] **Step 4: 카드 최대 부착 횟수 기본 계약 갱신**

`EmojiCardData.m_maxRecoveryCount`에 `[Min(1)]`을 추가하고 기본값을 기존 에셋 관례와 같은 `5`로 변경한다. Tooltip과 프로퍼티 문서를 “회수 횟수”가 아닌 “최대 표면 부착 횟수”로 변경하고, 에셋 계약 테스트는 `MaxRecoveryCount >= 1`을 요구한다.

- [ ] **Step 5: 투사체 스폰 성공 여부 반환**

`SpawnEmojiProjectile` 시그니처를 다음과 같이 변경한다.

```csharp
private bool SpawnEmojiProjectile(NetworkInputData input, EmojiCardData card, int recoveryCount)
```

`Runner.Spawn` 반환값을 받아 null·invalid를 검사한다.

```csharp
NetworkObject spawnedObject = Runner.Spawn(
    card.ProjectilePrefab,
    spawnPos,
    lookRotation,
    Object.InputAuthority,
    (runner, obj) =>
    {
        // 기존 의존성 주입과 EmojiProjectile.Initialize 처리 유지
    });

return spawnedObject != null && spawnedObject.IsValid;
```

- [ ] **Step 6: 스폰 성공 후에만 핫바 소비**

`TryThrowEmojiCard`의 서버 분기를 다음으로 교체한다.

```csharp
if (Runner.IsServer)
{
    bool spawned = SpawnEmojiProjectile(input, emojiCard, item.RecoveryCount);
    if (!spawned)
    {
        Debug.LogWarning($"[PlayerInteractionController] 투사체 스폰 실패로 핫바를 소비하지 않습니다: Item={emojiCard.ItemName}");
        return;
    }

    if (!m_inventory.Internal_ConsumeItem(selectedIndex, 1))
    {
        Debug.LogError($"[PlayerInteractionController] 투사체 스폰 후 핫바 소비에 실패했습니다: Slot={selectedIndex}, Item={emojiCard.ItemName}");
    }
}
```

소비 실패는 정상 경로에서 발생하지 않도록 스폰 전 선택 슬롯과 수량을 이미 검증한다. 별도 보상 스폰이나 중복 RPC는 추가하지 않는다.

- [ ] **Step 7: 테스트 실행은 사용자 요청 시까지 보류**

실행 예정 방식: Unity MCP `run_tests`에서 `mode=PlayMode`,
`filter=InventoryLogicPrecisionTest`를 지정한다.

기대 결과: 회수 시 횟수 보존, 인벤토리 가득 참 시 월드 유지, 투척 시 전달·소비 계약 PASS.

- [ ] **Step 8: 정적 검토**

다음을 확인한다.

- 회수 경로에 `RecoveryCount + 1`이 남아 있지 않다.
- 횟수 증가는 `EmojiProjectile.OnCollisionEnter` 한 곳에서만 일어난다.
- `Internal_TryAddItem`은 ItemID와 RecoveryCount가 모두 같은 카드만 스택한다.
- 투사체 초기화에 선택 슬롯의 `RecoveryCount`가 전달된다.
- `Runner.Spawn` 실패 경로는 핫바를 소비하지 않는다.

- [ ] **Step 9: Task 3 선택 커밋**

```bash
git add -- Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs \
  Assets/_Game/Scripts/04_Items/ItemPickup.cs \
  Assets/_Game/Scripts/04_Items/EmojiCardData.cs \
  Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
git commit -m "이모지 부착 횟수 획득 투척 보존"
```

### Task 4: Unity 직렬화와 최종 정적 검수

**Files:**
- Modify only if Unity serialization changes it: `Assets/_Game/Prefabs/Throw_Card.prefab`
- Review: `Assets/_Game/Data/Items/EmojiCards/*.asset`
- Review: all files modified by Tasks 1–3

**Interfaces:**
- Consumes: `EmojiProjectile`의 선택적 폭발 필드
- Produces: 기존 투사체 프리팹 직렬화 호환 상태

- [ ] **Step 1: Unity MCP로 프로젝트와 활성 인스턴스 확인**

`mcpforunity://custom-tools`, `mcpforunity://instances`, `editor_state`, `project_info`를 읽는다. 여러 인스턴스가 있으면 정확한 `GW_Devpirot@hash`를 활성 인스턴스로 지정한다.

- [ ] **Step 2: Unity에서 스크립트·에셋 Refresh**

사용자의 테스트·컴파일 보류 지침을 지키기 위해 `refresh_unity`를 `compile=none`, `scope=all`, `wait_for_ready=true`로 실행한다.

- [ ] **Step 3: 투사체 프리팹 직렬화 확인**

`Assets/_Game/Prefabs/Throw_Card.prefab`의 `EmojiProjectile`에 아래 필드가 노출되는지 확인한다.

- `m_explosionDuration = 0.35`
- `m_explosionEffect = None` 허용
- `m_explosionAudioSource = None` 허용
- `m_explosionAudioClip = None` 허용

기본값이 정상 직렬화되어 있으면 프리팹을 불필요하게 수정하지 않는다. Unity가 프리팹을 변경한 경우에만 해당 프리팹을 구현 커밋 범위에 포함한다.

- [ ] **Step 4: 이모지 데이터 설정 확인**

`Assets/_Game/Data/Items/EmojiCards/*.asset`의 `m_maxRecoveryCount`를 읽기 전용으로 확인한다. 값이 1 미만이어도 런타임 안전값 1로 동작하므로 사용자의 별도 밸런스 지시 없이 에셋 값을 일괄 변경하지 않는다.

- [ ] **Step 5: 전체 정적 검수**

```bash
git diff --check
git diff --name-only
rg -n "RecoveryCount\\s*\\+\\s*1|nextRecoveryCount" Assets/_Game/Scripts
rg -n "IsExploding|ResolveNextAttachment|Internal_ConsumeItem" \
  Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs \
  Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs
```

기대 결과:

- 공백 오류 없음
- 의도한 소스·테스트·필요 시 투사체 프리팹만 변경
- 회수 단계의 횟수 증가 코드 없음
- 충돌 단계에 수명 규칙과 폭발 상태가 존재
- 스폰 성공 후 소비 순서가 존재

- [ ] **Step 6: 테스트·컴파일 미실행 경계 기록**

완료 보고에 다음을 명시한다.

- 수행: 소스 정적 검토, Unity MCP `compile=none` Refresh, 직렬화 필드 확인
- 미수행: EditMode, PlayMode, Unity 스크립트 컴파일, 멀티프로세스 호스트·클라이언트 검증
- 후속 요청 시 실행할 대상: `EmojiAttachmentLifetimeRulesTests`, `InventoryLogicPrecisionTest`, `FeatureAssetContractPlayModeTests`

- [ ] **Step 7: 남은 구현 범위 선택 커밋**

Unity 직렬화로 `Throw_Card.prefab`이 실제 변경된 경우에만:

```bash
git add -- Assets/_Game/Prefabs/Throw_Card.prefab
git commit -m "이모지 폭발 연출 설정 노출"
```

변경되지 않았다면 별도 빈 커밋을 만들지 않는다.
