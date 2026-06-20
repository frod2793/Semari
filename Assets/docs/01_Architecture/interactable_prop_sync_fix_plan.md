# 상호작용 사물(InteractableProp) 멀티플레이 동기화 수정 계획서

## 개요
`InteractableProp` 컴포넌트가 부착된 사물들이 멀티플레이 환경에서 위치 동기화(NetworkTransform)와 로컬 물리(Rigidbody) 간의 충돌로 인해 발생하는 지터링 및 싱크 어긋남 문제를 해결합니다.

## 수정 단계

### 1단계: 프록시(Proxy) 클라이언트의 물리 시뮬레이션 비활성화
- **목적**: 권한이 없는 클라이언트에서 로컬 물리 엔진이 오브젝트를 움직이려 하는 것을 방지하여 `NetworkTransform`과의 충돌 제거.
- **작업**: `Spawned()` 시점에 `!HasStateAuthority`인 경우 `isKinematic = true` 설정.

### 2단계: 이중 중력(Double Gravity) 버그 수정
- **목적**: `OnDropped()` 시 기본 중력이 다시 켜져서 커스텀 중력과 중첩되는 현상 방지.
- **작업**: `OnDropped()` 내 `m_rigidbody.useGravity = true` 코드 제거.

### 3단계: 잡기(Pick) 상태 변화 시 물리 동기화 보강
- **목적**: 모든 클라이언트에서 잡기 상태에 따라 `isKinematic` 및 충돌 레이어를 일관되게 유지.
- **작업**: `UpdateColliderState()` 메서드 내에 `Rigidbody` 제어 로직 추가.

## 기대 효과
- 상호작용 사물의 움직임이 모든 클라이언트에서 부드럽게 동기화됨.
- 물건 투척 시의 궤적이 서버와 클라이언트 간에 일치하게 유지됨.
