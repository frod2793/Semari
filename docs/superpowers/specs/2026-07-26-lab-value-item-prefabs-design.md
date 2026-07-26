# 연구소 가치 아이템 프리팹 설계

## 1. 목적과 승인 범위

Confluence 데이터베이스 `42827777`의 연구소 상호작용 오브젝트 14행을 실제 프로젝트 자산으로 등록한다. 결과물은 프로젝트 소유 네트워크 프리팹, 정적 데이터, 아이콘, 드롭 데이터와 중앙 `ItemDatabase` 등록을 포함한다.

이번 범위는 다음 동작까지 포함한다.

- 일반 가치품의 가방 저장, 무게와 판매가 반영
- 모든 오브젝트의 중력 계수, 충돌, 잡기, 파괴 가능 여부 적용
- 카드 키·플로피 디스크·작은 키의 3종류 × 3색 구성과 가방 저장 차단
- 9개 연구소 키 중 정확히 1개만 정답이 되는 식별 경계
- 수상한 상자와 일반 상자의 파괴 및 이모지 카드 정확히 4장·2장 가중치 드롭
- 그래픽 카드 RAR의 FBX와 텍스처를 프로젝트 소유 경로로 추출·임포트

실제 연구소 씬 배치 수량과 위치, 금고 개방 뒤 그래픽 카드·DDR5 RAM을 출현시키는 씬 연출, 신규 파괴 이펙트 제작은 포함하지 않는다. 프리팹과 데이터는 이후 씬 배치가 가능한 완성 상태로 제공한다.

## 2. 설계 원칙

### 2.1 프로젝트 소유 래퍼

`Assets/Akduman`, `Assets/HorrorPuzzleItems`, `Assets/_Game/_DesignSource/stuff` 아래 원본은 수정하지 않는다. 각 원본 모델 또는 원본 프리팹을 자식으로 포함하는 프로젝트 소유 래퍼 프리팹을 `Assets/_Game/Prefabs/Items/Lab` 아래 만든다.

래퍼 루트가 네트워크, 물리, 상호작용과 아이템 데이터의 권위 지점이다. 원본 자식은 렌더러와 원본 재질만 제공한다. 원본 프리팹에 붙은 불필요한 Collider, Rigidbody, 카메라, 조명, 스크립트는 래퍼 계약에 사용하지 않으며, 프로젝트 소유 래퍼에서 명시적으로 구성한 컴포넌트만 런타임 계약으로 인정한다.

### 2.2 기존 구조의 재사용과 최소 확장

- 가방 저장과 공용 재화 반영은 기존 `ItemData` → `ItemPickup` → `GameManager.TryStoreLoot` 흐름을 유지한다.
- 중력은 기존 `NetworkObjectGravity`를 사용한다. `ItemPickup.OnDropped`가 Unity 기본 중력을 다시 켜지 않도록 `NetworkObjectGravity`가 있는 경우 `useGravity=false`를 보존한다.
- 파괴는 `ItemPickup`과 충돌하지 않는 프로젝트 소유 `LabItemDestructible`이 담당한다. `IPickable` 구현은 `ItemPickup` 하나만 유지해 상호작용 대상 선택의 컴포넌트 순서 의존성을 제거한다.
- 14행의 물리·파괴 규격은 `LabItemData : ItemData`에 둔다. 생성기가 `NetworkObjectGravity`와 Collider에 투영하는 직렬화 값은 파생 산출물이며 계약 테스트로 원본 데이터와의 일치를 강제한다.
- 기존 `InteractableProp`과 기존 `Resources/Data/Props/*.json`은 변경하지 않는다. 기존 드롭 구현은 독립 확률 평가라 “가중치에 따라 정확히 N장”을 보장하지 못하므로 연구소 상자에는 사용하지 않는다.

## 3. 데이터 모델

### 3.1 `LabItemData`

`LabItemData`는 기존 가방 필드에 다음 읽기 전용 속성을 추가한다.

