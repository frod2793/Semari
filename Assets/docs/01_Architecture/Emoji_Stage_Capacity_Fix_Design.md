# 이모지 스테이지 수용량 검증 수정 설계

## 1. 문제

서버의 `GameManager.StartGame()`은 게임 상태를 `Playing`으로 전환하기 전에
`ValidateItemAcquisitionConfiguration()`을 호출한다. 현재 검증에서는 다음 두 문제가
겹쳐 게임 시작이 중단된다.

1. `EmojiStageCapacityRules.MaxEmojiTypes`가 6으로 고정되어 있어 실제 스테이지가 사용하는
   8종의 이모지를 유효한 구성으로 인정하지 않는다.
2. 런타임 수집이 `Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, ...)`를
   사용하여 모든 로드 씬의 `ItemPickup`을 집계한다. 따라서 `GameManager`가 관리하지 않는
   다른 씬의 아이템까지 현재 스테이지 구성에 포함될 수 있다.

실패하면 다음 로그를 남기고 `StartGame()`이 즉시 반환하므로 라운드 상태, 타이머 및 목표가
초기화되지 않는다.

```text
[GameManager] 아이템 획득 설정 검증 실패로 게임 시작 중단:
총 이모지 종류 수(8종)가 최대 허용 수량(6종)을 초과했습니다.
```

## 2. 목표

- 총 이모지 종류 8종까지 유효한 스테이지 구성으로 허용한다.
- 런타임 검증 대상은 `GameManager.gameObject.scene`에 속한 `ItemPickup`으로 한정한다.
- 비활성 오브젝트를 포함하여 해당 씬의 정적 배치가 누락되지 않게 집계한다.
- 시작 로드아웃 3종, 종류별 5개 규칙을 유지한다.
- 시작 로드아웃에 포함된 종류의 정적 필드 배치 최대 4개 규칙을 유지한다.
- 신규 종류의 정적 필드 배치 최대 9개 규칙을 유지한다.
- 유효하지 않은 구성이면 기존처럼 게임 시작을 중단하고 구체적인 원인을 기록한다.

## 3. 비목표

- 시작 로드아웃 에셋이나 `GameScene`의 아이템 배치를 변경하지 않는다.
- 플레이어 가방 수용량, 아이템 획득·소비·드롭 규칙을 변경하지 않는다.
- 런타임에 생성된 아이템 수량을 스테이지 정적 배치로 재정의하지 않는다.
- `EmojiStageCapacityValidator`의 에디터 씬 열기 방식이나 결과 DTO 구조를 재설계하지 않는다.
- 게임 시작 실패를 경고로 낮추거나 검증 실패를 무시하지 않는다.

## 4. 대안 검토와 선택

### 대안 A: 현재 제한 6종을 유지하고 씬 배치를 줄인다

코드 변경은 작지만 실제 사용 중인 8종 구성을 제거해야 한다. 현재 스테이지 콘텐츠 요구와
맞지 않으므로 선택하지 않는다.

### 대안 B: 모든 로드 씬을 계속 집계하고 제한만 8종으로 높인다

현재 로그는 해소될 수 있으나 Additive 로드 또는 테스트 보조 씬의 아이템이 추가되면 같은
문제가 다시 발생한다. 검증 책임이 현재 게임 씬의 구성이라는 의미와도 일치하지 않으므로
선택하지 않는다.

### 대안 C: 8종을 허용하고 현재 게임 씬만 집계한다

실제 콘텐츠 수를 규칙에 반영하면서 다른 씬에 의한 오염을 제거한다. 에디터 검증기 역시
명시적으로 전달받은 씬의 루트부터 탐색하므로 런타임과 에디터의 범위 의미가 일치한다.
따라서 이 대안을 선택한다.

## 5. 변경 설계

### 5.1 도메인 규칙

`EmojiStageCapacityRules.MaxEmojiTypes`를 `6`에서 `8`로 변경한다. 나머지 상수와
`Validate()`의 검증 순서는 유지한다.

| 규칙 | 변경 전 | 변경 후 |
|---|---:|---:|
| 최대 활성 이모지 종류 | 6종 | 8종 |
| 시작 로드아웃 종류 | 3종 | 3종 |
| 시작 로드아웃 종류별 수량 | 5개 | 5개 |
| 시작 종류의 정적 필드 배치 상한 | 4개 | 4개 |
| 신규 종류의 정적 필드 배치 상한 | 9개 | 9개 |

### 5.2 런타임 씬 수집

`GameManager.ValidateItemAcquisitionConfiguration()`은 전역 검색 결과를 직접 집계하지
않는다. 다음 순서로 현재 관리 씬의 픽업만 수집한다.

1. `GameManager.gameObject.scene`을 검증 대상 씬으로 결정한다.
2. 씬이 유효하고 로드된 상태인지 확인한다.
3. `scene.GetRootGameObjects()`로 루트를 얻는다.
4. 각 루트에서 `GetComponentsInChildren<ItemPickup>(true)`를 호출해 비활성 오브젝트까지
   포함한다.
