# 이모지 카드 17종 전체 교체 설계

## 1. 목표

`Assets/_Game/Art_2D/emoji_cards_17_assets`의 PNG 17개를 정식 이모지 카드
리소스로 등록하고, 기존 14종 `EmojiCardData`와 모든 소비자 참조를 새 데이터로
교체한다.

- 새 카드의 Item ID는 `200`부터 `216`까지 중복 없이 연속 배정한다.
- 카드 아이콘과 투척 후 데칼에는 같은 새 PNG Sprite를 사용한다.
- 시작 로드아웃은 `Good`, `Check`, `Right`를 각각 5장 지급한다.
- `ItemDatabase`에는 새 17종만 이모지 카드로 등록한다.
- `GameScene`의 13개 정적 픽업 위치와 수량은 보존하면서 새 데이터로 치환한다.
- 기존 카드 데이터는 모든 참조를 새 데이터로 전환하고 검증한 뒤 삭제한다.

## 2. 비목표

- 카드 투척, 부착, 폭발, 회수 및 네트워크 복제 로직을 변경하지 않는다.
- 이모지 종류·수량에 관한 `EmojiStageCapacityRules`를 변경하지 않는다.
- 공용 월드 카드, 장착, 투사체 및 데칼 프리팹의 구조나 동작을 변경하지 않는다.
- 카드 재질, 스택 상한, 가방 저장 정책, 회수 상한 또는 판매·확률 밸런스를
  재설계하지 않는다.
- `GameScene`의 픽업 위치, 회전, 부모, 수량 또는 이모지와 무관한 오브젝트를
  변경하지 않는다.
- PlayMode, 멀티프로세스 네트워크, 시각 검수 또는 Player Build를 설계 문서
  작성 완료의 증거로 간주하지 않는다.

## 3. 현재 상태

### 3.1 데이터와 소비자

- 기존 `Assets/_Game/Data/Items/EmojiCards`에는 ID `200~213`의 카드 14종이 있다.
- `ItemDatabase.asset`은 기존 14종을 모두 포함한다.
- `EmojiStartingLoadout.asset`은 `Exclamation`, `Right`, `Good`을 각각 5장
  참조한다.
- `world_card.prefab`의 기본 `ItemPickup.m_itemData`는 기존 `Bad`를 참조한다.
- `GameScene.unity`에는 공용 `world_card` 프리팹 인스턴스가 13개 있고, 13개
  모두 `m_itemData`를 명시적으로 오버라이드한다.
- 현재 씬 배치는 `Exclamation` 3개, `Question` 3개, `Left` 3개,
  `Confirm` 3개, `Hmm` 1개이다.

### 3.2 새 원본

새 PNG 17개는 모두 `101×160` RGBA 이미지이다. 현재 `.meta`는
`textureType: 0`, `spriteMode: 0`, `alphaIsTransparency: 0`이므로 아직
Sprite 자산 계약을 충족하지 않는다.

### 3.3 수용량 제약

게임 시작 검증은 시작 로드아웃과 정적 배치의 합집합을 활성 이모지 종류로 센다.
현재 최대 허용 종류는 8종이다. 따라서 17종을 데이터베이스에 등록하더라도 한
스테이지의 시작 로드아웃과 정적 배치가 동시에 9종 이상을 사용해서는 안 된다.

## 4. 접근안 비교

### 접근안 A: 새 17종 데이터 자산을 만들고 모든 소비자를 명시적으로 교체한다 — 선택

새 의미와 ID가 일치하는 `EmojiCardData`를 17개 만들고, 시작 로드아웃,
데이터베이스, 공용 프리팹 및 씬 참조를 새 GUID로 교체한다. 전환 검증 뒤 기존
14종을 삭제한다.

- 장점: 기존 GUID가 다른 의미로 변하지 않으며 이름·ID·Sprite 관계가 명확하다.
- 단점: 소비자 참조를 빠짐없이 전환해야 하므로 계약 테스트와 참조 감사가 필요하다.

### 접근안 B: 기존 14개 자산을 재사용하고 3개만 추가한다

변경되는 GUID 수는 줄지만 `Exclamation` 같은 기존 자산이 `Bad` 또는
`ColorBlue`처럼 다른 의미로 바뀔 수 있다. 누락된 참조가 오류 없이 다른 카드로
동작할 위험이 있어 선택하지 않는다.

### 접근안 C: PNG만 교체하고 기존 14종 구성을 유지한다

작업량은 가장 작지만 색상 카드, 숫자 카드, `Police`를 정식 데이터로 등록할 수
없다. 17종 전체 교체 요구를 충족하지 않아 선택하지 않는다.

## 5. 새 카드 계약

자산 파일명은 `Emoji_<ID>_<Name>.asset`으로 통일한다. 모든 항목은 동일한
행의 PNG를 `m_icon`과 `m_decalSprite`에 함께 할당한다.

