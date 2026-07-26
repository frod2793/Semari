# Standard Door Proximity Opening Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 서버가 `GameManager` Inspector에서 조절 가능한 기본 `3m` 거리로 활성 플레이어와 일반문 7개의 근접 여부를 판정하고, 문별 열림 상태를 모든 클라이언트와 late join 클라이언트에 동기화한다.

**Architecture:** 엔진 비의존 `StandardDoorProximityRules`가 거리 경계·32비트 상태 계산·네트워크 쓰기 필요 여부를 담당하고, `GameManager`가 Fusion 서버 권위 어댑터 및 씬 참조 소유자가 된다. `DoorTweenController`는 초기 닫힘 월드 중심을 한 번 캐시하고 기존 DOTween 연출을 유지하며, `GameScene`은 `GameManager`에 일반문 7개만 명시적으로 연결한다.

**Tech Stack:** Unity `6000.3.19f1`, C#/.NET, Photon Fusion `NetworkBehaviour`/`Networked`/`OnChangedRender`, DOTween, NUnit EditMode tests, Unity MCP, Git linked worktree

---

## 0. 고정 범위와 사전 사실

### 변경 파일 지도

- Create: `Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs`
  - Unity 엔진에 의존하지 않는 거리 경계, 32개 용량, 비트 계산 및 쓰기 필요 여부 정책.
- Create: `Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs.meta`
- Modify: `Assets/_Game/Scripts/08_Props/DoorTweenController.cs`
  - 단일문/양문의 초기 닫힘 월드 중심 캐시와 조회 API.
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
  - Inspector 설정, 서버 판정, Fusion 비트마스크 동기화, Spawned/OnChangedRender 적용.
- Modify through Unity Editor/MCP only: `Assets/_Game/Scenes/GameScene.unity`
  - 기본 거리 `3`, 일반문 7개 참조.
- Create: `Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs`
- Create: `Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs`
- Create: `Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/GameManagerStandardDoorTests.cs`
- Create: `Assets/_Game/Tests/EditMode/GameManagerStandardDoorTests.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/GameSceneStandardDoorContractTests.cs`
- Create: `Assets/_Game/Tests/EditMode/GameSceneStandardDoorContractTests.cs.meta`

기존 런타임 어셈블리는 `GW_Devpirot.Main`, 테스트 어셈블리는
`GW_Devpirot.EditMode.Tests`이며 테스트 루트 네임스페이스는 `GW_Devpirot.Tests`다.
새 asmdef 또는 asmdef 참조 변경은 필요하지 않다.

### 실제 씬 직렬화 계약

`Assets/_Game/Scenes/GameScene.unity`에서 확인한 기존 컴포넌트 fileID는 다음과 같다.
배열 순서는 아래 순서를 그대로 사용하며 네트워크 비트 인덱스와 일치시킨다.

| 비트 | 타입 | 컴포넌트 fileID | 문 구성 |
|---:|---|---:|---|
| - | `GameManager` | `328666925` | `[-GameManager-]` |
| 0 | `DoorTweenController` | `64560826` | Single |
| 1 | `DoorTweenController` | `349714532` | Single |
| 2 | `DoorTweenController` | `387995571` | Double |
| 3 | `DoorTweenController` | `717457138` | Double |
| 4 | `DoorTweenController` | `786942812` | Double |
| 5 | `DoorTweenController` | `1003791507` | Double |
| 6 | `DoorTweenController` | `1879261905` | Double |

금고 `VaultController`, 엘리베이터 관련 객체, 다른 Collider/NetworkObject는 배열에 넣지 않는다.
기존 문의 `m_openDistance: 3`, `m_duration: 0.6`, `m_ease: 9`,
`m_startOpen: 0`, 좌우 패널 참조와 이동 방향은 변경하지 않는다.

### 구현 가정과 비목표

- 감지 경계는 `squaredDistance <= openDistance * openDistance`다. 정확히 `3m`는 열린다.
- 활성 플레이어 중 유효한 PlayerObject 한 명이라도 범위 안이면 해당 문이 열린다.
- 활성 플레이어가 없거나 모든 PlayerObject가 누락되거나 모두 범위 밖이면 닫힌다.
- 문 목록은 공통 거리 하나를 사용하고 최대 32개다. 32개는 허용하며 33개는 전체 계산을 거부한다.
- 배열의 null 문은 해당 비트를 닫힌 상태로 두며 다른 유효 문의 판정을 막지 않는다.
- null 배열, 33개 이상, null 항목, 중심 초기화 실패 로그는 매 틱 반복하지 않는다.
- 태그, 레이어, Trigger, 문별 NetworkObject, 문별 거리, 잠금/열쇠 기능은 추가하지 않는다.
- `VaultController`, 엘리베이터 코드, `Assets/ThirdParty`, `Packages`, 프리팹은 수정하지 않는다.
- VContainer 등록, 비동기 API, 렌더링 설정은 이 기능에 필요하지 않으므로 변경하지 않는다.
- 모든 새 타입과 메서드는 `m_` private 필드, 한글 로그, 작성자 `윤승종`,
  `xml_documentation_policy=all_methods`를 따른다.
- 고빈도 경로에서 LINQ, 매 틱 배열/리스트 생성, 매 틱 문자열 로그를 만들지 않는다.

## Task 1: linked worktree Unity Editor·MCP 안전 게이트

**Files:**
- Read: `.agents/AGENTS.md` from the original checkout
- Read: `ProjectSettings/ProjectVersion.txt`
- Modify: none

- [ ] **Step 1: 실행 루트를 물리 경로로 확정한다**

Run:

```bash
pwd -P
git rev-parse --show-toplevel
git rev-parse --git-dir
git rev-parse --git-common-dir
git rev-parse --show-superproject-working-tree
sed -n '1,20p' ProjectSettings/ProjectVersion.txt
```

