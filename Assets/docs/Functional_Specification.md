# GW_Devpirot 프로젝트 기능 명세서 (Functional Specification)

본 문서는 **GW_Devpirot** 프로젝트의 핵심 기능 아키텍처 및 시스템 구성을 명세합니다. 이 프로젝트는 **Unity** 엔진과 **Photon Fusion** 멀티플레이 프레임워크를 기반으로 하며, 의존성 주입 도구인 **VContainer**를 적용하여 SOLID 원칙 및 MVVM 패턴을 준수하는 고품질 상용급 구조로 개발되었습니다.

---

## 1. 멀티플레이어 및 세션 관리 시스템 (Multiplayer & Session Management)

### 1.1. 네트워크 세션 컨트롤러 (`NetworkManager`)
*   **기능**: 게임 룸(Session)의 생성, 검색, 조인 및 연결 해제(Shutdown) 등 전반적인 Photon Fusion 라이프사이클을 통제합니다.
*   **특징**:
    *   동적 세션 생성 시 맵 정보, 호스트 이름 등 커스텀 세션 프로퍼티(`SessionProperty`)를 설정 및 노출합니다.
    *   `JoinRandomSession()`, `StartGameAsync()`, `JoinLobbyAsync()` 등의 API를 제공하며, 내부 네트워크 동작은 `UniTask` 비동기 패턴으로 처리하여 UI 블로킹을 방지합니다.
    *   네트워크 이벤트(`OnSessionListUpdatedEvent`, `OnJoinedSessionEvent`, `OnConnectFailedEvent` 등)를 발행해 뷰모델이 UI 흐름을 단방향으로 제어할 수 있도록 중계합니다.

### 1.2. 플레이어 스폰 매니저 (`PlayerSpawner`)
*   **기능**: 세션 진입 및 동기화 완료 후 플레이어가 접속하거나 이탈할 때, 씬 내 스폰 지점을 연산하여 플레이어 캐릭터 프리팹을 동적으로 스폰하고 삭제합니다.
*   **특징**:
    *   각 플레이어 오브젝트에 입력 권한(Input Authority)과 상태 권한(State Authority)을 올바르게 부여합니다.
    *   새로 스폰되는 오브젝트와 기존 오브젝트 간의 VContainer 의존성 해소(`resolver.Inject()`)를 동적으로 수행하여 런타임 Null 참조를 방지합니다.

### 1.3. 세션 컨텍스트 및 DTO (`SessionContextService`, `PlayerSessionDTO`)
*   **기능**: 씬 전환 시 유지되어야 할 플레이어 고유 데이터(닉네임, 임시 세션 ID 등)를 보존하고 전달합니다.
*   **특징**:
    *   싱글톤 전역 객체 지양 원칙에 맞춰, `PlayerSessionDTO` 클래스로 캡슐화한 뒤 VContainer의 LifetimeScope를 통하여 초기 바인딩 시 주입됩니다.

---

## 2. 플레이어 제어 시스템 (Player Control System)

### 2.1. 캐릭터 컨트롤러 및 브릿지 (`SimpleNetworkPlayerController`, `NetworkCharacterBridge`)
*   **기능**: 물리 및 조작 입력을 동기화하여 플레이어 캐릭터를 이동, 웅크리기, 점프시킵니다.
*   **특징**:
    *   `NetworkCharacterBridge`는 물리 프레임워크와 네트워크 입력을 동기화하고 연동하는 브릿지 역할을 담당합니다.
    *   `SimpleNetworkPlayerController`는 클라이언트의 로컬 입력을 받아 서버 권한으로 이동 연산을 처리하며, 클라이언트 사이드 예측(Client-Side Prediction)을 수행하여 부드러운 움직임을 제공합니다.

### 2.2. 로컬 카메라 및 목 관절 역학 (`LocalCameraController`, `PlayerCameraLogic`)
*   **기능**: 1인칭 카메라의 회전과 위치를 제어하며, 사실적인 목 관절 기하학을 적용하여 시각적 클리핑을 방지합니다.
*   **특징**:
    *   `LocalCameraController`는 플레이어 입력 시선각(`ViewPitch`, `ViewYaw`)에 맞춰 메인 카메라를 캐릭터 루트에 동기화합니다.
    *   **목 관절 역학(Neck Kinematics)**: 고개를 수직 아래로 숙일 때 카메라가 제자리 회전을 하여 목 뼈 안으로 파고드는 문제를 해결하고자, 목뼈를 피벗으로 회전하는 원호(Arc) 궤적 공식($\Delta Z = \sin\theta \cdot L \cdot 1.8$, $\Delta Y = -(1-\cos\theta) \cdot L \cdot 1.2$)을 도입했습니다.
    *   이로 인해 아래를 볼수록 카메라가 앞으로 밀려나며 하강하여, 목구멍 내부가 노출되는 클리핑 현상을 완전히 해결하고 자신의 가슴, 앞 배, 발끝을 사실적으로 내려다볼 수 있게 합니다.

