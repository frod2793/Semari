# Photon 실서버 진단 (2026-11-02)

## 범위와 환경

- 사용자 지정 기존 설정을 `PhotonRoomConfig.TryLoad`로 읽고 앱의 `CreateClient`/`CreateSettings`를 호출했다. 값이나 서버 주소는 기록하지 않았다. Realtime, 고정 리전 kr, UDP, 앱 버전은 제품 코드와 같다.
- normal checkout `E:/Unity_workSpace/Projects/GW_Devpirot`, Unity 6000.3.26f1, PID 39376, port 7800. `unity status --json`의 project와 `unity command editor status`의 projectPath가 정확히 일치하고 ready, compiling=false, stopped였다. auto tick은 이미 활성 상태였다.
- 진단 스크립트 `AgentScripts/VerifySemariPhotonLive.cs`의 최종 dry-run 컴파일 성공, diagnostics 0건. 실서버 실행도 스크립트 자체는 정상 종료했으나 아래 방 생성 실패를 성공으로 해석하지 않는다. 원시 비식별 결과: `Temp/semari-photon-live-validation.json`.

## 관측 결과

- 독립 클라이언트 3개 모두 설정 로드, 연결 요청, 인증 응답 `230:0`, 마스터 접속에 성공했다. 따라서 이 실행의 Realtime 인증 단계에서 해당 AppId가 거부되었다는 증거는 없다.
- 첫 클라이언트의 방 생성 요청은 마스터에서 `227:0`을 받은 뒤 게임 서버에서 `227:32752`를 받았다. SDK의 `ErrorCode.PluginReportedError` 정의는 서버 측 플러그인 또는 WebHook이 오류를 보고했다는 뜻이며 구체 원인은 이 코드만으로 확정할 수 없다. 안전을 위해 원시 서버 debug message는 수집하거나 출력하지 않았다.
- 방은 생성되지 않았고 3인 입장에 실패했다. 각 클라이언트는 finally에서 Disconnect 후 유한 시간 Service 펌프를 거쳤으며, 3개 모두 Disconnected 상태를 확인했다.
- Fusion 타입 자체의 인증 거절은 관측되지 않았다. 게임 서버의 오류를 Fusion 타입 때문이라고 단정할 증거도 없다.

## 미실행과 남은 위험

- `not_run`: 실제 `PhotonP2PSessionAdapter` 연결 및 P2P 페이로드, 3인 방 입장 이후 동작, PlayerBuild, 전체 테스트, paid/TURN 설정, 브라우저 복구, git stage/commit/push. 방 생성이 불가능하여 어댑터 및 페이로드 검증을 진행할 수 없었다.
- 다음 조사에는 서버 플러그인/WebHook 설정 및 비밀을 보호한 서버 측 진단이 필요하다. 이 결과는 Player 환경이나 P2P 통신의 성공을 증명하지 않는다.

## 실패 사례 기록

- status: collected; 증상: `CreateGame` 서버 응답 32752; 환경: Unity Editor Realtime UDP kr; 원인: 미확정, SDK는 서버 플러그인 또는 WebHook 오류로 정의. 해결: 미적용; 검증: 동일 조건 재실행에서 코드 관측 (첫 실행은 클라이언트별 코드 직렬화 누락), 서버 설정 변경 및 해결 재검증 `not_run`; 재발 방지: 비식별 응답 코드 보존; 승격 상태: 미승격. 허용된 파일 범위 때문에 별도 트러블슈팅 사례 파일은 만들지 않았다.
- CLI의 이전 별칭 `editor_status` 및 `set_autotick`은 `REMOTE_COMMAND_NOT_FOUND`를 반환했고 CLI가 안내한 `editor status`, `editor set_auto_tick`으로 확인했다. 스크립트 중간 편집의 컴파일 오류는 수정 후 최종 dry-run과 실행에서 diagnostics 0건을 확인했다.

## 하네스 준수

`.agents/AGENTS.md`, 실제 pending 프로필, core/optimization, Karpathy, Unity CLI/worktree 가이드를 직접 읽었다. 승인된 진단·보고 경로만 수정했고 Unity CLI를 사용했으며 사용자 설정과 씬·제품 코드·서드파티를 수정하지 않았다. 독립 리뷰는 코디네이터가 수행하며, 미승인 검증은 실행하지 않았다.


## 추가 3인 재검증 (동일 날짜)

