# Game Scene Emoji Card Placement Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** GameScene의 주요 이동 동선 4개 권역에 기존 카드 2개를 포함한 핵심 이모지 카드 12장을 종류별·권역별로 균등 배치한다.

**Architecture:** 기존 `world_card` 프리팹 인스턴스와 `ItemPickup.m_itemData` 계약을 그대로 재사용하고, Unity Editor와 Unity MCP를 통해 `GameScene.unity`만 수정한다. linked worktree 전용 Editor·MCP identity를 먼저 고정한 뒤 실측한 씬 구조를 근거로 배치하고, Fusion 베이크·씬 저장·정적 직렬화 계약·컴파일 Console을 순서대로 확인한다.

**Tech Stack:** Unity 6000.3.19f1, Unity MCP, Unity Editor Scene/Inspector API, Photon Fusion `NetworkObject`, Git

---

## 파일 구조와 범위

- 아래 체크박스 하나는 실행·확인까지 2~5분인 단일 작업 단위로 수행한다. 실패 게이트를 만나면 다음 체크박스로 진행하지 않는다.
- 구현 시 수정: `Assets/_Game/Scenes/GameScene.unity` — 기존 카드 2개를 포함한 최종 12장의 배치, 이름, 이모지 데이터 연결과 Fusion 베이크 결과를 저장한다.
- 구현 시 생성: 없음.
- 테스트 코드: 생성·수정하지 않는다. 이번 작업은 씬 직렬화 계약과 컴파일 오류 확인까지만 수행한다.
- 변경 금지: 코드, 프리팹, ScriptableObject, 다른 씬, `ProjectSettings`, `Packages`, 서드파티 파일.
- 계획 실행 중 임시 endpoint 설정이 불가피한 경우 제품 변경으로 취급하지 않으며 커밋에서 제외하고 종료 전 원복한다. 안전한 분리·원복을 보장할 수 없으면 구현을 중단한다.

### Task 1: linked worktree와 전용 Unity Editor·MCP 바인딩 확정

**Files:**
- Inspect: `ProjectSettings/ProjectVersion.txt`
- Modify: 없음

- [ ] **Step 1: 실행 루트가 linked worktree인지 물리 경로로 판별한다**

Run:

```bash
pwd -P
git rev-parse --show-toplevel
git rev-parse --git-dir
git rev-parse --git-common-dir
git rev-parse --show-superproject-working-tree
```

Expected: 물리 프로젝트 경로가 `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/game-scene-emoji-card-placement`이고, 물리 `git-dir`와 `git-common-dir`가 서로 달라 실행 루트가 `linked_worktree`로 판별된다. 경로가 다르거나 판별 결과가 모순되면 구현을 중단한다.

- [ ] **Step 2: 요구 Unity 버전과 전용 Editor 실행 조건을 확인한다**

Run:

```bash
sed -n '1,20p' ProjectSettings/ProjectVersion.txt
```

Expected: `m_EditorVersion: 6000.3.19f1`이 확인된다. 이 버전의 Unity Editor를 위 물리 `projectPath`로 단독 실행하거나, 같은 경로와 버전에 정확히 대응하는 기존 전용 Editor 하나만 재사용한다. 다른 checkout·worktree의 Editor, 모호한 복수 Editor 또는 batchmode로 우회하지 않는다.

- [ ] **Step 3: MCP endpoint 충돌 여부를 확인하고 처리 원칙을 기록한다**

Expected: 정상 endpoint가 전용 Editor에 연결되면 endpoint 변경 사유를 `not_changed`로 기록한다. 실제 bind 또는 병렬 port 충돌이 확인된 경우에만 대상 Editor를 별도 loopback port로 분리하며, 정확한 충돌 근거와 이전·임시 endpoint를 기록한다. 프로젝트 파일을 남기지 않고 안전하게 분리·원복할 수 없으면 구현을 중단한다.

- [ ] **Step 4: 프로젝트 custom tools와 실행 인스턴스를 순서대로 조회한다**