Expected:

```text
physical project root:
/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/standard-door-proximity
execution_root_type: linked_worktree
Unity version: 6000.3.19f1
```

- [ ] **Step 2: 대상 물리 경로와 버전의 전용 Unity Editor를 준비한다**

Unity `6000.3.19f1` Editor를 다음 물리 `projectPath`로 하나만 실행한다.

```text
/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/standard-door-proximity
```

다른 checkout 또는 다른 worktree를 연 Editor는 재사용하지 않는다. 정상 endpoint를 우선
사용하며 실제 bind/병렬 port 충돌이 확인되지 않으면 port 기록은 `not_changed`다.

- [ ] **Step 3: MCP identity를 규정 순서로 고정한다**

MCP에서 아래 순서를 정확히 수행한다.

```text
1. read mcpforunity://custom-tools
2. read mcpforunity://instances
3. projectRoot가 대상 물리 경로와 exact match인 후보 하나 선택
4. set_active_instance(exact Name@hash)
5. read project/info
6. read editor/state
7. ready_for_tools == true 확인
```

Expected:

```text
projectRoot exact match: true
ready_for_tools: true
endpoint/port change reason: not_changed 또는 실제 충돌 근거와 임시 loopback port 기록
```

exact 후보가 없거나 여러 개이거나 `ready_for_tools=false`이면 구현을 중단한다. 다른
Editor, 메인 checkout, 목록의 첫 인스턴스, batchmode로 우회하지 않는다. 이후 모든 Unity
MCP 도구 호출에는 지원되는 경우 확정한 `unity_instance=Name@hash`를 명시한다.

- [ ] **Step 4: 시작 상태를 기록한다**

Run:

```bash
git status --short
git log -1 --oneline
```

Expected: 승인 설계 문서 외 추가 변경이 없으며 구현 대상 파일은 아직 수정되지 않았다.
사용자의 기존 변경이 있으면 정확히 기록하고 이후 모든 커밋에서 제외한다.

## Task 2: 순수 근접·비트마스크 정책

**Files:**
- Create: `Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs`
- Create: `Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs`
- Create: `Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs.meta`

- [ ] **Step 1: 정확한 거리·플레이어·비트·용량 경계의 실패 테스트를 작성한다**

테스트 클래스와 테스트 이름은 다음과 같이 고정한다.

```csharp
using System.Collections.Generic;
using GW_Devpirot.Props;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    public sealed class StandardDoorProximityRulesTests
    {
        [Test]
        public void TryCalculateOpenMask_PlayerExactlyThreeMetersAway_OpensDoor()
        {
            float?[] nearestSquaredDistances = { 9f };

            bool result = StandardDoorProximityRules.TryCalculateOpenMask(
                nearestSquaredDistances, 3f, out uint mask, out string error);

            Assert.IsTrue(result, error);
            Assert.AreEqual(1u, mask);
        }

        [Test]
        public void TryCalculateOpenMask_OnePlayerInRange_OpensDoor()
        {
            float?[] nearestSquaredDistances = { 2f * 2f };

            bool result = StandardDoorProximityRules.TryCalculateOpenMask(
                nearestSquaredDistances, 3f, out uint mask, out string error);

            Assert.IsTrue(result, error);
            Assert.AreEqual(1u, mask);
        }

        [Test]
        public void TryCalculateOpenMask_AllPlayersOutOfRange_ClosesDoor()
        {
            float?[] nearestSquaredDistances = { 3.01f * 3.01f };

            bool result = StandardDoorProximityRules.TryCalculateOpenMask(
                nearestSquaredDistances, 3f, out uint mask, out string error);

            Assert.IsTrue(result, error);
            Assert.AreEqual(0u, mask);
        }

        [Test]
        public void TryCalculateOpenMask_NoPlayers_ClosesAllDoors()
        {
            float?[] nearestSquaredDistances =
            {
                float.PositiveInfinity,
                float.PositiveInfinity
            };

            bool result = StandardDoorProximityRules.TryCalculateOpenMask(
                nearestSquaredDistances, 3f, out uint mask, out string error);

            Assert.IsTrue(result, error);
            Assert.AreEqual(0u, mask);
        }

        [Test]
        public void TryCalculateOpenMask_IndependentDoors_SetIndependentBits()
        {
            float?[] nearestSquaredDistances = { 1f, 16f, 9f };

            bool result = StandardDoorProximityRules.TryCalculateOpenMask(
                nearestSquaredDistances, 3f, out uint mask, out string error);

            Assert.IsTrue(result, error);
            Assert.AreEqual((1u << 0) | (1u << 2), mask);
        }

        [Test]
        public void TryCalculateOpenMask_ThirtyTwoDoors_SupportsHighestBit()
        {
            var nearestSquaredDistances = new float?[32];
            for (int i = 0; i < nearestSquaredDistances.Length; i++)
            {
                nearestSquaredDistances[i] = float.PositiveInfinity;
            }

            nearestSquaredDistances[31] = 0f;

            bool result = StandardDoorProximityRules.TryCalculateOpenMask(
                nearestSquaredDistances, 3f, out uint mask, out string error);

            Assert.IsTrue(result, error);
            Assert.AreEqual(1u << 31, mask);
        }

        [Test]
        public void TryCalculateOpenMask_ThirtyThreeDoors_ReturnsCapacityError()
        {
            var nearestSquaredDistances = new float?[33];

            bool result = StandardDoorProximityRules.TryCalculateOpenMask(
                nearestSquaredDistances, 3f, out uint mask, out string error);

            Assert.IsFalse(result);
            Assert.AreEqual(0u, mask);
            StringAssert.Contains("최대 지원 수량(32개)", error);
        }

        [Test]
        public void TryCalculateOpenMask_NullDoorEntry_LeavesBitClosedAndKeepsOtherDoor()
        {
            float?[] nearestSquaredDistances = { null, 1f };

            bool result = StandardDoorProximityRules.TryCalculateOpenMask(
                nearestSquaredDistances, 3f, out uint mask, out string error);

            Assert.IsTrue(result, error);
            Assert.AreEqual(1u << 1, mask);
        }

        [TestCase(true, 0u, 1u, true)]
        [TestCase(true, 1u, 1u, false)]
        [TestCase(false, 0u, 1u, false)]
        public void ShouldWriteNetworkMask_AuthorityAndChangeControlWrite(
            bool hasServerAuthority,
            uint currentMask,
            uint calculatedMask,
            bool expected)
        {
            Assert.AreEqual(
                expected,
                StandardDoorProximityRules.ShouldWriteNetworkMask(
                    hasServerAuthority,
                    currentMask,
                    calculatedMask));
        }
    }
}
```

