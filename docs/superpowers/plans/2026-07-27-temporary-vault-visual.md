# Temporary Vault Visual Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 기존 금고 로직과 위치를 보존하면서 프리미티브 기반 금고 외형, 내부 받침대와 문 개방 트윈을 GameScene에 구성한다.

**Architecture:** `VaultController`는 기존 `GameManager.ObjectivePhase`를 계속 권위 상태로 사용하고, 선택적으로 연결된 `DoorTweenController`에 표시 상태만 전달한다. 금고 본체·장식·받침대는 `Vault/VisualRoot` 아래의 씬 오브젝트로 한정하며, 네트워크 상태나 별도 RPC를 추가하지 않는다.

**Tech Stack:** Unity 6000.3.19f1, Photon Fusion, DOTween, Unity MCP, Git linked worktree

---

## 파일 구조

- Modify: `Assets/_Game/Scripts/08_Props/VaultController.cs`
  - 기존 금고 상태를 문 트윈에 전달한다.
- Create: `Assets/_Game/Materials/Props/TemporaryVaultBody.mat`
  - 어두운 금속 본체 재질이다.
- Create: `Assets/_Game/Materials/Props/TemporaryVaultTrim.mat`
  - 문틀·손잡이·잠금봉용 밝은 금속 재질이다.
- Create: `Assets/_Game/Materials/Props/TemporaryVaultLocked.mat`
  - 키패드 잠금 표시용 붉은 재질이다.
- Modify: `Assets/_Game/Scenes/GameScene.unity`
  - 금고 본체, 문틀, 문 장식, 내부 받침대와 직렬화 참조를 구성한다.

### Task 1: 기존 금고 상태와 문 트윈 연결

**Files:**
- Modify: `Assets/_Game/Scripts/08_Props/VaultController.cs`

- [ ] **Step 1: 선택적 문 트윈 참조 추가**

`m_animator` 아래에 다음 필드를 추가한다.

```csharp
[SerializeField] private DoorTweenController m_doorTween;
```

- [ ] **Step 2: 현재 상태 적용 API에 즉시 적용 인자 추가**

`OpenVisuals`를 다음 계약으로 변경한다. 인자 없는 기존 호출과 테스트 호환성을 유지한다.

```csharp
public void OpenVisuals(bool immediate = false)
{
    ResolveReferences();
    if (!ValidateDoorCollider())
    {
        return;
    }

    bool isOpen = IsOpen;
    m_doorCollider.enabled = !isOpen;

    if (m_animator != null)
    {
        m_animator.SetBool("Open", isOpen);
    }

    if (m_doorTween != null)
    {
        m_doorTween.SetOpen(isOpen, immediate);
    }
}
```

- [ ] **Step 3: 초기 상태는 즉시 적용**

`Spawned()` 마지막 호출만 다음과 같이 변경한다.

```csharp
OpenVisuals(true);
```

`HandleObjectivePhaseChanged`의 기존 `OpenVisuals()` 호출은 유지해 상태 변화 시 0.6초 트윈을 사용한다.

- [ ] **Step 4: 동일 계층의 문 트윈 자동 복구**

`ResolveReferences()` 마지막에 다음 코드를 추가한다.

```csharp
if (m_doorTween == null)
{
    m_doorTween = GetComponentInChildren<DoorTweenController>(true);
}
```

- [ ] **Step 5: Unity 컴파일 오류 확인**

전용 Editor `game-clear-audit-fix@881b427e726ec35c`의 `mcpforunity://editor/state`에서 `ready_for_tools=true`, `is_compiling=false`를 확인한 뒤 Console Error를 조회한다.

Expected: `VaultController.cs` 관련 C# 컴파일 오류 0건.

- [ ] **Step 6: 허용 파일만 커밋**

```bash
git add Assets/_Game/Scripts/08_Props/VaultController.cs
git commit -m "기능: 금고 문 개방 트윈 연결"
```

### Task 2: 임시 금고 재질 생성

**Files:**
- Create: `Assets/_Game/Materials/Props/TemporaryVaultBody.mat`
- Create: `Assets/_Game/Materials/Props/TemporaryVaultTrim.mat`
- Create: `Assets/_Game/Materials/Props/TemporaryVaultLocked.mat`