### 2.3. 입력 수집 핸들러 (`PlayerInputHandler`)
*   **기능**: 로컬 디바이스(키보드, 마우스)로부터 발생하는 입력을 실시간 캡처하여 Fusion의 `NetworkInputData` 구조체로 매핑합니다.
*   **특징**:
    *   로컬 권한 소유 여부(`Object.HasInputAuthority`)를 확인하여, 로컬 캐릭터일 때만 입력 장치를 수집 및 대입합니다.

### 2.4. 플레이어 장비 및 연출 (`PlayerEquipment`, `AnimatorIKProxy`, `PlayerNameDisplay`)
*   **기능**: 플레이어가 장착한 장비 비주얼 처리, 3인칭 시점의 머리 및 시선 IK 보정, 그리고 머리 위의 동적 이름표를 표시합니다.
*   **특징**:
    *   `PlayerNameDisplay`는 `NetworkPlayerInfo`에 저장된 동기화된 닉네임을 수신하여 TMPro 텍스트 컴포넌트에 단방향 바인딩 형태로 렌더링합니다.

---

## 3. 상호작용 시스템 (Interaction System)

### 3.1. 상호작용 컨트롤러 (`PlayerInteractionController`)
*   **기능**: 플레이어 정면의 레이캐스트 연산을 통해 상호작용이 가능한 사물을 탐색하고, 아이템 투척/투사체 발사를 통제합니다.
*   **특징**:
    *   상호작용 프롬프트 탐색 시, 주입받은 `InteractionViewModel`을 통해 화면 텍스트 정보(`Show(promptText)`)를 갱신하고 패널 가시성을 트리거합니다.
    *   상호작용 키 입력 시, 대상 사물의 RPC 메서드를 간접 호출하여 서버 권한으로 동기화된 상호작용 로직을 실행시킵니다.
    *   **투사체 궤적 정합성**: 이모지 카드 투사체 발사 시(`SpawnEmojiProjectile`), 캐릭터 월드 전방이 아닌 카메라 눈높이 원점(`GetInteractionOrigin()`)과 조준 회전(`lookRotation`)을 기준으로 전방 스폰 위치와 물리적 궤적을 연산하여, 플레이어가 바라보는 화면 정중앙 조준점으로 카드 투사체가 정확하고 부드럽게 발사되도록 교정되었습니다.

### 3.2. 상호작용 오브젝트 (`InteractableProp`)
*   **기능**: 문, 상자, 버튼, 장치 등 씬 내에 배치된 다양한 상호작용 사물의 개폐 상태 및 작동 기믹을 관리합니다.
*   **특징**:
    *   물리 연동 및 DOTween 연출을 활용하여 연출 효과를 제공합니다.
    *   서버 상태 권한(`StateAuthority`)하에 상태 동기화 변수를 설정하고, 클라이언트들은 `OnChanged` 콜백을 구독하여 비주얼 연출을 동기화합니다.

---

## 4. 인벤토리 및 아이템 시스템 (Inventory & Items)

### 4.1. 플레이어 인벤토리 (`PlayerInventory`)
*   **기능**: 각 플레이어 소유의 5슬롯 아이템 목록을 Fusion의 동기화 배열(`NetworkArray<InventoryItem>`)로 영속 보존합니다.
*   **특징**:
    *   아이템의 추가, 삭제, 슬롯 선택 변경 시 RPC 통신을 통해 검증 후 상태를 동기화합니다.
    *   `InventoryChangedEvent` 및 `OnSelectionChangedEvent` 이벤트를 갖추어, 뷰모델이 해당 이벤트를 감지하고 UI에 전달할 수 있도록 구성됩니다.

### 4.2. 아이템 줍기 및 데이터베이스 (`ItemPickup`, `ItemDatabase`, `ItemData`)
*   **기능**: 필드에 스폰된 아이템 오브젝트를 획득하고, 데이터베이스에서 ID를 조회하여 메타 정보(아이템 이름, 아이콘 등)를 가져옵니다.
*   **특징**:
    *   `ItemPickup`은 플레이어가 접근하여 상호작용 시 인벤토리에 아이템 추가를 요청하고 월드 내 오브젝트를 소멸시킵니다.

