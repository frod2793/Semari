# 이모지 카드 가방 저장 차단 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 이모지 카드는 손 슬롯과 투척 흐름에서만 사용되며, 직렬화 값과 무관하게 가방에 저장되지 않도록 보장한다.

**Architecture:** `ItemData.CanStoreInBag`을 다형 정책 확장점으로 만들고 `EmojiCardData`가 항상 `false`를 반환하게 한다. `PlayerInventory`는 기존의 `ItemData.CanStoreInBag` 검사만 유지하여 구체 타입 분기를 추가하지 않는다.

**Tech Stack:** Unity 6.0.3.19f1, C#, ScriptableObject, NUnit, Unity Test Framework, Fusion

---

## Task 1: 실패하는 이모지 가방 정책 테스트 추가

**Files:**
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs:233`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs:135`

- [ ] `ItemDatabase_EmojiCardsHaveCompleteUniqueDefinitions`에서 모든 `EmojiCardData.CanStoreInBag`이 `false`인지 검증한다.

```csharp
Assert.IsFalse(emojiCard.CanStoreInBag, $"{emojiCard.name} 이모지 카드는 가방 저장 불가여야 합니다.");
```

- [ ] 실제 `Emoji_00_Exclamation.asset`을 데이터베이스에 설치한 뒤 `Internal_TryStoreInBag` 호출이 실패하고 가방·용량·소지금이 변하지 않는 테스트를 추가한다.

```csharp
[UnityTest]
public IEnumerator Test_08_01B_StoreInBag_RejectsEmojiCardWithoutMutation() => UniTask.ToCoroutine(async () =>
{
    EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
        "Assets/_Game/Data/Items/EmojiCards/Emoji_00_Exclamation.asset");
    Assert.IsNotNull(emojiCard);
    InstallItemDatabase(emojiCard);
    m_inventory.UsedBagCapacity = 10;
    m_inventory.Wallet = 20;
    InventoryItem[] before = CaptureBagItems();

    bool stored = m_inventory.Internal_TryStoreInBag(emojiCard.ID, 1);
    await UniTask.DelayFrame(1);

    Assert.IsFalse(stored);
    AssertBagUnchanged(before, 10, 20);
});
```

- [ ] 임시 Unity TestRunnerApi 실행기를 사용해 다음 테스트를 실행하고, 현재 구현에서 이모지 저장 정책 위반으로 실패하는지 확인한다.

```text
GW_Devpirot.PlayMode.Tests.FeatureAssetContractPlayModeTests.ItemDatabase_EmojiCardsHaveCompleteUniqueDefinitions
GW_Devpirot.PlayMode.Tests.InventoryLogicPrecisionTest.Test_08_01B_StoreInBag_RejectsEmojiCardWithoutMutation
```

- [ ] 테스트 변경만 스테이징하고 커밋한다.

```bash
git add Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
git commit -m "이모지 카드 가방 정책 회귀 테스트 추가"
```

## Task 2: 타입 기반 가방 저장 정책 구현

**Files:**
- Modify: `Assets/_Game/Scripts/04_Items/ItemData.cs:36`
- Modify: `Assets/_Game/Scripts/04_Items/EmojiCardData.cs:42`

- [ ] `ItemData.CanStoreInBag`을 기존 직렬화 기본값을 보존하는 `virtual` 프로퍼티로 변경한다.

```csharp
public virtual bool CanStoreInBag => m_canStoreInBag;
```

- [ ] `EmojiCardData`에서 가방 저장 가능 여부를 항상 `false`로 재정의하고 프로젝트 XML 문서 규칙을 적용한다.

```csharp
/// <summary>
/// [기능]: 이모지 카드는 손 슬롯에서 사용하는 아이템이므로 가방 저장을 허용하지 않습니다.
/// [작성자]: 윤승종
/// [수정 날짜]: 2026-07-20
/// [마지막 수정 작성자]: 윤승종
/// [수정 내용]: 이모지 카드 타입의 가방 저장 불가 정책을 고정했습니다.
/// </summary>
public override bool CanStoreInBag => false;
```

- [ ] Task 1의 두 테스트를 다시 실행해 통과하는지 확인한다.
- [ ] 구현 파일만 스테이징하고 커밋한다.

```bash
git add Assets/_Game/Scripts/04_Items/ItemData.cs Assets/_Game/Scripts/04_Items/EmojiCardData.cs
git commit -m "이모지 카드 가방 저장 차단"
```

## Task 3: 관련 회귀와 Unity 컴파일 검증

**Files:**
- Verify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- Verify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`

- [ ] 임시 테스트 실행기로 다음 회귀 세트를 실행한다.

```text
ItemDatabase_EmojiCardsHaveCompleteUniqueDefinitions
Test_08_01_StoreInBag_CommitsCapacityWalletAndStackAtomically
Test_08_01A_StoreInBag_RejectsNonStorableItemWithoutMutation
Test_08_01B_StoreInBag_RejectsEmojiCardWithoutMutation
Test_09_03A_StoreInBag_NonStorableItemKeepsHeldItem
```

- [ ] 임시 실행기와 Unity가 생성한 테스트 씬·메타 파일만 정확한 경로로 제거하고, 추적 중인 자동 생성 노이즈만 복원한다.
- [ ] `git diff --check`로 변경 파일의 공백 오류를 확인한다.
- [ ] Unity 배치 모드로 최종 스크립트 컴파일을 실행하고 종료 코드와 `error CS` 부재를 확인한다.
- [ ] 프로젝트 하네스 검사를 실행하고 기존 경고와 신규 실패를 구분한다.

```bash
bash .agents/scripts/lint/check-harness.sh --project-root . --format machine
```

- [ ] `git status --short`, `git diff main...HEAD --stat`, 최근 커밋을 확인해 승인 범위 외 변경이 없는지 검수한다.