- [ ] **Step 1: 프로젝트 소유 재질 폴더 확인**

`Assets/_Game/Materials/Props`가 없으면 Unity MCP `manage_asset(action="create_folder")`로 생성한다.

- [ ] **Step 2: URP Lit 임시 재질 생성**

Unity MCP `manage_material`로 다음 재질을 생성한다.

```text
TemporaryVaultBody:   Base Color (0.07, 0.10, 0.14, 1), Metallic 0.75, Smoothness 0.35
TemporaryVaultTrim:   Base Color (0.42, 0.50, 0.58, 1), Metallic 0.90, Smoothness 0.55
TemporaryVaultLocked: Base Color (0.65, 0.04, 0.05, 1), Metallic 0.25, Smoothness 0.40
```

Shader는 프로젝트에 설치된 실제 URP Lit 셰이더를 Unity MCP 자산 검색으로 확인한 뒤 사용한다.

- [ ] **Step 3: 생성 결과 확인**

세 재질의 경로, 셰이더와 색상·Metallic·Smoothness 값을 `manage_material(action="get_material_info")`로 읽는다.

Expected: 세 재질이 `Assets/_Game/Materials/Props`에 존재하고 지정 값이 직렬화된다.

### Task 3: GameScene 금고 외형과 금고방 배치

**Files:**
- Modify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: 대상 씬과 기존 계약 재확인**

Unity MCP에서 다음 항목을 읽는다.

```text
Scene: Assets/_Game/Scenes/GameScene.unity
Vault path: RoundObjectives/Vault
Vault world position: (-29.8, 0, -5.3)
Vault children: Door, HighValueLoot
HighValueLoot count: 3
GameManager.m_standardDoors count: 7
```

값이 다르면 씬을 수정하지 않고 메인 에이전트에 보고한다.

- [ ] **Step 2: VisualRoot와 금고 본체 생성**

Unity MCP `batch_execute`로 `RoundObjectives/Vault/VisualRoot`와 다음 Cube 자식을 생성한다. 모든 좌표는 Vault 기준 로컬 좌표다.

```text
BackWall:  position (0, 1.5, -1.6), scale (4.4, 3.0, 0.30), Body
LeftWall:  position (-2.05, 1.5, 0), scale (0.30, 3.0, 3.5), Body
RightWall: position (2.05, 1.5, 0), scale (0.30, 3.0, 3.5), Body
Ceiling:   position (0, 2.90, 0), scale (4.4, 0.25, 3.5), Body
FloorBase: position (0, 0.10, 0), scale (4.4, 0.20, 3.5), Body
```

금고 Trigger가 이미 출입 판정을 담당하므로 위 장식 오브젝트에는 새 Trigger를 추가하지 않는다.

- [ ] **Step 3: 문틀과 기존 문 보강**

기존 `Vault/Door`의 이름과 Collider 참조를 유지하고 Body 재질을 적용한다. `VisualRoot` 아래에 다음 Trim Cube를 추가한다.

```text
FrameLeft:   position (-1.65, 1.45, 1.62), scale (0.30, 3.0, 0.35)
FrameRight:  position (1.65, 1.45, 1.62), scale (0.30, 3.0, 0.35)
FrameTop:    position (0, 2.80, 1.62), scale (3.6, 0.30, 0.35)
Threshold:   position (0, 0.15, 1.62), scale (3.6, 0.30, 0.35)
```

- [ ] **Step 4: 손잡이·잠금봉·키패드 생성**

장식은 기존 `Door`의 자식으로 생성해 문과 함께 이동시킨다.

```text
HandleHub: Cylinder, local position (0, 0, -0.65), local rotation (90, 0, 0), scale (0.28, 0.12, 0.28), Trim
LockBarHorizontal: Cube, local position (0, 0, -0.65), scale (0.75, 0.08, 0.08), Trim
LockBarVertical: Cube, local position (0, 0, -0.65), scale (0.08, 0.75, 0.08), Trim
KeypadBody: Cube, local position (0.38, 0, -0.65), scale (0.16, 0.28, 0.08), Trim
LockedLamp: Cube, local position (0.38, 0.08, -0.71), scale (0.08, 0.06, 0.03), Locked
```

