# Map Door Tween Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `GameScene/Map_OBJ/Testmap/BLD`의 단일 문 2개와 양문 5세트에 외부 조건 시스템이 호출할 수 있는 DOTween 슬라이딩 동작을 추가한다.

**Architecture:** `DoorTweenController`는 문 패널 Transform과 트위닝 상태만 소유하는 `MonoBehaviour`다. 플레이어 입력, 조건 판정, 네트워크 상태는 포함하지 않고 공개 `Open`, `Close`, `SetOpen` API로 분리한다. 씬에서는 단일 문 자체와 각 양문의 `Door_L`에 컴포넌트를 배치하고 명시적 참조를 연결한다.

**Tech Stack:** Unity 6000.3.19f1, C#, DOTween, Unity MCP

---

## 파일 구조

- Create: `Assets/_Game/Scripts/08_Props/DoorTweenController.cs`
  - 단일/양문 모드, 방향 계산, 공개 제어 API, Tween 생명주기를 담당한다.
- Create: `Assets/_Game/Scripts/08_Props/DoorTweenController.cs.meta`
  - Unity가 스크립트 임포트 시 생성한다.
- Modify: `Assets/_Game/Scenes/GameScene.unity`
  - 일반 문 7개 컨트롤러와 12개 문 패널 참조/Static 설정을 저장한다.
- Do not modify: `Assets/_Game/Tests/**`
  - 사용자 지시에 따라 자동 테스트를 추가하거나 실행하지 않는다.

### Task 1: 문 전용 트위닝 컴포넌트 구현

**Files:**
- Create: `Assets/_Game/Scripts/08_Props/DoorTweenController.cs`
- Create: `Assets/_Game/Scripts/08_Props/DoorTweenController.cs.meta`

- [ ] **Step 1: 스크립트 생성 전 현재 Unity 대상 확인**

Unity MCP의 `mcpforunity://instances`, `mcpforunity://project/info`, `mcpforunity://editor/state`를 읽는다.

Expected:

```text
instance: GW_Devpirot@...
projectRoot: /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot
activeScene: Assets/_Game/Scenes/GameScene.unity
ready_for_tools: true
```

- [ ] **Step 2: `DoorTweenController` 작성**

`Assets/_Game/Scripts/08_Props/DoorTweenController.cs`를 다음 내용으로 생성한다.

