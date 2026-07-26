# Room Game Emoji Multiplayer Test Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 실제 Host/Client Standalone Development Build로 방 접속, GameScene 진입, 2인 스폰과 양방향 이모지 동기화를 검증하고 재현 가능한 증거를 보존한다.

**Architecture:** 기존 `MultiplayerTestOrchestrator`가 새 macOS Development Build를 만들고 두 프로세스를 고유 Fusion 세션으로 실행한다. 각 `MultiplayerTestAgent`는 프로덕션 네트워크 API와 복제 상태를 관측하며, 최종 판정은 실행별 JSON·로그 아티팩트를 교차 확인한다.

**Tech Stack:** Unity 6000.3.19f1, Photon Fusion 2, VContainer, UniTask, NUnit, macOS Standalone Development Build

## Global Constraints

- 테스트 대상 워크트리는 `.worktrees/room-waiting-button-scale-hover`다.
- 실제 Unity 인스턴스의 `projectRoot`가 대상 워크트리와 일치해야 한다.
- Build Settings의 활성 씬은 `TitleScene`, `GameScene`, `OutGameScene`이며 GameScene 인덱스는 `1`이다.
- 기존 빌드를 재사용하지 않고 `Build And Run 2-Player Smoke`로 새 Development Build를 생성한다.
- Host 1개와 Client 1개만 실행하며 기대 인원은 정확히 `2`다.
- 전체 10개 상호작용 phase를 실행하고 방·인게임·이모지 결과를 핵심 증거로 별도 보고한다.
- 위치 허용 오차는 `0.10m`, 회전 허용 오차는 `2.0°`다.
- 실패 아티팩트와 실행 폴더를 삭제하거나 덮어쓰지 않는다.
- 테스트 실패가 발견되면 원인 분석까지만 수행하고 제품 코드 수정은 별도 승인 전에는 하지 않는다.
- 기존 `.DS_Store` 변경은 스테이징하거나 수정하지 않는다.

---

### Task 1: 대상 인스턴스와 사전 조건 검증

**Files:**
- Read: `ProjectSettings/EditorBuildSettings.asset`
- Read: `Assets/_Game/Scripts/Editor/MultiplayerTests/MultiplayerTestOrchestrator.cs`
- Read: `Assets/docs/03_SetupGuides/Multiplayer_Test_Automation_Guide.md`

**Interfaces:**
- Consumes: Unity MCP 인스턴스 목록, Editor 상태, Build Settings
- Produces: 검증 가능한 대상 인스턴스 ID와 빌드 사전 조건

- [ ] **Step 1: 작업 트리 상태 확인**

Run:

```bash
git status --short --branch
git rev-parse --show-toplevel
git log -1 --oneline
```

Expected: 브랜치가 `codex/room-waiting-button-scale-hover`이고 사용자 소유 `.DS_Store` 외에 미확인 변경이 없다.

- [ ] **Step 2: Unity 대상 인스턴스 확인**

Unity MCP의 `mcpforunity://custom-tools`, `mcpforunity://instances`, `mcpforunity://project/info`, `mcpforunity://editor/state`를 순서대로 읽는다.

Expected:

- Unity `6000.3.19f1`
- `projectRoot`가 대상 워크트리 절대 경로
- `ready_for_tools == true`
- `isCompiling == false`
- Play Mode가 아님

다른 프로젝트를 가리키면 테스트를 시작하지 않고 대상 워크트리 Unity를 별도로 연다.

- [ ] **Step 3: Build Settings 확인**

Run:

```bash
sed -n '1,120p' ProjectSettings/EditorBuildSettings.asset
```

Expected:

```text
index 0: Assets/_Game/Scenes/TitleScene.unity, enabled
index 1: Assets/_Game/Scenes/GameScene.unity, enabled
index 2: Assets/_Game/Scenes/OutGameScene.unity, enabled
```

- [ ] **Step 4: 컴파일 및 Console 오류 확인**

대상 Unity Editor에서 AssetDatabase 새로고침 후 컴파일이 끝날 때까지 `editor/state`를 폴링하고 Console `Error`를 읽는다.

Expected: C# 컴파일 오류 `0`.

오류가 있으면 외부 빌드와 멀티플레이 실행을 중단하고 파일·행·오류 코드를 보고한다.

---

### Task 2: 멀티플레이 자동화 계약 테스트

