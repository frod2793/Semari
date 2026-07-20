# 이모지 핫바 손 모델 및 데칼 부착 복구 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 핫바 선택 이모지가 손 모델에 즉시 반영되고, 투척 카드가 벽에 충돌하면 실제 데칼 메시가 생성되도록 복구한다.

**Architecture:** `PlayerEquipment`가 장착 프리팹 생성 직후 선택된 `ItemData`를 `ItemPickup`과 이모지 비주얼에 전달한다. `EmojiProjectile`은 충돌 후 데칼 생성 성공 여부를 실제 렌더 메시로 검증하고, 실패 원인이 확인된 초기화 경계만 최소 수정한다.

**Tech Stack:** Unity 6.0.3.19f1, C#, Fusion, NUnit, Unity Test Framework, DecalCollider

## Global Constraints

- 작업 브랜치는 `fix/emoji-hotbar-throw` 격리 워크트리다.
- 원본 프로젝트의 detached HEAD와 미커밋 `GameScene` 변경은 건드리지 않는다.
- 테스트 실패 원인을 확인하기 전에 프로덕션 코드를 수정하지 않는다.
- 전체 플레이어 빌드는 실행하지 않고 대상 PlayMode 테스트, Unity 컴파일, 하네스 검사를 수행한다.

---

### Task 1: 핫바 선택 이모지 손 모델 동기화

**Files:**
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerEquipment.cs`

**Interfaces:**
- Consumes: `PlayerInventory.SelectedSlotIndex`, `ItemDatabase.GetItem(int)`, `ItemPickup.SetItemID(int)`
- Produces: 선택된 아이템 ID가 설정된 손 장착 프리팹 인스턴스

- [ ] 실제 이모지 카드 두 개를 손 슬롯에 넣고 두 번째 슬롯을 선택한 뒤 장착 인스턴스의 `ItemPickup.ItemID`와 `ItemData`가 두 번째 카드인지 검사하는 실패 테스트를 추가한다.
- [ ] 대상 테스트를 실행해 프리팹 기본 카드 데이터 또는 ID `0`이 남아 실패하는지 확인한다.
- [ ] `PlayerEquipment.EquipItem(int)`에서 생성된 프리팹의 `ItemPickup`에 선택 ID를 설정하고 `EmojiCardWorldVisuals.UpdateVisuals()`를 호출한다.

```csharp
ItemPickup pickup = m_currentEquippedModel.GetComponentInChildren<ItemPickup>(true);
if (pickup != null)
{
    pickup.SetItemID(itemID);
}

EmojiCardWorldVisuals visuals = m_currentEquippedModel.GetComponentInChildren<EmojiCardWorldVisuals>(true);
if (visuals != null)
{
    visuals.UpdateVisuals();
}
```

- [ ] 동일 테스트를 다시 실행해 통과를 확인하고 관련 파일만 커밋한다.

### Task 2: 충돌 후 실제 데칼 메시 생성 보장

**Files:**
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- Modify if RED requires: `Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs`

**Interfaces:**
- Consumes: `EmojiProjectile.IsStuck`, `m_decalGraphic`, `DecalCollider.VisualMesh`
- Produces: 선택 이모지 스프라이트가 적용되고 정점이 존재하는 데칼 메시

- [ ] 기존 `Test_07_04_DecalItem_Stick_To_Wall_Physics`에 데칼 그래픽 활성, 선택 스프라이트, `VisualMesh.vertexCount > 0` 검증을 추가한다.
- [ ] 테스트를 실행해 실제 실패 경계가 의존성, 스프라이트 적용, 메시 생성 중 어디인지 확인한다.
- [ ] 확인된 단일 실패 경계만 `EmojiProjectile.InitializeDecalGraphic`에서 수정한다. 추정 수정은 금지한다.
- [ ] 동일 테스트를 다시 실행해 통과를 확인하고 관련 파일만 커밋한다.

### Task 3: 통합 회귀 및 에디터 구동 검수

**Files:**
- Verify: `Assets/_Game/Scripts/03_Player/PlayerEquipment.cs`
- Verify: `Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs`
- Verify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

**Interfaces:**
- Consumes: Task 1과 Task 2의 동작
- Produces: 획득 → 핫바 전환 → 손 모델 교체 → 투척 → 벽 데칼 부착 검증 결과

- [ ] 핫바 선택, 투척·소모, 벽 부착, 가방 저장 차단 관련 PlayMode 회귀 세트를 실행한다.
- [ ] Unity 배치 모드 컴파일에서 `error CS`가 없는지 확인한다.
- [ ] 기능 워크트리 Editor PlayMode에서 GameScene 흐름을 직접 재현하고 콘솔 오류와 실제 손 모델·데칼을 확인한다.
- [ ] 하네스 검사와 `git diff --check`, 변경 범위, 워크트리 상태를 확인한다.