```csharp
using DG.Tweening;
using UnityEngine;

namespace GW_Devpirot.Props
{
    /// <summary>
    /// [기능]: 단일 문 또는 양문의 슬라이딩 위치를 DOTween으로 제어합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class DoorTweenController : MonoBehaviour
    {
        private enum DoorType
        {
            Single,
            Double
        }

        private enum SingleDoorDirection
        {
            Left = -1,
            Right = 1
        }

        [Header("문 구성")]
        [SerializeField] private DoorType m_doorType = DoorType.Single;
        [SerializeField] private SingleDoorDirection m_singleDoorDirection = SingleDoorDirection.Left;
        [SerializeField] private Transform m_leftDoor;
        [SerializeField] private Transform m_rightDoor;

        [Header("트위닝")]
        [SerializeField, Min(0.01f)] private float m_openDistance = 3f;
        [SerializeField, Min(0f)] private float m_duration = 0.6f;
        [SerializeField] private Ease m_ease = Ease.OutCubic;
        [SerializeField] private bool m_startOpen;

        private Vector3 m_leftClosedPosition;
        private Vector3 m_leftOpenPosition;
        private Vector3 m_rightClosedPosition;
        private Vector3 m_rightOpenPosition;
        private Tween m_leftTween;
        private Tween m_rightTween;
        private bool m_isOpen;
        private bool m_isInitialized;

        /// <summary>현재 요청된 문 열림 상태를 반환합니다.</summary>
        public bool IsOpen => m_isOpen;

        /// <summary>
        /// [기능]: 직렬화 참조를 검증하고 닫힘·열림 위치를 한 번 계산합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Awake()
        {
            if (!TryInitialize())
            {
                enabled = false;
                return;
            }

            SetOpen(m_startOpen, true);
        }

        /// <summary>
        /// [기능]: 외부 조건 시스템에서 문을 엽니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Open()
        {
            SetOpen(true);
        }

        /// <summary>
        /// [기능]: 외부 조건 시스템에서 문을 닫습니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Close()
        {
            SetOpen(false);
        }

        /// <summary>
        /// [기능]: 지정한 상태로 문을 트위닝합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetOpen(bool isOpen)
        {
            SetOpen(isOpen, false);
        }

        /// <summary>
        /// [기능]: 지정한 상태를 트위닝하거나 즉시 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetOpen(bool isOpen, bool immediate)
        {
            if (!m_isInitialized && !TryInitialize())
            {
                enabled = false;
                return;
            }

            if (!immediate && m_isOpen == isOpen && !HasActiveTween())
            {
                return;
            }

            KillTweens();
            m_isOpen = isOpen;

            Vector3 leftTarget = isOpen ? m_leftOpenPosition : m_leftClosedPosition;
            Vector3 rightTarget = isOpen ? m_rightOpenPosition : m_rightClosedPosition;

            if (immediate || m_duration <= 0f)
            {
                m_leftDoor.localPosition = leftTarget;
                if (m_doorType == DoorType.Double)
                {
                    m_rightDoor.localPosition = rightTarget;
                }

                return;
            }

            m_leftTween = m_leftDoor
                .DOLocalMove(leftTarget, m_duration)
                .SetEase(m_ease)
                .SetLink(gameObject);

            if (m_doorType == DoorType.Double)
            {
                m_rightTween = m_rightDoor
                    .DOLocalMove(rightTarget, m_duration)
                    .SetEase(m_ease)
                    .SetLink(gameObject);
            }
        }

        /// <summary>
        /// [기능]: 문 참조와 이동 방향을 검증하고 목표 위치를 계산합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool TryInitialize()
        {
            if (m_isInitialized)
            {
                return true;
            }

            if (m_leftDoor == null)
            {
                Debug.LogError("[DoorTweenController] 왼쪽 또는 단일 문 Transform이 필요합니다.", this);
                return false;
            }

            if (m_doorType == DoorType.Double && m_rightDoor == null)
            {
                Debug.LogError("[DoorTweenController] 양문 모드에는 오른쪽 문 Transform이 필요합니다.", this);
                return false;
            }

            m_leftClosedPosition = m_leftDoor.localPosition;

            if (m_doorType == DoorType.Single)
            {
                Vector3 worldDirection = m_leftDoor.right * (int)m_singleDoorDirection;
                Vector3 parentDirection = m_leftDoor.parent != null
                    ? m_leftDoor.parent.InverseTransformVector(worldDirection).normalized
                    : worldDirection.normalized;

                m_leftOpenPosition = m_leftClosedPosition + parentDirection * m_openDistance;
                m_rightClosedPosition = Vector3.zero;
                m_rightOpenPosition = Vector3.zero;
            }
            else
            {
                if (m_leftDoor.parent != m_rightDoor.parent)
                {
                    Debug.LogError("[DoorTweenController] 양문 패널은 같은 부모 아래에 있어야 합니다.", this);
                    return false;
                }

                m_rightClosedPosition = m_rightDoor.localPosition;
                Vector3 center = (m_leftClosedPosition + m_rightClosedPosition) * 0.5f;
                Vector3 leftDirection = (m_leftClosedPosition - center).normalized;
                Vector3 rightDirection = (m_rightClosedPosition - center).normalized;

                if (leftDirection.sqrMagnitude <= Mathf.Epsilon || rightDirection.sqrMagnitude <= Mathf.Epsilon)
                {
                    Debug.LogError("[DoorTweenController] 양문 패널의 초기 위치가 서로 달라야 합니다.", this);
                    return false;
                }

                m_leftOpenPosition = m_leftClosedPosition + leftDirection * m_openDistance;
                m_rightOpenPosition = m_rightClosedPosition + rightDirection * m_openDistance;
            }

            m_isInitialized = true;
            return true;
        }

        /// <summary>
        /// [기능]: 이 컴포넌트가 생성한 문 트윈의 실행 여부를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool HasActiveTween()
        {
            return (m_leftTween != null && m_leftTween.IsActive() && m_leftTween.IsPlaying())
                || (m_rightTween != null && m_rightTween.IsActive() && m_rightTween.IsPlaying());
        }

        /// <summary>
        /// [기능]: 이 컴포넌트가 생성한 Tween만 종료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void KillTweens()
        {
            m_leftTween?.Kill();
            m_rightTween?.Kill();
            m_leftTween = null;
            m_rightTween = null;
        }

        /// <summary>
        /// [기능]: 컴포넌트 비활성화 시 실행 중인 문 트윈을 정리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            KillTweens();
        }

        /// <summary>
        /// [기능]: 오브젝트 파괴 시 실행 중인 문 트윈을 정리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            KillTweens();
        }
    }
}
```

