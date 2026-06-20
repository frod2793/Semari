# 멀티플레이어 세션 관리 및 플레이 데이터 흐름 분석 명세서

본 문서는 Fusion(Photon) 네트워크 프레임워크를 기반으로 구축된 프로젝트의 세션(방) 생성, 대기방 관리, 씬 전환, 그리고 인게임 캐릭터 스폰에 이르는 데이터 흐름과 로직 안정성을 검수하고 구조화한 설계 명세서입니다.

---

## 1. 네트워크 시스템 아키텍처 개요

프로젝트의 네트워크 아키텍처는 **VContainer**를 통한 의존성 주입(DI) 하에 **MVVM 패턴**을 준수하여 설계되었습니다. UI 상태 제어(Lobby/Waiting Room)와 실제 네트워크 엔진(NetworkRunner) 간의 결합도가 완전히 분리되어 있어 유지보수성과 확장성이 높습니다.

### 1.1. 주요 컴포넌트 역할
1. **NetworkManager**
   - Fusion의 `NetworkRunner` 생명주기를 캡슐화하고 관리하는 핵심 매니저입니다.
   - 로비 입장, 세션(방) 생성 및 입장, 씬 로드 요청을 중재합니다.
   - `INetworkRunnerCallbacks`를 구현하여 플레이어 조인/리브 및 네트워크 입출력을 제어합니다.
2. **NetworkPlayerInfo**
   - 세션에 참가한 각 플레이어의 고유 정보(닉네임 등)를 동기화하고 보존하는 `NetworkBehaviour`입니다.
   - `DontDestroyOnLoad`로 지정되어 씬 전환 시에도 파괴되지 않고 데이터를 유지합니다.
3. **LobbyViewModel**
   - 로비 UI의 비즈니스 로직과 화면 전환 상태를 관리하는 순수 C# 클래스(POCO)입니다.
   - `NetworkManager`의 세션 이벤트를 구독하여 로딩 및 화면 분기를 제어합니다.
4. **RoomWaitingPanelViewModel**
   - 대기실의 실시간 상태(방 이름, 참가자 수, 플레이어 정보 캐시)를 주기적으로 갱신하는 뷰모델입니다.
   - `NetworkPlayerInfo.SpawnedInstances` 정적 리스트를 통해 가비지 컬렉션(GC) 할당 없이 실시간 참가 상태를 수집합니다.
5. **PlayerSpawner**
   - 인게임 씬 로드가 확정된 직후 기동하는 스폰 제어 컴포넌트입니다.
   - 서버 권한으로 각 접속 플레이어에 대응되는 아바타 프리팹을 생성하고, 의존성을 다시 주입(DI 해소)한 뒤 네트워크 오너십을 바인딩합니다.
6. **GameManager**
   - 인게임 세션의 진행 상태(`GameState`)와 제한 시간 타이머(`TickTimer`)를 관리합니다.
   - 로비에서 주입받은 세션 속성(`TestMode` 등)에 맞추어 인게임 흐름을 제어합니다.

---

## 2. 클래스 다이어그램 (Class Diagram)

각 컴포넌트 간의 참조 및 의존성 주입 관계는 다음과 같습니다. VContainer DI 컨테이너를 통해 주입되는 의존성은 실선 화살표로 표현하였습니다.

