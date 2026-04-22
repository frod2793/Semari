# 완료된 최적화 및 아키텍처 개선 항목 (Completed Optimizations)

본 문서는 `Project_Optimization_Plan.md`에서 계획되어 성공적으로 구현 및 검증이 완료된 최적화 항목들을 기록합니다.

## 1. 런타임 의존성 주입(DI) 누락 에러 해결 (Runtime DI Fix)
- **완료 일자**: 2026-04-21
- **문제점**: 동적 스폰 객체(`PlayerInventory`, `PlayerInteractionController` 등)에 VContainer 주입(`Inject`)이 하위 컴포넌트까지 전파되지 않아 런타임 크래시(`NullReferenceException`)가 발생함.
- **해결 내용**: 
  - `NetworkObjectInjector.InjectGameObject` 메서드 로직을 수정하여, 대상 게임 오브젝트뿐만 아니라 `GetComponentsInChildren<MonoBehaviour>(true)`를 통해 모든 자식 컴포넌트들을 순회하며 `m_container.Inject(comp)`를 명시적으로 호출하도록 확장했습니다.
  - 이로써 임시 방어 코드(`FindFirstObjectByType`) 없이도 퓨전(Fusion)에서 스폰되는 루트 네트워크 객체 및 그 하위에 존재하는 모든 `[Inject]` 대상 컴포넌트에 의존성 주입이 완벽히 전파됨을 보장합니다.

## 2. Zero Allocation 및 렌더링/업데이트 최적화 (Zero Allocation)
- **완료 일자**: 2026-04-21
- **해결 내용**: 
  - `PlayerInteractionController.cs`: 매 프레임 실행되던 상호작용 감지 로직을 `UniTask.Delay` 기반의 0.1초 주기 비동기 루프로 전환하고, `SphereCastNonAlloc` 및 정적 히트 버퍼를 적용하여 가비지 컬렉션(GC) 할당을 제거했습니다.
  - `EmojiProjectile.cs`: `Render` 루프 내의 매 프레임 `Find` 탐색을 제거하고, 충돌 보정 로직에서 정적 리스트 버퍼를 활용하여 실시간 연산 시의 메모리 할당을 최적화했습니다.

## 3. 의존성 주입(DI)의 완전한 통제 (Strict Dependency Injection)
- **완료 일자**: 2026-04-21
- **해결 내용**: 
  - `EmojiProjectile.cs`, `InteractableProp.cs`, `PlayerSpawner.cs`, `SettingsView.cs` 등에 산재해 있던 `FindFirstObjectByType` 및 `FindAnyObjectByType` 폴백 로직을 전면 제거했습니다.
  - VContainer의 `[Inject]`와 빌드 콜백을 통해 의존성 해소 시퀀스를 확립하여, IoC(제어 역전) 원칙을 준수하는 무결한 DI 구조를 완성했습니다.

## 4. Coroutine 사용의 전면 배제 (Coroutine to UniTask)
- **완료 일자**: 2026-04-21
- **해결 내용**: 
  - 프로젝트 내 모든 게임 비즈니스 로직 스크립트에서 `IEnumerator` 기반 코루틴을 식별하여 `async UniTask` 또는 `async UniTaskVoid`로 리팩토링했습니다.
  - `CancellationToken`을 필수 적용하여 객체 파괴 시의 안전한 비동기 작업 취소를 보장합니다.

## 5. MVVM 구조 강화 및 DTO 적용 (UI & Data Architecture)
- **완료 일자**: 2026-04-21
- **해결 내용**: 
  - `InventoryUI.cs`, `LobbyUIView.cs`, `WaitingRoomUI.cs` 등 주요 UI 시스템을 MVVM 패턴으로 전환했습니다.
  - View는 데이터 바인딩과 입력 전달만 담당하며, 모든 네트워크 통신 및 복잡한 검색 로직은 ViewModel 및 순수 C# 데이터 클래스(DTO)로 분리하여 코드 가독성과 테스트 용이성을 극대화했습니다.

## 11. 상호작용 시스템 전면 재설계 및 동기화 안정화 (Interaction System Redesign)
- **완료 일자**: 2026-04-21
- **해결 내용**:
  - **Prioritized Target Selection**: `PlayerInteractionController.cs`에서 `SphereCast`와 버퍼 순회를 통해 지형 간섭 없이 상호작용 가능 객체를 최우선으로 탐색하는 로직을 구현했습니다.
  - **Inspector Control & Gizmos**: `m_interactionLayer`를 인스펙터에서 직접 조절 가능하게 변경하고, `Reset()` 메서드를 통해 기본 레이어를 자동 설정합니다. 씬 뷰에서 탐지 범위와 `m_holdPoint`를 시각화하는 기즈모를 추가했습니다.
  - **Forced Physical Sync**: 집은 물건을 단순 부모-자식 관계로 두지 않고, `FixedUpdateNetwork`에서 서버 권한으로 `m_holdPoint` 위치와 회전에 강제 동기화하여 네트워크 일관성을 확보했습니다.
  - **Unified Throw Logic**: 물건 투척 시 시점 데이터가 아닌 `m_holdPoint`의 실제 전방 방향을 투척 벡터로 활용하여 정밀도를 높였습니다.
