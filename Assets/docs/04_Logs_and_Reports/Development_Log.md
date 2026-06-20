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

### 3. 1인칭 카메라 목 구멍 클리핑 관통 버그 수정 (방안 A)
* **문제점**: 1인칭 조준 상태에서 시선을 아래로 크게 내릴 때, 카메라 근접 평면에 의해 캐릭터의 목 단면이나 몸통 내부 메쉬가 잘려서 속이 뚫려 보이는(Clipping) 시각적 결함이 있었습니다.
* **해결**: [NetworkCharacterBridge.cs](file:///Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/Assets/_Game/Scripts/03_Player/NetworkCharacterBridge.cs)의 `SetupCamera` 및 `CreateCameraRoot` 내부를 수정하여 카메라 루트 `StableCameraRoot` 의 로컬 Z축을 전방 `0.07m` 이동시키고, 메인 카메라의 `nearClipPlane` 값을 기존 0.3m에서 **`0.03f`**로 축소하여 잘림 현상을 원천 해결하였습니다.
* **형상 관리**: 수정한 C# 코드와 히스토리 문서를 한국어 커밋 규칙(`[Fix]`)을 적용하여 Git에 커밋 완료하였습니다. (커밋 ID: `edb55c5`)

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
