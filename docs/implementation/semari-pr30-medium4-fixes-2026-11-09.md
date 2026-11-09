# PR 30 중간 지적 4건 수정 — 2026-11-09

- M1: `RunSemariUiAfterCleanup20261108.ps1`은 기존 검증된 패턴을 재사용해 표준 출력과 오류를 동시 파일 수집하고 CLI 자식에 180초 제한 및 유한 drain을 적용한다. 시간 초과 시 해당 CLI 자식만 종료 시도하며 원시 출력과 종료 상태를 보존하고 기존 finally의 정리 호출도 같은 제한을 쓴다.
- M2: `script.run`의 평탄 또는 명시적 외피 응답을 검증하고 `FullValidationSummary.overallSuccess`, `executionInterrupted`, 20개 고유 요구 ID, 상태 및 `statusCounts`의 일치를 확인한다. FAIL/BLOCKED·누락·중복·손상·실행 중단은 실패이며 PARTIAL/NOT_RUN은 전체 PASS가 아닌 제한 관측으로 남는다. `TestSemariUiAfterCleanupAudit.ps1`은 해당 결과 형태의 회귀 명세 소스이며 실행하지 않았다.
- M3: CLI 콘솔 커서와 오류·경고 수, 실제 컴파일 성공을 관측하지 않은 보고 필드는 nullable로 두고 `consoleObservation`/`compileObservation`을 `not_run`으로 표시한다. 검증 스크립트의 중단 예외는 `executionInterrupted`에 기록한다. `EditorApplication.isCompiling=false`를 컴파일 성공 증거로 사용하지 않는다.
- M4: `LobbyView`가 기존 캔버스에 런타임 생성 TMP 안내 두 개로 세션 상태와 초대 복사 결과를 각각 표시한다. 기존 한글 폰트를 참조하고 입력을 가로막지 않으며 View의 바인딩/해제에서 이벤트와 오브젝트를 정리한다. 새 직렬화 필드나 씬·프리팹 변경은 없다.

## 확인과 제한

- linked worktree `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-pr30-medium`의 시작 상태는 clean이었고 승인된 fast-forward 후 HEAD는 `21354005f4bf8bc6acf216aa0e4311acf14deb08`다. 실제 Unity 버전은 `6000.3.26f1`, 대상 상주 Editor 0, Pipeline `0.10.0-exp.1` updateAvailable=false였다.
- PowerShell 7 파서: 운영 wrapper와 회귀 명세 두 파일 각각 오류 0, exit 0. 테스트 fixture는 실행하지 않았다.
- 동일 물리 root guard 배치 컴파일: exit 0, C# 오류 0, Tundra success, 입력 SHA-256 전후 일치. 별도 `script.run --dry-run true` AgentScripts memorycompile도 outer/inner success, diagnostics 0, 입력 해시 전후 일치다. 실 감사 본문은 실행하지 않았다.
- **범위 밖 자동 변경:** 새 worktree의 최초 Unity import 과정에서 시작 시 clean이던 `Assets/**/*.meta` 150개와 `Assets/_Game/Art_2D/Decal_card.mat` 1개가 자동으로 dirty가 됐다. 의도된 구현이 아니며 이후 코디네이터의 명시적 승인에 따라 최초 관측 이후 변경이 없음을 확인한 151개만 백업하고 시작 HEAD 바이트로 복원했다. 목록은 `/tmp/semari-pr30-medium4/unexpected-status.txt`, 백업과 복원 전후 해시는 `/tmp/semari-pr30-medium4/import-side-effects-backup/` 및 `/tmp/semari-pr30-medium4/import-side-effects-restored.json`에 보존했다.
- Unit/Integration/EditMode/PlayMode, 실제 Unity 감사·Photon/SDK 접속, UI 시각 확인, PlayerBuild, CI는 `not_run`. M4의 실제 노출·수명 및 CLI 타임아웃/다량 출력 동작은 이번 수정에서 실행 검증되지 않았다.