`Door`의 기존 비균일 스케일 때문에 월드 크기가 과도해지지 않도록 생성 후 실제 bounds를 확인하고, 필요하면 위 수치를 부모 스케일의 역수로 보정한다.

- [ ] **Step 5: 내부 아이템 받침대 생성 및 아이템 정렬**

`VisualRoot` 아래에 Body 재질 Cube 3개를 배치한다.

```text
LootPedestalLeft:   local position (-0.8, 0.25, -0.4), scale (0.60, 0.50, 0.60)
LootPedestalCenter: local position (0, 0.25, -0.4), scale (0.60, 0.50, 0.60)
LootPedestalRight:  local position (0.8, 0.25, -0.4), scale (0.60, 0.50, 0.60)
```

기존 `HighValueLoot_1~3`의 X/Z 좌표는 유지하고 로컬 Y를 `0.75`로 올려 받침대 위에 놓는다.

- [ ] **Step 6: 문 트윈과 VaultController 연결**

`Vault`에 `DoorTweenController`를 추가하고 다음 값을 직렬화한다.

```text
m_doorType: Single
m_singleDoorDirection: Left
m_leftDoor: RoundObjectives/Vault/Door
m_openDistance: 3.2
m_duration: 0.6
m_ease: OutCubic
m_startOpen: false
```

`VaultController.m_doorTween`에 같은 컴포넌트를 연결하고 기존 `m_gameManager`, `m_doorCollider`, `m_animator` 값을 보존한다.

- [ ] **Step 7: 씬 저장 및 정적 상태 확인**

Unity MCP로 씬을 저장한 뒤 다음을 읽어 확인한다.

```text
Vault root world position unchanged
Vault NetworkObject and trigger unchanged
VaultController references valid
DoorTweenController left door reference valid
HighValueLoot count = 3
GameManager.m_standardDoors count = 7
VisualRoot body/frame/decor/pedestal children present
```

- [ ] **Step 8: Unity 컴파일 오류 확인**

Editor가 idle이고 `is_compiling=false`가 된 뒤 Console Error를 조회한다.

Expected: C# 컴파일 오류 0건.

- [ ] **Step 9: 허용 파일과 재질만 커밋**

```bash
git add \
  Assets/_Game/Scenes/GameScene.unity \
  Assets/_Game/Materials/Props/TemporaryVaultBody.mat \
  Assets/_Game/Materials/Props/TemporaryVaultBody.mat.meta \
  Assets/_Game/Materials/Props/TemporaryVaultTrim.mat \
  Assets/_Game/Materials/Props/TemporaryVaultTrim.mat.meta \
  Assets/_Game/Materials/Props/TemporaryVaultLocked.mat \
  Assets/_Game/Materials/Props/TemporaryVaultLocked.mat.meta
git commit -m "기능: 임시 금고 외형과 금고방 구성"
```

### Task 4: 독립 정적 리뷰와 인계

**Files:**
- Review: `Assets/_Game/Scripts/08_Props/VaultController.cs`
- Review: `Assets/_Game/Scenes/GameScene.unity`
- Review: `Assets/_Game/Materials/Props/TemporaryVault*.mat`

- [ ] **Step 1: 메인 에이전트 요구사항 리뷰**

메인 에이전트가 구현 에이전트의 diff를 검토해 다음을 대조한다.

```text
기존 금고 열쇠 판정과 네트워크 권위 로직 유지
금고 외형이 Vault 계층에만 추가
문 장식이 Door 자식으로 함께 이동
late join은 Spawned에서 즉시 상태 적용
m_standardDoors 7개 유지
관련 없는 사용자 변경 미포함
```

- [ ] **Step 2: 중요 지적은 동일 구현 에이전트에 반환**

계약 위반이나 직렬화 누락이 있으면 같은 안티그래비티 CLI 대화에서 수정하고, 메인 에이전트가 재리뷰한다.

- [ ] **Step 3: 검증 경계 기록**

```text
compile_errors: 0 또는 실제 오류
EditMode: not_run
PlayMode: not_run
multiplayer_runtime: not_run
visual_runtime: not_run
player_build: not_run
```

사용자가 요청하지 않은 검증을 통과로 표현하지 않는다.
