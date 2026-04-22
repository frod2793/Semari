# 구현 재계획서 — 상호작용 시스템 안정화 (최종 보완)

**생성일**: 2026-04-22  
**원본 검수 보고서 기준**: [review_report_Interaction_2026-04-22.md](file:///Users/woodenshield/Desktop/UNITY/Project/GW_Devpirot/Assets/_Game/Docs/review_report_Interaction_2026-04-22.md)

검수 결과 식별된 누락 항목들을 보완하여 상호작용 탐지의 시각적 완성도를 100% 확보하기 위한 최종 작업 계획입니다.

## User Review Required

> [!IMPORTANT]
> **정밀 가시성 검증 (Precision Check)**: `SphereCast`는 반지름(0.2m)을 가진 물리적 부피이기 때문에, 바닥에 놓인 아이템을 탐지할 때 바닥면이 먼저 감지되어 탐지가 차단될 수 있습니다. 이를 해결하기 위해 타겟 지점으로 굵기가 0인 `Raycast`를 추가로 실행하여 실제 가려짐 여부를 재판단합니다.
>
> **레이어 최적화**: `Default` 레이어를 `interactionMask`에서 완전히 분리하여 탐지 로직의 부하와 노이즈를 줄입니다.

## Proposed Changes

### [Player Interaction Logic]

#### [MODIFY] [PlayerInteractionController.cs](file:///Users/woodenshield/Desktop/UNITY/Project/GW_Devpirot/Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs)

- **`TryGetInteractionTarget` 로직 고도화**:
    - `m_interactionLayer` (6: Interaction) 레이어만 필터링하도록 수정.
    - `SphereCast`로 타겟 발견 시, `PlayerInteractionOrigin` -> `Hit.Point` 방향으로 정밀 `Raycast` (보조 탐사) 수행.
    - 정밀 `Raycast`가 장애물 없이 타겟에 도달하면 `SphereCast` 차단 결과를 무시하고 상호작용 허용.
- **카메라 보정**:
    - 탐지 시작 전 `m_cameraTransform` 유효성을 재확인하여 레이 각도 불일치 방지.

## Verification Plan

### Automated Tests
- **콘솔 로그 확인**: "정밀 가시성 검증(Precision Check) 통과" 로그 출력 여부 확인.
- **Hash ID 일치 확인**: UI와 플레이어 간의 ViewModel 바인딩 상태 재검증.

### Manual Verification
- 바닥에 놓인 아이템(Weapon, Ammo 등)에 에임을 가져다 댈 때 상호작용 UI가 즉시 나타나는지 확인.
- 아이템 획득 시 UI가 지연 없이 사라지는지 확인.