Run with Unity MCP resources:

```text
read mcpforunity://custom-tools
read mcpforunity://instances
```

Expected: custom tools의 프로젝트별 추가 규칙을 먼저 확인한다. 인스턴스 목록에서 `projectRoot`가 위 물리 worktree 경로와 exact match하는 후보를 찾고, 실행 시 표시된 정확한 `Name@hash`와 물리 `projectRoot`를 작업 기록에 남긴다. exact match 후보가 없거나 하나로 확정되지 않으면 구현을 중단하며 목록 첫 항목을 임의 선택하지 않는다.

- [ ] **Step 5: exact-match 인스턴스를 고정하고 준비 상태를 재검증한다**

Run with Unity MCP: Step 4에서 기록한 실측 `Name@hash`를 `set_active_instance`의 값으로 전달한 뒤 `project/info`와 `editor/state` 리소스를 읽는다.

Expected: 실행 시 실측한 정확한 `Name@hash`로 인스턴스를 고정하고, `project/info`의 물리 `projectRoot`가 대상 worktree와 exact match하며 `editor/state`의 `ready_for_tools=true`임을 기록한다. 어느 값도 임의로 만들지 않으며 exact match 또는 ready 게이트가 실패하면 구현 서브 에이전트를 파견하지 않고 중단한다. 이후 지원되는 모든 MCP 호출에는 이 실측 `Name@hash`를 명시한다.

### Task 2: GameScene 현황과 배치 근거 조사

**Files:**
- Inspect: `Assets/_Game/Scenes/GameScene.unity`
- Modify: 없음

- [ ] **Step 1: 고정된 인스턴스에서 GameScene을 로드하고 저장하지 않는다**

Run with Unity MCP scene management using the exact instance fixed in Task 1:

```text
load Assets/_Game/Scenes/GameScene.unity
query active scene
```

Expected: 활성 씬 경로가 정확히 `Assets/_Game/Scenes/GameScene.unity`이다. 이 조사 Task에서는 오브젝트 생성·수정·삭제와 씬 저장을 하지 않는다.

- [ ] **Step 2: hierarchy를 페이지 단위로 조회해 기존 `world_card` 2개를 식별한다**

Run with Unity MCP:

```text
get GameScene hierarchy with page_size=50; follow next_cursor until null
get components for each world_card candidate with include_properties=false first
inspect only the required ItemPickup and NetworkObject properties
```

Expected: 기존 `world_card` 계열 인스턴스가 정확히 2개인지 확인하고 각 hierarchy path, position, prefab 연결, `ItemPickup.m_itemData`, `NetworkObject` 상태를 작업 기록에 남긴다. 2개가 아니거나 프리팹·데이터를 정확히 식별할 수 없으면 임의 해석하지 않고 구현을 중단한다.

- [ ] **Step 3: 이모지 데이터 4종과 `world_card` 프리팹을 실제 프로젝트 자산으로 확인한다**

Run with Unity MCP asset search:

```text
search Assets/_Game/Prefabs/world_card.prefab
search Assets/_Game/Data/Items/EmojiCards/Emoji_00_Exclamation.asset
search Assets/_Game/Data/Items/EmojiCards/Emoji_01_Question.asset
search Assets/_Game/Data/Items/EmojiCards/Emoji_11_Left.asset
search Assets/_Game/Data/Items/EmojiCards/Emoji_13_Confirm.asset
```

Expected: 프리팹 하나와 네 ScriptableObject의 실제 GUID·타입을 확인한다. 누락, 중복 또는 타입 불일치가 있으면 대체 자산을 추측하지 않고 중단한다.

- [ ] **Step 4: hierarchy와 Scene View를 함께 사용해 4개 권역을 실측한다**

Expected: 주요 맵 동선, 문, 플레이어 시작 지점, 금고와 금고 접근로, 벽·장식물·바닥 높이를 hierarchy와 Scene View에서 확인한다. 네 권역의 경계와 권역별 후보 지점 3개를 실제 월드 좌표로 작업 기록에 남기되, 문·스폰·금고 접근로의 이동 및 상호작용 공간을 침범하지 않는 지점만 선택한다. 현재 계획에 좌표를 발명하지 않으며 실측값을 기록할 수 없으면 구현을 중단한다.

