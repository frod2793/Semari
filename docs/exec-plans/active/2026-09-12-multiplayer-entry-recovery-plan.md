# 멀티플레이 참가 차단·씬 전환 실패 복구 계획

> 구현자는 승인 후 superpowers:subagent-driven-development 절차와 프로젝트 하네스를 적용한다. 현재는 계획 승인 대기이며 제품 구현 승인이 아니다.

## 목표·권한

방 생성/참가 흐름의 두 정적 리뷰 지적을 수정한다. 로딩 중 신규 참가를 서버에서 거부하고, 씬 로드 요청의 동기 실패 후 기존 대기실에서 다시 시작할 수 있게 한다. 실제 멀티플레이 재현은 아직 수행하지 않았다.

- 프로젝트: `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`. 현재 프로필 `confirmed`; MVVM / VContainer / UniTask / DOTween / URP / Windows / Unity 6000.3.19f1.
- source_root: `Assets/_Game`; test_root: `Assets/_Game/Tests`, `Assets/_Game/Scripts/Editor`. 이전 normal_checkout 기록은 있으나 구현 파견 직전 물리 루트와 Git 실행 루트 유형을 다시 확인한다. 현재 Git 명령 실행 없음.
- 이번 허용: 이 계획 문서 작성과 로컬 읽기. 제품·테스트·씬·프리팹·설정 수정, Unity·Console·외부 서비스 실행, 커밋 없음. 문서 컴파일 N/A; tests/runtime/Windows/build/lint/CI not_run.
- 계획 및 제안 제품 변경은 Editor 비의존(기존 C# 로직만, 직렬화 표면 불변). 계획 단계 Editor identity N/A. 기존 그래프 조회와 실제 코드 대조를 재사용하며 그래프 재생성 없음.
- 범위 제외: 호스트 마이그레이션 도입, 방 정원/비밀번호 정책 변경, 인게임 카드·단서 수정, 패키지 추가, 새 워크트리 자동 생성. 이전 인게임 7/7 통과는 이번 멀티플레이 변경의 검증 증거가 아니다.

## 근거와 후보 파일

경로의 `S`는 `Assets/_Game/Scripts`, `T`는 `Assets/_Game/Tests`다. 구현 승인 목록은 아래 기존 5개 파일이며 추가 파일은 범위 재검토 후 결정한다.

| 파일 | 역할 / 변경 목적 |
|---|---|
| `S/02_Network/NetworkManager.cs` | Unity/Fusion 어댑터. `LoadGameScene:490`, `UpdateRoomPhase:603`, `OnConnectRequest:1121`의 권위 연결·복구 공통 경계 |
| `S/02_Network/RoomSessionPolicy.cs` | Pure C# 정책. 기존 세션 상태/접근 정책 옆에 필요한 최소 참가 판정 함수만 추가; 새 서비스/인터페이스 없음 |
| `S/06_UI/Lobby/RoomWaitingPanelViewModel.cs` | MVVM ViewModel. `RequestStartGame:148`이 `LoadGameScene` 실패 결과를 소비하고 기존 대기실 상태 이벤트를 갱신 |
| `T/EditMode/NetworkManagerLifecycleTests.cs` | 기존 중복 게이트·stale Runner·씬 완료 테스트 재사용 및 실패 복구/참가 판정 회귀 정의 추가 |
| `T/Tests/RoomWaitingPanelViewModelTest.cs` | 기존 SetUp/TearDown·Dispose 구성을 재사용하고 호스트/준비 및 시작 실패 재시도 테스트를 새로 정의(기존 테스트가 해당 경계를 검증한다고 주장하지 않음) |

`T/Tests/NetworkRoomLockAndJoinTest.cs:135,157`은 비밀번호 검증 함수 테스트이며 원격 참가를 증명하지 않는다. 기존 `S/02_Network/PlayerSpawner.cs:473`의 인게임 사후 강퇴는 유지하되 로딩 시작 시점의 차단을 대신한다고 판단하지 않는다.

## M1 — 서버 참가 승인 경계 수정

근거: `LoadGameScene:512`는 공개 RoomPhase만 LoadingGame으로 바꾼다. `OnConnectRequest:1123`은 비밀번호만 검사하며 `Scripts` 범위에서 SessionInfo.IsOpen 설정 경로를 찾지 못했다. 로비 목록 필터는 이미 받은 목록에서 늦게 보내는 참가 요청을 막지 못한다.

- [ ] 기존 콜백 `OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)`에서 현재 Runner 일치, 서버 권한, 씬 전환 게이트 미점유, 권위 대기 상태를 확인한 뒤 기존 비밀번호 검증을 실행한다. 불명확한 진행 상태는 거부한다. 최초 호스트 생성 시 상태 초기화 순서를 확인하여 정상 첫 참가를 막지 않는다.
- [ ] `UpdateRoomPhase`에서 대기 상태는 방 입장 가능, LoadingGame/InGame은 입장 불가로 SessionInfo.IsOpen을 맞춘다. 상태 변경 직후 공개 속성 반영 지연에도 안전하도록 로컬 권위 상태/기존 전환 게이트를 판정 근거로 사용한다. 공개 RoomPhase만 다시 읽어 차단 완료라고 간주하지 않는다.
- [ ] 방 생성, 정상 게임 종료 후 대기실 복귀, 실패 복원, 세션 정리에서 동일 참가 상태가 일관되게 초기화/복원되도록 기존 호출자를 한 번씩 확인한다. IsVisible 정책은 변경하지 않는다.
- [ ] 회귀 정의: 대기+정상 비밀번호 허용; 오답 거부; 로딩 게이트 점유/인게임/stale Runner 거부; 로비 복귀 후 정상 재허용. 승인 함수가 실제 OnConnectRequest에서 사용됨을 검수한다.

완료조건: 정상 방 생성/참가는 유지되고, 시작 요청 수락부터 게임 종료까지 신규 참가 승인 경계가 닫힌다. 기존 사후 강퇴만으로 완료 처리하지 않는다. 잠금방 비밀번호 원문을 공개 속성에 추가하지 않는다.

## M2 — 씬 로드 요청 실패 복원 및 UI 결과 처리

근거: `NetworkManager.cs:512`~516에서 방·플레이어·연결 상태를 변경하지만 `:519`~523은 게이트만 해제한다. `RoomWaitingPanelViewModel.cs:165`는 반환 결과를 무시한다.

- [ ] 전환 게이트 획득 후 첫 변경 전에 현재 Runner, 방 상태/입장 가능 여부, ConnectionState, 동일 Runner의 유효 NetworkPlayerInfo별 RoomState를 임시 스냅샷으로 보관한다. 모든 참가자를 임의로 Ready 처리하지 않는다.
- [ ] `LoadGameScene(int sceneIndex)`의 동기 예외 경로에서 살아 있는 동일 Runner/플레이어만 이전 값으로 복원한다. 복원 중 오류가 나도 finally에서 게이트를 반드시 해제하고 실패 결과를 반환한다. 입장 재개는 상태 복원 이후 마지막에 수행한다. 원상 복구 자체가 불가능하면 방을 닫은 채 기존 로비 복구 경로로 넘기고 정상 대기 복구라고 보고하지 않는다.
- [ ] 성공한 비동기 씬 로드의 이후 실패와 즉시 요청 예외를 구분한다. 이번 복원은 요청 수락 전 동기 실패 대상이며, 진행 중인 씬을 임의로 되돌리지 않는다. 성공 경로는 기존 OnSceneLoadDone 완료 처리와 게이트 해제를 유지한다.
- [ ] `RequestStartGame()`에서 NetworkOperationResult를 검사한다. 실패는 기존 한국어 진단과 UpdateRoomState 이벤트로 대기실을 갱신하고 다시 시작 가능하도록 한다. 중복 요청 거부는 이미 진행 중인 첫 전환을 취소하거나 복원하지 않는다. 새 UI 패널/직렬화 참조는 추가하지 않는다.
- [ ] 회귀 정의: 로드 호출 직전 예외를 유도하여 방/연결 상태 및 서로 다른 참가자 Ready/ProfileReady 값이 그대로 복원됨을 확인; 게이트 재획득 가능; stale/despawned 참가자 제외; 성공 시 조기 복원 없음; 복원 실패 시 입장 재개 없음. 기존 메서드에 좁은 내부 콜백 경계가 필요하면 같은 파일에만 두며 테스트용 우회 로직을 만들지 않는다.

완료조건: 동기 로드 실패 후 기존 준비 상태가 보존되고 재시도가 가능하다. 실패 결과가 UI에서 처리되며 새 전환/다른 Runner의 상태를 이전 스냅샷으로 덮어쓰지 않는다.

## 실행 순서·검증 명세

구현은 한 명이 M1 → M2 순차 수행한다. NetworkManager.cs와 NetworkManagerLifecycleTests.cs는 같은 작성자가 소유한다. 공유 파일 동시 쓰기는 금지하고, 독립 읽기 리뷰만 병행 가능하다. 구현자/터미널은 승인 후 현재 가용 상태로 지정하며 과거 터미널을 재사용한다고 가정하지 않는다. 예상 구현·정적 검수 60~90분, 실제 Host/Client 재현 시간은 별도다.

1. 승인된 5파일 범위와 9필드 전달 패킷을 확정한다. 구현 서브 에이전트가 자기 루트 AGENTS.md를 직접 재독하고 MVVM/Core/Optimization/Profiles, Karpathy·ponytail을 적용한다.
2. 기존 테스트 파일에 위 경계별 회귀 정의를 추가하고 최소 공통 경계만 수정한다. 메인 에이전트가 실제 호출자·초기 호스트 생성·복귀·중복 요청을 정적 리뷰한다.
3. 제품 구현 승인 후 필수 컴파일은 프로젝트 하네스의 Unity CLI 단일 경로를 사용한다. 같은 물리 root/6000.3.19f1에서 CLI status → exact editor_status → list 확인 후 등록된 recompile 명령을 사용한다. 바인딩 불가 시 하네스 background 경로를 적용한다. 다른 Editor 또는 과거 MCP 증거를 사용하지 않는다.
4. focused 테스트 실행은 별도 실행 권한이 있을 때만: NetworkManagerLifecycleTests, RoomWaitingPanelViewModelTest와 기존 NetworkRoomLockAndJoinTest. 실제 테스트 진입점/필터는 실행 당시 Unity CLI 등록 명령으로 확정한다. 현재 전부 not_run이며 RED/GREEN을 주장하지 않는다.
5. 실제 Windows Host 1 + Client 1 재현은 별도 요청 시: 정상 생성/참가, 비밀번호 오답 후 정답 재시도, 호스트 시작과 클라이언트 참가 경합, 로딩 요청 실패 후 재시작, 대기실 복귀 후 재참가. 실제 네트워크 외부 연결과 Player Build는 이번 계획 작성 권한에 포함되지 않는다.

## 상태 체크리스트

- [x] 정적 조사에 근거한 두 문제와 정확한 수정 후보 정의
- [x] 계획 문서 작성·내용 자체 검수
- [ ] 사용자 전체 구현 승인 및 구현자 지정
- [ ] M1/M2 구현·메인 독립 정적 리뷰·같은 루트 컴파일
- [ ] 별도 승인된 실행 검증 및 결과 기록(현재 tests/runtime/Windows/build/lint/CI not_run)

전체 기능 마일스톤/Player Build 계획이 아닌 두 버그의 개별 Task 계획이다. build_authority/change-id/prebuild/built 증거는 이번 범위 N/A이며 CI/Approve/Merge/Done 전환 및 completed 이동을 하지 않는다. 정책 선택을 반복 질문할 미결정 사항은 없으며, 전체 제품 구현 승인만 남는다.
