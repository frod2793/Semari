# 프로젝트 아키텍처 종합 진단 및 개선 보고서 (Project Architecture Comprehensive Review)

본 보고서는 `GW_Devpirot` 프로젝트의 전체 코드베이스 및 아키텍처 상태를 정밀 진단하고, 상용급 성능(Optimization)과 유지보수성(Maintainability), 안정성(Stability)을 확보하기 위해 수립된 최신 종합 개선 로드맵 및 분석서입니다.

---

## 1. 아키텍처 종합 평가 (Architecture Overview)

현재 `GW_Devpirot` 프로젝트는 SOLID 설계 원칙, 의존성 주입(DI), MVVM 패턴 등의 최신 개발 트렌드를 매우 높은 수준으로 준수하여 견고한 아키텍처 구조를 갖추고 있습니다.

### 1.1. 주요 강점 (Strengths)
1. **완벽한 의존성 주입(DI) 환경**:
   * 정적 싱글톤(Static Singleton) 패턴을 완전히 배제하고, VContainer의 `RootLifetimeScope`와 `GameLifetimeScope`를 통해 명확한 객체 생명주기와 의존 관계를 정의하고 있습니다. 이를 통해 결합도를 낮추고 유연한 테스트 환경을 확보했습니다.
2. **MVVM 패턴 기반의 UI 레이어**:
   * `InteractionUI`, `InventoryUI` 등 주요 UI 컴포넌트들이 ViewModel의 이벤트를 구독하여 데이터를 렌더링하는 리액티브(Reactive) 흐름이 안정적으로 정착되었습니다. View와 비즈니스 도메인 로직 간의 분리가 명확합니다.
3. **물리와 네트워크의 명확한 분리**:
   * Photon Fusion의 `FixedUpdateNetwork` 물리 동기화 프레임과 유니티 렌더링 루프(`Render`/`Update`)가 명확히 구분되어, 레이턴시 및 롤백 상황에서도 시각적 끊김이 없이 부드러운 플레이 환경을 보장합니다.

### 1.2. 최근 개선 성과 (Recent Accomplishments)
* **상호작용 정밀 탐지 (Precision Raycast)**: 구체 캐스팅(`SphereCast`)이 바닥/벽면 콜라이더에 가려져 오작동하던 물리 탐지 한계를 Raycast 이중 가시성 판정으로 극복했습니다.
* **데칼 모서리 정렬 아키텍처 (Edge Snap)**: 이등분선(Bisector) 및 `BoxCollider` 로컬 좌표 분석 수학 공식을 적용하여, 90도 꺾인 벽면이나 모서리 엣지에서도 데칼 투영 박스가 깨지거나 잘리는 현상을 완벽히 해결했습니다.
* **1인칭 카메라 클리핑 해결**: 아래를 내려다볼 때 카메라 근접 평면이 목 메쉬를 관통하던 버그를 Near Clip Plane(0.03f) 보정 및 StableCameraRoot Z축 전방 배치(0.07f)를 통해 교정 완료했습니다.

---

## 2. 발견된 문제점 및 안티 패턴 (Identified Issues)

상용급(AAA) 완성도로 넘어가기 위해 코드 레벨에서 즉각 개선이 요구되는 몇 가지 잠재적 병목 및 구조적 문제입니다.

### ⚠️ 2.1. `FindAnyObjectByType`의 남용
* **문제점**: 씬 로드 완료 시점에 의존성 해결을 위해 씬 전체 노드를 O(N)으로 순회 탐색하는 `FindAnyObjectByType` 및 `FindObjectsByType`이 빈번하게 실행되고 있습니다.
* **영향**: 씬 내 오브젝트 수가 늘어남에 따라 메인 스레드 락(Stuttering)을 유발하고, 씬 로딩 시간이 기하급수적으로 느려집니다.

### ⚠️ 2.2. Zero-Allocation 원칙 위반 (GC Spike 위험)
* **문제점**: UI 갱신이나 무거운 로깅 처리 시 문자열 보간(`$"{variable}"`)이 런타임 루프 내부에서 과도하게 호출되고 있습니다. 또한 일부 물리 감지 시 `new Collider[10]` 등 가비지 배열을 매 틱 생성하고 있습니다.
* **영향**: 주기적인 가비지 컬렉션(GC) 발동으로 인한 미세 프레임 드랍(Hitch)이 유발됩니다.