`OnePlayerInRange`는 GameManager가 여러 플레이어 중 계산한 최솟값을 정책에 전달하는
계약이다. `AllPlayersOutOfRange`는 그 최솟값조차 경계 밖인 경우다.

- [ ] **Step 2: RED를 확인한다**

MCP Test Runner에서 정확히 다음 fixture를 EditMode로 실행한다.

```text
GW_Devpirot.Tests.StandardDoorProximityRulesTests
```

Expected: FAIL/compile error because
`GW_Devpirot.Props.StandardDoorProximityRules` does not exist. 테스트가 예상 이유가 아닌
asmdef, 문법 또는 다른 프로젝트 오류로 실패하면 구현하지 말고 원인을 먼저 수정/보고한다.

- [ ] **Step 3: 최소 순수 정책을 구현한다**

`StandardDoorProximityRules.cs`의 공개 계약은 다음과 같이 구현한다. 이 파일은
`UnityEngine`을 참조하지 않는다.

```csharp
using System;
using System.Collections.Generic;

namespace GW_Devpirot.Props
{
    /// <summary>
    /// [기능]: 일반문 근접 거리와 네트워크 비트마스크 갱신 여부를 계산합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class StandardDoorProximityRules
    {
        public const int MaxDoorCount = 32;
        public const float MinimumOpenDistance = 0.1f;

        /// <summary>
        /// [기능]: 문별 가장 가까운 유효 플레이어 제곱거리로 열림 비트마스크를 계산합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryCalculateOpenMask(
            IReadOnlyList<float?> nearestPlayerSquaredDistances,
            float openDistance,
            out uint openMask,
            out string error)
        {
            openMask = 0u;
            error = string.Empty;

            if (nearestPlayerSquaredDistances == null)
            {
                error = "일반문 거리 목록이 필요합니다.";
                return false;
            }

            if (nearestPlayerSquaredDistances.Count > MaxDoorCount)
            {
                error =
                    $"일반문 설정 수가 최대 지원 수량({MaxDoorCount}개)을 초과했습니다.";
                return false;
            }

            float safeDistance = Math.Max(MinimumOpenDistance, openDistance);
            float openDistanceSquared = safeDistance * safeDistance;
            for (int i = 0; i < nearestPlayerSquaredDistances.Count; i++)
            {
                float? squaredDistance = nearestPlayerSquaredDistances[i];
                if (squaredDistance.HasValue
                    && squaredDistance.Value <= openDistanceSquared)
                {
                    openMask |= 1u << i;
                }
            }

            return true;
        }

        /// <summary>
        /// [기능]: 서버 권위가 있고 계산 결과가 달라 Networked 쓰기가 필요한지 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool ShouldWriteNetworkMask(
            bool hasServerAuthority,
            uint currentMask,
            uint calculatedMask)
        {
            return hasServerAuthority && currentMask != calculatedMask;
        }
    }
}
```

실제 구현에는 프로젝트 XML 템플릿의 수정 날짜/작성자 항목을 일관되게 추가하되, 정책
범위를 넓히는 메서드나 인터페이스는 추가하지 않는다.

- [ ] **Step 4: GREEN을 확인한다**

MCP Test Runner에서 같은 fixture를 EditMode로 실행한다.

Expected: 모든 `StandardDoorProximityRulesTests` PASS.

- [ ] **Step 5: 논리 단위로 커밋한다**

명시적 allowlist만 stage한다.

```bash
git add -- \
  Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs \
  Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs.meta \
  Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs \
  Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs.meta
git diff --cached --check
git diff --cached --name-only
git commit -m "기능: 일반문 근접 판정 정책 추가"
```

Expected: allowlist 4개만 commit.

## Task 3: DoorTweenController 고정 닫힘 중심

**Files:**
- Modify: `Assets/_Game/Scripts/08_Props/DoorTweenController.cs`
- Create: `Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs`
- Create: `Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs.meta`

- [ ] **Step 1: 단일문/양문의 고정 중심 실패 테스트를 작성한다**

테스트는 비활성 루트에 패널을 만들고 reflection으로 기존 private 직렬화 필드를 설정한다.
각 테스트는 `try/finally`에서 생성한 GameObject를 `DestroyImmediate`한다.