---

## 5. 미션 시스템 (Mission System)

### 5.1. 미션 매니저 및 생성기 (`MissionManager`, `MissionGenerator`)
*   **기능**: 서버 사이드에서 이번 스테이지에 수행해야 할 미션 시나리오 DTO 데이터 목록을 조립하고 배포합니다.
*   **특징**:
    *   `MissionGenerator`는 사전에 정의된 데이터 테이블 및 조건에 의거하여 "장소", "대상", "행동", "제약 조건"을 동적으로 조합하여 미션을 생성합니다.
    *   `MissionManager`는 생성된 미션을 전체 관리하며, 조건이 달성되거나 게이트가 해방될 때 클라이언트로의 공개 처리를 통제합니다.

### 5.2. 플레이어 미션 핸들러 (`PlayerMissionHandler`)
*   **기능**: 서버가 개인별로 비밀리에 제공한 미션 조건 조각들을 Target RPC를 통해 수신하고 보존합니다.
*   **특징**:
    *   로컬 권한 소유자만 볼 수 있는 DTO 리스트를 가지고 있으며, 데이터 수신 시 `OnConditionRevealed` 등의 이벤트를 트리거합니다.
    *   뷰모델(`MissionViewModel`)이 비동기적으로 이를 추적/바인딩하여 UI에 표시하도록 분리되어 있습니다.

---

## 6. 글로벌 설정 및 부트스트랩 (Global Systems & Utilities)

### 6.1. 게임 설정 매니저 (`GameSettingsManager`)
*   **기능**: 오디오 볼륨(마스터, BGM, SFX), 그래픽 해상도/화질/전체화면 모드, 마우스 감도 설정을 저장하고 시스템에 적용합니다.
*   **특징**:
    *   `PlayerPrefs`를 활용해 데이터를 로컬에 암호화/저장하며, DTO(`GameSettingsDTO`)를 통해 관리합니다.

### 6.2. 부트스트랩 및 진입점 (`DevelopmentBootstrap`)
*   **기능**: 타이틀 씬을 거치지 않고 특정 테스트 씬이나 인게임 씬에서 바로 유니티 재생(Play) 버튼을 눌렀을 때, 필요한 필수 글로벌 매니저(`RootLifetimeScope`, `NetworkManager` 등)가 존재하지 않는 경우 자동으로 폴백 생성 및 의존성 환경을 구축해 주는 개발자용 Bootstrap 클래스입니다.

---

## 7. 시스템 검증 및 회귀 테스트 (System Verification & Regression Testing)

### 7.1. 테스트 러너 개요
*   **검증 원칙**: 본 프로젝트는 멀티플레이어 환경에서의 로직 안정성과 데이터 무결성을 보장하기 위해 Unity Test Runner 및 NUnit 프레임워크 기반의 회귀 테스트 체계를 기동합니다.
*   **테스트 대상**: 의존성 주입(VContainer) 바인딩 정합성, 네트워크 닉네임 동기화, 인벤토리 정밀 분배/소모, 그리고 데칼 투사체의 물리 충돌 스냅 기능.

### 7.2. 주요 테스트 제품군 및 시나리오
*   **세션/닉네임 동기화 검증 (`NetworkManagerNicknameSyncTest`)**:
    *   로컬 플레이어가 닉네임을 설정하거나 세션 데이터 갱신 시 `NetworkManager`와 `SessionContextService` 간의 양방향 동기화 및 널참조 방지 상태를 검증합니다.
*   **인벤토리 수명주기 단계별 정밀 검증 (`InventoryLogicPrecisionTest`):**
    *   **1단계 (획득)**: 월드 공간의 이모지 데칼 카드 아이템 수집(`RPC_Collect`) 시 인벤토리 자동 삽입 정합성 확인.
    *   **2단계 (선택)**: 핫바 슬롯 인덱스(`SelectedSlotIndex`) 조작 시 바인딩 정합성 확인.
    *   **3단계 (투척/소모)**: 이모지 투척 시 슬롯 내 카드 개수 차감(`RPC_ConsumeItem`) 및 `EmojiProjectile` 스폰 확인.
    *   **4단계 (물리 스냅)**: 투척된 카드 투사체가 벽면에 도달 시 물리 쿼리를 거쳐 `IsStuck` 상태로 전환되는 정밀 기믹 검증.

