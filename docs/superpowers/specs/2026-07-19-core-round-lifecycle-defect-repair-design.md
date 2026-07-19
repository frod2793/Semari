# 코어 라운드 수명주기 결함 수정 설계

**작성일:** 2026-07-19
**대상 프로젝트:** GW_Devpirot
**범위:** 기존 타이머 기반 라운드의 씬 전환, 종료, 로비 복귀, 플레이어 준비 장벽

## 1. 목표

신규 개인 단서·금고·체포·탈출 기능을 추가하기 전에 현재 코어 수명주기를 안정화한다.

```text
방 대기
→ 게임 씬 로드
→ 모든 활성 플레이어 캐릭터 준비
→ Playing 및 미션 분배
→ 라운드 타이머 만료
→ 가방 정리와 Ending 전환
→ 로비 씬 로드
→ 같은 세션의 방 대기 상태 복구
```

이 단계는 기존 `GameState.Waiting/Playing/Ending`, 180초 라운드, 5초 종료 연출, 지갑 보존 정책을 유지한다. 목표 기반 승패 상태는 후속 코어 라운드 루프 구현 단계에서 추가한다.

## 2. 확인된 결함

### 2.1 씬 전환 게이트 미해제

`NetworkManager.LoadGameScene`은 `m_gameStartOperationState`를 사용해 중복 요청을 차단하지만 정상적인 씬 로드 완료 시 값을 해제하지 않는다. 게임 씬 진입 이후 `GameManager.ReturnToLobby`가 같은 API를 호출하면 기존 요청이 진행 중인 것으로 판단되어 로비 복귀가 거부될 수 있다.

### 2.2 로비 복귀 상태 미정의

현재 씬 전환 API는 모든 목적지를 `RoomPhase.LoadingGame`, `PlayerRoomState.SceneLoading`, `NetworkConnectionState.LoadingGame`으로 처리한다. 로비 씬 로드 완료 후 `OnSceneLoadDone`에도 로비 분기가 없어 방 상태와 연결 상태가 인게임 값으로 남을 수 있다.

### 2.3 부분 스폰 상태의 미션 조기 확정

`MissionManager`는 `ActivePlayers`가 한 명이라도 있으면 현재 찾을 수 있는 `PlayerMissionHandler`만으로 미션을 분배하고 완료 플래그를 기록한다. 네트워크 캐릭터가 늦게 준비된 참가자는 이번 라운드의 개인 정보를 받지 못할 수 있다.

### 2.4 통합 회귀 검증 부재

가방 정리와 `StageEndTransition`의 순수 동작은 검증하지만, 실제 타이머 만료부터 로비 복귀 완료까지 이어지는 전체 수명주기 검증은 없다.

## 3. 설계 원칙

- 수정 범위는 기존 코어 수명주기 결함에 한정한다.
- 씬 전환의 시작·완료·실패가 하나의 소유자와 하나의 게이트를 사용한다.
- 목적지 씬 인덱스로 완료 상태를 결정하고 게임 진입과 로비 복귀를 명시적으로 분기한다.
- 미션 분배는 활성 참가자 전원의 유효한 PlayerObject와 `PlayerMissionHandler`가 준비된 뒤 한 번만 실행한다.
- 서버 권위 상태만 변경하며 클라이언트는 복제된 상태를 소비한다.
- 새 개인 단서, 금고, 체포, 탈출 타입은 이 단계에서 만들지 않는다.
- 기존 공개 자동화 JSON `ProtocolVersion = 1`은 변경하지 않는다.

## 4. 씬 전환 경계

### 4.1 단일 전환 API

기존 호출 호환성을 위해 `LoadGameScene(int sceneIndex)` 시그니처는 유지하되 내부 의미를 네트워크 씬 전환 요청으로 정리한다. 요청 시 다음을 수행한다.

1. Runner 실행·서버 권위를 검사한다.
2. 원자적 게이트 획득에 실패하면 요청을 거부한다.
3. 목적지가 `GameSceneIndex`이면 게임 진입 준비 상태를 기록한다.
4. 목적지가 `LobbySceneIndex`이면 방 대기 복귀 준비 상태를 기록한다.
5. 지원하지 않는 씬 인덱스는 게이트를 획득하기 전에 거부한다.
6. `Runner.LoadScene` 호출이 동기적으로 실패하면 게이트와 상태를 복구한 뒤 오류를 기록한다.

게임 진입 요청 시 기존 상태를 유지한다.

- `RoomPhase.LoadingGame`
- 모든 PlayerInfo: `PlayerRoomState.SceneLoading`
- 연결 상태: `NetworkConnectionState.LoadingGame`

로비 복귀 요청은 빠른 참가 대상이 되지 않도록 로드 중에는 `RoomPhase.LoadingGame`을 유지한다. 씬 로드 완료 후에만 방 대기 상태로 공개한다.

### 4.2 씬 로드 완료

`OnSceneLoadDone`은 실제 활성 씬 인덱스를 기준으로 완료 상태를 적용한다.

게임 씬:

- `RoomPhase.InGame`
- PlayerInfo: `PlayerRoomState.SceneLoaded`
- 연결 상태: `NetworkConnectionState.InGame`

로비 씬:

- `RoomPhase.Waiting`
- PlayerInfo: `PlayerRoomState.ProfileReady`
- 연결 상태: `NetworkConnectionState.RoomWaiting`

완료 상태 적용과 `OnSceneLoadDoneEvent` 발행이 끝난 뒤 `finally` 성격의 공통 경로에서 씬 전환 게이트를 해제한다. 따라서 이벤트 구독자가 예외를 발생시키더라도 다음 전환이 영구 차단되지 않아야 한다.