```mermaid
classDiagram
    direction TB

    class IObjectResolver {
        <<interface>>
        +Inject(object obj)
        +InjectGameObject(GameObject go)
    }

    class NetworkManager {
        -NetworkRunner m_runner
        -SessionContextService m_sessionContext
        -IObjectResolver m_container
        -Dictionary~PlayerRef, NetworkObject~ m_spawnedPlayerInfos
        +LocalNickname : string
        +LocalInput : PlayerInputHandler
        +IsTestMode : bool
        +JoinLobbyAsync() UniTask
        +StartGameAsync(GameMode mode, string sessionName) UniTask
        +LeaveSession() UniTask
        +LoadGameScene(int sceneIndex)
    }

    class NetworkPlayerInfo {
        +Nickname : NetworkString~_16~
        +NetworkManagerInjected : NetworkManager
        +SessionContext : SessionContextService
        +RPC_SetNickname(string name)
        +OnNicknameChangedCallback()
        +static SpawnedInstances : List~NetworkPlayerInfo~
    }

    class PlayerSpawner {
        -NetworkManager m_networkManager
        -IObjectResolver m_resolver
        -Dictionary~PlayerRef, NetworkObject~ m_spawnedCharacters
        +GameStarted : bool
        +SpawnAllPlayers()
        +SpawnPlayer(PlayerRef player) UniTaskVoid
        -TryConnectToScenePlayer(PlayerRef player) UniTask~bool~
    }

    class GameManager {
        +CurrentState : GameState
        +StateTimer : TickTimer
        -m_isTestMode : bool
        +StartGame()
        +EndGame()
        -UpdateGameState()
    }

    class LobbyViewModel {
        -LobbyUIModel m_model
        -NetworkManager m_networkManager
        -RoomWaitingPanelViewModel m_roomWaitingViewModel
        +EnterLobby()
        +StartHostGame()
        +CreateRoom(string roomName)
        +JoinSession(SessionInfo session)
        -WaitForRoomReadyAsync() UniTaskVoid
    }

    class RoomWaitingPanelViewModel {
        -NetworkManager m_networkManager
        -SessionContextService m_sessionService
        -Dictionary~PlayerRef, NetworkPlayerInfo~ m_playerInfoCache
        +StartViewModelLoop()
        +StopViewModelLoop()
        +UpdateRoomState()
        +RequestStartGame()
        +RequestLeaveRoom()
    }

    %% 관계 및 의존성 구조 정의
    NetworkManager --> IObjectResolver : 의존성 컨테이너 소유
    NetworkManager ..> NetworkPlayerInfo : Spawn & VContainer 주입 연계
    NetworkPlayerInfo --> NetworkManager : DI 주입
    NetworkPlayerInfo --> SessionContextService : DI 주입
    
    LobbyViewModel --> NetworkManager : 참조 및 이벤트 구독
    LobbyViewModel --> RoomWaitingPanelViewModel : 내부 생명주기 관리
    
    RoomWaitingPanelViewModel --> NetworkManager : 참조 및 세션 제어
    RoomWaitingPanelViewModel ..> NetworkPlayerInfo : SpawnedInstances를 통한 정적 정보 참조
    
    PlayerSpawner --> NetworkManager : DI 주입
    PlayerSpawner --> IObjectResolver : DI 주입 (스폰된 아바타의 의존성 해소용)
    PlayerSpawner ..> NetworkManager : OnSceneLoadDone 이벤트 수신 시 기동
    
    GameManager --> NetworkManager : Runner 및 세션 프로퍼티 참조
```

---

## 3. 시퀀스 다이어그램 (Sequence Diagram)

다음은 로컬 플레이어가 로비 화면에서 닉네임을 변경하고 방(세션)을 생성/참가한 뒤, 인게임 씬으로 로딩되어 최종 캐릭터 아바타가 스폰되는 비동기 제어 시퀀스 흐름입니다.

