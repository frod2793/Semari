# [분석 및 계획서] 단일 데칼 모서리 정렬 아키텍처 구현

## 1. 문제 분석 (Root Cause Analysis)
- **증상**: `EmojiProjectile`이 모서리(Corner)나 엣지에 충돌하여 부착될 때, 자식 객체인 데칼이 한쪽 면으로만 투영되거나 잘려 보이는 현상 발생.
- **원인**:
    1. **좌표계 혼동**: 기존 로직은 월드 공간에서 계산된 벤딩 회전값을 데칼의 `localRotation`에 대입함. 부모 오브젝트의 회전값과 중첩되어 엉뚱한 방향을 바라보게 됨.
    2. **투영 깊이 부족**: 90도 모서리에 대각선으로 투영할 경우, 투영 박스의 `maxDistance`가 부족하여 먼 쪽 면에 데칼이 닿지 않음.
    3. **Up 벡터 유실**: 단순 회전 보정 시 카드의 상단 방향(Up)이 무작위로 결정되어 카드가 누워버리는 현상 발생.

## 2. 해결 방안 (Solution Strategy)
- **단일 데칼 이등분선(Bisector) 정렬**:
    - 보조 데칼을 사용하는 대신, 메인 데칼 하나를 모서리 각도의 이등분선(Bisector) 방향으로 회전시킵니다.
    - 투영 방향(Forward)을 `-BisectorNormal`로 설정하여 양쪽 면에 균등하게 데칼이 그려지도록 합니다.
    - 투영 박스의 깊이(`maxDistance`)와 시작점(`center.z`)을 보정하여 클리핑을 방지합니다.

## 3. 구현 내역 (Implementation Details)

### 3.1 `DecalColliderExtensions.cs` 리팩토링
- `TryGetEdgeBendingInfo` 메서드가 월드 공간의 이등분 법선(`bisectorNormal`)과 위치 오프셋(`positionOffset`)을 반환하도록 수정.
- 8방향 스타 탐색 및 8단계 바이너리 서치를 통해 엣지 감지 정밀도 상향.
- 서드파티 API 의존성을 제거하고 독립적인 레이캐스트(`GetSurfaceManual`) 로직 구축.

### 3.2 `EmojiProjectile.cs` 리팩토링
- `InitializeDecalGraphic`에서 엣지 감지 시 `bisectorNormal`을 사용하여 월드 회전(`transform.rotation`)을 직접 제어.
- `Quaternion.LookRotation(-bisectorNormal, transform.up)`을 사용하여 카드의 상단 방향을 보존.
- 모서리 부착 시 `maxDistance = 2.0f`, `center.z = -0.2f`로 투영 박스 최적화.
- 불필요해진 보조 데칼(`m_decalGraphicSecondary`) 관련 로직 및 필드 전량 제거.

## 4. 검증 결과 (Verification)
- [x] 90도 모서리 및 사선 엣지 부착 시 데칼이 양면을 자연스럽게 덮음.
- [x] 부착된 이모지의 상하 방향이 투척 방향을 기준으로 올바르게 유지됨.
- [x] 디버그 로그 `[EdgeCorrection] Success! Bisector alignment applied.`를 통해 동작 확인.