- `GravityScale` (`float`, 0 이상)
- `UsesCollision` (`bool`)
- `IsPickable` (`bool`)
- `IsDestructible` (`bool`)
- `MaxHealth` (`float`, 파괴 가능일 때 0보다 큼)
- `DropTable` (`WeightedEmojiDropTable`, 상자 두 종 외에는 null)
- `DropCount` (`int`, 수상한 상자 4, 상자 2, 나머지 0)
- `LabKeyIdentity` (`LabKeyIdentity.None` 또는 9개 키 식별자)
- `Availability` (`Default` 또는 `AfterVaultOpened`)

`OnValidate`는 다음을 오류로 보고한다.

- 음수 중력, 파괴 가능한데 체력이 0 이하인 데이터
- 드롭 수와 드롭 테이블 중 하나만 설정된 데이터
- 가방 저장 불가인데 양의 판매가를 가진 데이터
- 키 식별자가 있는데 가방 저장 가능 또는 파괴 가능인 데이터
- `AfterVaultOpened`인데 그래픽 카드나 DDR5 RAM이 아닌 데이터

가방 저장 불가 오브젝트도 기존 `ItemData.BagCapacityCost`가 최소 1을 반환하므로 직렬화 값은 `1`, 판매가는 `0`으로 고정한다. 이 값은 `CanStoreInBag=false` 게이트 뒤에서만 존재하며 실제 가방 계산에 사용하지 않는다.

### 3.2 9개 연구소 키

기존 `VaultKeyData.Color`만으로는 같은 색의 카드 키·플로피·작은 키를 구분할 수 없어 “9개 중 1개 정답”을 만족하지 못한다. 연구소 키는 `LabItemData.LabKeyIdentity`로 다음 9개를 고유하게 식별한다.

- `CardRed`, `CardBlue`, `CardYellow`
- `FloppyRed`, `FloppyBlue`, `FloppyYellow`
- `SmallKeyRed`, `SmallKeyBlue`, `SmallKeyYellow`

라운드 시작 시 서버가 9개 값 중 하나를 `CorrectLabKeyIdentity`로 선택하고 네트워크 상태로 복제한다. `VaultController`는 연구소 키가 접촉하면 이 고유 식별자를 비교한다. 기존 `VaultKeyData`와 `VaultKeyColor` 기반 금고 키 경로는 호환성을 위해 유지하며 연구소 키 판정과 혼용하지 않는다.

정답 선택은 서버 권위에서 라운드마다 한 번만 수행한다. 정답이 아닌 8개는 소모하거나 가방에 넣지 않으며, 금고 접촉 뒤에도 월드에 남는다. 연구소 키 단서가 필요한 소비자는 `LabKeyIdentity`를 표시 이름으로 변환하는 순수 포매터를 사용한다.

### 3.3 가중 이모지 드롭

`WeightedEmojiDropTable`은 `EmojiCardData` 참조와 양의 정수 가중치의 배열이다. 두 상자는 동일한 기본 테이블을 참조하고 `DropCount`만 4와 2로 다르게 둔다.

서버는 상자가 파괴되는 단일 권위 시점에 누적 가중치 방식으로 복원 추출을 `DropCount`회 수행한다. 따라서 각 추출은 한 장을 반드시 선택하며 총 스폰 수는 정확히 N장이다. 같은 카드가 여러 번 선택될 수 있다. 현재 ItemDatabase에 등록된 이모지 카드 `200`~`213`을 후보로 사용하고, 각 카드의 가중치는 별도 기획값이 없으므로 모두 `1`로 고정한다. 이는 14종 전체를 균등 확률로 추출한다.

## 4. 14행 자산 매핑과 규격