| ID | Name | 데이터 자산 | PNG |
|---:|---|---|---|
| 200 | Bad | `Emoji_200_Bad.asset` | `bad.png` |
| 201 | Bell | `Emoji_201_Bell.asset` | `bell.png` |
| 202 | Check | `Emoji_202_Check.asset` | `check.png` |
| 203 | ColorBlue | `Emoji_203_ColorBlue.asset` | `color-blue.png` |
| 204 | ColorRed | `Emoji_204_ColorRed.asset` | `color-red.png` |
| 205 | ColorYellow | `Emoji_205_ColorYellow.asset` | `color-yellow.png` |
| 206 | Downward | `Emoji_206_Downward.asset` | `downward.png` |
| 207 | Good | `Emoji_207_Good.asset` | `good.png` |
| 208 | Hmm | `Emoji_208_Hmm.asset` | `hmm.png` |
| 209 | Num1 | `Emoji_209_Num1.asset` | `num_1.png` |
| 210 | Num2 | `Emoji_210_Num2.asset` | `num_2.png` |
| 211 | Num3 | `Emoji_211_Num3.asset` | `num_3.png` |
| 212 | Num4 | `Emoji_212_Num4.asset` | `num_4.png` |
| 213 | Police | `Emoji_213_Police.asset` | `police.png` |
| 214 | Right | `Emoji_214_Right.asset` | `right.png` |
| 215 | Upward | `Emoji_215_Upward.asset` | `upward.png` |
| 216 | Watch | `Emoji_216_Watch.asset` | `watch.png` |

## 6. Sprite Importer 계약

17개 PNG는 Unity Editor의 `TextureImporter`를 통해 다음 값으로 통일한다.

| 설정 | 값 |
|---|---|
| Texture Type | `Sprite (2D and UI)` |
| Sprite Mode | `Single` |
| Alpha Source | 입력 텍스처 알파 사용 |
| Alpha Is Transparency | 활성 |
| Read/Write | 비활성 |
| Generate Mip Maps | 비활성 |

기존 `.meta`의 GUID는 보존하고 importer 설정만 변경한다. 원본 PNG 자체는
수정하지 않는다. Sprite의 단일 서브에셋을 각 카드의 아이콘과 데칼에 할당한다.

## 7. 카드 공통 필드와 밸런스 보존

17개 새 카드 모두 기존 검증된 카드와 같은 공용 참조를 사용한다.

- `m_worldItemPrefab`과 `m_equipPrefab`: 기존 공용 `world_card`
- `m_projectilePrefab`: 기존 공용 투척 카드 프리팹
- `m_cardMeshMaterial`: 기존 공용 카드 재질
- `m_decalPrefab`: 기존 공용 데칼 카드 프리팹
- `m_maxStack`: `9`
- `m_maxRecoveryCount`: `5`

동일한 의미가 있는 9종은 기존 카드의 확률 가중치, 가방 비용 및 판매 가격을
그대로 승계한다. 새 의미 8종은 클래스의 직렬화 기본값인 가중치 `10`, 가방 비용
`1`, 판매 가격 `10`을 사용한다.

| 신규 카드 | 승계 원본 | Weight | BagCapacityCost | SellPrice |
|---|---|---:|---:|---:|
| Bad | 기존 Bad | 8 | 45 | 225 |
| Bell | 기존 Bell | 4 | 60 | 300 |
| Check | 기존 Confirm | 7 | 85 | 425 |
| Downward | 기존 Downward | 7 | 70 | 350 |
| Good | 기존 Good | 8 | 40 | 200 |
| Hmm | 기존 Hmm | 6 | 50 | 250 |
| Right | 기존 Right | 7 | 80 | 400 |
| Upward | 기존 Upward | 7 | 65 | 325 |
| Watch | 기존 Watch | 4 | 55 | 275 |
| ColorBlue, ColorRed, ColorYellow | 신규 기본값 | 10 | 1 | 10 |
| Num1, Num2, Num3, Num4 | 신규 기본값 | 10 | 1 | 10 |
| Police | 신규 기본값 | 10 | 1 | 10 |

이번 교체는 그래픽과 카드 종류 등록 작업이므로 기존 의미 카드의 밸런스를 바꾸거나
신규 종류 사이에 임의의 희귀도 차등을 도입하지 않는다. 이모지 카드는
`EmojiCardData.CanStoreInBag == false`이므로 가방 저장 동작 자체는 계속 차단된다.
향후 밸런스 변경은 별도 승인 범위로 분리한다.

## 8. 소비자별 명시적 전환

### 8.1 시작 로드아웃