```csharp
[Test]
public void TryGetClosedWorldCenter_SingleDoor_RemainsAtInitialClosedPositionAfterOpen()
{
    GameObject root = new GameObject("SingleDoorRoot");
    root.SetActive(false);
    GameObject panel = new GameObject("SinglePanel");
    panel.transform.SetParent(root.transform);
    panel.transform.localPosition = new Vector3(2f, 0f, 1f);
    DoorTweenController controller = root.AddComponent<DoorTweenController>();
    SetPrivateField(controller, "m_leftDoor", panel.transform);
    SetPrivateEnum(controller, "m_doorType", 0);

    try
    {
        Assert.IsTrue(controller.TryGetClosedWorldCenter(out Vector3 before));
        controller.SetOpen(true, true);
        Assert.IsTrue(controller.TryGetClosedWorldCenter(out Vector3 after));
        Assert.AreEqual(before, after);
        Assert.AreEqual(new Vector3(2f, 0f, 1f), before);
    }
    finally
    {
        Object.DestroyImmediate(root);
    }
}

[Test]
public void TryGetClosedWorldCenter_DoubleDoor_RemainsAtInitialMidpointAfterOpen()
{
    GameObject root = new GameObject("DoubleDoorRoot");
    root.transform.position = new Vector3(10f, 0f, 4f);
    root.SetActive(false);
    GameObject left = new GameObject("LeftPanel");
    GameObject right = new GameObject("RightPanel");
    left.transform.SetParent(root.transform);
    right.transform.SetParent(root.transform);
    left.transform.localPosition = new Vector3(-1f, 0f, 0f);
    right.transform.localPosition = new Vector3(3f, 0f, 0f);
    DoorTweenController controller = root.AddComponent<DoorTweenController>();
    SetPrivateField(controller, "m_leftDoor", left.transform);
    SetPrivateField(controller, "m_rightDoor", right.transform);
    SetPrivateEnum(controller, "m_doorType", 1);

    try
    {
        Assert.IsTrue(controller.TryGetClosedWorldCenter(out Vector3 before));
        controller.SetOpen(true, true);
        Assert.IsTrue(controller.TryGetClosedWorldCenter(out Vector3 after));
        Assert.AreEqual(before, after);
        Assert.AreEqual(new Vector3(11f, 0f, 4f), before);
    }
    finally
    {
        Object.DestroyImmediate(root);
    }
}
```

`SetPrivateField`는 `BindingFlags.Instance | BindingFlags.NonPublic`로 필드를 찾아
`Assert.IsNotNull(field)` 후 값을 설정한다. `SetPrivateEnum`은 필드 타입에
`Enum.ToObject(field.FieldType, rawValue)`를 전달한다. 이 두 helper의 전체 구현을 같은
테스트 클래스에 작성한다.

- [ ] **Step 2: RED를 확인한다**

MCP Test Runner에서 다음 fixture를 EditMode로 실행한다.

```text
GW_Devpirot.Tests.DoorTweenControllerProximityTests
```

Expected: FAIL/compile error because
`DoorTweenController.TryGetClosedWorldCenter(out Vector3)` does not exist.

- [ ] **Step 3: 초기 닫힘 월드 중심 캐시와 조회 API를 구현한다**

`DoorTweenController`에 다음 필드와 API를 추가한다.

```csharp
private Vector3 m_closedWorldCenter;

/// <summary>
/// [기능]: 문 패널 이동에 영향받지 않는 초기 닫힘 월드 중심을 반환합니다.
/// [작성자]: 윤승종
/// </summary>
public bool TryGetClosedWorldCenter(out Vector3 center)
{
    if (!m_isInitialized && !TryInitialize())
    {
        center = default;
        return false;
    }

    center = m_closedWorldCenter;
    return true;
}
```

`TryInitialize()`에서 패널 참조 검증이 끝난 뒤, 패널 이동 전 닫힘 중심을 한 번만 기록한다.

```csharp
m_closedWorldCenter = m_doorType == DoorType.Single
    ? m_leftDoor.position
    : (m_leftDoor.position + m_rightDoor.position) * 0.5f;
```

이 계산은 `m_isInitialized = true` 이전에 한 번만 수행한다. `Open`, `Close`,
`SetOpen`, Tween 생성·Kill·OnDisable 동작은 변경하지 않는다.

- [ ] **Step 4: GREEN과 기존 트윈 계약 회귀를 확인한다**

MCP Test Runner에서 다음 fixture를 EditMode로 실행한다.

```text
GW_Devpirot.Tests.DoorTweenControllerProximityTests
```

Expected: 두 중심 테스트 PASS. 테스트에 기존 중복 상태 방어를 검증하는
`SetOpen_SameState_KeepsCurrentTweenReference`와 반전 시 교체를 검증하는
`SetOpen_OppositeState_ReplacesCurrentTween`를 포함한다. private `m_leftTween`을 reflection으로
읽어 같은 상태에서는 동일 참조, 반대 상태에서는 새 참조임을 확인하고 모든 Tween을
`DOTween.Kill(root)` 또는 객체 파괴로 정리한다.

- [ ] **Step 5: 논리 단위로 커밋한다**

```bash
git add -- \
  Assets/_Game/Scripts/08_Props/DoorTweenController.cs \
  Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs \
  Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs.meta
git diff --cached --check
git diff --cached --name-only
git commit -m "기능: 일반문 고정 감지 중심 추가"
```

Expected: allowlist 3개만 commit.

## Task 4: GameManager 서버 권위 판정과 복제 상태 적용

**Files:**
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Create: `Assets/_Game/Tests/EditMode/GameManagerStandardDoorTests.cs`
- Create: `Assets/_Game/Tests/EditMode/GameManagerStandardDoorTests.cs.meta`

- [ ] **Step 1: 적용 매핑·null 독립성의 실패 테스트를 작성한다**

네트워크 Runner 없이 검증 가능하도록 `GameManager`의 문 적용 책임은 다음 static helper로
분리한다.

```csharp
internal static void ApplyStandardDoorOpenMask(
    IReadOnlyList<DoorTweenController> doors,
    uint openMask,
    bool immediate)
```

테스트 이름과 핵심 단언:

```csharp
[Test]
public void ApplyStandardDoorOpenMask_IndependentBits_ApplyMatchingDoorStates()
{
    DoorTweenController[] doors =
    {
        CreateInitializedDoor("Door0"),
        CreateInitializedDoor("Door1"),
        CreateInitializedDoor("Door2")
    };

    GameManager.ApplyStandardDoorOpenMask(doors, (1u << 0) | (1u << 2), true);

    Assert.IsTrue(doors[0].IsOpen);
    Assert.IsFalse(doors[1].IsOpen);
    Assert.IsTrue(doors[2].IsOpen);
}

[Test]
public void ApplyStandardDoorOpenMask_NullEntry_DoesNotBlockValidDoor()
{
    DoorTweenController validDoor = CreateInitializedDoor("Door1");
    DoorTweenController[] doors = { null, validDoor };

    Assert.DoesNotThrow(
        () => GameManager.ApplyStandardDoorOpenMask(doors, 1u << 1, true));
    Assert.IsTrue(validDoor.IsOpen);
}
```

테스트 클래스는 `TearDown`에서 생성한 모든 GameObject를 `DestroyImmediate`한다.
런타임 어셈블리에 `InternalsVisibleTo`가 없으므로 helper는 기존 테스트 관례에 맞춰
public static으로 노출하거나 테스트에서 reflection으로 호출한다. 최소 공개 표면을 위해
reflection 호출을 우선하고 실제 helper는 private static으로 유지한다.

- [ ] **Step 2: RED를 확인한다**

MCP Test Runner에서 다음 fixture를 EditMode로 실행한다.

```text
GW_Devpirot.Tests.GameManagerStandardDoorTests
```

Expected: FAIL because `ApplyStandardDoorOpenMask` does not exist.

- [ ] **Step 3: Inspector/Networked 필드와 재사용 버퍼를 추가한다**

`GameManager.cs`에 `using GW_Devpirot.Props;`를 추가하고 에디터 설정 영역에 다음 필드만
추가한다.

```csharp
[Header("일반문 설정")]
[Tooltip("활성 플레이어가 일반문을 여는 공통 감지 거리입니다.")]
[SerializeField, Min(StandardDoorProximityRules.MinimumOpenDistance)]
private float m_standardDoorOpenDistance = 3f;

[Tooltip("일반문 목록입니다. 배열 인덱스는 네트워크 상태 비트와 일치합니다.")]
[SerializeField] private DoorTweenController[] m_standardDoors;
```

Networked 프로퍼티와 내부 버퍼/진단 상태:

```csharp
[Networked, OnChangedRender(nameof(OnStandardDoorOpenMaskChanged))]
public uint StandardDoorOpenMask { get; set; }

private readonly List<float?> m_standardDoorNearestPlayerSquaredDistances =
    new List<float?>(StandardDoorProximityRules.MaxDoorCount);
private bool m_hasValidatedStandardDoorConfiguration;
private bool m_isStandardDoorConfigurationValid;
```

새 컬렉션은 틱마다 생성하지 않고 `Clear()` 후 재사용한다.

- [ ] **Step 4: 설정 검증을 한 번 수행한다**

다음 private 메서드를 추가하고 모든 메서드에 프로젝트 XML 문서를 작성한다.

```csharp
private bool ValidateStandardDoorConfiguration()
{
    if (m_hasValidatedStandardDoorConfiguration)
    {
        return m_isStandardDoorConfigurationValid;
    }

    m_hasValidatedStandardDoorConfiguration = true;
    if (m_standardDoors == null)
    {
        Debug.LogError("[GameManager] 일반문 목록이 설정되지 않았습니다.", this);
        return false;
    }

    if (m_standardDoors.Length > StandardDoorProximityRules.MaxDoorCount)
    {
        Debug.LogError(
            $"[GameManager] 일반문 설정 수가 최대 지원 수량({StandardDoorProximityRules.MaxDoorCount}개)을 초과했습니다.",
            this);
        return false;
    }

    m_isStandardDoorConfigurationValid = true;
    for (int i = 0; i < m_standardDoors.Length; i++)
    {
        DoorTweenController door = m_standardDoors[i];
        if (door == null)
        {
            Debug.LogError($"[GameManager] 일반문 배열 인덱스 {i}의 참조가 비어 있습니다.", this);
            continue;
        }

        if (!door.TryGetClosedWorldCenter(out _))
        {
            Debug.LogError(
                $"[GameManager] 일반문 배열 인덱스 {i}({door.name})의 감지 중심을 초기화할 수 없습니다.",
                door);
        }
    }

    return true;
}
```

null 항목/중심 실패는 개별 문만 닫히게 하므로 전체 구성 유효성은 유지한다. null 배열과
33개 이상만 전체 판정을 중단한다. 로그는 첫 검증에서만 발생한다.

- [ ] **Step 5: 서버의 nearest squared distance와 mask를 계산한다**

`FixedUpdateNetwork()`의 기존 서버 블록 안에서 기존 게임 흐름 호출을 유지하고
`UpdateStandardDoorOpenMask()`를 추가한다.

