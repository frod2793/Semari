# In-Game Hotbar Slot Resources Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 인게임 핫바의 기본 슬롯과 선택 슬롯에 지정된 두 Sprite 리소스를 적용한다.

**Architecture:** 기존 `InventoryUI` 선택 이벤트 흐름은 유지하고, `InventorySlotUI`가 직렬화된 기본/선택 Sprite 중 하나를 배경 `Image`에 지정한다. `Slot Prefab`이 두 리소스를 직접 참조하여 빌드와 런타임에서 동일한 결과를 보장한다.

**Tech Stack:** Unity 6, uGUI `Image`, NUnit EditMode tests, Unity YAML prefab serialization

## Global Constraints

- 기본 Sprite는 `Assets/_Game/Art_2D/1x/Asset 19-8.png`이다.
- 선택 Sprite는 `Assets/_Game/Art_2D/1x/Asset 15-8.png`이다.
- Sprite는 겹치지 않고 하나의 배경 `Image.sprite`를 교체한다.
- 배경 색상은 흰색을 사용해 원본 색상을 유지한다.
- 사용자 소유의 기존 미커밋 변경은 수정하거나 스테이징하지 않는다.
- 커밋은 전체 구현과 검증이 끝난 뒤 한 번만 한다.

---

### Task 1: 선택 상태 Sprite 전환 계약

**Files:**
- Create: `Assets/_Game/Tests/EditMode/UI/InventorySlotUIResourceTests.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InventorySlotUI.cs`

**Interfaces:**
- Consumes: `InventorySlotUI.SetSelected(bool)`
- Produces: 직렬화 필드 `m_defaultSlotSprite`, `m_selectedSlotSprite`와 상태별 배경 Sprite 전환

- [ ] **Step 1: 실패 테스트 작성**

리플렉션으로 `InventorySlotUI`에 테스트용 `Image`, 기본 Sprite, 선택 Sprite를 주입하고 `SetSelected(false/true/false)` 호출마다 배경 Sprite와 흰색 틴트를 검증한다.

- [ ] **Step 2: RED 확인**

Run: Unity EditMode test `GW_Devpirot.Tests.InventorySlotUIResourceTests`

Expected: 새 Sprite 필드가 없거나 `SetSelected`가 색상만 변경하여 FAIL.

- [ ] **Step 3: 최소 구현**

`InventorySlotUI`에 다음 필드를 추가하고 `SetSelected`에서 Sprite를 교체한다.

```csharp
[SerializeField] private Sprite m_defaultSlotSprite;
[SerializeField] private Sprite m_selectedSlotSprite;

public void SetSelected(bool isSelected)
{
    if (m_Selectable == null) return;
    Sprite targetSprite = isSelected ? m_selectedSlotSprite : m_defaultSlotSprite;
    if (targetSprite != null) m_Selectable.sprite = targetSprite;
    m_Selectable.color = Color.white;
}
```

- [ ] **Step 4: GREEN 확인**

Run: 동일한 EditMode fixture.

Expected: 모든 상태 전환 테스트 PASS.

---

### Task 2: Slot Prefab 리소스 연결

**Files:**
- Modify: `Assets/_Game/Prefabs/Slot Prefab.prefab`

**Interfaces:**
- Consumes: `m_defaultSlotSprite`, `m_selectedSlotSprite`
- Produces: 기본 GUID `5e2859e65f9b646048801a4cdc55a84b`, 선택 GUID `b345da70eff8e4b81b6ea1626d4d3822` 직렬화 참조

- [ ] **Step 1: 프리팹 계약 실패 확인**

Run: `rg -n "5e2859e65f9b646048801a4cdc55a84b|b345da70eff8e4b81b6ea1626d4d3822" "Assets/_Game/Prefabs/Slot Prefab.prefab"`

Expected: 두 GUID 참조가 없어 계약 불충족.

- [ ] **Step 2: 프리팹 최소 변경**

`InventorySlotUI` 직렬화 블록에 두 Sprite를 연결하고 루트 배경 `Image`의 기본 Sprite와 흰색을 설정한다.

- [ ] **Step 3: 프리팹 계약 확인**

Run: 같은 `rg` 명령과 Unity 프리팹 로드 검증.

Expected: 두 GUID가 각각 직렬화 필드에 존재하고 Missing 참조가 없다.

---

### Task 3: Unity 회귀 및 시각 검증

**Files:**
- Verify: `Assets/_Game/Scenes/GameScene.unity`
- Verify: `Assets/_Game/Prefabs/Slot Prefab.prefab`

**Interfaces:**
- Consumes: 수정된 슬롯 UI와 프리팹
- Produces: 컴파일·테스트·인게임 화면 증거

- [ ] **Step 1: 스크립트 컴파일 확인**

Unity refresh 후 Console의 C# error가 0인지 확인한다.

- [ ] **Step 2: EditMode 회귀 테스트**

Run: `GW_Devpirot.EditMode.Tests` assembly 전체.

Expected: 실패 0.

- [ ] **Step 3: 인게임 핫바 화면 확인**

GameScene Play Mode 또는 Development Player에서 핫바 6개를 확인한다. 미선택 슬롯은 `Asset 19-8`, 선택 슬롯은 `Asset 15-8`, 아이콘과 수량은 배경 위에 유지되어야 한다.

- [ ] **Step 4: 최종 범위 감사와 단일 커밋**

의도한 스크립트, 테스트, 프리팹, 설계/계획 문서만 스테이징하고 기존 사용자 변경을 제외한다.

```text
feat: 인게임 핫바 슬롯 리소스 적용
```