### 4.3 라운드 종료

`GameManager.EndGame`은 현재의 단일 실행 보장과 가방 정리를 유지한다. Ending 타이머 만료 후 로비 복귀 요청이 수락된 경우에만 `m_hasRequestedLobbyReturn`을 확정한다.

이를 위해 `LoadGameScene`은 요청 수락 여부를 `bool` 또는 기존 프로젝트 규칙에 맞는 `NetworkOperationResult`로 반환해야 한다. 권장안은 기존 네트워크 작업 계약과 일치하는 `NetworkOperationResult`다. 요청이 거부되면 `GameManager`는 플래그를 세우지 않고 다음 서버 틱에서 제한적으로 재시도할 수 있어야 한다.

## 5. 플레이어 준비 장벽

서버는 다음 조건을 모두 만족할 때만 미션을 생성한다.

- `GameManager.CurrentState == GameState.Playing`
- `Runner.ActivePlayers`가 비어 있지 않음
- 모든 활성 PlayerRef에 대해 `Runner.GetPlayerObject(playerRef)`가 Unity null이 아니고 유효함
- 각 PlayerObject 자식에 `PlayerMissionHandler`가 존재함
- 준비된 핸들러 수가 중복 제거된 활성 PlayerRef 수와 같음

한 명이라도 준비되지 않았다면 상태를 변경하지 않고 다음 네트워크 틱에 다시 검사한다. 성공적인 분배 이후에만 `m_hasGeneratedCurrentMission=true`를 기록한다.

연결 해제로 `ActivePlayers`에서 제거된 참가자는 다음 검사부터 요구 인원에서 제외한다. 분배 완료 후의 중도 참가 정책은 현재 `m_allowLateJoin=false`를 유지하며 이번 단계에서 변경하지 않는다.

## 6. 오류 처리

- 비서버 씬 전환 요청은 상태 변경 없이 거부한다.
- 이미 전환 중인 요청은 기존 전환을 유지하고 거부 결과를 반환한다.
- 알 수 없는 목적지 인덱스는 상태 변경 없이 거부한다.
- 씬 로드 완료 콜백은 게임·로비 이외의 씬을 성공 완료로 처리하지 않는다.
- 의존성 주입이 누락된 `NetworkManager`에서는 `GameManager`가 로비 복귀 완료 플래그를 세우지 않는다.
- 정상 완료, 동기 실패, Runner 종료 경로 모두 전환 게이트 해제 책임을 가진다.
- 재시도 로그는 매 틱 출력하지 않고 상태 변화 또는 제한된 최초 실패만 기록한다.

## 7. 테스트 전략

### 7.1 EditMode 순수 정책

씬 목적지별 완료 상태를 순수 정책으로 분리할 경우 다음을 검증한다.

- GameScene → `InGame/SceneLoaded/InGame`
- LobbyScene → `Waiting/ProfileReady/RoomWaiting`
- 알 수 없는 인덱스 → 거부

플레이어 준비 정책은 빈 집합, 부분 준비, 핸들러 누락, 전원 준비, 연결 해제 후 축소를 검증한다.

### 7.2 PlayMode 네트워크 수명주기

- 첫 게임 씬 전환 완료 후 게이트가 해제되어 두 번째 로비 전환을 수락한다.
- 중복 전환 요청은 첫 요청만 실행한다.
- 로비 완료 후 RoomPhase, PlayerRoomState, NetworkConnectionState가 방 대기 값이다.
- 일부 PlayerObject가 준비되지 않은 동안 미션을 생성하지 않는다.
- 전원 준비 후 미션을 정확히 한 번 생성하고 각 플레이어가 개인 조건을 받는다.
- `StageEndTransition`은 가방을 한 번만 정리하고 지갑을 보존한다.
- 라운드 타이머 만료 → Ending → 로비 복귀 요청이 정확히 한 번 이어진다.

### 7.3 회귀 검증

- 기존 `NetworkManagerLifecycleTests`
- 기존 `InventoryLogicPrecisionTest`
- 기존 `MultiplayerTestScenarioTests`
- Unity 스크립트 컴파일 오류 0
- 하네스 오류 0
- `git diff --check` 통과

전체 플레이어 빌드와 신규 2프로세스 라운드 스모크는 후속 목표 기반 라운드 루프 단계에서 수행한다. 다만 현재 자동화가 제공하는 기존 Host/Client 씬 전환 스모크는 가능한 환경에서 실행한다.

## 8. 비범위

- 개인 단서 재설계
- 금고와 열쇠
- 체포 마감과 오답 패널티
- 전원 탈출 판정
- 새로운 라운드 결과 enum
- HUD 신규 표현
- 재접속 복구와 호스트 마이그레이션 정책 변경
- 수동 나가기 버튼의 별도 비동기 리팩터링
- 무관한 폰트, PNG, 씬 UI 배치, Photon 또는 DecalCollider 메타 변경

## 9. 완료 기준

- 게임 씬 진입 후 라운드 종료가 같은 세션의 로비 씬 복귀로 이어진다.
- 정상 씬 로드 후 다음 전환 요청이 영구 차단되지 않는다.
- 로비 복귀 후 방, 플레이어, 연결 상태가 방 대기 계약과 일치한다.
- 활성 플레이어 전원의 캐릭터와 미션 핸들러 준비 전에는 미션을 확정하지 않는다.
- 종료 시 가방은 한 번만 비워지고 지갑은 유지된다.
- 관련 EditMode·PlayMode 테스트, Unity 컴파일, 하네스 검사가 통과한다.
- 후속 목표 기반 코어 라운드 루프 계획이 이 안정된 수명주기 API를 전제로 작성될 수 있다.