```csharp
private void UpdateStandardDoorOpenMask()
{
    if (Runner == null || !Runner.IsServer || !ValidateStandardDoorConfiguration())
    {
        return;
    }

    m_standardDoorNearestPlayerSquaredDistances.Clear();
    for (int doorIndex = 0; doorIndex < m_standardDoors.Length; doorIndex++)
    {
        DoorTweenController door = m_standardDoors[doorIndex];
        if (door == null || !door.TryGetClosedWorldCenter(out Vector3 doorCenter))
        {
            m_standardDoorNearestPlayerSquaredDistances.Add(null);
            continue;
        }

        float nearestSquaredDistance = float.PositiveInfinity;
        foreach (PlayerRef player in Runner.ActivePlayers)
        {
            NetworkObject playerObject = Runner.GetPlayerObject(player);
            if (playerObject == null)
            {
                continue;
            }

            float squaredDistance =
                (playerObject.transform.position - doorCenter).sqrMagnitude;
            if (squaredDistance < nearestSquaredDistance)
            {
                nearestSquaredDistance = squaredDistance;
            }
        }

        m_standardDoorNearestPlayerSquaredDistances.Add(nearestSquaredDistance);
    }

    if (!StandardDoorProximityRules.TryCalculateOpenMask(
            m_standardDoorNearestPlayerSquaredDistances,
            m_standardDoorOpenDistance,
            out uint calculatedMask,
            out string error))
    {
        Debug.LogError($"[GameManager] 일반문 상태 계산 실패: {error}", this);
        return;
    }

    if (StandardDoorProximityRules.ShouldWriteNetworkMask(
            Runner.IsServer,
            StandardDoorOpenMask,
            calculatedMask))
    {
        StandardDoorOpenMask = calculatedMask;
    }
}
```

`Runner.ActivePlayers`가 비어 있거나 PlayerObject가 전부 null이면 각 거리 값은
`PositiveInfinity`로 남아 모든 비트가 닫힌다. 같은 mask면 Networked 프로퍼티에 쓰지 않는다.
매 틱 로그, LINQ, 새 컬렉션 생성은 금지한다.

- [ ] **Step 6: Spawned/OnChangedRender와 Host/late join 적용을 구현한다**

다음 적용 helper와 콜백을 추가한다.

```csharp
private static void ApplyStandardDoorOpenMask(
    IReadOnlyList<DoorTweenController> doors,
    uint openMask,
    bool immediate)
{
    if (doors == null)
    {
        return;
    }

    int count = Math.Min(doors.Count, StandardDoorProximityRules.MaxDoorCount);
    for (int i = 0; i < count; i++)
    {
        DoorTweenController door = doors[i];
        if (door != null)
        {
            door.SetOpen((openMask & (1u << i)) != 0u, immediate);
        }
    }
}

/// <summary>
/// [기능]: 복제된 일반문 비트마스크를 로컬 문 연출에 적용합니다.
/// [작성자]: 윤승종
/// </summary>
public void OnStandardDoorOpenMaskChanged()
{
    ApplyStandardDoorOpenMask(m_standardDoors, StandardDoorOpenMask, false);
}
```

`Spawned()`에서는 서버 분기와 기존 상태 콜백을 보존하고 마지막에 다음을 수행한다.

```csharp
ValidateStandardDoorConfiguration();
ApplyStandardDoorOpenMask(m_standardDoors, StandardDoorOpenMask, true);
```

이 즉시 적용은 복제된 mask를 late join 클라이언트와 Host에 스폰 시 맞춘다. 이후 변경은
`OnChangedRender`가 `immediate: false`로 기존 DOTween 연출을 사용한다.

- [ ] **Step 7: GREEN을 확인한다**

MCP Test Runner에서 다음 fixture를 EditMode로 실행한다.

```text
GW_Devpirot.Tests.GameManagerStandardDoorTests
GW_Devpirot.Tests.StandardDoorProximityRulesTests
GW_Devpirot.Tests.DoorTweenControllerProximityTests
```

Expected: 모두 PASS. 서버 권위와 unchanged-mask 무쓰기 계약은
`ShouldWriteNetworkMask_AuthorityAndChangeControlWrite`, 독립 비트 적용과 null 항목은
GameManager fixture가 검증한다. 실제 멀티프로세스 replication/late join은 이 EditMode
범위의 통과 주장에 포함하지 않는다.

- [ ] **Step 8: 논리 단위로 커밋한다**

```bash
git add -- \
  Assets/_Game/Scripts/01_Managers/GameManager.cs \
  Assets/_Game/Tests/EditMode/GameManagerStandardDoorTests.cs \
  Assets/_Game/Tests/EditMode/GameManagerStandardDoorTests.cs.meta
git diff --cached --check
git diff --cached --name-only
git commit -m "기능: 일반문 근접 상태 네트워크 동기화"
```

Expected: allowlist 3개만 commit.

## Task 5: GameScene Inspector 연결

**Files:**
- Modify through Unity Editor/MCP only: `Assets/_Game/Scenes/GameScene.unity`
- Create: `Assets/_Game/Tests/EditMode/GameSceneStandardDoorContractTests.cs`
- Create: `Assets/_Game/Tests/EditMode/GameSceneStandardDoorContractTests.cs.meta`

- [ ] **Step 1: 씬 계약 실패 테스트를 작성한다**

테스트는 `EditorSceneManager.OpenScene(k_GameScenePath, OpenSceneMode.Single)` 후
`Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include)`로 GameManager를
찾고 `SerializedObject`로 필드를 검증한다.

