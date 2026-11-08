# Semari 런타임 러너 검토 (2026-11-07)

기존 러너는 방 코드 입력란의 여섯 글자를 생성 완료로 취급했고, 참가 작업을 기다리지 않은 채 교환 대기를 PASS로 기록했다. 입력란의 고정 문자열만으로 실제 Photon 방이나 동료 참가를 증명할 수 없으므로 기존 실패 보고도 제품 결함으로 단정하지 않는다.

러너는 Create 요청과 Photon `InRoom`, 실제 방 이름과 어댑터의 방 이름 일치, 양수 로컬 actor를 확인한다. 두 참가 작업은 각각 25초 취소 토큰으로 직접 기다리고 결과, 연결 종료 원인과 참가 응답 코드만 기록한다. 참가 실패나 세 슬롯 미점유 시 나머지 검증은 중단되고 BLOCKED 또는 좁은 진입점에서는 NOT_RUN으로 기록된다. 교환 요청 ID와 revision은 스냅샷에서 읽으며 요청 송수신 및 패널 상태를 확인하고, 거절 후 요청 해제와 패널 닫힘이 확인돼야 P2-02가 PASS다. 전체 성공은 오류 없이 20개 항목이 모두 PASS일 때만 가능하다. P1-02와 이모지 송수신은 로컬 관측만으로 전체 동기화 PASS를 주장하지 않는다.

## 제한된 실측

- 정상 checkout `E:/Unity_workSpace/Projects/GW_Devpirot`, Unity `6000.3.26f1`, PID `49796`, port `7800`, ready, compiling false, auto tick 활성 상태에서 실행했다.
- 실제 호스트의 방 생성과 두 in-process Photon SDK peer의 `Success`, `Joined`, 응답 코드 `0`, 호스트의 세 슬롯 점유를 확인했다. 이 결과는 독립 실행 게임 클라이언트 세 개의 전체 게임 플레이 증명이 아니다.
- peer 1, peer 2, 호스트 모두 `ShutdownAsync` 완료 후 dispose했고 PlayMode 종료 후 TitleScene 한 개가 열려 있고 dirty false임을 CLI로 확인했다. PlayMode 종료와 씬 복원은 실행 래퍼의 `finally`가 수행했다. 러너 자체는 에디터 도메인 재로드 중 CLI 결과가 유실될 수 있으므로 씬 복원을 스스로 보장하지 않으며 후속 실행에도 같은 외부 finally가 필요하다.
- 제한된 참가 실행 영수증: `Temp/semari-runtime-runner/review-20261107-235022-733-499a3768cf594b50924926bb4d135a62/probe-raw.json`; 실행 당시 스크립트 SHA-256 `404D5CC56E1259E346BD96B29FB6CBB1F2D31C3287D9FB2DF7286650AFE3C331`. 씬 복원 등 원시 CLI 영수증은 같은 디렉터리에 있다.
- 실제 PNG는 모두 1920×1080이다. 1280×720으로 요청한 파일도 실제 1920×1080이므로 1280×720 증거가 아니다. 캡처 요청은 Game View 크기를 변경하지 않으며 실행별 폴더에 실제 크기와 요청 크기를 함께 기록한다.
- 참가 실측 후 추가한 방어적 판정 및 문서 주석이 포함된 최종 스크립트 SHA-256 `1F0FBE398CE32616A5A95AD3A2827CFF6D2AF367E7026691054F051AA6C73BAA`: `Temp/semari-runtime-runner/final-dryrun-20261107-235218-102-1ce46b7d641c47f486c013fbb5696c48/dry-run-raw.json`에서 오류 0으로 건식 컴파일했다. 최종 SHA 자체에 대한 실제 참가 재실행은 중복 실행을 피하려고 not_run이다.

전체 20개 재검증, P2 교환 동작의 수정 후 실제 실행, 독립 클라이언트의 렌더링과 통신, SceneReady의 실제 세 클라이언트 씬 로딩, 1280×720 캡처, Player Build, CI는 not_run이다. 기존 전체 러너의 SceneReady 주입은 수동 프로토콜 관측에 한정되고, 스크롤 및 일부 기타 PASS 조건도 전체 요구 충족을 증명하기에 불충분할 수 있어 후속 독립 검수가 필요하다. 실패 예외는 현재 타입과 스택만 기록하며 메시지 전체의 비식별 보존은 구현되지 않았다. 화면 캡처에는 게임 UI 자체가 포함되므로 배포 전 방 코드 등 표시 내용을 별도 확인해야 한다.

## 하네스와 범위

