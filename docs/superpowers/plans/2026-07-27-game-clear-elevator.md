# Game Clear Elevator Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 연구소 열쇠 9종을 실제 맵에서 획득해 금고를 열고, 탈출용 엘리베이터 문 개방과 전원 탑승으로 라운드를 클리어할 수 있게 한다.

**Architecture:** 권위 있는 상태 전환은 기존 `GameManager`, `VaultController`, `EscapeZone`에 유지한다. 새 `EscapeElevatorDoorController`는 복제된 `ObjectivePhase`를 관찰해 기존 `DoorTweenController`에 문 표시 상태만 전달하며, 열쇠 9종은 `GameScene`에 고정 네트워크 픽업으로 배치한다.

**Tech Stack:** Unity 6000.3.19f1, C# 9, Photon Fusion 2, DOTween, NUnit, Unity Test Framework

## Global Constraints

- 작업 루트는 `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/game-clear-audit-fix`다.
- 제품 및 테스트 구현은 Antigravity Gemini 3.6 Flash 에이전트가 수행한다.
- 메인 에이전트는 구현 후 diff와 씬 직렬화를 독립 검토한다.
- TDD 순서는 RED 확인 후 GREEN 구현이다.
- `GameManager`의 권위 상태와 기존 일반문 7개 배열을 변경하지 않는다.
- `VaultController`와 `EscapeZone`의 책임을 확장하지 않는다.
- Unity 씬 변경은 대상 워크트리 전용 Editor·MCP exact match 이후 수행한다.
- 관련 없는 파일과 기존 사용자 변경은 수정·스테이징하지 않는다.

---

### Task 1: 엘리베이터 문 상태 프레젠테이션

**Files:**
- Create: `Assets/_Game/Scripts/08_Props/EscapeElevatorDoorController.cs`
- Create: `Assets/_Game/Scripts/08_Props/EscapeElevatorDoorController.cs.meta`
- Test: `Assets/_Game/Tests/EditMode/EscapeElevatorDoorControllerTests.cs`
- Test: `Assets/_Game/Tests/EditMode/EscapeElevatorDoorControllerTests.cs.meta`

**Interfaces:**
- Consumes: `GameManager.ObjectivePhase`, `GameManager.OnObjectivePhaseChanged`, `DoorTweenController.SetOpen(bool, bool)`
- Produces: `EscapeElevatorDoorController.IsOpen`, `RefreshFromCurrentPhase(bool immediate)`

- [ ] **Step 1: RED 테스트 작성**

`Locked`에서는 닫힘, `VaultOpened`에서는 열림, `Cleared/Arrested`에서는 마지막 상태 유지, 중복 이벤트에서는 상태가 변하지 않는 계약을 작성한다.

- [ ] **Step 2: RED 실행**

대상 Unity MCP의 EditMode 테스트로 `GW_Devpirot.Tests.EscapeElevatorDoorControllerTests`를 실행한다.

Expected: `EscapeElevatorDoorController` 타입 부재로 실패.

- [ ] **Step 3: 최소 구현**

```csharp
public sealed class EscapeElevatorDoorController : MonoBehaviour
{
    [SerializeField] private GameManager m_gameManager;
    [SerializeField] private DoorTweenController m_door;

    public bool IsOpen => m_door != null && m_door.IsOpen;

    private void OnEnable()
    {
        ResolveReferences();
        if (m_gameManager != null)
        {
            m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
            m_gameManager.OnObjectivePhaseChanged += HandleObjectivePhaseChanged;
        }
        RefreshFromCurrentPhase(true);
    }

    private void OnDisable()
    {
        if (m_gameManager != null)
        {
            m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
        }
    }

    public void RefreshFromCurrentPhase(bool immediate)
    {
        if (m_gameManager == null || m_door == null) return;
        if (m_gameManager.ObjectivePhase == RoundObjectivePhase.Locked)
            m_door.SetOpen(false, immediate);
        else if (m_gameManager.ObjectivePhase == RoundObjectivePhase.VaultOpened)
            m_door.SetOpen(true, immediate);
    }

    private void HandleObjectivePhaseChanged(RoundObjectivePhase phase)
        => RefreshFromCurrentPhase(false);
}
```

구현에는 누락 참조 오류 1회 보고와 같은 오브젝트/씬 폴백 해석을 포함하되 새 RPC를 추가하지 않는다.

- [ ] **Step 4: GREEN 실행**

Expected: 대상 fixture 전체 통과, 실패 0.

- [ ] **Step 5: 커밋**

```bash
git add Assets/_Game/Scripts/08_Props/EscapeElevatorDoorController.cs* \
  Assets/_Game/Tests/EditMode/EscapeElevatorDoorControllerTests.cs*
git commit -m "기능: 금고 상태 기반 탈출 엘리베이터 문 제어"
```

---

### Task 2: GameScene 열쇠 및 엘리베이터 직렬화