### ⚠️ 2.3. 불필요한 `Update` 루프 잔존
* **문제점**: 상태 변화가 감지될 때만 갱신되면 되는 UI 컴포넌트(`SettingsView.cs` 등)나 일부 수집 모듈이 매 프레임 실행되는 유니티 `Update()` 생명주기에 결합되어 있습니다.
* **영향**: 불필요한 CPU 클럭 소모 및 연산 오버헤드가 누적됩니다.

---

## 3. 핵심 개선 방향 (Improvement Directions)

### 3.1. 성능 최적화 (Memory & Zero-GC)
* **Non-Alloc 물리 API 강제**: `Update`/`Render`/`FixedUpdateNetwork` 내부의 모든 겹침 감지 및 캐스팅 쿼리는 Non-Alloc API(`OverlapSphereNonAlloc` 등)를 의무 사용하고, 버퍼 배열을 전역 또는 클래스 멤버 수준에서 캐싱하여 메모리 할당을 0으로 만듭니다.
* **문자열 할당 관리**: 동적 문자열 조립 시 `StringBuilder` 풀링이나 ZString을 적극 도입하고, 상태 변경 이벤트가 발생할 때만 문자열을 조립해 UI에 밀어내는 이벤트 스트림 갱신 구조를 강화합니다.

### 3.2. 유연성 및 추상화 (DIP & Abstraction)
* **서드파티 래퍼(Wrapper) 계층 설계**: `DOTween`, `DecalCollider` 등 서드파티 라이브러리 API가 핵심 도메인 로직에 깊게 결합되지 않도록 인터페이스로 느슨하게 추상화하여, 향후 라이브러리 교체나 플랫폼 변동 시 리스크를 최소화합니다.
* **인터페이스 중심 설계**: 모든 상호작용 가능한 요소는 `IInteractable`을 매개체로 소통하게 만들어, 개별 클래스가 아닌 규격 중심의 확장 체계를 견지합니다.

### 3.3. DTO 기반 씬 전환 데이터 표준화
* 씬 전환 시 유지할 공유 데이터(닉네임, 세션 상태 등)는 전역 정적 싱글톤에 의존하지 않고 순수 C# 데이터 DTO(`~DTO`)로 캡슐화한 뒤, 씬 초기화(EntryPoint) 시 DI 컨테이너를 통해 대상 클래스에 주입되도록 규격화합니다.

---

## 4. 단계별 개선 및 액션 플랜 (Action Plan)

| 단계 | 목표 | 주요 작업 내용 |
| :--- | :--- | :--- |
| **Phase 1** | **DI 및 초기화 최적화** | 씬 LifetimeScope에서 `FindAnyObjectByType` 제거 및 Inspector `[SerializeField]` 직접 바인딩 또는 Factory 패턴 도입 |
| **Phase 2** | **Zero-GC 성능 달성** | `Render`/`Update` 내 `new` 할당, LINQ 제거 및 Overlap Non-Alloc 버퍼 캐싱 적용. 빌드 버전 디버그 로그 제거 |
| **Phase 3** | **완전한 리액티브 UI** | 매 프레임 UI 폴링을 하던 `Update`를 제거하고 R3 또는 `UniTask` 이벤트 스트림 기반 비동기 알림 구조로 전환 |
| **Phase 4** | **추상화 및 DTO 표준화** | 서드파티 모듈 인터페이스 래핑 및 씬 전환 간 DTO 주입 체계 완전 장착 |

---

## 5. 결론 (Conclusion)
`GW_Devpirot` 프로젝트는 이미 탄탄한 설계와 아키텍처 완성도를 보장하고 있습니다. 본 종합 개선 보고서의 마일스톤에 맞춘 메모리 최적화 및 씬 초기화 O(1) 달성은 상용 타이틀로서의 **최고의 퍼포먼스와 극상의 비주얼 안정성**을 선사하는 최종 관문이 될 것입니다.