- [ ] **Step 3: Unity 임포트와 컴파일 완료 대기**

스크립트 생성 도구가 임포트와 컴파일을 요청하도록 하고 `mcpforunity://editor/state`에서 다음을 확인한다.

```text
compilation.is_compiling: false
compilation.is_domain_reload_pending: false
advice.ready_for_tools: true
```

- [ ] **Step 4: 컴파일 오류 확인**

Unity Console에서 `Error` 로그만 조회한다.

Expected:

```text
DoorTweenController.cs 관련 컴파일 Error 0건
```

기존 작업 트리의 다른 오류가 있으면 이번 스크립트 원인인지 파일과 스택을 구분한다. 테스트와 PlayMode는 실행하지 않는다.

- [ ] **Step 5: 스크립트 구현 검수**

다음을 정적으로 확인한다.

```text
공개 API: Open(), Close(), SetOpen(bool), SetOpen(bool, bool)
입력 처리: 없음
조건 판정: 없음
네트워크 상태: 없음
Tween 정리: m_leftTween, m_rightTween만 Kill
단일 문 방향: Inspector enum
양문 방향: 초기 위치 중점 기준 바깥쪽
```

### Task 2: GameScene 일반 문 바인딩

**Files:**
- Modify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: 대상 문 재조회**

Unity MCP로 `Map_OBJ/Testmap/BLD/A`, `B`, `C` 자식 계층을 읽고 다음 대상이 존재하는지 확인한다.

```text
단일:
BLD/A/Door
BLD/A/Door (1)

양문:
BLD/A/Door_L + Door_R
BLD/B/Door_L (1) + Door_R (1)
BLD/B/Door_L (2) + Door_R (2)
BLD/C/Door_L (1) + Door_R (1)
BLD/C/Door_L (2) + Door_R (2)
```

다음은 범위에서 제외한다.

```text
BLD/C/Elevator_Door_L (1)
BLD/C/Elevator_Door_R (1)
```

- [ ] **Step 2: 대상 문 패널의 Static 해제**

단일 문 2개와 양문 패널 10개, 총 12개에 대해 `isStatic=false`를 설정한다.

Expected:

```text
Door 패널 12개: isStatic=false
Elevator_Door 패널: 변경 없음
```

- [ ] **Step 3: 단일 문 컴포넌트 연결**

다음 설정으로 각 단일 문 자체에 `DoorTweenController`를 추가한다.

```text
BLD/A/Door
  m_doorType: Single
  m_singleDoorDirection: Left
  m_leftDoor: self
  m_rightDoor: null
  m_openDistance: 3
  m_duration: 0.6
  m_ease: OutCubic
  m_startOpen: false

BLD/A/Door (1)
  m_doorType: Single
  m_singleDoorDirection: Left
  m_leftDoor: self
  m_rightDoor: null
  m_openDistance: 3
  m_duration: 0.6
  m_ease: OutCubic
  m_startOpen: false
```

