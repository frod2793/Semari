# 프로젝트 개발 로그 (Development Log)

본 문서는 `GW_Devpirot` 프로젝트의 수석 클라이언트 개발자가 수행한 주요 시스템 개발, 버그 수정, 아키텍처 개선 이력 및 향후 개발 작업 백로그(Backlog)를 누적식으로 통합 관리하는 공식 기록물입니다.

---

## 📅 2026-06-20 주요 개선 사항 (최신)

### 1. 에이전트 문서 자산 공식 이관 및 폴더 정비
* **내용**: 기존 `.agents/docs`에 누적되어 있던 아키텍처, 스펙, 셋업 가이드 등 총 16개의 문서들을 Unity 공식 경로인 `Assets/docs`로 무손실 이관하였습니다.
* **병합 및 최적화**: 20여 개의 파편화된 기술 스펙 문서들을 중복 검사를 통해 **9개의 핵심 문서군**으로 단일화 및 통폐합하여 문서의 가독성과 접근성을 강화하였습니다.

### 2. 이모지 투사체 스폰 위치 및 궤적 정합성 교정
* **문제점**: 이모지 카드 투사체 발사 시, 플레이어가 조준하고 있는 카메라 방향이 아닌 캐릭터 본체의 수평 앞부분을 기준으로 생성되어 조준점 편차가 심하고 시야각(FOV)에서 유실되는 현상이 있었습니다.
* **해결**: [PlayerInteractionController.cs](file:///Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs)의 `SpawnEmojiProjectile` 메서드를 직접 수정하여, 눈높이 원점(`GetInteractionOrigin()`)에서 카메라 시선 회전(`lookRotation`)을 투영한 전방 좌표 및 미세 수직 높이 보정(-0.1f)을 적용함으로써 조준선 중앙에서 자연스럽게 발사되도록 교정 완료하였습니다.

### 3. 1인칭 목 관절 역학(Neck Kinematics) 기반 카메라 고도화 및 목 구멍 클리핑 해결
* **문제점**: 1인칭 시점에서 시선을 수직 아래로 숙일 때(Pitch 각도가 아래로 향할 때) 카메라가 캐릭터의 목 뼈 영역 안으로 깊이 파고들어 내부 메쉬가 잘리며 속이 뚫려 보이는(Clipping) 결함이 있었습니다.
* **해결**: [LocalCameraController.cs](file:///Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/Assets/_Game/Scripts/03_Player/Logic/LocalCameraController.cs)를 수정하여, 고개를 아래로 숙일 때 카메라가 단순 제자리 회전을 하는 것이 아닌 실제 인간의 목 뼈를 회전축으로 움직일 때 그리는 원호(Arc) 궤적 공식($\Delta Z = \sin\theta \cdot L \cdot 1.8$, $\Delta Y = -(1-\cos\theta) \cdot L \cdot 1.2$)을 도입했습니다. 이로 인해 카메라가 전방 및 하방으로 자연스럽게 오프셋 이동하여 목구멍 단면을 절대 침범하지 않고, 자신의 가슴, 앞 배, 발끝을 시각적으로 자연스럽게 내려다볼 수 있도록 1인칭 카메라 연출을 극적으로 고도화했습니다.
* **최적화**: 시뮬레이션 매개변수를 인스펙터에 무분별하게 노출시키지 않고 최적의 기하 상수로 캡슐화하여 튜닝 오작동을 차단했습니다.
* **형상 관리**: 수정한 C# 코드와 히스토리 문서를 한국어 커밋 규칙(`[Feat]`)을 적용하여 Git에 커밋 완료하였습니다. (커밋 ID: `4230faa`)

### 4. 프로젝트 코딩 표준 일괄 교정 및 테스트 러너 Setup 안정성 통합 업데이트
* **배경**: `coding_standard_compliance_report.md` 검수 결과 검출된 코딩 표준 위반 코드와 PlayMode 테스트 구동 중 `SetUp`/`TearDown` 단계에서 발생하던 널 참조 예외 및 씬 파괴 결함을 연동하여 일괄 교정하였습니다.
* **상세 작업 내역**:
  * **Unity Safety 및 널 안정성 강화**:
    * `EmojiProjectile.cs` 내 유니티 Object에 대고 사용한 `?.` Fake Null 연산자를 `for` 루프 및 `p != null` 명시적 널 가드로 교정해 런타임 안정성을 확보했습니다.
    * `NetworkManager.cs` 내 `OnPlayerJoined` 콜백 발생 시 미초기화 상태의 `m_playerInfoPrefab` 구조체 접근으로 인한 `NullReferenceException`을 `m_playerInfoPrefab != default` 비교 구문을 통해 해결했습니다.
  * **테스트 격리 및 씬 전환 안정화**:
    * `NetworkManager.cs`에 단위 테스트 감지용 `IsTestMode` 속성을 도입하고, `SetUp` 시점에 `IsTestMode = true`를 세팅하여 `TearDown` 시 로비로 씬 강제 리로드가 유발되어 테스트 실행 환경 씬이 파괴되는 결함을 방지했습니다.
  * **using 최적화 및 명명 규칙 수식**:
    * `RootLifetimeScope.cs` 및 `NetworkManager.cs`에서 최상단 using 지시문으로 축소 가능한 중복 네임스페이스 경로(`UnityEngine.Debug`, `UnityEngine.Random` 등)를 일괄 제거했습니다.
    * `PauseMenuView.cs` 및 `InGameUIView.cs` 내 UI 버튼 바인딩용 OnClick 이벤트 핸들러 명칭에 `func_` 접두사를 일괄 부여하여 에디터 직관성을 향상했습니다.
  * **이모지 데칼 수명주기 4단계 정교화**:
    * 기존의 통합 데칼 기믹 테스트를 **1단계: 획득, 2단계: 핫바 선택, 3단계: 투척 및 소모, 4단계: 벽면 물리 스냅**의 4가지 세밀한 단위 테스트로 쪼개어 단계별 회귀 검증의 완성도를 다졌습니다.
* **형상 관리**: 리팩토링 및 테스트 러너 널 안전성 강화를 병합하여 단일 통합 커밋으로 Git에 반영 예정입니다. (커밋 메시지 제안: `[Fix] 테스트 러너 Setup 널 예외 해결 및 코딩 표준 일괄 정합성 교정 통합본`)

### 5. 1인칭 카메라 수평 목 관절 회전(Yaw Kinematics) 원호 궤적 보정
* **요구사항**: 수직(Pitch) 주시각 보정에 맞추어, 마우스를 좌우로 크게 회전할 때(Yaw 회전)도 머리가 목뼈 피벗을 기준으로 도는 원호(Arc) 회전 보정이 동등하게 적용되도록 개선합니다.
* **해결**: [LocalCameraController.cs](file:///Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/Assets/_Game/Scripts/03_Player/Logic/LocalCameraController.cs)의 `LateUpdate` 루프를 보완하여, 플레이어 몸통(Root)의 Yaw 각도와 마우스 입력 시선 Yaw 각도 간의 편차(`yawDelta`)를 실시간 계산했습니다. 이 편차각을 라디안 변환한 뒤 $\Delta X = \sin(\text{yawDelta}) \cdot k\_NeckLength$, $\Delta Z_{yaw} = (\cos(\text{yawDelta}) - 1) \cdot k\_NeckLength$ 삼각함수 보정 공식을 반영하여 로컬 X, Z축 오프셋에 더해 통합했습니다. 이로써 고개를 좌우로 돌릴 때 카메라가 제자리 회전을 하지 않고, 목뼈를 축으로 횡 이동 및 미세 전후퇴를 동반하는 현실적인 관절 회전 궤적을 그리도록 시뮬레이션을 고도화했습니다.

---

## 📅 2026-03-24 ~ 2026-03-29 주요 작업 요약

### 1. 로비(Lobby) 시스템 분석 및 설계
* `NetworkManager` 및 `LobbyUI` 관련 클래스 분석을 통해 방 생성, 참가, 플레이어 목록 갱신 등의 핵심 동작을 문서화하였습니다.

### 2. 플레이어 애니메이션 시스템 전면 교체
* `Universal Animation Library [Standard]` 에셋을 도입하여 기존 모델 애니메이션을 고품질 휴머노이드 릭으로 교체하였습니다.
* **자동화 도구 구축**:
  * `FBXAnimationFixer.cs`: FBX 리깅 Humanoid 고정 및 애니메이션 클립 자동 생성.
  * `PlayerAnimationOverrider.cs`: 런타임 애니메이션 오버라이드 조율.
* **웅크리기 및 후진(Locomotion) 최적화**:
  * 블렌드 트리 오버라이드를 통해 웅크리기 이동(`CrouchWalk`)과 대기(`CrouchIdle`) 모션을 독립 매핑하였습니다.
  * 캐릭터 이동 방향이 정면과 역방향(후진)일 때 모델 회전을 억제하고 애니메이션 재생 속도를 `-1.0f`로 역재생하는 시스템을 구축하였습니다.

### 3. 유니티 물리 및 렌더링 버그 해결
* **지면 묻힘 현상 해결**: `SimpleNetworkPlayerController.cs`의 렌더링 프레임 내에서 `applyRootMotion = false`를 강제하여 캐릭터가 바닥 아래로 꺼지는 버그를 예방했습니다.
* **애니메이터 런타임 에러 해결**: `PlayerPrefabFixerV2.cs`를 구현하여 프리팹 데이터를 자동 교정함으로써 Animator Missing 에러를 조치하였습니다.

---

## 🚀 차기 개발 작업 백로그 (Development Backlog)

아래 항목들은 향후 프로젝트 고도화 단계에서 착수해야 할 작업 예정 목록입니다.

### 1. UI & 설정 시스템 고도화
* **[ ] 일시 정지 메뉴 (Pause Menu)**
  * **상세**: 인게임 내 `ESC` 키 입력 시 기동하는 일시 정지 UI 패널 구축.
  * **핵심**: 멀티플레이를 고려하여 로컬 캐릭터의 제어권만 일시 정지(물리 롤백은 서버 권위 유지)하고 방 나가기 및 로비 폴백을 연동합니다.
* **[ ] 조작 키 및 마우스 감도 커스텀 설정**
  * **상세**: UI 환경 설정창에서 마우스 감도(Sensitivity)를 동적으로 변경하고 사용자 정의 키 바인딩을 리바인딩(Rebinding)하는 시스템을 탑재합니다.
  * **핵심**: `InputSystem`의 Rebinding API 및 DTO를 로컬 `PlayerPrefs` 암호화 저장소에 영속화합니다.

### 2. 아키텍처 리팩토링
* **[ ] EmojiProjectile 클래스 분리 리팩토링 (SRP)**
  * **상세**: 비대해진 `EmojiProjectile` 스크립트를 물리 충돌 모듈, 데칼 투영 모듈, 네트워크 상태 동기화 모듈로 분할하여 단일 책임 원칙(SRP)을 충족시킵니다.
  * **전제 조건**: VContainer DI Native Factory 패턴 표준화가 선행된 후 안전하게 진행합니다.