| 슬롯 | 기존 | 신규 | 수량 |
|---|---|---|---:|
| Card1 | Exclamation | Good (`207`) | 5 |
| Card2 | Right | Check (`202`) | 5 |
| Card3 | Good | Right (`214`) | 5 |

세 슬롯은 서로 다른 ID를 유지하며 기존 `ValidateLoadout()` 계약을 충족한다.

### 8.2 ItemDatabase

`ItemDatabase.asset`의 기존 이모지 카드 14개 참조를 제거하고 새 17개를 ID
오름차순으로 등록한다. 이모지가 아닌 기존 ItemData의 순서와 참조는 보존한다.
동기화 도구가 목록을 재정렬할 경우 최종 결과가 ID 중복 없이 17종을 정확히
포함하는지 계약으로 검증한다.

### 8.3 공용 월드 카드 프리팹

`world_card.prefab`의 기본 `ItemPickup.m_itemData`는 기존 `Bad`에서 새
`Bad (200)`으로 교체한다. 공용 프리팹의 그 밖의 직렬화 필드는 변경하지 않는다.

### 8.4 GameScene 정적 픽업

기존 13개 인스턴스의 Transform, 부모, SortKey 및 수량은 보존하고 이름과
`m_itemData`만 다음과 같이 바꾼다.

| 기존 오브젝트 | 신규 카드 | 신규 오브젝트 이름 |
|---|---|---|
| `EmojiCard_Exclamation_01` | Bell (`201`) | `EmojiCard_Bell_01` |
| `EmojiCard_Exclamation_02` | Bell (`201`) | `EmojiCard_Bell_02` |
| `EmojiCard_Exclamation_03` | Bell (`201`) | `EmojiCard_Bell_03` |
| `EmojiCard_Question_01` | Num1 (`209`) | `EmojiCard_Num1_01` |
| `EmojiCard_Question_02` | Num2 (`210`) | `EmojiCard_Num2_01` |
| `EmojiCard_Question_03` | Num3 (`211`) | `EmojiCard_Num3_01` |
| `EmojiCard_Left_01` | Right (`214`) | `EmojiCard_Right_01` |
| `EmojiCard_Left_02` | Right (`214`) | `EmojiCard_Right_02` |
| `EmojiCard_Left_03` | Right (`214`) | `EmojiCard_Right_03` |
| `EmojiCard_Confirm_01` | Check (`202`) | `EmojiCard_Check_01` |
| `EmojiCard_Confirm_02` | Check (`202`) | `EmojiCard_Check_02` |
| `EmojiCard_Confirm_03` | Check (`202`) | `EmojiCard_Check_03` |
| `world_card (2)` | Hmm (`208`) | `EmojiCard_Hmm_01` |

이 배치는 시작 로드아웃의 `Good`, `Check`, `Right`와 합쳐 정확히 8종
(`Good`, `Check`, `Right`, `Bell`, `Hmm`, `Num1`, `Num2`, `Num3`)을
사용한다. 따라서 17종 전체 등록과 현재 스테이지 최대 8종 계약을 동시에 충족한다.
`Bad`, 세 색상, `Downward`, `Num4`, `Police`, `Upward`, `Watch`는
데이터베이스에는 등록하지만 이 스테이지의 정적 픽업에는 배치하지 않는다.

### 8.5 기존 데이터 삭제 순서

1. 새 17종 생성과 모든 소비자 전환을 완료한다.
2. 프로젝트 소유 범위에서 기존 14개 데이터 GUID 참조가 0개인지 검사한다.
3. Unity Editor에서 기존 14개 `.asset`을 삭제하여 대응 `.meta`도 함께 제거한다.
4. 삭제 후 재임포트와 계약 검증을 실행한다.

기존 데이터 삭제를 먼저 수행하지 않는다. 참조가 하나라도 남으면 삭제를 중단하고
소비자 매핑을 보완한다.

## 9. 데이터 흐름

```text
17 PNG
  └─ TextureImporter (Sprite/Single/Alpha)
      └─ 17 EmojiCardData (ID 200~216)
          ├─ m_icon / m_decalSprite
          ├─ ItemDatabase → 런타임 ID 조회
          ├─ EmojiStartingLoadout → Good/Check/Right × 5
          ├─ world_card 기본값 → Bad
          └─ GameScene 13개 픽업 → 7개 정적 종류

시작 3종 ∪ 정적 7종 = 활성 8종
  └─ EmojiStageCapacityRules 검증 통과
```

아이템 획득 후 기존 경로가 `EmojiCardData`의 공용 투사체·재질·데칼 프리팹과
새 Sprite를 사용한다. 런타임 코드 변경은 필요하지 않다.

## 10. 오류 처리와 롤백

- PNG가 17개가 아니거나 이름이 표와 다르면 데이터 생성을 중단한다.
- importer 계약을 충족하지 않은 PNG가 있으면 카드 참조 전환을 진행하지 않는다.
- ID 중복, 누락, 비연속 또는 데이터 이름 불일치가 있으면 데이터베이스 전환을
  실패로 처리한다.