### Task 3: 카드 12장 균등 배치

**Files:**
- Modify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: 기존 카드 2개를 최종 수량에 포함한 배치표를 확정한다**

Expected: 다음 불변 조건을 동시에 충족하는 배치표를 작업 기록에 작성한다.

```text
최종 카드 수: 12
Emoji_00_Exclamation: 3
Emoji_01_Question: 3
Emoji_11_Left: 3
Emoji_13_Confirm: 3
권역 1: 3
권역 2: 3
권역 3: 3
권역 4: 3
기존 카드 2개: 위 12장에 포함
각 권역: 종류를 섞고 한 종류만 몰아두지 않음
```

Expected: 기존 2개의 재배치 또는 `m_itemData` 재연결 필요 여부가 표에 명시되고, 종류별 합계와 권역별 합계가 모두 12이다.

- [ ] **Step 2: 기존 카드 2개의 이름·데이터·위치를 배치표에 맞춘다**

Run with Unity MCP/Editor API only:

```text
rename the two existing world_card prefab instances
assign each ItemPickup.m_itemData to the exact measured emoji asset
set each transform to the measured position, approximately 0.5m above its measured floor
```

Expected: 이름은 해당 종류에 맞는 `EmojiCard_<종류>_01`부터 `EmojiCard_<종류>_03` 중 배치표의 고유 번호를 사용하고, 이름의 종류와 `ItemPickup.m_itemData`가 일치한다. YAML은 직접 편집하지 않는다.

- [ ] **Step 3: `world_card` 프리팹 인스턴스 10개를 batch로 생성한다**

Run with Unity MCP `batch_execute` and the exact instance fixed in Task 1:

```text
instantiate Assets/_Game/Prefabs/world_card.prefab for the ten remaining rows in the measured placement table
apply the measured names, transforms, and ItemPickup.m_itemData assignments in the same bounded batch
```

Expected: 신규 10개와 기존 2개를 합쳐 정확히 12개가 된다. 모든 인스턴스가 기존 `world_card` 프리팹 연결과 기존 자동 획득·네트워크 구성을 유지하며, 이름은 네 종류 각각 `_01`, `_02`, `_03`이 한 번씩 존재한다. batch 일부가 실패하면 남은 항목을 임의로 추정하지 않고 실제 hierarchy 상태를 재조회한다.

- [ ] **Step 4: Scene View에서 배치 간섭을 확인하고 필요한 카드만 조정한다**

Expected: 모든 카드가 실측 바닥에서 약 `0.5m` 높이이며 벽·장식물 내부에 겹치지 않고, 문 개폐, 플레이어 시작 지점, 금고 접근로와 주요 통행 폭을 침범하지 않는다. 변경은 간섭이 확인된 카드 transform에만 제한하며 맵 구조와 주변 오브젝트는 수정하지 않는다.

### Task 4: Fusion `NetworkObject` 베이크와 씬 저장

**Files:**
- Modify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: 현재 Editor가 지원하는 Fusion 베이크 진입점을 먼저 조사한다**

Run with Unity MCP:

```text
read available menu items and project custom tools
search existing project Editor tooling for the supported Fusion NetworkObject scene bake entrypoint
```

Expected: 현재 Editor가 실제로 노출한 메뉴 또는 프로젝트 기존 도구에서 씬 `NetworkObject` 베이크 진입점을 확인하고 정확한 메뉴명·경로를 작업 기록에 남긴다. 메뉴명을 추측하거나 존재하지 않는 경로를 실행하지 않는다. 지원 경로를 확정할 수 없으면 구현을 중단한다.

- [ ] **Step 2: 확인된 기존 진입점으로 NetworkObject 베이크를 실행한다**