시작 시 실행 루트 `.agents/AGENTS.md`, 실제 pending 프로필, Unity CLI/worktree 지침 및 디버깅 지침을 확인했고 기존 씬, 제품 코드 및 다른 사용자 변경은 수정하지 않았다. 로컬 CLI의 일회성 참가 검증만 수행했으며 전체 테스트, 빌드, CI, git 작업과 추가 에이전트 사용은 하지 않았다.

## 2026-11-08 실행 래퍼 중간 심각도 수정

PR 30의 기존 래퍼는 `script.run`의 바깥 성공만 확인해 러너가 반환한 문자열 JSON의 오류·실패를 놓칠 수 있었다. `RunSemariUiRuntimeAudit.ps1`은 실제 영수증의 평탄한 `success/result`와 명시적인 `data.result` 외피를 각각 검증한 뒤 내부 실행 성공과 JSON 필수 필드 및 20개 요구 ID를 검사하고, `errorMessage`, `FAIL`, `BLOCKED`, 누락·중복·손상 결과를 실패로 처리한다. `PARTIAL`/`NOT_RUN`이 있는 정상 제한 관측은 별도 상태로 기록하고 전체 PASS로 표시하지 않는다.

표준 출력과 오류 출력은 동시에 비동기 파일로 수집하며 각 CLI 호출의 종료 대기는 180초, 종료 후 배출 대기는 2초로 제한한다. 시간 초과에는 해당 CLI 자식만 종료 시도하고 출력과 종료 상태를 receipt에 남긴 뒤 기존 `finally`의 PlayMode 종료·씬 복원을 수행한다. 원시 파일은 보존하되 메모리 파싱은 각 출력 64MiB를 넘으면 실패로 중단한다. 두 정리 호출에도 같은 제한이 적용된다. Unity Editor 또는 다른 프로세스를 종료하도록 변경하지 않았다.

평탄·외피 정상 결과와 내부 실패·손상·부분 관측을 다루는 `AgentScripts/TestSemariUiRuntimeAudit.ps1` fixture 소스를 작성했으나 실행하지 않았다. PowerShell 실행 파일과 `System.Management.Automation.dll`을 현재 macOS의 설치 경로 및 Spotlight에서 찾지 못해 PowerShell 파서 구문 확인과 실행 검증은 `not_run`이다. 새 런타임 감사, 외부 접속, 회귀 테스트 실행, Unity 실행·컴파일, 빌드와 CI도 `not_run`이며 기존 실측 증거를 다시 작성하거나 새 실행으로 주장하지 않는다. PowerShell이 제공된 동일 환경에서 구문 파싱과 모의 프로세스의 대용량 양방향 출력·시간 초과·중첩 JSON·정리 경로를 별도 승인 후 검증해야 한다.

## 2026-11-08 macOS PowerShell 검증 후속

위 PowerShell 미설치와 구문·fixture `not_run`은 **수정 당시의 이력**이다. 이후 사용자가 검증을 승인했고 메인이 임시 경로의 PowerShell 7.4.22로 실행한 요약 `/tmp/semari-pr30-review/native-validation-summary-20261108.json`에 따르면, `RunSemariUiRuntimeAudit.ps1`과 `TestSemariUiRuntimeAudit.ps1`의 네이티브 Parser 오류는 각각 0건이고 구문 확인과 JSON 결과 fixture는 각각 exit 0이었다.

운영 `Invoke-UnityCmd`의 AST를 그대로 추출하고 PATH에 임시 가짜 `unity`만 둔 process fixture에서 stdout과 stderr 각 2,097,152바이트를 동시에 수집했다. 실제 180초 제한 값을 변경하지 않은 시간 초과 사례는 180.0398689초에 해당 자식이 종료됐고, 부분 stdout·stderr와 `TIMEOUT; childExited=True; exitCode=137; drainCompleted=True` receipt가 보존됐으며 fixture 바깥 `finally` 플래그는 true, fixture exit은 0이었다. fixture는 `/tmp/semari-pr30-review/process-fixture-20261108/process-fixture.ps1` 및 같은 디렉터리의 가짜 CLI를 사용했다. 이 플래그는 **실제 Unity PlayMode 종료나 씬 복원 증거가 아니다**.

요약에 기록된 입력 SHA-256은 운영 래퍼 `9d2cc6a93ba716c321bbf5aad980c1794aea8a04d09b4a5cd434d128de852cbd`, JSON fixture `098c526ac7de225d8abfdef5c80e0ee5e8bec349e4f205553795bf3ffd1a754e`다. 이번 후속 문서 작업에서는 제품 소스·fixture를 수정하거나 검증을 재실행하지 않았다. 실제 Unity·Photon 감사, 실제 PlayMode 중지·씬 복원, Windows 환경 및 CI는 여전히 `not_run`이다.
