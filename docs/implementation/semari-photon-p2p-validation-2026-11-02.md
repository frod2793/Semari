# Photon P2P 실제 3인 검증 — 2026-11-02

## 범위 및 결과

제품 `PhotonP2PSessionAdapter` 세 인스턴스와 각각의 `P2PLinkHub`/`NativeRtcDriver`로 실제 Photon 방과 시그널링을 사용했다. 호스트와 두 클라이언트의 각 SDK에서 방 인원 3명, 서로 다른 actor, 네 `PeerReady`, 네 native peer와 각 링크 `Direct`를 확인했다. Hub `Send`와 `MessageReceived`에서 호스트↔각 클라이언트의 ctrl/state 8개 조합에 대해 발신 actor와 바이너리 본문 일치를 확인했다 (`payloadMask=255`). 헤더 epoch와 sequence는 제품이 송신 시 덮어쓰므로 본문과 타입을 비교했다. 종료 후 active 0, retired 0, queue 0, 세 큐 closed를 확인했다. 비식별 원시 결과: `Temp/semari-photon-p2p-validation.json`.

State는 client→host Input, host→client Snapshot, ctrl은 client→host LobbySelect, host→client LobbySnapshot이다. 실제 씬 전환 없이 각 Hub의 공개 barrier API로 actor, ready, generation을 설정하고 Playing phase를 부여한 transport fixture다. 따라서 실제 Photon signaling과 native 채널 transport를 검증했지만 씬 로드, 게임 시작이나 gameplay 전체를 검증한 것은 아니다. Ctrl 테스트 패킷은 제품 adapter도 수신하므로 테스트 세션의 로비 상태에 영향을 줄 수 있으며, 종료 후 폐기했다.

## 선행 서버 문제

코디네이터 제공 증거: 기존 Fusion 앱 사용 시 Unsupported Plugin을 재현했다. 공식 대시보드에서 무료 Realtime 앱을 생성하고 로컬 설정에만 새 AppId를 적용한 뒤, 별도 `VerifySemariPhotonLive.Run`에서 roomCreated, roomThree, eventRoundTrip, 세 클라이언트 master/joined/disconnected가 모두 true이고 unsupportedPlugin은 false였다. 원시 증거는 `Temp/semari-photon-live-validation.json`이며 설정 값은 이 보고서에 기재하지 않는다.

## 실행 및 제한

- 실행 루트 `normal_checkout`, 물리 경로 `E:/Unity_workSpace/Projects/GW_Devpirot`; 프로젝트 버전 6000.3.26f1. Pipeline PID 39376, port 7800, exact projectPath, Editor ready, compiling=false, stopped, auto tick=true 확인.
- `unity command script run --file AgentScripts/VerifySemariPhotonP2P.cs --entry VerifySemariPhotonP2P.Run --dry_run true --project-path E:/Unity_workSpace/Projects/GW_Devpirot --json`: 컴파일 성공, 진단 0, 66ms.
- 같은 명령에서 `--dry_run true` 제외 실제 실행: 컴파일 성공 진단 0, execute 36062ms, 결과 succeeded=true. 수동 메인 스레드 pump는 제품 ServiceLoop의 SDK Service, Hub Poll, CheckDeadlines 순서를 호출한다. 실제 Update 기반 ServiceLoop 자체의 정상 진행은 별도로 입증하지 않았다.
- 65초 본 작업 제한, 종료에 별도 10초 제한 및 finally dispose. 제품 코드, 씬, 설정, 서버는 수정하지 않았다.
- `not_run`: 실제 씬/gameplay, Player Build, 원격 장치/서로 다른 네트워크, TURN/relay, 전체 EditMode/PlayMode 및 CI. Direct 결과는 이 환경에 한정된다.

## 진단 기록

초기 링크 상태 검사에서 `Connected`만 허용하여 실패했다. 제품 구현은 연결 경로가 관측되면 `Direct` 또는 `Relayed`를 사용하므로 검사 오류였고, 세 연결 상태를 명시적으로 확인하도록 고친 뒤 네 상태 모두 Direct로 재실행 통과했다. 초기 구형 CLI 명령 `editor_status`, `set_autotick`, `list`는 현재 CLI에서 각각 이름 변경 또는 미지원으로 실패했고, `editor status`, `editor set_auto_tick`과 `unity status`로 확인했다. 문제 수집 색인을 읽었으며 수정 허용 파일 제한 때문에 별도 troubleshooting 사례는 생성하지 않았다.

## 하네스

실행 루트 `.agents/AGENTS.md`, 실제 pending 프로필, Core/Optimization, Karpathy, 현행 Unity CLI/worktree 가이드를 직접 읽고 적용했다. 승인된 두 파일만 수정하고 제품 코드·씬·로컬 설정·서버·Git을 변경하지 않았으며, 정적 리뷰는 코디네이터에게 남겼다.