Run: Step 1에서 실제 확인한 Fusion 베이크 메뉴 또는 프로젝트 도구를 Unity Editor에서 실행한다.

Expected: 베이크가 오류 없이 완료되고 12개 카드의 `NetworkObject`가 유효한 씬 오브젝트 상태를 갖는다. 베이크 중 오류가 발생하면 성공으로 보고하지 않고 Console과 변경 파일을 확인한다.

- [ ] **Step 3: GameScene을 저장하고 동일 씬을 다시 로드한다**

Run with Unity MCP:

```text
save active scene
reload Assets/_Game/Scenes/GameScene.unity
query active scene and card hierarchy
```

Expected: 저장과 재로드가 성공하고 활성 씬이 GameScene이며 카드 12개가 유지된다. 다른 씬이나 프로젝트 파일은 저장하지 않는다.

- [ ] **Step 4: 재로드 후 `NetworkObject`와 SortKey 유효성을 검사한다**

Expected: 카드 12개 각각에서 `NetworkObject` 컴포넌트와 베이크된 SortKey가 누락·중복·무효 상태가 아닌지 Inspector/직렬화 상태로 확인한다. 기존 씬 오브젝트의 네트워크 ID나 프리팹 오버라이드가 카드 배치 범위 밖에서 변경되지 않았는지도 diff와 함께 확인한다.

### Task 5: 씬 정적 계약 검증

**Files:**
- Inspect: `Assets/_Game/Scenes/GameScene.unity`
- Modify: 없음

- [ ] **Step 1: hierarchy와 Inspector에서 최종 수량·이름·데이터 계약을 집계한다**

Expected:

```text
전체 EmojiCard_*: 12
종류별: 각각 3
각 종류의 suffix: _01, _02, _03 각 1개
각 이름의 종류: ItemPickup.m_itemData의 실제 이모지 데이터와 일치
모든 항목: world_card prefab instance
```

Expected: 하나라도 불일치하면 완료로 간주하지 않고 Task 3의 해당 카드만 교정한 뒤 Task 4 베이크·저장·재로드부터 다시 수행한다.

- [ ] **Step 2: Scene View와 기록된 배치표로 권역·간섭 계약을 확인한다**

Expected: 네 권역에 각각 정확히 3장이 있고, 각 카드가 기록된 실측 지점과 약 `0.5m` 높이를 유지하며 문·플레이어 시작 지점·금고 접근로를 방해하지 않는다.

- [ ] **Step 3: Git diff로 변경 파일과 변경 성격을 제한한다**

Run:

```bash
git status --short
git diff --name-only
git diff -- Assets/_Game/Scenes/GameScene.unity
```

Expected: 구현 변경 파일은 정확히 `Assets/_Game/Scenes/GameScene.unity` 하나뿐이고 diff가 카드 배치·데이터 연결·Fusion 베이크 결과에 한정된다. 다른 파일이 변경되었으면 출처를 확인하고, 사용자 변경은 건드리지 않으며 이번 구현으로 생긴 범위 밖 변경만 안전하게 원복할 수 있을 때 원복한다. exact one-file 조건을 만들 수 없으면 커밋하지 않고 보고한다.

이 Task의 확인은 Inspector와 씬 직렬화 계약에 대한 정적 검증이며 EditMode·PlayMode·런타임·멀티플레이·시각 검증을 대신하지 않는다.

### Task 6: 동일 worktree Editor 컴파일 오류 확인

**Files:**
- Inspect: 대상 Unity Editor Console
- Modify: 없음

- [ ] **Step 1: 동일 worktree의 고정 MCP identity를 다시 확인한다**

Run with Unity MCP: Task 1에서 기록한 실측 `Name@hash`를 `set_active_instance`의 값으로 다시 전달한 뒤 `project/info`와 `editor/state` 리소스를 읽는다.

Expected: 물리 `projectRoot`가 대상 linked worktree와 exact match이고 `ready_for_tools=true`이다. identity가 달라졌거나 연결이 끊겼으면 컴파일 증거를 수집하지 않고 Task 1의 전체 바인딩 순서를 다시 수행한다.

