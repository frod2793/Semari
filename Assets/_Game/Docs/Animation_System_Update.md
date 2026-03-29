# 애니메이션 시스템 업데이트 및 최적화

본 문서는 플레이어 애니메이션 시스템을 전면 교체하고, 이 과정에서 발생한 기술적 이슈와 해결책을 정의합니다.

---

## 📽️ 애니메이션 라이브러리 (Library Integration)

### **에셋 정보**
- **소스**: `Universal Animation Library [Standard]`
- **위치**: `Assets/_Game/Art/Universal Animation Library[Standard]/`
- **리깅 타입**: `Humanoid (Rig)`

---

## 🛠️ 핵심 변경 사항 (Key Changes)

### **1. FBX 설정 및 자동화**
- **`FBXAnimationFixer.cs`**:
  - 리깅 타입을 `Humanoid`로 강제 설정하여 다른 모델과의 호환성 확보.
  - **Translation DOF**를 활성화하여 리타겟팅 시의 왜곡 및 경고 해결.
  - 프레임 범위를 기준으로 7가지 핵심 클립(Idle, Walk, Crouch, Jump 등)을 자동 추출 및 개별 정의.

### **2. 8방향 애니메이션 시스템 복구 및 최적화 완료**
8방향 이동 시 전진 애니메이션만 재생되던 근본 원인이 FBX `.meta` 파일의 초기화(클립 정보 소실)임을 확인하고, 이를 완벽히 복구했습니다.

- **애니메이션 변체 복구**: ±45°, ±90°, ±135°, 180°의 모든 8방향 애니메이션 클립(총 14종)을 FBX 메타 파일에 다시 주입했습니다.
- **포즈 베이킹 적용**: 모든 방향성 클립에 **Bake Into Pose (BIP)** 설정을 적용하여, 루트 모션이 꺼진 상태에서도 메시가 이동 방향에 맞춰 시각적으로 회전하도록 수정했습니다.
- **자동 복구 파이프라인**: 향후 메타 파일이 소실되더라도 `Tools/Full Restoration UAL` 메뉴 클릭 한 번으로 모든 설정을 즉시 복구할 수 있는 스크립트를 구축했습니다.
- **애니메이터 동기화**: `PlayerAnimator.controller`의 2D Blend Tree가 새롭게 생성된 클립 ID들과 완벽하게 연동되는 것을 확인했습니다.

### **3. 애니메이션 오버라이드 시스템**
- **`PlayerAnimator_Override.overrideController`**:
  - 기존 상태 머신(`PlayerAnimator.controller`)의 로직을 그대로 사용하면서 실제 클립만 교체.
  - `PlayerAnimationOverrider.cs`를 통해 원본 애니메이션과 신규 애니메이션을 1:1 매핑하여 통합 완료.

---

## 🩹 주요 이슈 및 해결책 (Issue & Solution)

### **이슈: Animator runtime controller missing**
- **상태**: 런타임에 "Animator is not playing an AnimatorController" 오류 발생.
- **원인**: 프리팹 내의 Animator 컴포넌트가 시리얼라이즈된 컨트롤러 참조를 잃어버리는 현상.
- **해결**: 
  - `PlayerPrefabFixerV2.cs` 제작.
  - 프리팹 에셋을 직접 로드하여 Animator 컴포넌트에 오버라이드 컨트롤러를 할당한 후 `EditorUtility.SetDirty` 및 `PrefabUtility.SavePrefabAsset`를 통해 데이터 영구 보전.

### **4. 애니메이션 루핑 및 도구 통합 관리**
- **루핑 자동화**: FBX 파일의 `ModelImporter` 설정을 직접 제어하여 `loopTime`과 `bakeIntoPose`를 프로그래밍 방식으로 일괄 활성화함으로써 애니메이션 스톨링 문제를 근본적으로 해결했습니다.
- **`PlayerAnimatorSystemFixer.cs` 통합**:
  - `Fix Animator Controller References`: 깨진 애니메이션 참조를 FBX 내 유효한 클립으로 자동 재바인딩합니다.
  - `Enable FBX Looping`: FBX 메타데이터를 직접 수정하여 루핑을 강제합니다.
  
### **5. 후진(Backward) 역재생 시스템**
- **회전 억제**: 카메라 정면을 유지하며 이동해야 하는 후진 상황에서 모델의 불필요한 회전을 제한합니다.
- **역재생 파라미터**: `AnimSpeed` 파라미터를 도입하여 `Mathf.Sign` 및 내적 기반으로 재생 방향(1.0 or -1.0)을 동적으로 제어합니다.

---

## ✅ 검증 결과
- 모든 기본 이동(아이들, 걷기) 및 특수 동작(웅크리기, 점프)이 자연스럽게 재생됨을 확인.
- 후진 시 회전 없이 발을 뒤로 떼는 동작이 정상 구현됨.
- 지면 꺼짐 현상이 해결되었으며, 에디터 도구를 통한 일괄 복구가 가능해짐.

---
*Created by: Senior Client Developer Agent*
*Last Updated: 2026-03-29*