- 공용 프리팹·재질 참조가 누락된 카드는 유효한 카드로 인정하지 않는다.
- 기존 GUID 참조가 남아 있으면 기존 14종 삭제를 중단한다.
- 씬의 정적 픽업 수가 13개가 아니거나 활성 합집합이 8종이 아니면 씬 저장을
  중단한다.
- Unity가 씬을 대규모 재직렬화하거나 관련 없는 오브젝트를 변경하면 씬 변경만
  폐기하고 최신 기준 씬에 승인된 이름과 `m_itemData` 변경을 다시 적용한다.
- 전환 실패 시 새 17종 소비자 변경을 되돌리고 기존 14종과 기존 참조를 유지한다.
  기존 데이터는 최종 검증 전까지 삭제하지 않으므로 롤백 기준점이 보존된다.

## 11. 구현 및 검증 방식

모든 `.asset`, `.prefab`, `.unity`, importer 설정과 삭제는 Unity
`6000.3.19f1` Editor에서 수행한다. linked worktree를 사용할 경우 물리
`projectRoot`가 정확히 일치하는 전용 MCP 인스턴스의 정확한 `Name@hash`와
`ready_for_tools=true`를 확인한 후 작업한다. Unity 직렬화 파일을 텍스트로 직접
편집하지 않는다.

### 11.1 자동 계약 검증

focused EditMode 테스트는 다음을 검증한다.

- PNG 17개가 모두 Sprite, Single, Alpha Transparency, mipmap 비활성 설정이다.
- 새 데이터가 정확히 17개이며 ID가 `200~216`으로 중복 없이 연속이다.
- 각 데이터의 이름, ID, `m_icon`, `m_decalSprite`가 5절 표와 일치한다.
- 각 데이터의 icon과 decal이 같은 새 PNG Sprite를 참조한다.
- 모든 데이터의 공용 프리팹·재질과 공통 값이 7절 계약과 일치한다.
- `ItemDatabase`가 새 17종을 정확히 포함하고 기존 14종 GUID를 포함하지 않는다.
- 시작 로드아웃이 `Good`, `Check`, `Right` 각 5장이다.
- `world_card.prefab` 기본 데이터가 새 `Bad`이다.
- `GameScene`의 13개 픽업 이름·카드 매핑이 8.4절과 일치한다.
- 시작 로드아웃과 씬 배치의 활성 종류 합집합이 정확히 8종이며 용량 검증이 통과한다.
- 프로젝트 소유 소비자에서 기존 14개 데이터 GUID 참조가 0개이다.
- 씬을 열고 닫는 테스트는 전체 `SceneManagerSetup`을 저장·복원한다.

### 11.2 완료 전 검증

- exact-match MCP Editor에서 재임포트와 컴파일 완료를 확인한다.
- Console Error가 0개인지 확인한다.
- focused EditMode 테스트 결과 XML과 `Test run completed` 로그를 확인한다.
- `git diff --check`를 통과시킨다.
- 씬 diff에서 승인된 13개 이름과 `m_itemData` 외 Transform, 계층, 수량,
  미니맵, UI 및 조명 변경이 없는지 의미 단위로 검수한다.
- 삭제된 기존 14종과 생성된 새 17종의 `.asset/.meta` 쌍을 확인한다.

PlayMode, 멀티프로세스 네트워크, 실제 시각 비교, 전체 EditMode, Player Build 및
외부 CI는 현재 설계 문서 검증 범위에서는 `not_run`이다. 구현 단계에서 사용자가
별도로 승인한 항목만 실행하며, 컴파일과 focused 테스트가 런타임·시각 검증을
대체한다고 주장하지 않는다.

## 12. 변경 파일 범위

구현 계획은 다음 범위로 제한한다.

- `Assets/_Game/Art_2D/emoji_cards_17_assets/*.png.meta` 17개
- `Assets/_Game/Data/Items/EmojiCards`의 기존 14개 `.asset/.meta` 삭제
- 같은 폴더의 새 17개 `.asset/.meta` 생성
- `Assets/_Game/Data/Items/EmojiStartingLoadout.asset`
- `Assets/_Game/Data/Items/ItemDatabase.asset`
- `Assets/_Game/Prefabs/world_card.prefab`
- `Assets/_Game/Scenes/GameScene.unity`
- 이 교체 계약만 검증하는 `Assets/_Game/Tests/EditMode/Items`의 테스트와 `.meta`

런타임 C# 코드, 서드파티, Packages, ProjectSettings, 조명 데이터, 미니맵,
다른 씬·프리팹 및 관련 없는 dirty 파일은 변경하지 않는다.
