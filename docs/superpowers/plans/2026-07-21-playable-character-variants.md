# Playable Character Variants Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 기존 원숭이와 신규 고양이·강아지를 동일한 Fusion 플레이어 기능으로 스폰 가능한 캐릭터 변형으로 제공한다.

**Architecture:** 기존 `Player.prefab`과 직렬화된 `m_playerPrefab`을 호환 기준으로 유지하고, 두 개의 플레이어 프리팹 변형을 추가 배열로 확장한다. 순수 C# 선택 규칙이 기존 서버 스폰 인덱스를 결정론적으로 3종에 매핑하며, 각 변형은 리그별 머리·카메라·손 참조를 자체 보유한다.

**Tech Stack:** Unity 6000.3.19f1, C#, Photon Fusion, NUnit EditMode tests, Humanoid Animator, Unity Prefab API

---

### Task 1: 캐릭터 선택 규칙

**Files:**
- Create: `Assets/_Game/Scripts/02_Network/Logic/PlayerCharacterSelectionLogic.cs`
- Create: `Assets/_Game/Tests/EditMode/PlayerCharacterSelectionLogicTests.cs`

- [ ] **Step 1: 순환 배정 실패 테스트 작성**

`ResolveVariantIndex(int spawnIndex, int variantCount)`가 `0,1,2,0`을 반환하고, 변형 수가 0이면 `-1`을 반환하는 NUnit 테스트를 작성한다.

- [ ] **Step 2: RED 확인**

Unity EditMode에서 `PlayerCharacterSelectionLogicTests`를 실행한다. 타입이 아직 없어서 컴파일 또는 테스트가 실패하는 것을 확인한다.

- [ ] **Step 3: 최소 구현 작성**

음수 스폰 인덱스도 안전하게 정규화하고 `variantCount <= 0`이면 `-1`을 반환하는 엔진 비의존 정적 클래스를 작성한다.

- [ ] **Step 4: GREEN 확인**

같은 EditMode 테스트를 다시 실행해 모든 케이스가 통과하는지 확인한다.

### Task 2: PlayerSpawner 다중 프리팹 지원

**Files:**
- Modify: `Assets/_Game/Scripts/02_Network/PlayerSpawner.cs`
- Create: `Assets/_Game/Tests/EditMode/PlayerSpawnerCharacterPrefabTests.cs`

- [ ] **Step 1: 호환성과 선택 계약 실패 테스트 작성**

리플렉션 기반 계약 테스트로 `m_playerPrefab`이 유지되고 `m_additionalPlayerPrefabs`가 존재하는지 확인한다. 선택 헬퍼가 기본 프리팹, 유효한 추가 프리팹, 무효 추가 프리팹의 기본 폴백을 반환하는 계약을 작성한다.

- [ ] **Step 2: RED 확인**

대상 EditMode 테스트를 실행해 추가 배열 또는 선택 헬퍼 부재로 실패하는지 확인한다.

- [ ] **Step 3: 최소 스폰 선택 구현**

`m_additionalPlayerPrefabs`를 추가하고 기본 프리팹을 인덱스 0으로 취급하는 선택 메서드를 작성한다. 기존 `SpawnPlayer`에서 위치에 사용한 동일 `spawnIndex`로 프리팹을 고른 뒤 `runner.Spawn`에 전달한다.

- [ ] **Step 4: GREEN과 기존 회귀 확인**

신규 테스트와 기존 `InventoryLogicPrecisionTest`의 PlayerSpawner 관련 테스트를 실행한다.

### Task 3: 고양이·강아지 플레이어 프리팹 생성

**Files:**
- Create: `Assets/_Game/Prefabs/Players/Player_Cat.prefab`
- Create: `Assets/_Game/Prefabs/Players/Player_Dog.prefab`
- Create: `Assets/_Game/Scripts/Editor/PlayerCharacterPrefabBuilder.cs`
- Create: `Assets/_Game/Tests/EditMode/PlayerCharacterPrefabContractTests.cs`
- Modify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: 프리팹 계약 실패 테스트 작성**

세 프리팹에 `NetworkObject`, `NetworkTransform`, `CharacterController`, `SimpleNetworkPlayerController`, `NetworkCharacterBridge`, `Animator`가 있고 브리지의 머리·카메라 및 상호작용/장비의 손 참조가 비어 있지 않아야 한다는 EditMode 테스트를 작성한다.

- [ ] **Step 2: RED 확인**

대상 테스트를 실행해 고양이·강아지 프리팹이 없어 실패하는지 확인한다.

- [ ] **Step 3: 에디터 생성 도구 구현 및 실행**

기존 플레이어 프리팹을 복제하고 원숭이 모델을 새 Humanoid FBX로 교체한다. Animator에 `Assets/_Game/Art_2D/Animations/Player/Controllers/PlayerAnimator.controller`를 연결하고 Humanoid `Head`와 `RightHand`를 찾아 `StableCameraRoot`, `HoldPoint` 및 네 개 직렬화 참조를 설정한다. 두 결과 프리팹에 `FusionPrefab` 라벨을 유지한다.

- [ ] **Step 4: 씬 배열 연결**

`GameScene`의 `PlayerSpawner.m_additionalPlayerPrefabs`에 `Player_Cat`, `Player_Dog` 순으로 할당하고 씬을 저장한다.

- [ ] **Step 5: GREEN 확인**

프리팹 계약 테스트를 다시 실행해 세 프리팹이 모두 통과하는지 확인한다.

### Task 4: 통합 검증

**Files:**
- Verify: `Assets/_Game/Prefabs/Player.prefab`
- Verify: `Assets/_Game/Prefabs/Players/Player_Cat.prefab`
- Verify: `Assets/_Game/Prefabs/Players/Player_Dog.prefab`
- Verify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: Unity 컴파일 확인**

콘솔의 컴파일 오류가 0인지 확인한다.

- [ ] **Step 2: 관련 EditMode 회귀 실행**

신규 선택/Spawner/프리팹 계약 테스트와 기존 플레이어 이동·카메라·멀티플레이 시나리오 테스트를 실행하고 XML 결과의 실패 수가 0인지 확인한다.

- [ ] **Step 3: 스폰 직렬화 검증**

`GameScene`의 기본 프리팹 GUID가 기존 `Player.prefab`을 유지하고 추가 배열이 고양이·강아지 프리팹 GUID를 순서대로 포함하는지 확인한다.

- [ ] **Step 4: 정적 검사 실행**

`bash .agents/scripts/lint/check-harness.sh --project-root .`와 `git diff --check`를 실행한다.

- [ ] **Step 5: 수동 확인 경계 기록**

로컬 1인칭 머리 숨김, 손 장착, 원격 애니메이션, 3명 접속 순환 배정은 실제 멀티플레이 세션에서 확인해야 함을 완료 보고에 기록한다. Unity MCP가 현재 세션에 활성화되면 가능한 범위에서 직접 확인한다.
