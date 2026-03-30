# 프로젝트 개발 로그 (Development Log)

## [2026-03-29] 플레이어 시야 최적화 및 로코모션 완성
- **로컬 시야 보호**: `NetworkCharacterBridge.cs`를 수정하여 로컬 플레이어의 머리 본을 비활성화(Scale 0) 처리.
- **후진 시스템 안정화**: 8방향 이동 및 역재생 정합성 최종 확인.
- **문서화**: 애니메이션 시스템 가이드 업데이트 및 차기 에이전트를 위한 [핸드오버 가이드](file:///Users/woodenshield/.gemini/antigravity/brain/b38ac4e9-47d6-4df7-8144-9d53646c6496/FINAL_AGENT_HANDOVER.md) 작성.
- **형상 관리**: 시야 최적화 코드 Git 커밋.

본 문서는 Senior Client Developer Agent에 의해 수행된 주요 작업 내역과 시스템 변경 사항을 기록합니다.

---

## 📅 2026-03-24 ~ 2026-03-28 주요 작업 요약

### 1. 로비(Lobby) 시스템 분석 및 설계
- **로비 기능 명세화**: `NetworkManager` 및 `LobbyUI` 관련 클래스들을 분석하여 방 생성, 참가, 플레이어 리스트 관리 등의 핵심 기능을 문서화했습니다.
- **클래스 다이어그램 작성**: 로비 도메인의 객체 간 관계와 의존성 구조를 시각화했습니다.
- **상세 명세**: [Assets/_Game/Docs/Lobby_Specification.md](file:///Users/woodenshield/Desktop/UNITY/Project/GW_Devpirot/Assets/_Game/Docs/Lobby_Specification.md) 참조.

### 2. 플레이어 애니메이션 시스템 전면 교체
- **에셋 통합**: `Universal Animation Library [Standard]`를 도입하여 기존의 제한적인 애니메이션을 고품질의 휴먼형 애니메이션으로 교체했습니다.
- **자동화 도구 개발**:
  - `FBXAnimationFixer.cs`: FBX 리깅 설정을 Humanoid로 고정하고 프레임별 애니메이션 클립을 자동 생성합니다.
  - `PlayerAnimationOverrider.cs`: 런타임에 애니메이션을 오버라이딩하여 유연한 교체가 가능하도록 설계했습니다.
- **상세 리포트**: [Assets/_Game/Docs/Animation_System_Update.md](file:///Users/woodenshield/Desktop/UNITY/Project/GW_Devpirot/Assets/_Game/Docs/Animation_System_Update.md) 참조.

### 3. 시스템 안정성 및 버그 수정
- **Animator 런타임 오류 해결**: "Animator is not playing an AnimatorController" 오류를 해결하기 위해 `Player.prefab`의 데이터를 강제 수정하는 `PlayerPrefabFixerV2.cs`를 구현하고 적용했습니다.
- **리타겟팅 최적화**: Humanoid 릭의 Translation DOF 설정을 자동화하여 애니메이션 왜곡 및 경고를 제거했습니다.

### 2026-03-28 (오후)
- **웅크리기 애니메이션 수동 매핑 및 개선**:
    - 원본 `PlayerAnimator.controller`의 `Crouch Locomotion Tree`가 단일 클립만 사용하는 구조적 한계를 발견.
    - 블렌드 트리의 두 번째 노드에 별도의 플레이스홀더 GUID를 할당하여 이동 애니메이션을 분리 가능하게 수정.
    - `PlayerAnimator_Override`에서 `CrouchIdle` 및 `CrouchWalk`를 각각 독립적으로 매핑 완료.
- **기타 애니메이션 매핑 강화**:
    - `JumpStart`, `JumpLoop` 등 누락되었던 핵심 기동 애니메이션들을 새 라이브러리 클립으로 수동 매핑.
    - UAL FBX의 `hasTranslationDoF` 설정을 활성화하여 리타겟팅 정밀도 향상.

### 4. 게임플레이 기능 추가: 웅크리기(Crouch)
- **입력 시스템 바인딩**: `DevPirot.inputactions`를 수정하여 웅크리기 동작을 'C' 키에 할당했습니다.
- **물리 및 네트워크 동기화**: `SimpleNetworkPlayerController`를 통해 웅크리기 시 콜라이더 높이 조절 및 전역 상태 동기화를 완료했습니다.
- **상세 내역**: [Assets/_Game/Docs/Player_Mechanics.md](file:///Users/woodenshield/Desktop/UNITY/Project/GW_Devpirot/Assets/_Game/Docs/Player_Mechanics.md) 참조.

---

### 2026-03-29 (오전)
- **애니메이터 시스템 안정화**:
    - `SimpleNetworkPlayerController.cs`의 `Render` 루프에서 `applyRootMotion = false`를 강제하여 캐릭터가 지면 아래로 꺼지는 버그를 해결했습니다.
    - FBX 애니메이션 클립의 루핑 설정을 프로그래밍 방식으로 자동화하여 Walk, Idle, Crouch 등의 애니메이션이 끊기지 않도록 수정했습니다.
- **통합 관리 도구 개발**:
    - 난립하던 에디터 스크립트들을 `PlayerAnimatorSystemFixer.cs`로 단일 통합했습니다. (`Tools/Fix Player Animator` 메뉴)
- **후진 시 역재생(Backward Walk) 구현**:
    - 이동 방향이 캐릭터 정면과 반대일 경우, 모델 회전을 억제하고 애니메이션 속도를 `-1.0f`로 설정하여 실감나는 후진 동작을 구현했습니다.
    - `PlayerAnimator.controller`에 `AnimSpeed` 파라미터를 추가하고 속도 배수(Multiplier)를 바인딩했습니다.

---

## 🚀 향후 로드맵 (상세 내역: [Backlog.md](file:///Users/woodenshield/Desktop/UNITY/Project/GW_Devpirot/Assets/_Game/Docs/Backlog.md) 참조)
- **상호작용 시스템**: 물건 집기 및 발차기를 이용한 사물 조작(파괴/이동).
- **UI 및 설정**: 일시 정지 메뉴, 환경 설정 팝업 및 조작 키/감도 설정 시스템.
- **전투 로직 최적화**: 발차기 판정 정밀도 및 애니메이션 전환 부드러움 개선.

---
*Last Updated: 2026-03-29*
