# 프로젝트 최적화 로드맵 (Optimization Roadmap)

본 문서는 `GW_Devpirot` 프로젝트의 성능 최적화 진행 상황과 향후 AAA급 품질 확보를 위한 마일스톤을 관리합니다.

---

## 1. 최적화 원칙 (Core Principles)
1. **Zero-Allocation**: `Update`, `FixedUpdateNetwork`, `Render` 루프 내에서의 매 프레임 GC 할당을 0으로 지향.
2. **CPU/GPU 부하 분산**: 물리 연산 최적화 및 드로우 콜 관리를 통한 프레임 안정성 확보.
3. **네트워크 효율성**: Fusion 대역폭 최적화 및 직렬화 데이터 최소화.

---

## 2. 완료된 최적화 항목 (Completed)

### 2.1 물리 및 상호작용
- **정밀 가시성 검증 최적화**: 레이어 마스크를 상호작용 대상과 장애물로 분리하여 불필요한 물리 충돌 계산 감소.
- **데칼 엣지 정렬 알고리즘**: 휴리스틱 레이캐스트 대신 `BoxCollider` 로컬 좌표계를 활용한 수학적 계산으로 전환하여 물리 쿼리 횟수 감소 및 정확도 향상.

### 2.2 코드 아키텍처
- **DI(VContainer) 기반 의존성 관리**: `FindObjectOfType` 및 싱글톤 사용을 배제하여 초기화 성능 및 메모리 안정성 확보.
- **POCO 로직 분리**: 물리 연산 로직을 `MonoBehaviour` 외부로 분리하여 불필요한 엔진 오버헤드 감소.

---

## 3. 진행 중 및 예정 항목 (In Progress & Backlog)

### 3.1 메모리 최적화 (Memory & GC) - **Priority: High**
- **Non-Alloc 물리 API 적용**: 모든 `Raycast` 및 `Overlap` 호출을 `NonAlloc` 버전으로 전환하여 전역 버퍼 활용.
- **문자열 풀링**: UI 업데이트 시의 문자열 할당을 방지하기 위한 캐싱 시스템 도입.

### 3.2 렌더링 최적화 (Graphics) - **Priority: Medium**
- **URP 배치 최적화**: 동일 머티리얼을 사용하는 정적 객체들의 배칭 상태 점검.
- **LOD 시스템 강화**: 원거리 프롭 및 복잡한 메쉬의 LOD 설정 적용.

### 3.3 네트워크 최적화 (Network) - **Priority: Medium**
- **관심 지역(AOI) 설정**: 플레이어 주변 일정 거리 내의 데이터만 동기화하도록 설정 최적화.
- **RPC 사용량 모니터링**: 잦은 RPC 호출을 네트워크 프로퍼티(`[Networked]`)로 마이그레이션.

---

## 4. 모니터링 지표
- **Target Frame Rate**: 60 FPS (Mobile/Low-end PC 기준)
- **Target GC Alloc**: < 1.0 KB per frame
- **Target Draw Calls**: < 150 per scene

---
*Last Updated: 2026-04-24*
*Created by: Senior Client Developer Agent*
