# 플레이어 프리팹 컴포넌트 하이어라키 분할 리팩토링 보고서

> [!NOTE]
> **폐기 안내 (Deprecation Notice)**<br>
> 본 문서의 리팩토링 기록 중 `Missions/PlayerMissionHandler` 항목은 폐기된 과거 구조에 대한 기록으로, **현재 요구사항이나 활성 컴포넌트가 아닙니다.** 과거 기록 보존을 위해 문서를 변경 없이 유지합니다.

본 문서는 플레이어 프리팹(`Player.prefab`)의 루트 오브젝트에 집중되어 있던 11개의 컴포넌트 구조를 진단하고, 컴포넌트 기반 아키텍처(Component-Based Architecture) 및 SOLID 설계 원칙에 입각하여 하위 자식 서브시스템 오브젝트로 물리적 분할을 수행한 내역을 상세히 기록합니다.

---

## 1. 리팩토링 이전의 상태 및 문제점

개선 이전의 플레이어 프리팹은 루트 오브젝트 하나에 다음과 같이 11개의 컴포넌트가 일체형으로 부착되어 있었습니다.

### 부착 컴포넌트 목록
- `Transform`
- `CharacterController`
- `SimpleNetworkPlayerController` (이동 제어)
- `NetworkObject` (네트워크 단위)
- `PlayerInputHandler` (입력 중개)
- `NetworkCharacterBridge` (카메라 및 비주얼 브릿지)
- `PlayerInventory` (인벤토리 데이터)
- `PlayerEquipment` (장치 관리)
- `PlayerInteractionController` (상호작용)
- `NetworkTransform` (동기화)
- `PlayerMissionHandler` (미션 데이터)

### 문제점
- **역할 비대화(Bloated GameObject)**: 단일 오브젝트가 물리, 네트워크, 비주얼, 입력, 데이터, 미션 등의 책임을 전부 지고 있어 인스펙터 시인성이 매우 낮았습니다.
- **컴포지션 재사용 제한**: 인벤토리 및 장치 로직만 다른 몬스터나 NPC 캐릭터에 모듈형으로 재사용하기 불가능한 밀집 결합 상태였습니다.

---

## 2. 하이어라키 재설계 및 이관 구조

네트워크 동기화와 물리 이동의 중심축이 되는 핵심 컴포넌트를 제외한 나머지 로직 영역을 자식 오브젝트로 이관하여 **관심사 분리(SoC)**를 확립했습니다.

### 개편 후 하이어라키 레이아웃

```
Player (루트)
 ├─ [CharacterController, SimpleNetworkPlayerController, NetworkObject, NetworkTransform, NetworkCharacterBridge]
 ├─ Input (입력 서브시스템)
 │   └─ [PlayerInputHandler, PlayerInput]
 ├─ Inventory (아이템 서브시스템)
 │   └─ [PlayerInventory, PlayerEquipment]
 ├─ Interaction (상호작용 서브시스템)
 │   └─ [PlayerInteractionController]
 └─ Missions (미션 데이터 서브시스템)
     └─ [PlayerMissionHandler]
```

- **루트 잔존**: 물리 기동 및 네트워크 심장부인 트랜스폼/컨트롤러/브릿지 컴포넌트.
- **자식 이관**: 독립적인 로직 영역을 담당하는 컴포넌트들.

---

## 3. 스크립트 컴포넌트 참조 보완

컴포넌트의 부착 깊이가 자식 레이어로 달라짐에 따라, 동일 루트 레벨 탐색(`GetComponent<T>`)을 사용하던 구문을 부모 루트를 경유하는 자식 검색(`GetComponentInChildren<T>`)으로 보정하였습니다.

1. **PlayerInteractionController.cs**
   - 인벤토리 획득 경로를 부모 브릿지를 거쳐 자식 전체를 뒤지는 `GetComponentInParent<NetworkCharacterBridge>().GetComponentInChildren<PlayerInventory>()` 로 변경.
2. **PlayerEquipment.cs**
   - 인벤토리 획득 경로를 `GetComponentInParent<NetworkCharacterBridge>().GetComponentInChildren<PlayerInventory>()` 로 변경.
3. **NetworkCharacterBridge.cs**
   - 자식으로 분리된 입력 핸들러 및 입력 스크립트 획득을 `GetComponentInChildren<PlayerInputHandler>()` 및 `GetComponentInChildren<PlayerInput>()` 로 수정.
4. **PlayerInputHandler.cs**
   - 입력 시스템 참조 획득을 `GetComponentInChildren<PlayerInput>()` 로 변경.

---

## 4. 기대 효과
- **인스펙터 가독성 향상**: 루트 오브젝트 인스펙터 스크롤 깊이가 절반 이하로 감소하여 기획 및 아티스트 조작성 증가.
- **모듈화**: 인벤토리(`Inventory`) 및 상호작용(`Interaction`) 자식 오브젝트를 추출하여 타 컴포넌트나 프리팹에 즉각적인 합성(Composition)이 가능해짐.
- **유지보수 격리**: 디버깅 시 특정 기능 영역 컴포넌트의 검색이 하위 자식 노드로 격리되어 추적이 용이해짐.

---
**[보고서 작성일자: 2026-06-20]**  
**[작성자: 윤승종]**