```mermaid
sequenceDiagram
    autonumber
    actor Client as "로컬 플레이어 (View)"
    participant LobbyVM as "LobbyViewModel"
    participant RoomVM as "RoomWaitingPanelVM"
    participant NetMgr as "NetworkManager"
    participant Runner as "NetworkRunner (Fusion)"
    participant PlayerInfo as "NetworkPlayerInfo"
    participant Spawner as "PlayerSpawner (In-Game)"

    Note over Client, LobbyVM: [1단계: 로비 진입 및 닉네임 설정]
    Client->>LobbyVM: 닉네임 입력 및 저장 (Enter)
    LobbyVM->>NetMgr: LocalNickname 갱신 설정
    NetMgr->>NetMgr: SessionContextService 동기화 및 LocalPlayer 정보 갱신

    Note over Client, Runner: [2단계: 방 생성 / 참가 요청]
    Client->>LobbyVM: 방 생성 버튼 클릭 (CreateRoom)
    LobbyVM->>LobbyVM: UI 상태를 LoadingPanel로 즉시 전환
    LobbyVM->>NetMgr: StartGameAsync(GameMode.Host, roomName, properties) 호출
    NetMgr->>Runner: InitializeRunnerAsync() 실행
    NetMgr->>Runner: NetworkRunner.StartGame(args) 호출
    Runner-->>NetMgr: StartGame 완료 리턴 (result.Ok)

    Note over NetMgr, LobbyVM: [3단계: 방 입장 성공 및 데이터 동기화 대기]
    NetMgr-->>LobbyVM: OnJoinedSessionEvent 트리거
    LobbyVM->>LobbyVM: WaitForRoomReadyAsync() 비동기 진입 (대기 루프 시작)
    
    rect rgb(240, 248, 255)
        Note over NetMgr, PlayerInfo: [서버 측 동작] OnPlayerJoined 콜백 수신
        NetMgr->>Runner: runner.Spawn(m_playerInfoPrefab) 호출
        Runner-->>PlayerInfo: NetworkPlayerInfo 동적 인스턴스화
        NetMgr->>NetMgr: VContainer를 통해 PlayerInfo에 의존성(Inject) 주입
        PlayerInfo->>PlayerInfo: SpawnedInstances 정적 리스트 등록
        PlayerInfo->>Runner: RPC_SetNickname(myNick) 호출하여 세션 전체에 닉네임 브로드캐스팅
    end

    LobbyVM-->>LobbyVM: runner.SessionInfo 및 ActivePlayers 복제 확인 완료
    LobbyVM->>LobbyVM: UI 상태를 RoomWaiting Panel로 전환
    LobbyVM->>RoomVM: StartViewModelLoop() 호출 (1초 주기 Refresh)

    loop 1초 주기 갱신
        RoomVM->>RoomVM: CachePlayerInfos() 실행 (NetworkPlayerInfo.SpawnedInstances 조회)
        RoomVM-->>Client: OnRoomDataUpdated / OnPlayerListUpdated 실시간 UI 갱신
    end

    Note over Client, Spawner: [4단계: 게임 시작 및 인게임 아바타 스폰]
    Client->>RoomVM: 시작 버튼 클릭 (RequestStartGame - 호스트만 가능)
    RoomVM->>NetMgr: LoadGameScene(GameSceneIndex) 호출
    NetMgr->>Runner: LoadScene(SceneRef) 호출
    Runner-->>NetMgr: OnSceneLoadDone 수신 (모든 클라이언트 동시 씬 로드)
    NetMgr-->>Spawner: OnSceneLoadDoneEvent 전파
    
    rect rgb(255, 240, 245)
        Note over Spawner, Runner: [서버 측 동작] SpawnAllPlayers 실행
        Spawner->>Runner: runner.Spawn(m_playerPrefab, spawnPos) 호출
        Runner-->>Spawner: 플레이어 아바타 인스턴스 반환
        Spawner->>Spawner: VContainer IObjectResolver를 활용하여 아바타 스크립트 컴포넌트에 의존성 주입
        Spawner->>Runner: runner.SetPlayerObject(player, avatar) 바인딩 수행
        Spawner->>Runner: AssignInputAuthority(player) 지정 완료
    end
```

---

## 4. 데이터 흐름 및 로직 안정성 진단 결과

문서 작성 및 검수 과정에서 도출된 핵심 안정성 제어 장치는 다음과 같습니다.

### 4.1. 널 참조 방지 (Null Reference Prevention)
- **현상**: 네트워크 세션 조인 시 다른 사용자의 동기화가 느려 `OnPlayerJoined` 시점에 해당 액터의 `NetworkPlayerInfo` 컴포넌트 혹은 인벤토리 데이터베이스가 존재하지 않을 수 있습니다.
- **해결 방안**: 
  - `NetworkManager.cs` 내에서 `m_playerInfoPrefab` 스폰 전에 `m_playerInfoPrefab != default` 비교 구문을 보강하여 미배치 에셋 참조를 완전히 차단했습니다.
  - `RoomWaitingPanelViewModel`에서 `NetworkPlayerInfo.SpawnedInstances`를 읽어올 때 `info != null && info.Object != null` 구조로 안전성을 더블 체킹합니다.

### 4.2. 단위 테스트 환경의 안전한 격리
- **현상**: 테스트 러너를 통해 핫바 기믹이나 인벤토리 검증을 기동할 때, 테스트 대상 코드 내의 `Shutdown()` 또는 로비 전환 처리가 돌면 테스트 실행 환경 씬이 강제로 닫혀 에러가 유발될 수 있습니다.
- **해결 방안**:
  - `NetworkManager`에 `IsTestMode` 필드를 추가하여, 테스트 모드 진행 시에는 `OnShutdown` 콜백 내에서 `SceneManager.LoadScene(m_lobbySceneIndex)`의 무조건적인 기동을 차단(우회)함으로써 테스트 시나리오 종료 후의 무결성을 확보했습니다.

### 4.3. GC (가비지 컬렉션) 최소화
- **현상**: 대기실 UI 갱신 등 1초 주기로 발생하는 화면 리프레시 루프에서 `FindObjectsByType`과 같이 힙 할당을 과하게 일으키는 API를 남용할 시 성능 저하 및 프레임 드랍이 누적됩니다.
- **해결 방안**:
  - `NetworkPlayerInfo` 스폰 시 `SpawnedInstances` 정적 리스트를 두어 자가 등록/제거를 수행하도록 구현하였으며, `RoomWaitingPanelViewModel`은 이 캐시 리스트를 `for` 루프 인덱스로 순회하여 가비지 생성을 `Zero (0)`로 최적화했습니다.