```csharp
private const string k_GameScenePath = "Assets/_Game/Scenes/GameScene.unity";

private static readonly long[] s_ExpectedDoorFileIds =
{
    64560826L,
    349714532L,
    387995571L,
    717457138L,
    786942812L,
    1003791507L,
    1879261905L
};

[Test]
public void GameScene_GameManagerHasThreeMeterStandardDoorDistance()
{
    GameManager gameManager = OpenGameSceneAndFindManager();
    var serializedManager = new SerializedObject(gameManager);

    SerializedProperty distance =
        serializedManager.FindProperty("m_standardDoorOpenDistance");

    Assert.IsNotNull(distance);
    Assert.AreEqual(3f, distance.floatValue);
}

[Test]
public void GameScene_GameManagerReferencesExactlySevenExpectedStandardDoors()
{
    GameManager gameManager = OpenGameSceneAndFindManager();
    Assert.AreEqual(
        328666925L,
        GlobalObjectId.GetGlobalObjectIdSlow(gameManager).targetObjectId);

    var serializedManager = new SerializedObject(gameManager);
    SerializedProperty doors = serializedManager.FindProperty("m_standardDoors");
    Assert.IsNotNull(doors);
    Assert.AreEqual(s_ExpectedDoorFileIds.Length, doors.arraySize);

    var uniqueDoors = new HashSet<DoorTweenController>();
    for (int i = 0; i < doors.arraySize; i++)
    {
        DoorTweenController door =
            doors.GetArrayElementAtIndex(i).objectReferenceValue
                as DoorTweenController;
        Assert.IsNotNull(door, $"일반문 배열 인덱스 {i}가 비어 있습니다.");
        Assert.AreEqual(gameManager.gameObject.scene, door.gameObject.scene);
        Assert.IsTrue(uniqueDoors.Add(door), $"인덱스 {i}에 중복 문이 있습니다.");
        Assert.AreEqual(
            s_ExpectedDoorFileIds[i],
            GlobalObjectId.GetGlobalObjectIdSlow(door).targetObjectId);
        Assert.IsNull(door.GetComponent<VaultController>());
    }
}
```

`OpenGameSceneAndFindManager` helper는 GameScene을 열고 GameManager를 찾지 못하면 명확한
assert 메시지로 실패한다. 엘리베이터는 배열의 exact 7 fileID 목록에 포함되지 않으므로
별도 이름 추측에 의존하지 않는다. 금고는 각 참조에 `VaultController`가 없는지도 확인한다.

- [ ] **Step 2: RED를 확인한다**

MCP Test Runner에서 다음 fixture를 EditMode로 실행한다.

```text
GW_Devpirot.Tests.GameSceneStandardDoorContractTests
```

Expected: FAIL because GameScene의 기존 GameManager에는
`m_standardDoorOpenDistance`, `m_standardDoors` 직렬화 값이 아직 없다.

- [ ] **Step 3: Unity MCP/Editor로 GameScene을 수정한다**

직접 YAML 편집은 금지한다. Task 1에서 고정한 exact `Name@hash`를 다시 활성화하고
`project/info`, `editor/state`, `ready_for_tools=true`를 재확인한다.

MCP 도구 스키마를 먼저 확인한 뒤 지원되는 Editor 경로로 다음 값만 설정한다.

```text
Scene: Assets/_Game/Scenes/GameScene.unity
GameManager component fileID: 328666925
m_standardDoorOpenDistance: 3
m_standardDoors[0]: DoorTweenController fileID 64560826
m_standardDoors[1]: DoorTweenController fileID 349714532
m_standardDoors[2]: DoorTweenController fileID 387995571
m_standardDoors[3]: DoorTweenController fileID 717457138
m_standardDoors[4]: DoorTweenController fileID 786942812
m_standardDoors[5]: DoorTweenController fileID 1003791507
m_standardDoors[6]: DoorTweenController fileID 1879261905
```

권장 MCP 순서:

```text
manage_scene(load GameScene)
manage_scene/get_hierarchy(paged)
manage_gameobject/manage_component로 fileID exact 대상 해석
manage_component의 지원되는 serialized property 편집으로 두 필드 설정
manage_scene(save GameScene)
```

현재 MCP 스키마가 object reference 배열 편집을 안전하게 지원하지 않으면 Unity Editor의
SerializedObject 기반 일회성 Editor 작업을 사용하되 제품 소스에 helper를 남기지 않는다.
어느 Editor 경로도 안전하지 않으면 작업을 중단하고 보고한다. YAML 문자열 치환으로
우회하지 않는다.

- [ ] **Step 4: 직렬화 결과와 제외 범위를 GREEN으로 확인한다**

MCP Test Runner에서 같은 fixture를 EditMode로 실행한다.

Expected: 두 테스트 PASS. 추가로 `git diff -- Assets/_Game/Scenes/GameScene.unity`를 읽어
다음만 변경됐는지 확인한다.

```text
m_standardDoorOpenDistance: 3
m_standardDoors: 7 exact references
```

기존 문 트윈 설정, 금고, 엘리베이터, NetworkObject, Collider, 다른 씬 객체 변경은 없어야
한다. Unity가 관련 없는 씬 전체를 재직렬화했다면 저장하지 말고 원인을 해결한 뒤 대상
필드만 다시 편집한다.

- [ ] **Step 5: 씬과 계약 테스트를 커밋한다**

```bash
git add -- \
  Assets/_Game/Scenes/GameScene.unity \
  Assets/_Game/Tests/EditMode/GameSceneStandardDoorContractTests.cs \
  Assets/_Game/Tests/EditMode/GameSceneStandardDoorContractTests.cs.meta
git diff --cached --check
git diff --cached --name-only
git commit -m "설정: 일반문 근접 오픈 씬 연결"
```

Expected: allowlist 3개만 commit.

## Task 6: focused 회귀, 컴파일·Console 및 최종 정적 검수

**Files:**
- Verify: all files listed in Tasks 2–5
- Modify: none unless a focused failure traces directly to this feature

- [ ] **Step 1: 대상 MCP identity를 다시 확인한다**

`custom-tools → instances → set_active_instance → project/info → editor/state`를 다시
수행한다.

Expected:

```text
execution_root_type: linked_worktree
physical projectRoot:
/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/standard-door-proximity
Unity: 6000.3.19f1
Name@hash: exact target
projectRoot exact match: true
ready_for_tools: true
endpoint/port reason: Task 1 기록과 일치
```