5. 기존 방식대로 `ItemData`를 우선 사용하고, 필요한 경우 유효한 `ItemID`를
   `NetworkManagerInjected.ItemDatabase`에서 조회한다.
6. `EmojiCardData`만 Item ID별 정적 필드 수량에 합산한다.

이 방식은 `GameManager`와 같은 씬의 계층만 순회하므로 다른 Additive 씬이나 테스트 보조
씬의 `ItemPickup`은 제외한다.

### 5.3 데이터 흐름

```text
EmojiStartingLoadoutData
  └─ 3종의 Item ID와 시작 수량
GameManager.gameObject.scene
  └─ Root GameObjects
      └─ ItemPickup (비활성 포함)
          └─ EmojiCardData의 Item ID와 Amount
               ↓
Item ID별 (StartingAmount, StaticWorldAmount) 합산
               ↓
EmojiStageCapacityRules.Validate()
  ├─ 유효: StartGame() 초기화 계속
  └─ 실패: 오류 로그 후 StartGame() 중단
```

## 6. 오류 처리

- 시작 로드아웃이 없거나 자체 검증에 실패하면 기존 오류를 유지한다.
- `GameManager`가 속한 씬이 유효하지 않거나 로드되지 않았다면 빈 필드 배치로 조용히
  통과시키지 않고, 검증 대상 씬을 결정할 수 없다는 명시적 오류를 반환한다.
- 픽업의 `ItemData`가 없고 Item ID로도 조회할 수 없으면 이모지 항목으로 합산하지 않는다.
  이 동작은 기존 데이터 해석 범위를 유지한다.
- 9종 이상이면 기존 종류 수 초과 형식의 오류를 반환한다.
- 종류별 배치 상한, 중복 Item ID, 음수 수량 및 시작 로드아웃 규칙 오류는 기존 메시지와
  실패 동작을 유지한다.

## 7. TDD 검증 계획

구현 전에 실패하는 테스트를 추가하거나 기존 테스트 기대값을 새 계약에 맞게 변경하고,
최소 구현 후 통과시킨다.

### 7.1 순수 도메인 규칙

대상: `EmojiStageCapacityRulesTests`

- 시작 로드아웃 3종을 포함한 활성 이모지 **8종**이 통과한다.
- 시작 로드아웃 3종을 포함한 활성 이모지 **9종**이 종류 수 초과 오류로 실패한다.
- 기존 종류별 필드 배치 상한 테스트가 계속 통과한다.
- 기존 시작 로드아웃 3종×5개, 중복 ID 및 음수 수량 테스트가 계속 통과한다.

### 7.2 씬 범위 수집

런타임 수집 경계를 독립적으로 검증할 수 있도록 씬별 수집 책임을 작은 헬퍼로 분리하거나,
`GameManager.ValidateItemAcquisitionConfiguration()`을 대상으로 다음 계약을 검증한다.

- `GameManager`와 같은 씬의 활성·비활성 `ItemPickup`이 포함된다.
- 별도로 로드된 다른 씬의 `ItemPickup`은 포함되지 않는다.
- 다른 씬에 아홉 번째 이모지 종류가 있어도 현재 게임 씬 구성이 8종이면 검증이 통과한다.
- 현재 게임 씬 자체가 9종이면 다른 씬 상태와 무관하게 검증이 실패한다.

### 7.3 기존 에디터 씬 검증

대상: `EmojiStageCapacityValidatorTests`

- `GameScene.unity` 정적 배치가 갱신된 8종 제한으로 통과하는지 확인한다.
- 명시적으로 전달된 씬만 순회하는 기존 에디터 검증 계약이 런타임 범위와 일치하는지
  정적 리뷰한다.

## 8. 런타임 검증 경계

자동화 검증은 규칙 값과 씬 범위 수집 계약을 증명하지만 실제 Fusion 서버 시작과
`StartGame()`의 전체 실행을 대신하지 않는다.

런타임 확인이 별도로 승인되면 대상 브랜치의 전용 Unity Editor와 exact-match MCP
인스턴스에서 다음을 확인한다.

1. `GameScene`의 8종 구성에서 용량 오류 없이 서버 게임이 시작된다.
2. `CurrentState`가 `Playing`으로 전환되고 타이머 및 라운드 목표 초기화가 이어진다.
3. Additive로 다른 씬이 로드되어도 그 씬의 픽업 때문에 검증 결과가 바뀌지 않는다.
4. 현재 게임 씬에 아홉 번째 종류를 추가한 통제 조건에서는 오류 로그와 함께 시작이
   중단된다.

Unity 컴파일, EditMode 테스트, PlayMode·멀티플레이 런타임 검증, Player Build는 구현
단계의 별도 검증 결과로 기록한다. 이 설계 문서 작성 자체는 코드 컴파일 대상이 아니다.

## 9. 변경 예정 파일

- `Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs`
- `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs`
- 씬 범위 계약을 검증할 기존 또는 신규 EditMode 테스트 파일

구현은 위 승인 범위에 한정하고 서드파티, 씬 배치, 시작 로드아웃 에셋 및 관련 없는
작업트리 변경을 수정하지 않는다.