두 문 모두 인접한 `DoorWall` 방향이 로컬 왼쪽이므로 `Left`를 사용한다.

- [ ] **Step 4: 양문 컴포넌트 연결**

각 세트의 `Door_L`에 `DoorTweenController`를 추가하고 다음처럼 같은 접미사의 패널을 연결한다.

```text
BLD/A/Door_L
  m_doorType: Double
  m_leftDoor: BLD/A/Door_L
  m_rightDoor: BLD/A/Door_R

BLD/B/Door_L (1)
  m_doorType: Double
  m_leftDoor: BLD/B/Door_L (1)
  m_rightDoor: BLD/B/Door_R (1)

BLD/B/Door_L (2)
  m_doorType: Double
  m_leftDoor: BLD/B/Door_L (2)
  m_rightDoor: BLD/B/Door_R (2)

BLD/C/Door_L (1)
  m_doorType: Double
  m_leftDoor: BLD/C/Door_L (1)
  m_rightDoor: BLD/C/Door_R (1)

BLD/C/Door_L (2)
  m_doorType: Double
  m_leftDoor: BLD/C/Door_L (2)
  m_rightDoor: BLD/C/Door_R (2)
```

모든 양문 컨트롤러의 공통 값:

```text
m_openDistance: 3
m_duration: 0.6
m_ease: OutCubic
m_startOpen: false
```

- [ ] **Step 5: GameScene 저장**

Unity MCP의 씬 저장 기능으로 `Assets/_Game/Scenes/GameScene.unity`를 저장한다. YAML을 직접 대량 수정하지 않는다.

- [ ] **Step 6: 씬 바인딩 구현 검수**

컴포넌트 조회로 다음을 확인한다.

```text
DoorTweenController 총 7개
Single 컨트롤러 2개
Double 컨트롤러 5개
양문 5세트의 left/right 참조 접미사 일치
Elevator_Door의 DoorTweenController 0개
대상 문 패널 12개의 isStatic=false
```

### Task 3: 최종 컴파일 및 변경 범위 검수

**Files:**
- Inspect: `Assets/_Game/Scripts/08_Props/DoorTweenController.cs`
- Inspect: `Assets/_Game/Scripts/08_Props/DoorTweenController.cs.meta`
- Inspect: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: Unity 컴파일 상태 확인**

`mcpforunity://editor/state`에서 컴파일과 도메인 리로드가 끝났는지 확인한다.

- [ ] **Step 2: Unity Console Error 확인**

Console의 Error 로그를 읽고 `DoorTweenController` 또는 씬 직렬화 관련 오류가 0건인지 확인한다.

- [ ] **Step 3: Git 변경 범위 확인**

```bash
git status --short
git diff --check -- Assets/_Game/Scripts/08_Props/DoorTweenController.cs Assets/_Game/Scenes/GameScene.unity
git diff --numstat -- Assets/_Game/Scenes/GameScene.unity
```

기존 사용자 변경과 이번 문 변경을 구분한다. 이번 구현에서 새로 변경해야 하는 범위는 스크립트, 메타, `GameScene.unity`의 문 컴포넌트 바인딩뿐이다.

- [ ] **Step 4: 구현 검수 보고**

다음 경계를 명시한다.

```text
수행: Unity 컴파일 오류 확인, 코드 정적 검수, 씬 참조/개수/Static 설정 검수
생략: EditMode 테스트, PlayMode 테스트, 실제 문 이동 시각 검증, 멀티플레이 동기화 검증
```

- [ ] **Step 5: 구현 커밋**

기존 작업 트리 변경을 포함하지 않고 다음 파일만 선별 스테이징한다.

```bash
git add Assets/_Game/Scripts/08_Props/DoorTweenController.cs
git add Assets/_Game/Scripts/08_Props/DoorTweenController.cs.meta
git add Assets/_Game/Scenes/GameScene.unity
git diff --cached --name-status
git commit -m "기능: 맵 문 슬라이딩 트위닝 추가"
```