- [ ] **Step 2: focused EditMode fixtures를 실행한다**

MCP Test Runner에서 다음 네 fixture를 EditMode로 실행한다.

```text
GW_Devpirot.Tests.StandardDoorProximityRulesTests
GW_Devpirot.Tests.DoorTweenControllerProximityTests
GW_Devpirot.Tests.GameManagerStandardDoorTests
GW_Devpirot.Tests.GameSceneStandardDoorContractTests
```

Expected: 결과 job이 완료 상태이고 모든 테스트 PASS, failed `0`. Job ID와 pass/fail/skip
수를 기록한다. Unity Test Runner가 결과를 생성하지 않았거나 완료 로그가 없으면 통과로
주장하지 않는다.

- [ ] **Step 3: 동일 Editor에서 컴파일과 Console을 확인한다**

대상 MCP에서 asset refresh/compile을 요청하고 `editor/state.isCompiling == false`,
`ready_for_tools == true`가 될 때까지 짧게 폴링한다. 그 뒤 Console을 Error 필터로 읽는다.

Expected:

```text
compile finished
Console Error count: 0
```

기존 오류가 있으면 대상 변경과의 관련성을 파일·스택으로 구분하되 성공으로 숨기지 않는다.

- [ ] **Step 4: 요구사항과 diff를 독립 정적 리뷰한다**

Run:

```bash
git diff origin/dev...HEAD -- \
  Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs \
  Assets/_Game/Scripts/08_Props/DoorTweenController.cs \
  Assets/_Game/Scripts/01_Managers/GameManager.cs \
  Assets/_Game/Scenes/GameScene.unity \
  Assets/_Game/Tests/EditMode
git status --short
```

정적 리뷰 체크리스트:

- `3m` exact boundary가 `<=`로 열린다.
- 여러 플레이어 중 최소 제곱거리 하나가 범위 안이면 열린다.
- all-out/no-player/all-null-PlayerObject는 닫힌다.
- 문별 비트가 독립적이고 32번째 비트가 동작하며 33개는 오류로 중단한다.
- null 문은 해당 비트만 닫히고 다른 문은 계산/적용된다.
- 단일문 중심은 초기 왼쪽 패널 월드 위치, 양문 중심은 초기 두 패널 월드 중점이다.
- 문이 열린 뒤에도 캐시 중심이 움직이지 않는다.
- 서버만 mask를 쓰고 같은 mask에는 쓰지 않는다.
- `Spawned`는 즉시 적용하고 `OnChangedRender`는 Tween 적용한다.
- GameManager fileID `328666925`에 거리 `3`과 정확한 7개 문 fileID가 순서대로 연결됐다.
- 금고/엘리베이터 및 기존 문 Tween 직렬화는 변경되지 않았다.
- 틱 경로에 LINQ, 새 컬렉션, 반복 로그가 없다.
- 새 메서드 XML, private `m_` 네이밍, 한글 로그, Unity explicit null 비교를 지킨다.
- 관련 없는 파일과 서드파티 변경이 없다.

- [ ] **Step 5: 완료 경계를 명확히 보고한다**

완료 보고에는 다음을 모두 포함한다.

```text
- 변경 파일 목록
- 구현 요약
- Inspector: m_standardDoorOpenDistance=3, m_standardDoors=7 exact refs
- focused EditMode job ID와 결과
- 동일 linked worktree Editor/MCP 컴파일 결과
- Console Error 결과
- PlayMode: not_run
- 멀티프로세스 서버/클라이언트 및 late join 런타임: not_run
- 실제 3m 이동/문 Tween 시각 확인: not_run
- Player Build: not_run
- 외부 CI: not_run
- 남은 위험: 실제 Fusion replication과 네트워크 지연 중 Tween 전환은 런타임 미검증
- git status와 관련 없는 제외 파일
```

사용자가 별도로 요청하지 않았으므로 PlayMode, 멀티프로세스, 런타임/시각, Player Build,
외부 CI를 실행하지 않으며 focused EditMode 및 컴파일 결과로 대체했다고 표현하지 않는다.

- [ ] **Step 6: 최종 상태를 확인한다**

Run:

```bash
git status --short --branch
git log --oneline --decorate -6
```

Expected: 구현 커밋들이 `codex/standard-door-proximity`에 존재하고, 승인 범위 파일 외
stage된 변경이 없으며, 모든 관련 없는 사용자 변경은 보존되어 있다.

---

## 계획 self-review 결과

- 승인 설계의 거리 설정, 서버 권위, 문별 비트, unchanged-mask 무쓰기,
  Spawned/OnChangedRender, late join, 32/33 용량, null 항목, 고정 중심, 씬 7개 참조를
  각각 Task 2–5에 매핑했다.
- `GameManager.cs`, `DoorTweenController.cs`, 실제 asmdef/namespace와 GameScene fileID를
  현재 파일에서 확인했다.
- Pure C# 정책은 `UnityEngine.Vector3`에 의존하지 않고 제곱거리 값만 입력받는다.
- 기존 구조를 재편하거나 문별 네트워크 컴포넌트/Trigger를 추가하지 않는 최소 변경이다.
- 구현 단계마다 RED → 최소 GREEN → focused 재실행 → explicit allowlist commit 순서를
  고정했다.
- 계획의 모든 단계에 실제 대상, 시그니처, 명령, 기대 결과가 있으며 직접 YAML 편집 단계는 없다.
- 테스트, 구현 시그니처와 후속 호출 이름은
  `TryCalculateOpenMask`, `ShouldWriteNetworkMask`,
  `TryGetClosedWorldCenter`, `UpdateStandardDoorOpenMask`,
  `ApplyStandardDoorOpenMask`, `OnStandardDoorOpenMaskChanged`로 일치한다.
