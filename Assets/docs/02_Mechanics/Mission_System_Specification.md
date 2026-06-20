# 미션 시스템 명세 및 가이드 (Mission System Specification & Guide)

본 문서는 플레이어의 행동을 탐지하고 현재 활성화된 미션 조건과 비교하여 승패를 판정하는 미션 시스템의 아키텍처 구조, 세부 소스 사양, 그리고 에디터 설정 및 운영 가이드를 통합하여 정의합니다.

---

## 1. 아키텍처 개요 (Architecture Overview)

미션 시스템은 **생성(Generation) ──► 분배(Distribution) ──► 실행(Action) ──► 판정(Evaluation)**의 4단계 라이프사이클을 가집니다.

* **서버-클라이언트 구조**: 미션의 최종 판정은 전적으로 서버(`StateAuthority`)에서 이루어집니다. 클라이언트는 자신의 행동을 서버로 보고하는 역할을 수행하며, 성공 여부는 서버가 판정한 뒤 전체에 공유합니다.
* **주요 클래스 관계**:
  * **`MissionGenerator` (Pure C#)**: 미션 구성(장소, 대상, 행동, 제약)을 무작위로 조립합니다.
  * **`MissionManager` (NetworkBehaviour)**: 서버 단에서 미션의 라이프사이클을 제어하고, 클라이언트의 행동 보고를 수신해 판정을 조율합니다.
  * **`MissionEvaluator` (Pure C#)**: 수신된 행동 데이터가 미션의 정답 조건과 일치하는지 계산하는 비즈니스 로직 클래스입니다.
  * **`PlayerMissionHandler` (NetworkBehaviour)**: 개인별로 주어진 미션 조건 조각들을 수신하고 보존하며 로컬 뷰모델에 이벤트를 전파합니다.

```
 [MissionGenerator] (조합 생성)
        ▼
 [MissionManager] (서버) ───► RPC_ReportMissionAction ───► [MissionEvaluator] (조건 검증)
        │
    Target RPC (비밀 분배)
        ▼
 [PlayerMissionHandler] (개인 수신) ──► [MissionViewModel] ──► [MissionUIView] (UI 노출)
```

---

## 2. 미션 데이터 에셋 설정 (MissionCombinationSO)

미션의 룰을 정의하는 핵심 데이터 에셋입니다.

### 2.1. 에셋 생성
1. **Project** 창의 빈 공간에서 우클릭합니다.
2. `Create` -> `GW_Devpirot` -> `Mission` -> `CombinationData`를 선택합니다.
3. 생성된 에셋의 이름을 스테이지에 맞게 변경합니다. (예: `Stage1_MissionPool`)

### 2.2. 필드 사양
* **Valid Combinations (List)**: 게임에서 실제로 발생할 수 있는 `[장소 + 대상 + 행동]`의 유효한 조합을 등록합니다.
  * *예: Place(OnObject) + Target(Object) + Behavior(Kick) -> 특정 오브젝트 위에서 대상을 발차기.*
* **Target Object Tags (List)**: 미션의 대상(`Target`)이 `Object`일 때, 씬 내에서 무작위로 선택할 수 있는 오브젝트들의 태그 목록입니다. (기본값: `Interactable`, `Prop`)
* **Possible Time Constraints (Array)**: 시간 제약 조건(`AfterTime`)이 선택될 때 무작위로 결정될 초 단위 시간 목록입니다. (예: `20, 30, 40, 50`)

---

## 3. 씬 컴포넌트 및 의존성 설정

### 3.1. MissionManager (핵심 엔진)
* **Combination Data**: 위에서 생성한 `MissionCombinationSO` 에셋을 할당합니다.
* **Stage Manager**: 구역 이동을 관리하는 씬 내 `StageManager`를 연결합니다.
* **동작 방식**: 
  * `GameManager`에 의해 게임이 시작되면 자동으로 미션을 생성 및 분배합니다.
  * 플레이어들의 액션(점프, 발차기 등)을 서버 권위로 판정합니다.

### 3.2. StageManager (구역 및 게이트)
* **Gates (Array)**: 각 구역의 통로를 막고 있는 게이트 오브젝트들을 순서대로 배열에 등록합니다.
* **동작 방식**: 미션 조건이 완수되면 해당 단계의 게이트를 비활성화(`SetActive(false)`)하고, 다음 미션 생성을 준비합니다.

### 3.3. InGameUIView (UI 라우터)
* **Mission UI**: `MissionUIView` 컴포넌트가 붙은 객체를 할당합니다.
* **동작 방식**: 로컬 플레이어가 스폰되면 자동으로 해당 플레이어의 미션 핸들러와 바인딩하여 공개된 정보를 화면에 출력합니다.

---

## 4. 미션 구성 요소 세부 명세

### 4.1. 장소 (MissionPlace)
* **`Anywhere`**: 장소 제약 없음.
* **`OnObject`**: {특정 오브젝트} 위에서 행동해야 함.
* **`Gathered`**: 모든 플레이어가 일정 거리(3m) 내에 모여있어야 함.

### 4.2. 대상 (MissionTarget)
* **`Anyone`**: 대상 제약 없음 (아무 플레이어나 대상이 됨).
* **`Object`**: 씬 내 무작위 오브젝트(`NetworkObject` 필수)가 대상이 됨.
* **`Player`**: 무작위 플레이어 한 명이 대상이 됨.

### 4.3. 행동 (MissionBehavior)
* **`Kick`**: 대상을 발차기하여 적중시켜야 함.
* **`Jump`**: (장소 조건을 만족한 상태에서) 점프해야 함.
* **`Put`**: 물건을 들고 있다가 내려놓아야 함. (잡기 상태는 인정 안됨)
* **`Gaze`**: 대상을 3초 동안 시야 정중앙에 두어야 함.

### 4.4. 제약 조건 (MissionConstraint)
* **`AfterTime`**: 미션 시작 후 {n}초가 지난 후에만 성공 인정.
* **`ExceptPlayer`**: 특정 플레이어가 행동의 주체인 경우 성공으로 인정하지 않음.

---

## 5. 기술 구현 상세 및 API

### 5.1. MissionActionData (DTO)
플레이어의 행동 정보를 담아 네트워크로 보고하는 데이터 규격입니다.
```csharp
public struct MissionActionData : INetworkStruct
{
    public EMissionBehavior Behavior; // 수행한 행동 (Kick, Jump, PickUp 등)
    public EMissionPlace Place;       // 수행한 장소
    public EMissionTarget Target;     // 상호작용 대상 (Object, Player 등)
    public int ActorPlayerId;         // 수행한 플레이어 ID
}
```

### 5.2. 행동 보고 추가 방법
플레이어 컨트롤러나 상호작용 로직에서 새로운 행동을 미션 시스템에 알리려면 `MissionManager`를 주입받아 다음과 같이 호출합니다.

```csharp
// 예시: 물건을 특정 위치에 놓았을 때의 보고
if (Object.HasInputAuthority && m_missionManager != null)
{
    m_missionManager.RPC_ReportMissionAction(new MissionActionData
    {
        Behavior = EMissionBehavior.Put,
        ActorPlayerId = Object.InputAuthority.RawEncoded,
        Target = EMissionTarget.Object,
        Place = currentAreaID // 현재 위치 정보
    });
}
```

### 5.3. VContainer 의존성 주입 (DI)
미션 시스템을 참조하려는 스크립트는 `Construct` 메서드를 통해 `MissionManager` 인스턴스를 주입받아야 합니다.
```csharp
private MissionManager m_missionManager;

[Inject]
public void Construct(MissionManager missionManager)
{
    m_missionManager = missionManager;
}
```

---

## 6. 확장 및 주의 사항

* **새로운 행동 추가**: `EMissionBehavior` 열거형에 값을 추가하고, `MissionEvaluator` 클래스에서 해당 행동에 대한 특수 판정 로직(예: 거리 체크, IK 각도 연산 등)을 구현합니다.
* **네트워크 비용 최적화**: 모든 사소한 행동(단순 미세 이동 등)을 실시간 RPC로 보고하면 패킷 부하가 심각해질 수 있습니다. 반드시 의미 있는 단발성 액션(키 입력 완료, 물리 충돌 발생, 트리거 진입 시점) 시에만 보고하도록 구현해야 합니다.
* **메쉬 및 컴포넌트 정합성**: 미션의 대상이 될 오브젝트는 씬 탐색을 위해 반드시 **`NetworkObject`**가 부착되어 있어야 하며, 적절한 태그 지정이 선행되어야 합니다.
