# 플레이어 캐릭터 변형 플레이어블화 설계

## 목표

기존 원숭이 플레이어의 네트워크·입력·인벤토리·상호작용 동작을 유지하면서 `Cha_Cat`과 `Cha_Dog` 모델을 같은 게임에서 플레이 가능한 캐릭터로 추가한다.

## 확인된 현행 구조

- `Assets/_Game/Prefabs/Player.prefab`은 Fusion `NetworkObject`, `NetworkTransform`, `CharacterController`, `SimpleNetworkPlayerController`, `NetworkCharacterBridge`를 가진 단일 플레이어 루트다.
- 기존 비주얼은 `Chibi_Monkey_01` 프리팹 인스턴스이며, 머리 본·카메라 기준·손 장착 지점 참조가 이 모델 계층을 가리킨다.
- `PlayerSpawner`는 `m_playerPrefab` 하나만 스폰한다.
- 신규 `Cha_Cat.fbx`와 `Cha_Dog.fbx`는 Humanoid 모델로 임포트됐으며 공용 URP 재질을 사용한다.
- `PlayerSessionDTO.CharacterTypeId`는 존재하지만 현재 로비 선택이나 스폰 경로에는 연결되지 않는다.

## 선택한 방식

기존 `Player.prefab`을 원본으로 유지하고 `Player_Cat.prefab`, `Player_Dog.prefab` 변형을 만든다. `PlayerSpawner`에는 추가 캐릭터 프리팹 배열을 직렬화하고, 기존 `m_playerPrefab`을 첫 번째 항목으로 간주한다. 서버의 기존 `SpawnIndexCounter`를 사용해 원숭이, 고양이, 강아지 순으로 반복 배정한다.

이 방식은 기존 씬의 `m_playerPrefab` 직렬화 값을 그대로 보존한다. 각 모델마다 다른 머리 본과 손 본을 프리팹에서 명시적으로 연결할 수 있어 런타임 이름 탐색에 의존하지 않는다. 로비 선택 기능은 이번 범위에서 추가하지 않으며, 향후 `CharacterTypeId`가 실제 세션 데이터에 연결되면 배정 함수의 입력만 교체할 수 있다.

## 구성 요소

### 캐릭터 선택 규칙

순수 C# `PlayerCharacterSelectionLogic`이 `spawnIndex`와 사용 가능한 프리팹 수를 받아 0부터 시작하는 변형 인덱스를 반환한다. 프리팹 수가 0 이하일 때는 선택 불가를 나타내는 `-1`을 반환한다. 이 규칙은 Unity 객체나 Fusion 타입에 의존하지 않는다.

### PlayerSpawner

기존 `m_playerPrefab`은 호환성을 위해 유지한다. 새 `m_additionalPlayerPrefabs` 배열에는 고양이와 강아지 순서로 프리팹을 할당한다. 스폰 시점에 동일한 `spawnIndex`로 위치와 캐릭터 변형을 결정하고, 선택된 `NetworkPrefabRef`를 기존 `runner.Spawn` 경로에 전달한다. 배열에 유효하지 않은 항목이 있으면 기존 원숭이 프리팹으로 폴백한다.

### 고양이·강아지 프리팹

두 프리팹은 기존 플레이어 루트 컴포넌트와 하위 `Input`, `Inventory`, `Interaction`, `Missions` 모듈을 유지한다. 원숭이 비주얼만 제거하고 해당 FBX 모델 인스턴스로 교체한다. 공용 `PlayerAnimator` 컨트롤러를 Animator에 할당하고 다음 참조를 새 리그에 맞춘다.

- `NetworkCharacterBridge.m_headBone`: Humanoid `Head`
- `NetworkCharacterBridge.m_cameraRoot`: 플레이어 루트 바로 아래 `StableCameraRoot`
- `PlayerInteractionController.m_holdPoint`: 오른손 아래 `HoldPoint`
- `PlayerEquipment.m_handTransform`: 같은 `HoldPoint`

로컬 1인칭 머리 숨김과 장비 부착이 캐릭터별로 동일하게 동작해야 한다.

## 오류 처리

- 기본 프리팹이 유효하지 않으면 기존과 같이 스폰하지 않는다.
- 추가 프리팹 배열이 비어 있으면 기존 원숭이만 스폰한다.
- 선택된 추가 프리팹이 유효하지 않으면 원숭이로 폴백하고 경고를 남긴다.
- 모델의 Humanoid 머리 또는 오른손 본을 찾지 못하면 프리팹 생성 도구가 저장을 중단하고 명확한 에러를 발생시킨다.

## 검증

- EditMode 테스트로 3종 순환 배정, 단일 프리팹 호환, 빈 목록 처리를 검증한다.
- 프리팹 계약 테스트로 3개 플레이어 프리팹의 필수 네트워크·플레이어 컴포넌트, Animator, 머리/카메라/손 참조를 검증한다.
- Unity 스크립트 컴파일 오류가 0인지 확인한다.
- 관련 EditMode 및 기존 멀티플레이 스폰 테스트를 실행한다.
- 하네스 검사와 `git diff --check`를 실행한다.
- 전체 PC 플레이어 빌드는 사용자가 요청하지 않았으므로 실행하지 않는다.

## 범위 제외

- 로비 캐릭터 선택 UI
- 계정별 캐릭터 저장
- `CharacterTypeId` 네트워크 전송
- 캐릭터별 능력치 차이
- 신규 애니메이션 제작