| 행 | 표시 이름 | 구체 프리팹 | 원본 자산 | 가치 | 무게 | 중력 | 충돌 | 잡기 | 파괴 | 드롭 |
| ---: | --- | --- | --- | ---: | ---: | ---: | :---: | :---: | :---: | --- |
| 1 | 노트북 | `LabLaptopBlack`, `LabLaptopBlue` | ToonTastic `Prop_Notebook_00`, `Prop_Notebook_02` | 2000 | 100 | 1 | O | O | O | 없음 |
| 2 | 카드 키 | `LabCardKeyRed/Blue/Yellow` | HorrorPuzzleItems Card 3색 | 저장 불가 | 저장 불가 | 1 | X | O | X | 없음 |
| 3 | 플로피 디스크 | `LabFloppyRed/Blue/Yellow` | HorrorPuzzleItems Floppy 3색 | 저장 불가 | 저장 불가 | 1 | X | O | X | 없음 |
| 4 | 작은 키 | `LabSmallKeyRed/Blue/Yellow` | HorrorPuzzleItems `SmallKey_Rusty` 모델 + 프로젝트 소유 3색 재질 | 저장 불가 | 저장 불가 | 1 | X | O | X | 없음 |
| 5 | 수상한 상자 | `LabSuspiciousCrate` | `stuff/box_A.fbx` | 저장 불가 | 저장 불가 | 1 | O | O | O | 균등 가중 이모지 4장 |
| 6 | 상자 | `LabCrate` | `stuff/Pickup_Crate.fbx` | 저장 불가 | 저장 불가 | 0.7 | O | O | O | 균등 가중 이모지 2장 |
| 7 | 라디오 | `LabRadio` | `stuff/Radio.fbx` | 40 | 40 | 1 | O | O | O | 없음 |
| 8 | 권총 | `LabPistol` | `stuff/Pistol_3.fbx` | 500 | 10 | 1 | X | O | X | 없음 |
| 9 | 로봇 머리 | `LabRobotHead` | Robot Kit `model.obj`의 노란 머리 메시 | 3000 | 200 | 1.3 | O | O | O | 없음 |
| 10 | 후라이팬 | `LabFryingPan` | `stuff/Pan.fbx` | 10 | 20 | 1 | O | O | X | 없음 |
| 11 | 전등 | `LabDeskLight` | `stuff/Light_Desk.fbx` | 20 | 10 | 1 | O | O | O | 없음 |
| 12 | 레이더 | `LabRadar` | `stuff/Roof_Radar.fbx` | 3000 | 600 | 1 | O | O | X | 없음 |
| 13 | 그래픽 카드 | `LabGraphicsCard` | RAR의 FBX + PNG 2개 | 3000 | 100 | 1 | O | O | O | 없음 |
| 14 | DDR5 RAM | `LabDDR5Ram` | `stuff/RAM by iPoly3D - obBMPOGYvy/RAM.fbx` | 2000 | 20 | 1 | O | O | O | 없음 |

노트북의 “검은색·파란 배경 모델 2종”은 검은 본체가 분명한 `Prop_Notebook_00`과 파란 화면 계열 `Prop_Notebook_02`를 사용한다. 구현 시 실제 렌더 결과에서 의미가 뒤바뀌면 이름과 참조를 함께 교환하되 두 외형 계약은 유지한다.

작은 키 원본에는 Rusty 한 종류만 있으므로 원본 메시를 재사용하고 `Assets/_Game/Art_3D/Items/Lab/Materials/Keys`에 Red, Blue, Yellow URP 재질을 생성한다. 카드 키와 플로피는 기존 3색 원본 프리팹을 그대로 시각 자식으로 사용한다.

노트북·라디오·로봇 머리·전등·그래픽 카드·DDR5 RAM은 파괴 시 드롭 명세가 없으므로 파괴 후 제거만 하고 추가 아이템을 생성하지 않는다. 권총은 발사 기능이나 무기 컴포넌트를 포함하지 않는다.

## 5. ID와 이름 정책

하나의 `ItemData.WorldPrefab`은 하나의 구체 외형만 참조할 수 있으므로 14개 논리 행을 21개 구체 데이터로 등록한다. ID는 기존 `1001` 임시 전리품과 충돌하지 않는 연구소 전용 `1100`번대를 사용한다.

