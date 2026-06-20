# 플레이어 조작 및 메카닉 명세서 (Player Mechanics Spec)

본 문서는 플레이어의 제어 로직, 물리적 상호작용 메카닉, 그리고 네트워크 동기화 구조를 정의합니다.

---

## 🕹️ 1. 입력 시스템 (Input System)

### 1.1. 입력 에셋 및 바인딩
- **에셋 위치**: `Assets/_Game/Input/DevPirot.inputactions`
- **핵심 액션**:
  - `Move`: WASD (8방향 이동)
  - `Jump`: Space (점프)
  - `Sprint`: Left Shift (질주)
  - `Crouch`: **C** (웅크리기)
  - `Kick`: F (발차기)
  - `Interact`: E (상호작용)

### 1.2. 입력 전달 흐름
- `PlayerInteractionController.cs`에서 입력을 감지하고 `NetworkInputData` 구조체에 실어 Photon Fusion 서버로 전송합니다.

---

## 🧭 2. 이동 및 로코모션 (Movement & Locomotion)

### 2.1. 8방향 로코모션 및 스트레이프(Strafe)
- **부드러운 회전**: 이동 방향에 따라 캐릭터 모델(`Visual Child`)이 `Slerp`를 통해 부드럽게 정렬됩니다.
- **후진 제어 (Backward Walk)**:
    - 이동 방향과 정면 벡터의 내적(`Dot`) 값이 `-0.5` 이하일 때 후진으로 판정합니다.
    - 후진 시 모델은 뒤를 돌아보지 않고 정면을 유지하며, 애니메이션은 역재생되거나 속도가 보정됩니다.

### 2.2. 애니메이션 속도 보정 (`AnimSpeed`)
- 실제 이동 속도와 애니메이션 재생 속도를 동기화하여 '발 미끄러짐(Foot Sliding)' 현상을 최소화합니다.
- 계산식: `AnimSpeed = (실제 이동 속도 / 기본 속도) * 방향성(-1 or 1)`

---

## 🏃 3. 웅크리기 메카닉 (Crouch Mechanic)

### 3.1. 물리적 변화 (Dynamic Collider)
- **높이 조절**: 상태 전이 시 캐릭터 컨트롤러의 `height`를 `1.8m`에서 `0.9m`로 절반 가량 축소합니다.
- **중심점 보정**: 지면 접촉을 유지하기 위해 `center` 위치를 자동으로 재계산합니다.
- **감속**: 웅크린 상태에서는 기본 이동 속도의 `0.5배`가 적용됩니다.

### 3.2. 장애물 감지 (`CanStandUp`)
- 머리 위로 `Raycast` 또는 `SphereCast`를 발사하여 장애물이 있을 경우 일어서기 명령을 무시함으로써 물리적 끼임 현상을 방지합니다.

---

## 🛡️ 4. 시스템 아키텍처 (Core Architecture)

### 4.1. 클래스 책임 분리
- **`SimpleNetworkPlayerController.cs`**: Photon Fusion의 `FixedUpdateNetwork`를 통한 입력 동기화 및 상태 관리.
- **`PlayerMovementLogic.cs`**: 물리적 수치 계산(속도, 콜라이더 크기)을 담당하는 순수 C# 로직 클래스.
- **`PlayerAnimator_Override`**: 리타겟팅된 고품질 애니메이션 클립을 동적으로 매핑.

---
*Created by: Senior Client Developer Agent*
