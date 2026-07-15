# 네트워크 개선 구현 검수 보고서

검수일: 2026-07-15  
작성자: 윤승종  
기준 문서: `docs/NetworkArchitectureSpec.md`

## 계획 대비 구현 매핑

| 계획 항목 | 상태 | 구현 근거 |
|---|---|---|
| 연결 상태 FSM | 완료 | `NetworkConnectionStateModel` |
| 명시적 네트워크 작업 결과 | 완료 | `NetworkOperationResult` |
| Runner 작업 직렬화 | 완료 | `NetworkManager.m_runnerOperationGate`, 중복 시작 상태 |
| 빠른 호스트 생성 | 완료 | `LobbyViewModel.StartHostGame` |
| 설정형 방 생성 | 완료 | 방 이름, 비밀번호, 최대 인원, 빠른 참가 허용 UI 및 DTO |
| 방 목록 필터 | 완료 | 공개, 열림, 정원, Waiting 상태 검사 |
| 빠른 참가 정책 | 완료 | 허용된 공개 비잠금 대기방만 선택, 자동 생성 금지 |
| 비밀번호 서버 검증 | 완료 | SHA-256 호스트 해시와 Fusion Connection Token |
| 대기실 프로필 준비 장벽 | 완료 | `ProfileReady` 확인 후 대기실 진입 |
| 플레이어 준비 상태 | 완료 | 서버 권한 RPC와 전원 준비 시작 조건 |
| 안전한 씬 전환 | 완료 | `RoomPhase.LoadingGame`, 중복 시작 차단 |
| 인게임 지연 참가 차단 | 완료 | `PlayerSpawner.m_allowLateJoin = false` |
| 롤백 안전 입력 | 완료 | 직전 버튼 상태 `[Networked]` 저장 |
| 플레이어 Transform 단일 권한 | 완료 | Player 프리팹 루트 NetworkTransform 1개 |
| Fusion 물리 Runner 구성 | 완료 | 런타임 `RunnerSimulatePhysics3D`, `SyncTransforms` |
| 정상 퇴장 후 로비 복귀 | 완료 | 세션 종료, 로비 재참가, UI 메인 패널 복귀 이벤트 |
| 호스트 이탈 복구 | 완료 | 검증되지 않은 호스트 승격 대신 안전한 로비 복구 |
| 실제 2클라이언트 지연 매트릭스 | 수동 검증 필요 | 별도 빌드 2개와 네트워크 시뮬레이션 환경 필요 |

## 아키텍처 검수

- View는 Model을 직접 참조하지 않고 ViewModel 명령과 상태 이벤트만 사용한다.
- 세션 생성 옵션은 `RoomCreateOptionsDTO`로 전달한다.
- 빠른 참가와 방 접근 검증은 인터페이스 기반 순수 C# 정책으로 분리했다.
- VContainer는 씬 View를 `RegisterComponentInHierarchy`로 등록한다.
- 신규 Singleton 패턴, `async void`, Unity Object 대상 널 조건부 연산자는 없다.
- 서드파티 Photon/Fusion 원본은 수정하지 않았다.

## 경계 조건 검수

- 연속 클릭은 중복 작업 결과로 거절한다.
- 잘못된 비밀번호, 정원 초과, 시간 초과를 실패 결과로 반환한다.
- 대기실 동기화 시간 초과 시 실제 세션을 종료하고 로비에 복귀한다.
- 정상 퇴장과 비정상 종료를 별도 경로로 처리한다.
- 호스트 종료와 `OnShutdown` 중복 복구는 원자적 상태 값으로 차단한다.
- 인게임 중 참가 경쟁 조건은 씬 인덱스와 게임 시작 상태로 재검사한다.

## 자동 검증 결과

| 검증 | 결과 |
|---|---|
| Unity 스크립트 컴파일 | 오류 0건 |
| EditMode | 76/76 통과 |
| PlayMode | 29/29 통과 |
| 플레이어 NetworkTransform | 루트 1개 |
| 로비 신규 SerializeField | 전부 할당 |
| 공개 Password 속성 | 없음 |
| 네트워크 물리 보간 | 통과 |
| 플레이어 입력 및 애니메이터 파라미터 | 통과 |

테스트 러너가 EditMode 직후 첫 PlayMode 전체 실행에서 기존 SetUp NullReference 연쇄 실패를 한 차례 보였으나, 대표 테스트 단독 실행과 PlayMode 전체 재실행은 모두 통과했다. 기능 단위 실패가 아니라 테스트 환경 상태 오염으로 분류한다.

## 잔여 검증

코드 및 단일 에디터 자동화 범위의 구현은 완료되었다. 아래 항목은 실제 네트워크 품질 판정을 위한 배포 전 수동 검증이다.

1. Host 빌드와 Client 빌드를 별도 프로세스로 실행한다.
2. RTT 0ms, 100ms, 200ms 조건에서 이동, 점프, 웅크리기, 킥을 각 30회 반복한다.
3. 패킷 손실 1%, 3%, 5% 조건에서 원샷 행동 중복과 누락을 기록한다.
4. 준비 버튼 동시 입력과 씬 전환 도중 참가 요청을 검증한다.
5. 대기실과 인게임에서 호스트 프로세스를 종료하고 두 클라이언트의 로비 복구를 확인한다.

## 결론

승인된 네트워크 로직 사양은 코드, 씬 참조, 프리팹 구성 및 자동 테스트 범위에서 구현되었다. 실제 회선 조건의 두 클라이언트 위치 오차 수치는 별도 멀티 프로세스 QA 결과로 확정해야 한다.