| ID | 데이터/프리팹 |
| ---: | --- |
| 1101, 1102 | 노트북 Black, Blue |
| 1111, 1112, 1113 | 카드 키 Red, Blue, Yellow |
| 1121, 1122, 1123 | 플로피 Red, Blue, Yellow |
| 1131, 1132, 1133 | 작은 키 Red, Blue, Yellow |
| 1141, 1142 | 수상한 상자, 상자 |
| 1151 | 라디오 |
| 1152 | 권총 |
| 1153 | 로봇 머리 |
| 1154 | 후라이팬 |
| 1155 | 전등 |
| 1156 | 레이더 |
| 1157 | 그래픽 카드 |
| 1158 | DDR5 RAM |

파일명은 영문 PascalCase, 사용자 표시 이름은 한국어를 사용한다. 변형 데이터의 표시 이름에는 색상을 붙인다. 예: `파란색 카드 키`, `검은색 노트북`. 모든 데이터의 `MaxStack`은 1이다.

## 6. 파일 배치

### 6.1 프로젝트 소유 런타임과 데이터

```text
Assets/_Game/Scripts/04_Items/Lab/
  LabItemData.cs
  LabKeyIdentity.cs
  WeightedEmojiDropTable.cs
  LabItemDestructible.cs

Assets/_Game/Data/Items/Lab/
  LabLaptopBlack.asset ... LabDDR5Ram.asset
  LabEmojiDropTable.asset

Assets/_Game/Prefabs/Items/Lab/
  LabLaptopBlack.prefab ... LabDDR5Ram.prefab

Assets/_Game/Art_2D/ItemIcons/Lab/
  LabLaptopBlack.png ... LabDDR5Ram.png

Assets/_Game/Art_3D/Items/Lab/Materials/Keys/
  LabSmallKeyRed.mat
  LabSmallKeyBlue.mat
  LabSmallKeyYellow.mat
```

### 6.2 그래픽 카드 압축 해제

RAR 원본은 `Assets/_Game/_DesignSource/stuff/43--winrar-3.rar`에 그대로 둔다. 게임에서 사용하는 추출물만 다음처럼 이름을 정규화해 프로젝트 소유 경로로 복사한다.

```text
Assets/_Game/Art_3D/Items/Lab/GraphicsCard/
  LabGraphicsCard.fbx
  LabGraphicsCard_BaseColor.png
  LabGraphicsCard_Detail.png
  LabGraphicsCard.mat
```

Blender 원본은 런타임에 필요하지 않으므로 프로젝트로 복사하지 않는다. FBX 재질 슬롯에 두 텍스처를 대조한 뒤 URP Lit 재질을 명시적으로 연결한다. 파일명에 공백·쉼표가 섞인 RAR 내부 이름은 프로젝트 경로에 유지하지 않는다.

### 6.3 에디터 생성기와 테스트

반복적인 21개 에셋·프리팹 생성은 결정론적 에디터 생성기로 수행한다.

```text
Assets/_Game/Scripts/Editor/Items/Lab/LabItemAssetBuilder.cs
Assets/_Game/Tests/EditMode/Items/LabItemAssetContractTests.cs
Assets/_Game/Tests/EditMode/Items/LabWeightedDropTests.cs
Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs
```

생성기는 명시적인 메뉴 실행만 제공하고 플레이 모드나 도메인 재로드 때 자동 실행하지 않는다. 동일 입력으로 재실행하면 기존 프로젝트 소유 에셋을 갱신하되 GUID를 보존한다. 서드파티 및 DesignSource 파일은 쓰기 대상이 될 수 없다.

## 7. 프리팹 계약

모든 21개 래퍼 루트는 다음을 갖는다.

- `NetworkObject`
- `Rigidbody`
- `NetworkRigidbody3D`
- `NetworkObjectGravity`
- `ItemPickup`
- 모델 크기에 맞춘 단순 Collider 한 개 이상
- `FusionPrefab` 라벨
- 루트 `localScale=(1,1,1)`과 활성 상태

`ItemPickup.m_itemData`는 자신과 동일한 이름의 `LabItemData`를 참조한다. `LabItemData.m_worldItemPrefab`은 해당 래퍼를 역참조한다.