- 동일 물리 경로의 유일한 Editor PID 39376, port 7800, Unity 6000.3.26f1, ready / compiling=false / stopped 확인 후 auto-tick 활성 상태를 확인했다. `unity list`는 이 설치에서 알 수 없는 명령이었고, 실제 `unity command`를 명시 경로로 사용했다.
- 스크립트 dry-run 컴파일 성공, diagnostics 0건. 첫 실행에서 동적 스크립트의 중첩 결과가 `JsonUtility`에 의해 누락되어 실측을 보존하지 못했다. 코디네이터가 직렬화 수정 후 재실행을 허용했고 개별 시도와 클라이언트를 명시 직렬화한 최종 dry-run도 diagnostics 0건이었다.
- 재실행에서 제품 옵션 1회 및 실패 후 최소 `RoomOptions` (`MaxPlayers=3`) 1회 모두 독립 클라이언트 3개가 마스터에 접속했다. 각각 마스터 생성 응답 `227:0` 이후 게임 서버 `227:32752`를 받아 방 생성에 실패했고 모든 클라이언트가 finally 이후 Disconnected였다. 최소 옵션도 실패하므로 제품 커스텀 속성만이 원인이라는 가설은 지지되지 않으나, 이것만으로 서버 정책을 확정하지 않는다.
- `OperationResponse.DebugMessage`는 메모리에서 AppId, GUID, 주소 패턴을 제거하고 허용된 공통 진단 단어 외에는 마스킹했다. 두 시도의 안전한 결과는 `[redacted] plugin`이며, 식별자와 자격 증명을 남기지 않기 위한 보수적인 필터 때문에 세부 원인을 식별할 수 없다. 플러그인 관련 서버 오류라는 관측 이상으로 추정하지 않는다. 비식별 원시 결과: `Temp/semari-photon-live-validation.json`.
- `not_run`: 3인 동일 방 입장, 이벤트 왕복, 실제 `PhotonP2PSessionAdapter` 및 P2P 페이로드는 방 생성 실패로 검증하지 못했다. PlayerBuild, 전체 테스트, paid/TURN 및 서버 설정 변경도 수행하지 않았다. 서버 측 플러그인 설정의 비밀을 보호한 별도 진단이 필요하며 제품 호환성은 미확인이다.
- 실패 사례: status `collected`; 증상 `227:32752`, 안전 메시지 `[redacted] plugin`; 환경 Editor Realtime kr UDP; 원인 미확정; 해결 미적용; 검증 제품 및 최소 옵션 각각 실패, 서버 측 해결 재검증 `not_run`; 재발 방지 비식별 결과 보존; 승격 미승격. 트러블슈팅 색인을 확인했으며 허용된 파일 범위 때문에 별도 사례 파일은 만들지 않았다.
- 하네스 준수: 실행 루트의 `.agents/AGENTS.md`, 실제 pending 프로필, Core/Optimization, Karpathy, Unity CLI/worktree 가이드를 직접 읽고 승인된 두 파일만 수정했다. Unity CLI와 지정 Editor를 사용하고 범위 밖 테스트 및 설정 변경을 하지 않았으며, 독립 정적 리뷰는 코디네이터가 담당한다.

## 독립 리뷰 후속: 서버 오류 문구 확인

- `unsupported`를 안전 단어 목록에 추가하고 원문에서 `Unsupported Plugin` 포함 여부만 대소문자 무시 불리언으로 분류했다. 제품 전용 진입점을 추가해 기존 제품·최소 비교 결과 `Temp/semari-photon-live-validation.json`을 보존하고 최소 옵션을 반복하지 않았다.
- 동일 Editor PID 39376, port 7800, Unity 6000.3.26f1, 정확한 프로젝트 경로, ready / compiling=false / stopped 및 auto-tick을 확인했다. 제품 전용 진입점 dry-run 컴파일은 diagnostics 0건이고 제품 조건은 1회 실행했다.
- 클라이언트 3개 모두 마스터 접속 후 생성자는 게임 서버에서 `227:32752`, 안전 메시지 `unsupported plugin`, `unsupportedPlugin=true`를 관측했다. 세 클라이언트 모두 finally에서 연결 종료를 확인했다. 서버가 해당 플러그인을 지원하지 않는다는 오류를 보고한 것은 확인했으나, 정확한 서버 설정이나 해결책은 이 응답만으로 확정하지 않는다.
- 이번 비식별 결과는 `Temp/semari-photon-product-followup.json`에 별도 보존했다. 3인 입장, 이벤트 왕복, 실제 어댑터와 P2P는 방 생성 실패로 `not_run`이며, PlayerBuild 및 서버 설정 변경도 `not_run`이다. 제품 호환성은 여전히 미확인이고 서버 측 확인과 독립 리뷰가 남았다.
- 하네스: 이번 Task 시작 전 `.agents/AGENTS.md`를 재독하고 기존 pending 프로필과 승인 경계를 유지했다. 지정된 두 지속 파일만 수정하고 Unity CLI를 사용했으며 트러블슈팅 관측은 이 보고서에 기록했다.