**Files:**
- Test: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerTestScenarioTests.cs`
- Test: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs`
- Read: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionScenario.cs`
- Read: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs`

**Interfaces:**
- Consumes: 명령행 DTO, 결과 DTO, 관측 JSON과 상호작용 판정 규칙
- Produces: 빌드 전에 검증된 2인 실행·JSON·오차 계약

- [ ] **Step 1: 대상 EditMode 테스트 실행**

Unity Test Runner 또는 Unity MCP `run_tests`로 다음 fixture 두 개만 실행한다.

```text
GW_Devpirot.Tests.MultiplayerTestScenarioTests
GW_Devpirot.Tests.MultiplayerInteractionObservationTests
```

Expected: 모든 대상 테스트 통과, 실패 `0`, 오류 `0`.

- [ ] **Step 2: 테스트 결과 증거 저장**

Test Runner 결과에서 총 테스트 수, 통과 수, 실패 수와 실행 시간을 기록한다. XML 결과가 제공되면 작업 결과 문서에서 해당 절대 경로를 참조한다.

- [ ] **Step 3: 시나리오 계약 정적 확인**

Run:

```bash
rg -n "emoji-host-attached|emoji-client-attached|PositionTolerance|RotationTolerance" \
  Assets/_Game/Scripts/99_Automation/Multiplayer
```

Expected:

- `emoji-host-attached`
- `emoji-client-attached`
- `PositionTolerance = 0.10f`
- `RotationTolerance = 2.0f`

계약 테스트나 정적 확인이 실패하면 Development Build를 만들지 않는다.

---

### Task 3: 새 Development Build와 실제 2인 스모크 실행

**Files:**
- Execute: `Assets/_Game/Scripts/Editor/MultiplayerTests/MultiplayerTestOrchestrator.cs`
- Output: `Temp/MultiplayerTests/Build/DevPirot-MultiplayerTest.app`
- Output: 실행 로그에 기록된 `Temp/MultiplayerTests/Runs/` 하위 실행 폴더

**Interfaces:**
- Consumes: 활성 Build Settings 씬, Fusion 설정, 외부 네트워크
- Produces: Host/Client 프로세스 결과와 10개 phase 아티팩트

- [ ] **Step 1: 메뉴 항목 존재 확인**

Unity 메뉴 항목 리소스를 읽고 다음 항목이 존재하는지 확인한다.

```text
GW_Devpirot/Tests/Multiplayer/Build And Run 2-Player Smoke
GW_Devpirot/Tests/Multiplayer/Stop Running Smoke
```

- [ ] **Step 2: Build And Run 실행**

Unity MCP `execute_menu_item`으로 다음 메뉴를 한 번 실행한다.

```text
GW_Devpirot/Tests/Multiplayer/Build And Run 2-Player Smoke
```

Expected:

- macOS Standalone Development Build 성공
- Host 프로세스 먼저 실행
- 약 2초 후 Client 실행
- 실행 폴더가 `Temp/MultiplayerTests/Runs/` 아래 생성되고 절대 경로가 Console에 기록됨

- [ ] **Step 3: 오케스트레이터 완료 감시**

Unity Console과 실행 폴더를 최대 70초 동안 조건 기반으로 감시한다.

성공 로그:

```text
[MultiplayerTestOrchestrator] 2인 멀티플레이 스모크 테스트를 통과했습니다.
```

실패 또는 타임아웃이면 `Stop Running Smoke`를 실행하고 생성된 Host/Client 로그와 부분 JSON을 보존한다.

- [ ] **Step 4: 프로세스 종료 확인**

오케스트레이터가 시작한 Host와 Client 프로세스가 종료되었는지 확인한다. 전역 Unity 또는 게임 프로세스를 일괄 종료하지 않는다.

---

### Task 4: 구조화 결과 판정과 핵심 경로 보고

**Files:**
- Read: Console 성공·실패 로그에 기록된 실행 폴더의 `host.json`
- Read: 같은 실행 폴더의 `client.json`
- Read: 같은 실행 폴더의 `host.log`
- Read: 같은 실행 폴더의 `client.log`
- Read: 같은 실행 폴더의 `interaction-00-*.json` through `interaction-09-*.json`

**Interfaces:**
- Consumes: 프로세스별 결과와 phase별 command/observation/verdict
- Produces: 방 접속·인게임·이모지별 근거가 분리된 최종 판정

- [ ] **Step 1: Host/Client 최종 결과 확인**

