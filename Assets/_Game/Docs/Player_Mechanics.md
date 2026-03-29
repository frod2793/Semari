# 플레이어 조작 및 메카닉 명세서

본 문서는 플레이어의 제어 로직과 물리적 상호작용 메카닉을 정의합니다.

---

## 🕹️ 입력 시스템 (Input System)

### **바인딩 정보**
- **입력 액션 에셋**: `Assets/_Game/Input/DevPirot.inputactions`
- **조작 매핑**:
  - `Move`: WASD / 방향키
  - `Jump`: Space
  - `Sprint`: Left Shift
  - **`Crouch`**: **C** (기존 Left Ctrl에서 수정됨)
  - `Kick`: F
  - `Interact`: E

---

---

## 🧭 이동 및 방향 제어 (Movement & Rotation)

### **8방향 로코모션 및 스트레이프(Strafe)**
- **기본 동작**: 플레이어의 이동 방향에 맞춰 캐릭터 모델(`Visual Child`)이 부드럽게 회전(`Slerp`)합니다.
- **후진 제어 (Backward Walk)**:
  - **감지**: `Vector3.Dot(이동방향, 정면)` 값이 `-0.5` 이하일 경우 후진으로 판정합니다.
  - **회전 제한**: 후진 시에는 모델이 뒤를 돌아보지 않고 현재의 정면 방향을 유지합니다.
  - **역재생 및 배속**: 애니메이터의 `AnimSpeed` 파라미터에 방향(-1.0 or 1.0)과 실제 이동 속도 비율(`actual / base`)을 계산하여 적용함으로써 발 미끄러짐을 억제합니다.

### **애니메이션 및 IK 규칙**
- **헤드 회전 제한 (180도 규칙)**:
  - 머리의 시선 방향은 모델(`Visual Child`)의 정면을 기준으로 좌우 ±90도(총 180도) 범위를 벗어날 수 없습니다.
  - 제자리 회전 시에도 모델이 캐릭터 루트 방향으로 부드럽게 정렬되어 자연스러운 시선을 유지합니다.
- **IK 가중치**: 머리 회전에 집중하기 위해 몸체(`bodyWeight`)의 영향력을 0.05 이하로 제한하고 클램핑 가중치를 최대화했습니다.

---

## 🏃 웅크리기 (Crouch) 메카닉

### 2.2. 애니메이션 (Animator)
- **파라미터**: `bool Crouch` 값이 `true`일 때 웅크리기 상태로 전이합니다.
- **블렌드 트리 개선**: 원본 컨트롤러의 `Crouch Locomotion Tree`를 수정하여 **Crouch Idle**과 **Crouch Walk** 애니메이션이 독립적으로 재생되도록 구조를 개선했습니다.
- **오버라이드 매핑**: `PlayerAnimator_Override`를 통해 `UAL1_Standard`의 고품질 웅크리기 클립들을 매핑 완료했습니다.
- **물리 변화**: 
  - 캐릭터 컨트롤러의 높이(`height`)가 `1.8m`에서 `0.9m`로 감소합니다.
  - 중심점(`center`)이 지면에 맞게 자동으로 보정됩니다.
- **이동 속도**: 웅크린 상태에서는 기본 속도의 `0.5배`로 감속됩니다.
- **애니메이션**: `Crouch` 파라미터를 통해 아이들 및 이동 애니메이션이 전용 클립으로 전환됩니다.

---

## 🛡️ 시스템 로직 (Core Logic)

### **네트워크 동기화 (`SimpleNetworkPlayerController.cs`)**
- `HandleCrouch` 메서드에서 매 프레임 입력 데이터를 확인합니다.
- `CanStandUp` 메서드를 통해 머리 위에 장애물이 있을 경우 일어서기를 방지하는 물리 체크 로직이 포함되어 있습니다.

### **물리 계산 (`PlayerMovementLogic.cs`)**
- `CalculateCrouchDimensions`: 상태에 따른 높이와 중심점을 계산하는 순수 C# 로직입니다.
- `CalculateMoveSpeed`: 질주 및 웅크리기 계수를 적용하여 최종 속도를 산출합니다.

---
*Created by: Senior Client Developer Agent*
