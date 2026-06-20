# 미션 판정 시스템 (Mission Evaluation System)

본 문서는 플레이어의 행동을 탐지하고 현재 활성화된 미션 조건과 비교하여 승패를 판정하는 시스템의 구조와 사용법을 설명합니다.

## 1. 시스템 아키텍처
미션 시스템은 **생성(Generation) -> 분배(Distribution) -> 실행(Action) -> 판정(Evaluation)**의 4단계 라이프사이클을 가집니다.

- **MissionGenerator (Pure C#)**: 미션 조합(장소, 대상, 행동)을 무작위로 생성합니다.
- **MissionManager (NetworkBehaviour)**: 서버에서 미션을 관리하고 클라이언트로 분배하며, 행동 보고를 수신합니다.
- **MissionEvaluator (Pure C#)**: 보고된 행동 데이터가 미션 조건과 일치하는지 검사하는 핵심 로직 클래스입니다.
- **MissionActionData (NetworkStruct)**: 플레이어의 행동 정보를 담아 네트워크로 전송하는 데이터 규격입니다.

## 2. 주요 구성 요소

### 2.1. MissionActionData (DTO)
```csharp
public struct MissionActionData : INetworkStruct
{
    public EMissionBehavior Behavior; // 수행한 행동 (Kick, Jump, PickUp 등)
    public EMissionPlace Place;       // 수행한 장소
    public EMissionTarget Target;     // 상호작용 대상 (Object, Player 등)
    public int ActorPlayerId;         // 수행한 플레이어 ID
}
```

### 2.2. MissionEvaluator (Logic)
서버에서만 실행되며, `activePieces` 리스트를 순회하며 보고된 `action`이 모든 필수 조건을 만족하는지 Boolean 결과를 반환합니다.

### 2.3. MissionManager (Controller)
서버 권한 객체로, 다음과 같은 핵심 RPC를 제공합니다.
- `RPC_ReportMissionAction`: 클라이언트가 자신의 행동을 보고할 때 호출합니다.

## 3. 사용 방법

### 3.1. 새로운 행동 보고 추가하기
플레이어 컨트롤러나 상호작용 로직에서 새로운 행동을 미션 시스템에 알리려면 `MissionManager`를 주입받아 다음과 같이 호출합니다.

```csharp
// 예: 물건을 특정 위치에 놓았을 때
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

### 3.2. 의존성 주입 (VContainer)
미션 시스템을 사용하려는 클래스는 `Construct` 메서드를 통해 `MissionManager`를 주입받아야 합니다.
```csharp
[Inject]
public void Construct(MissionManager missionManager)
{
    m_missionManager = missionManager;
}
```

## 4. 확장 가이드
- **새로운 행동 추가**: `EMissionBehavior` 열거형에 값을 추가하고, `MissionEvaluator`에서 해당 행동에 대한 특수 판정 로직(예: 거리 체크 등)을 구현합니다.
- **제약 조건(Constraint) 판정**: 현재는 장소/대상/행동만 체크하지만, `MissionEvaluator`에 `EMissionConstraint`(시간 제한, 특정 인원 제외 등) 판정 로직을 추가할 수 있습니다.

## 5. 주의 사항
- **서버 권위**: 모든 판정은 서버(`StateAuthority`)에서 이루어집니다. 클라이언트는 보고만 수행하며, 실제 성공 여부는 서버의 로그를 통해 확인해야 합니다.
- **네트워크 비용**: 모든 사소한 행동(단순 이동 등)을 보고하면 트래픽이 과도해질 수 있으므로, 의미 있는 액션(키 입력, 물리 충돌 등) 시에만 보고하도록 설계하십시오.