생성기는 `LabItemData.GravityScale`을 `NetworkObjectGravity.m_initialGravityScale`에, `UsesCollision`을 Collider의 `isTrigger` 반대값에 투영한다. 이 두 직렬화 값은 사람이 별도로 편집하는 설정이 아니며, 생성기 재실행과 계약 테스트가 데이터와 동일하게 유지한다. `LabItemDestructible`은 `ItemPickup.ItemData`에서 체력·드롭 값을 직접 읽으므로 별도의 프리팹 복제 필드를 갖지 않는다.

파괴 가능한 프리팹은 추가로 `LabItemDestructible`을 갖는다. 이 컴포넌트는 서버 권위 체력, 한 번만 실행되는 파괴 상태, 드롭 스폰과 지연 Despawn을 담당한다. 파괴 불가 프리팹에는 컴포넌트를 붙이지 않는다.

비충돌 오브젝트는 Collider를 제거하지 않고 `isTrigger=true`로 설정해 조준·잡기와 금고 접촉을 유지한다. 충돌 오브젝트는 `isTrigger=false`다. 잡기 값은 14행 모두 O이므로 모든 프리팹에 `ItemPickup`을 둔다.

아이콘은 각 래퍼의 실제 모델과 재질을 정사영 카메라로 렌더한 투명 PNG로 생성한다. 모든 아이콘은 Sprite(2D and UI), 알파 투명, 동일한 픽셀 크기와 패딩 정책을 사용하며 임시 플레이스홀더를 허용하지 않는다.

## 8. 런타임 흐름

### 8.1 스폰과 물리

1. 서버가 `LabItemData.WorldPrefab`을 Fusion으로 스폰한다.
2. `ItemPickup`은 데이터와 네트워크 ID를 해석한다.
3. `NetworkObjectGravity`는 기본 Rigidbody 중력을 끄고 전역 중력 × `GravityScale`을 서버에서 적용한다.
4. 잡으면 Rigidbody를 kinematic으로 만들고 Collider를 비활성화한다.
5. 놓으면 kinematic만 해제하고 `NetworkObjectGravity`가 계속 중력을 전담한다.

### 8.2 가방 저장

1. 플레이어가 들고 있거나 조준한 `ItemPickup`에 가방 저장 입력을 유지한다.
2. 기존 `GameManager.TryStoreLoot`가 `CanStoreInBag`을 검사한다.
3. 저장 가능하면 `BagCapacityCost × Amount`와 `SellPrice × Amount`를 기존 원자 트랜잭션으로 반영하고 월드 오브젝트를 Despawn한다.
4. 키와 상자는 `CanStoreInBag=false`이므로 상태 변경 없이 거절된다.

### 8.3 파괴와 드롭

1. 서버 권위 `LabItemDestructible.OnDamage`만 체력을 감소시킨다.
2. 체력이 0 이하가 되는 첫 호출이 파괴 상태를 확정한다.
3. 렌더러와 Collider를 비활성화한다.
4. 상자는 가중 테이블에서 정확히 `DropCount`번 뽑아 각 `EmojiCardData.WorldPrefab`을 Fusion으로 스폰한다.
5. 모든 클라이언트가 상태 변경을 렌더한 뒤 원본 오브젝트를 Despawn한다.
6. 상자 외 파괴 가능 가치품은 드롭 없이 제거한다.

### 8.4 금고 키

1. 서버가 라운드 초기화 때 9개 `LabKeyIdentity` 중 하나를 고른다.
2. 금고 접촉 Collider가 `ItemPickup.ItemData`를 `LabItemData`로 해석한다.
3. 식별자가 정답과 같을 때만 기존 금고 개방 상태 전이를 호출하고 그 키를 Despawn한다.
4. 오답은 상태를 바꾸거나 키를 제거하지 않는다.

그래픽 카드와 DDR5 RAM의 `Availability=AfterVaultOpened`는 데이터 등록과 후속 스폰 시스템의 필터 계약이다. 이번 작업은 씬 출현 위치를 임의로 정하지 않는다.

## 9. 오류 처리와 원자성

