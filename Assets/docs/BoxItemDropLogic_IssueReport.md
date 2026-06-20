# Box Item Drop Logic Issue Report

## 1. 개요
현재 프로젝트의 박스 파괴(`InteractableProp.cs`) 및 아이템 드롭 로직, 그리고 이를 트리거하는 플레이어 발차기 로직(`PlayerKickLogic.cs`)에 대한 아키텍처 및 성능 분석 결과입니다. Unity Senior Client Developer 기준에서 발견된 주요 문제점과 개선 방향을 제시합니다.

## 2. 주요 문제점 (Critical Issues)

### 2.1. Zero Allocation 및 런타임 성능 위반 (Performance)
- **JSON 런타임 파싱**: `InteractableProp.SpawnDrops()`에서 아이템 드롭 시마다 `Resources.Load<TextAsset>`와 `JsonUtility.FromJson`을 호출합니다. 이는 심각한 프레임 드랍(Hitch)과 GC 부하를 유발합니다.
- **런타임 컴포넌트 검색**: `TryPlayExplosionEffect()` 내부에서 `GetComponentsInChildren<Renderer>()`를 매번 호출하여 가비지 배열을 생성합니다.
- **반복적인 배열 할당**: `PlayerKickLogic.ExecuteKick()`에서 발차기 시마다 `new Collider[10]` 배열을 새로 생성(new)하고 있습니다. 빈번한 입력이나 FixedUpdateNetwork에서 성능 저하의 원인이 됩니다.

### 2.2. 단일 책임 원칙 (SRP) 및 아키텍처 위반 (Clean Code)
- **과도한 책임 (Fat Class)**: `InteractableProp` 클래스가 물리 상태 제어, 네트워크 동기화, 파괴 연출 뿐만 아니라 데이터 로딩 및 드롭 확률 계산 로직까지 모두 포함하고 있습니다.
- **인게임 로직 강결합**: 비즈니스 로직(드롭 확률 계산 등)이 MonoBehaviour에 결합되어 있어 단위 테스트가 어렵고 유지보수성이 낮습니다.

### 2.3. 의존성 주입 (DI) 최적화 부족
- **과도한 인터페이스 의존성**: `NetworkManager` 전체를 주입받아 그 내부의 `ItemDatabase`를 참조하고 있습니다. 디미터 법칙(Law of Demeter)에 따라 필요한 데이터만 직접 주입받는 것이 바람직합니다.

## 3. 개선 제안 (Recommendations)

- **데이터 캐싱 및 프리로딩**: 드롭 테이블 데이터를 게임 시작 시 미리 로드하거나 `ScriptableObject`화하여 런타임 파싱을 제거해야 합니다.
- **배열 캐싱 (Zero Allocation)**: 오버랩 체크용 콜라이더 배열을 멤버 필드로 선언하고, `Runner.GetPhysicsScene().OverlapSphereNonAlloc` 등을 사용하여 가비지 생성을 방지해야 합니다.
- **Loot 시스템 분리 (SRP)**: 드롭 로직을 전담하는 순수 C# 클래스(`LootDropLogic`)를 구현하고, `InteractableProp`은 이를 주입받아 사용하도록 분리해야 합니다.
- **인터페이스 기반 주입**: `NetworkManager` 대신 `IItemDatabase`와 같은 구체적인 인터페이스를 주입받아 결합도를 낮추어야 합니다.

---
**작성일**: 2026-04-26  
**작성자**: Gemini CLI (Unity Senior Client Developer Agent)