- [ ] **Step 2: 에셋 새로고침 후 컴파일 완료까지 대기한다**

Run with Unity MCP:

```text
refresh assets
poll editor/state until isCompiling=false and ready_for_tools=true
```

Expected: 같은 전용 Editor에서 컴파일이 끝난다. 컴파일이 끝나지 않거나 MCP identity가 바뀌면 성공으로 보고하지 않는다.

- [ ] **Step 3: 같은 Editor Console의 Error 로그를 확인한다**

Run with Unity MCP:

```text
read Console filtered to Error after compilation completes
```

Expected: Console compile error가 `0`개다. 오류가 있으면 정확한 오류를 기록하고 완료·통과로 보고하지 않는다.

- [ ] **Step 4: 요청하지 않은 검증을 `not_run`으로 기록한다**

Expected:

```text
EditMode: not_run
PlayMode: not_run
런타임 자동 획득: not_run
멀티플레이 동기화: not_run
시각 검증: not_run
Player Build: not_run
```

사용자가 요청하지 않은 테스트나 빌드를 실행하지 않으며, 위 항목을 통과로 해석하지 않는다.

### Task 7: 최종 diff 검증과 범위 제한 커밋

**Files:**
- Stage: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: diff 형식과 exact changed-file 조건을 최종 확인한다**

Run:

```bash
git diff --check
git status --short
git diff --name-only
```

Expected: `git diff --check` 출력이 없고 종료 코드가 `0`이며, 구현 변경 파일이 정확히 `Assets/_Game/Scenes/GameScene.unity` 하나다.

- [ ] **Step 2: GameScene 하나만 명시적으로 stage한다**

Run:

```bash
git add -- Assets/_Game/Scenes/GameScene.unity
git diff --cached --name-only
git diff --cached --check
```

Expected: staged 파일이 정확히 `Assets/_Game/Scenes/GameScene.unity` 하나이고 cached diff check가 통과한다. `git add .` 또는 `git add -A`는 사용하지 않는다.

- [ ] **Step 3: 범위가 드러나는 한국어 메시지로 커밋한다**

Run:

```bash
git commit -m "게임 씬에 핵심 이모지 카드 배치"
```

Expected: 커밋이 성공하고 커밋 SHA가 출력된다.

- [ ] **Step 4: 커밋 후 상태와 변경 파일을 확인한다**

Run:

```bash
git status --short --branch
git show --stat --oneline --name-only HEAD
```

Expected: 대상 브랜치에 커밋이 생성되고 해당 커밋의 파일이 `Assets/_Game/Scenes/GameScene.unity` 하나다. 관련 없는 사용자 변경이 있었다면 그대로 보존되며 별도로 보고한다.

## 자체 검토 체크리스트

- [ ] 설계의 최종 12장, 4종 각 3장, 4개 권역 각 3장, 기존 2개 포함 조건이 Task 2·3·5에 모두 반영되었는지 확인한다.
- [ ] `world_card`, `ItemPickup.m_itemData`, `NetworkObject`, SortKey, 네 이모지 asset 이름이 전 Task에서 일관적인지 확인한다.
- [ ] 미결정 표식, 나중 구현 지시, 임의 좌표, 임의 `Name@hash`, 추측한 Fusion 메뉴명 같은 placeholder 또는 발명한 사실이 없는지 검색한다.
- [ ] 구현 변경 파일이 `Assets/_Game/Scenes/GameScene.unity` 하나뿐이며 코드·프리팹·ScriptableObject·다른 씬·테스트로 범위가 확대되지 않았는지 확인한다.
- [ ] 정적 계약과 컴파일 Console 확인을 EditMode·PlayMode·런타임·멀티플레이·시각·Player Build 증거로 과장하지 않았는지 확인한다.
- [ ] YAML 직접 편집 금지, Unity MCP/Editor API 전용 변경, `batch_execute` 활용, Fusion 진입점 선확인 게이트가 빠짐없이 포함되었는지 확인한다.