- 원본 모델, 머티리얼 또는 텍스처가 없으면 생성기는 해당 항목만 임시 대체하지 않고 전체 빌드를 실패시킨다.
- ID 중복, null 아이콘, null 프리팹, 데이터↔프리팹 역참조 불일치는 중앙 DB 저장 전에 실패시킨다.
- 에셋 생성 중 실패하면 새로 만든 프로젝트 소유 파일만 제거하고 기존 에셋의 GUID와 이전 직렬화 값을 복원한다.
- 드롭 테이블이 비었거나 총 가중치가 0이면 파괴는 진행하되 드롭은 중단하고 서버에서 오류를 한 번 기록한다. 임의 기본 카드를 생성하지 않는다.
- 선택된 카드가 DB에 없거나 WorldPrefab이 없으면 해당 추출을 다른 카드로 대체하지 않고 오류를 기록한다. 정확한 N장 계약이 깨졌음을 감출 수 없게 한다.
- 네트워크 권위가 없는 클라이언트의 파괴·드롭·금고 판정 요청은 상태를 변경하지 않는다.
- `NetworkObjectGravity`가 없거나 중력 계수가 데이터와 다르면 프리팹 계약 검증에서 실패한다.

## 10. 검증 경계와 완료 조건

### 10.1 정적·EditMode 계약

- 21개 `LabItemData`의 ID가 고유하고 표의 경제·물리·행동 값과 일치한다.
- 모든 데이터가 `ItemDatabase.asset`에 정확히 한 번 등록된다.
- 21개 프리팹이 프로젝트 소유 경로에 있고 데이터↔프리팹, 아이콘, 원본 시각 자산을 올바르게 참조한다.
- 서드파티 및 DesignSource 원본의 Git blob/GUID가 변경되지 않는다.
- 모든 프리팹의 네트워크·물리·Collider·Fusion 라벨 계약을 검사한다.
- 9개 키 식별자가 중복 없이 모두 존재하고 저장·파괴가 금지된다.
- 고정 시드에서 가중 추출이 호출당 정확히 한 카드를 반환하며 4회와 2회 요청이 정확한 개수를 만든다.
- 그래픽 카드 FBX와 두 텍스처가 정규화 경로에 존재하고 재질에 연결된다.

### 10.2 PlayMode 계약

- 잡기/놓기 뒤 `NetworkObjectGravity`가 유일한 중력 공급자로 유지된다.
- 비충돌 아이템은 잡기 Raycast와 금고 Trigger를 유지하면서 물리 충돌을 막는다.
- 가방 저장 가능 아이템은 무게와 가격을 반영하고, 저장 불가 키·상자는 거절된다.
- 서버 권위 파괴는 한 번만 처리되고 상자 두 종은 각각 정확히 4장·2장을 스폰한다.
- 9개 키 중 선택된 단 하나의 식별자만 금고를 연다.

### 10.3 Unity 에디터 확인

- 대상 linked worktree 전용 Unity 6000.3.19f1 Editor와 exact-match MCP 인스턴스에서 임포트와 컴파일 오류 0건을 확인한다.
- Prefab Mode에서 각 대표군(노트북, 키 3종, 상자, 일반 가치품, 그래픽 카드, RAM)의 스케일, 방향, Collider와 재질을 시각 확인한다.
- 아이콘 21개가 잘리지 않고 투명 배경과 일관된 패딩을 갖는지 확인한다.

Player Build, 외부 CI, 실제 GameScene 배치, 멀티프로세스 네트워크 검증은 이번 완료 조건에 포함하지 않는다. 이 항목들은 실행하지 않았다면 `not_run`으로 보고한다.

## 11. 범위 밖 항목

- 연구소 씬의 배치 위치와 수량 결정
- 금고 개방 후 그래픽 카드·DDR5 RAM 출현 연출과 스폰 지점
- 키 정답을 알려주는 신규 단서 UI 디자인
- 신규 파괴 VFX·SFX 제작
- 아이템 밸런스 또는 Confluence 값 변경
- 서드파티 에셋 자체 수정
