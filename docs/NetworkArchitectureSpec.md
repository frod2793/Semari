# 네트워크 아키텍처 및 로직 사양서

작성자: 윤승종  
최종 수정일: 2026-07-15

## 1. 목표

로비 진입부터 방 생성, 방 목록, 빠른 참가, 대기실, 게임 씬 전환, 인게임 동기화, 연결 종료 복구까지 하나의 명시적인 네트워크 생명주기로 관리한다. UI는 ViewModel 명령만 호출하며, Fusion 세션과 Runner 조작은 `NetworkManager`가 단일 진입점으로 담당한다.

## 2. 연결 상태 FSM

`NetworkConnectionStateModel`은 다음 상태를 관리한다.

1. `Idle`
2. `JoiningLobby`
3. `Lobby`
4. `CreatingRoom`
5. `JoiningRoom`
6. `RoomWaiting`
7. `LoadingGame`
8. `InGame`
9. `Disconnecting`
10. `Recovering`

Runner 생성, 시작, 종료 요청은 비동기 게이트로 직렬화한다. 모든 작업은 `NetworkOperationResult`를 반환하여 성공, 실패, 취소, 중복 거절을 UI가 구분할 수 있게 한다.

## 3. 로비 명령 사양

### 빠른 방 생성

- 자동 생성한 방 이름으로 Host 세션을 시작한다.
- 기본 정원은 4명이다.
- 비밀번호는 없다.
- 빠른 참가를 허용한다.

### 설정형 방 생성

- 사용자가 방 이름, 비밀번호, 최대 인원 2~8명, 빠른 참가 허용 여부를 지정한다.
- 비밀번호 원문과 해시는 공개 Session Property에 저장하지 않는다.
- 잠금 여부만 `IsLocked`로 공개한다.
- 참가 시 Connection Token을 호스트가 검증한다.

### 방 목록

- `IsVisible`, `IsOpen`, 정원, `RoomPhase`를 검사한다.
- 진행 중이거나 로딩 중인 방은 참가 대상으로 표시하지 않는다.

### 빠른 참가

- `AllowQuickJoin == 1`
- `RoomPhase == Waiting`
- `IsLocked != 1`
- 공개, 열림, 정원 미달
- 조건을 만족하는 방이 없으면 자동 생성하지 않고 실패 결과를 반환한다.

## 4. 세션 공개 속성

| 키 | 의미 |
|---|---|
| `HostName` | 호스트 표시 이름 |
| `RoomPhase` | Waiting, LoadingGame, InGame |
| `AllowQuickJoin` | 빠른 참가 허용 여부 |
| `IsLocked` | 비밀번호 필요 여부 |
| `RoomDisplayName` | 사용자 표시 방 이름 |
| `RoomVersion` | 호환 버전 |
| `TestMode` | 테스트 세션 여부 |

`Password` 속성은 사용하지 않는다.

## 5. 대기실 준비 장벽

`NetworkPlayerInfo.RoomState`는 다음 순서로 전환한다.

`Connected → ProfileReady → Ready → SceneLoading → SceneLoaded → Spawned`

- 닉네임 RPC가 서버에 반영되면 `ProfileReady`가 된다.
- 준비 버튼은 Input Authority에서 서버 권한 RPC로 요청한다.
- 호스트는 모든 활성 플레이어가 `Ready`일 때만 게임을 시작할 수 있다.
- 시작 시 세션 `RoomPhase`를 `LoadingGame`으로 바꾸어 신규 참가를 차단한다.
- 인게임 씬 로드 완료 시 `InGame`, 캐릭터 생성 완료 시 `Spawned`로 전환한다.

## 6. 인게임 동기화 규칙

- 플레이어 프리팹에는 루트 `NetworkTransform` 하나만 둔다.
- 모델 자식의 시각 회전은 애니메이션 View가 담당하며 별도 NetworkTransform을 사용하지 않는다.
- 이동, 점프, 웅크리기, 발차기 버튼의 직전 틱 상태는 `[Networked]` 프로퍼티로 저장하여 롤백 재시뮬레이션 결과를 동일하게 유지한다.
- 모든 입력은 `OnInput`에서 `NetworkInputData`로 묶어 Fusion 틱에 전달한다.
- 게임 시작 후 지연 참가는 기본적으로 차단한다.

## 7. 물리 동기화 규칙

- 상호작용 물체는 `NetworkRigidbody3D`와 시각 보간 자식을 사용한다.
- 물리 루트의 Unity Rigidbody 보간은 `None`으로 유지하고 Fusion 보간 대상을 사용한다.
- `AddForce`, `isKinematic`, 스폰 및 데스폰은 State Authority에서만 수행한다.
- 런타임 Runner 생성 시 `RunnerSimulatePhysics3D`와 `ClientPhysicsSimulation.SyncTransforms`를 함께 구성한다.

## 8. 종료 및 복구 정책

- 정상 퇴장은 `LeaveSession`으로 Runner를 종료하고 세션 캐시를 정리한 뒤 로비에 다시 참가한다.
- 비정상 종료와 호스트 이탈은 `Recovering` 상태로 전환한다.
- 현재 정책은 검증되지 않은 즉석 호스트 승격 대신 안전한 로비 복구를 사용한다.
- 복구 시 실패 Runner 파기, 인증 및 입력 캐시 정리, 로비 씬 복귀, 세션 로비 재참가를 순서대로 수행한다.

## 9. UI 참조

### CreateRoomPanelView

- `m_roomNameInput`
- `m_passwordInput`
- `m_allowQuickJoinToggle`
- `m_maxPlayersInput`
- `m_confirmCreateButton`
- `m_cancelCreateButton`

### RoomWaitingPanelView

- `m_roomNameText`
- `m_playerCountText`
- `m_playerListContent`
- `m_playerItemPrefab`
- `m_readyButton`
- `m_readyButtonText`
- `m_startGameButton`
- `m_leaveButton`

### RoomPasswordPanelView

- `m_panelRoot`
- `m_roomNameText`
- `m_passwordInput`
- `m_submitButton`
- `m_cancelButton`

모든 참조는 `TitleScene`에 연결되어 있으며 PlayMode 회귀 테스트로 검증한다.

## 10. 검증 기준

- Unity 컴파일 오류 0건
- EditMode 전체 테스트 통과
- PlayMode 전체 테스트 통과
- Player 프리팹 NetworkTransform 1개
- 잠금방 공개 속성에 비밀번호 원문 없음
- 대기실 신규 UI 참조 누락 없음
- Fusion 네트워크 물리 보간 대상 누락 없음

실제 배포 전에는 별도 빌드 두 개로 Host와 Client를 실행하고 RTT 0ms, 100ms, 200ms 및 패킷 손실 조건에서 위치, 원샷 행동, 준비 상태, 씬 전환, 호스트 종료 복구를 반복 검증한다.