두 결과에 다음 값을 요구한다.

```text
ProtocolVersion == 1
IsSuccess == true
LastStep == "완료"
Error == ""
PlayerCount == 2
SpawnedPlayerCount == 2
SceneIndex == 1
InteractionChecksPassed == 10
InteractionChecksTotal == 10
```

- [ ] **Step 2: 방 접속과 인게임 접속 판정**

`host.log`, `client.log`와 최종 결과를 교차 확인한다.

- 동일한 `SessionName`
- Host 방 생성 성공
- Client 동일 세션 참가 성공
- 양쪽 플레이어 정보 `2`
- Ready 동기화 성공
- 양쪽 GameScene 로드 성공
- 양쪽 플레이어 스폰 `2`

- [ ] **Step 3: 이모지 양방향 동기화 판정**

다음 verdict와 양쪽 observation을 읽는다.

```text
interaction-06: emoji-host-attached
interaction-07: emoji-client-attached
```

각 phase에서 다음을 요구한다.

- Host/Client 모두 같은 NetworkObject를 관측
- 부착 상태 일치
- `PositionError <= 0.10`
- `RotationError <= 2.0`
- verdict 오류 문자열이 비어 있음

- [ ] **Step 4: 아티팩트 완전성 확인**

실행 폴더에 다음 파일이 모두 있어야 한다.

- `host.json`, `client.json`
- `host.log`, `client.log`
- `host.ready`, `client.ready`
- 10개 command JSON
- 20개 Host/Client observation JSON
- 10개 verdict JSON

Console에 기록된 실행 폴더와 일치하는 최신 폴더를 확인한 뒤 실행한다.

Run:

```bash
MULTIPLAYER_RUN_DIR="$(find Temp/MultiplayerTests/Runs -mindepth 1 -maxdepth 1 -type d -print | sort | tail -1)"
test -n "$MULTIPLAYER_RUN_DIR"
find "$MULTIPLAYER_RUN_DIR" -maxdepth 1 -type f | sort
find "$MULTIPLAYER_RUN_DIR" -maxdepth 1 -name '*.tmp-*' -print
```

Expected: 임시 게시 파일 `0`.

- [ ] **Step 5: 로그 예외 확인**

Run:

```bash
rg -n "Exception|NullReferenceException|Unhandled|Fusion.*Error|테스트 실패" \
  "$MULTIPLAYER_RUN_DIR/host.log" \
  "$MULTIPLAYER_RUN_DIR/client.log"
```

Expected: 처리되지 않은 예외와 테스트 실패 로그 `0`.

- [ ] **Step 6: 최종 보고**

다음 형식으로 결과를 보고한다.

```text
Build: PASS|FAIL
EditMode contracts: 실제 통과 수/실제 전체 수
Run directory: 오케스트레이터가 기록한 실제 절대 경로
Room connection: PASS|FAIL
GameScene connection and spawn: PASS|FAIL
Host emoji replication: PASS|FAIL, 실제 위치 오차 m, 실제 회전 오차 deg
Client emoji replication: PASS|FAIL, 실제 위치 오차 m, 실제 회전 오차 deg
Full interaction regression: 실제 통과 수/10
Unhandled exceptions: 실제 발견 개수
Not verified: 실제 UI 클릭·시각 표시, 3인 이상, 이동·점프, 이탈·재접속, 네트워크 장애
```

실패 시 최초 실패 단계, 역할, 오류 메시지와 관련 아티팩트 경로를 함께 기록한다.

---

### Task 5: 작업 트리 무결성 확인

**Files:**
- Read: Git working tree

**Interfaces:**
- Consumes: 테스트 실행 후 Unity 생성 변경
- Produces: 제품 소스 변경 없는 테스트 결과

- [ ] **Step 1: 테스트 전후 Git 상태 비교**

Run:

```bash
git status --short
git diff --check
```

Expected: 제품 코드와 씬에 새 변경이 없다. Unity가 IDE 설정, 솔루션 파일 또는 누락 에셋 `.meta`를 변경했다면 테스트 생성 변경으로 분리해 보고하고 커밋하지 않는다.

- [ ] **Step 2: 아티팩트 경계 확인**

`Temp/MultiplayerTests/Build`와 `Temp/MultiplayerTests/Runs`는 테스트 증거이며 Git 커밋 대상이 아니다. 설계·계획 문서 외에 새 커밋을 만들지 않는다.