**Files:**
- Modify: `Assets/_Game/Scenes/GameScene.unity`
- Test: `Assets/_Game/Tests/EditMode/GameSceneGameClearContractTests.cs`
- Test: `Assets/_Game/Tests/EditMode/GameSceneGameClearContractTests.cs.meta`

**Interfaces:**
- Consumes: 연구소 열쇠 9종 프리팹, `EscapeElevatorDoorController`, 기존 엘리베이터 좌·우 문
- Produces: 구역별 열쇠 3개와 엘리베이터 문 직렬화 계약

- [ ] **Step 1: RED 씬 계약 테스트 작성**

다음을 엄격히 검증한다.

```text
LabCardKeyRed/Blue/Yellow 각 1개
LabFloppyRed/Blue/Yellow 각 1개
LabSmallKeyRed/Blue/Yellow 각 1개
LeftPurpleKeys, TopRedKeys, CenterGreenKeys 각 3개
EscapeElevatorDoorController 정확히 1개
DoorTweenController 양문 참조가 Elevator_Door_L (1), Elevator_Door_R (1)
GameManager m_standardDoors 배열은 기존 7개 유지
EscapeZone은 정확히 1개이며 엘리베이터 내부 위치 유지
```

- [ ] **Step 2: RED 실행**

Expected: 열쇠 0개 및 엘리베이터 제어 컴포넌트 0개로 실패.

- [ ] **Step 3: 대상 Unity Editor·MCP 확정**

`custom-tools → instances → set_active_instance → project/info → editor/state` 순서로 대상 물리 루트와 `ready_for_tools=true`를 확인한다. 다른 프로젝트라면 씬을 수정하지 않는다.

- [ ] **Step 4: 열쇠 9종 배치**

기존 고정 아이템 루트 아래에 구역별 자식 루트를 만들고 각 구역에 3개씩 배치한다.

```text
LeftPurpleKeys: CardRed, FloppyBlue, SmallKeyYellow
TopRedKeys: CardBlue, FloppyYellow, SmallKeyRed
CenterGreenKeys: CardYellow, FloppyRed, SmallKeyBlue
```

각 인스턴스는 바닥·벽과 겹치지 않는 구역 내부 좌표에 배치하고 원본 프리팹 연결을 유지한다.

- [ ] **Step 5: 엘리베이터 문 연결**

엘리베이터 양문의 공통 부모 또는 전용 자식에 `DoorTweenController`를 추가해 Double, 거리 3m, 0.6초, 시작 닫힘으로 설정한다. `EscapeElevatorDoorController`에 `GameManager`와 문 컨트롤러를 연결한다. 기존 일반문 배열은 수정하지 않는다.

- [ ] **Step 6: 씬 저장 및 GREEN 실행**

Expected: 씬 계약 fixture 전체 통과, 실패 0.

- [ ] **Step 7: 커밋**

```bash
git add Assets/_Game/Scenes/GameScene.unity \
  Assets/_Game/Tests/EditMode/GameSceneGameClearContractTests.cs*
git commit -m "기능: 게임 클리어 열쇠와 탈출 엘리베이터 배치"
```

---

### Task 3: 클리어 경로 회귀 검증

**Files:**
- Test: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`
- Read: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Read: `Assets/_Game/Scripts/08_Props/VaultController.cs`
- Read: `Assets/_Game/Scripts/08_Props/EscapeZone.cs`

**Interfaces:**
- Consumes: Task 1 문 상태와 Task 2 씬 배치
- Produces: 정답 열쇠부터 성공 결과까지의 검증 증거

- [ ] **Step 1: 기존 통합 테스트로 부족한 경로만 RED 추가**

정답 연구소 열쇠가 금고를 열고, 문 상태가 열리며, 활성 플레이어 전원 탑승이 `Cleared → Ending`을 만드는 단일 통합 경로를 추가한다.

- [ ] **Step 2: 대상 테스트 실행**

```text
GW_Devpirot.Tests.EscapeElevatorDoorControllerTests
GW_Devpirot.Tests.GameSceneGameClearContractTests
GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests
GW_Devpirot.Tests.RoundObjectivePlayModeTests
GW_Devpirot.Tests.LabItemRuntimePlayModeTests
```

Expected: 전체 통과, 실패 0.

- [ ] **Step 3: 컴파일 및 Console 확인**

대상 Editor 컴파일 종료 후 Console Error 0건을 확인한다.

- [ ] **Step 4: 실제 2인 스모크**

가능한 환경이면 Host/Client에서 정답 열쇠 → 금고 → 양쪽 문 개방 → 전원 탑승 → 성공 결과를 확인한다. MCP·외부 네트워크가 막히면 실행하지 않은 범위를 명시한다.

- [ ] **Step 5: 최종 상태 확인**

```bash
git status --short --branch
git diff --check
git log --oneline -5
```

관련 없는 변경이 없어야 한다.
