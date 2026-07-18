# 멀티플레이 테스트 자동화 구성 및 사용 가이드

## 1. 문서 목적

본 문서는 GW_Devpirot 프로젝트에 구축된 **2인 멀티프로세스 멀티플레이 스모크 테스트 자동화**의 구성, 실행 절차, 내부 동작, 성공 판정, 결과 분석 및 확장 방법을 기록합니다.

이 자동화의 목적은 단일 Unity 프로세스나 Mock 환경이 아니라, 현재 Unity Editor 운영체제에 맞는 Windows, macOS 또는 Linux Standalone Development Build 두 개를 Host와 Client로 실행하여 다음 핵심 연결 경로를 반복 검증하는 것입니다.

1. Host 세션 생성
2. Client 세션 참가
3. 양쪽 `NetworkPlayerInfo` 동기화
4. Ready 상태 동기화
5. Host 권한의 GameScene 전환
6. Host와 Client 양쪽의 플레이어 캐릭터 스폰
7. 구조화된 JSON 결과 기록
8. Fusion 세션 정리 및 프로세스 종료

> 현재 자동화 범위는 **2인 접속과 인게임 플레이어 스폰부터 아래의 정확한 10개 상호작용 phase까지**입니다. 가방 아이템의 줍기·보관·용량 초과 거부와 held 상태, 경고 HUD·이동 속도, 이모지 부착, 스테이지 종료 시 가방 초기화·지갑 보존을 검증합니다. 플레이어 이동, 점프, 강제 이탈 및 재접속은 아직 포함하지 않습니다.

---

## 2. 전체 구성

### 2.1. 파일 구성

| 구분 | 경로 | 역할 |
|---|---|---|
| 런타임 진입점 | `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerTestAgent.cs` | 각 빌드 프로세스에서 Host 또는 Client 시나리오 수행 |
| 입력 DTO | `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerTestScenarioDTO.cs` | 명령행 인자 검증 및 실행 설정 전달 |
| 결과 DTO | `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerTestResultDTO.cs` | 프로세스별 결과를 JSON으로 직렬화 |
| 에디터 오케스트레이터 | `Assets/_Game/Scripts/Editor/MultiplayerTests/MultiplayerTestOrchestrator.cs` | 빌드, Host/Client 실행, 결과 감시 및 최종 판정 |
| DI 등록 | `Assets/_Game/Scripts/00_Systems/RootLifetimeScope.cs` | Development 환경에서 테스트 에이전트를 EntryPoint로 등록 |
| EditMode 테스트 | `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerTestScenarioTests.cs` | 인자 파싱과 결과 JSON 형식 검증 |

### 2.2. 책임 분리

- `MultiplayerTestOrchestrator`는 **프로세스 외부 제어자**입니다. 테스트 빌드를 만들고 두 프로세스를 시작하며 결과 파일을 감시합니다.
- `MultiplayerTestAgent`는 **프로세스 내부 실행자**입니다. 실제 프로덕션 `NetworkManager` API를 사용해 네트워크 시나리오를 수행합니다.
- `MultiplayerTestScenarioDTO`와 `MultiplayerTestResultDTO`는 Unity 오브젝트를 참조하지 않는 순수 데이터 객체입니다.
- 프로세스 간 완료 동기화는 전역 싱글톤이 아니라 실행별 결과 폴더의 `host.ready`, `client.ready` 파일을 사용합니다.

### 2.3. 의존성 주입 및 일반 실행 격리

`RootLifetimeScope`는 다음 전처리 조건에서만 `MultiplayerTestAgent`를 VContainer EntryPoint로 등록합니다.

```csharp
#if UNITY_EDITOR || DEVELOPMENT_BUILD
builder.RegisterEntryPoint<Automation.Multiplayer.MultiplayerTestAgent>();
#endif
```

에이전트가 등록되어도 명령행에 `-multiplayerTest`가 없으면 즉시 종료되므로 일반 에디터 플레이와 일반 Development Build 실행에는 테스트가 개입하지 않습니다. Release Build에는 테스트 EntryPoint 자체가 포함되지 않습니다.

---

## 3. 실행 아키텍처

```mermaid
flowchart TD
    Editor["Unity Editor 메뉴"] --> Orchestrator["MultiplayerTestOrchestrator"]
    Orchestrator --> Build["현재 Editor 플랫폼의 Standalone Development Build"]
    Orchestrator --> Host["Host 프로세스"]
    Orchestrator -->|2초 후 실행| Client["Client 프로세스"]
    Host --> Session["고유 Fusion 세션"]
    Client --> Session
    Host --> HostAgent["MultiplayerTestAgent"]
    Client --> ClientAgent["MultiplayerTestAgent"]
    HostAgent --> HostResult["host.json / host.log / host.ready"]
    ClientAgent --> ClientResult["client.json / client.log / client.ready"]
    HostResult --> Orchestrator
    ClientResult --> Orchestrator
    Orchestrator --> Verdict["양쪽 성공 여부 최종 판정"]
```

각 실행은 UTC 시각 기반의 고유 실행 ID를 생성합니다.

- 세션 이름: `GW_AUTO_<실행 ID>`
- 결과 폴더: `Temp/MultiplayerTests/Runs/<실행 ID>/`
- 빌드 폴더: `Temp/MultiplayerTests/Build/`

고유 세션과 결과 폴더를 사용하므로 이전 테스트 결과 및 실행 중인 다른 세션과의 충돌을 방지합니다.

---

## 4. 내부 실행 로직

### 4.1. 오케스트레이터 흐름

1. 실행 중인 오케스트레이터 소유 프로세스를 정리합니다.
2. Build And Run 선택 시 `EditorBuildSettings`에서 활성화된 씬으로 현재 Editor 플랫폼에 대응하는 Windows, macOS 또는 Linux Standalone Development Build를 생성합니다.
3. 실행 ID, Fusion 세션 이름, 결과 폴더를 생성합니다.
4. Host 프로세스를 먼저 시작합니다.
5. Host의 방 생성 시간을 확보하기 위해 2초 후 Client 프로세스를 시작합니다.
6. `EditorApplication.update`에서 `host.json`과 `client.json` 생성을 감시합니다.
7. 두 JSON을 현재 프로토콜 DTO로 읽고 `ProtocolVersion == 1`, `IsSuccess == true`, `InteractionChecksPassed == 10`, `InteractionChecksTotal == 10`일 때만 전체 성공으로 판정합니다.
8. 70초 이내에 양쪽 결과를 받지 못하면 오케스트레이터 타임아웃으로 실패 처리하고 소유 프로세스를 종료합니다.

### 4.2. 프로세스 내부 시나리오

Host와 Client의 `MultiplayerTestAgent`는 같은 전체 제한 시간을 공유하는 상태 기반 장벽을 순서대로 통과합니다.

| 순서 | 단계명 | 검증 내용 | 실패 예시 |
|---:|---|---|---|
| 1 | 의존성 검증 | VContainer가 `NetworkManager`를 주입했는지 확인 | `NetworkManager가 VContainer에 등록되지 않았습니다.` |
| 2 | 세션 접속 | Host는 방 생성, Client는 동일 세션 참가 | Fusion 세션 접속 실패 |
| 3 | 참가자 동기화 | 현재 Runner 소속 `NetworkPlayerInfo`가 정확히 2개인지 확인 | 참가자 정보 동기화 타임아웃 |
| 4 | 로컬 준비 설정 | 입력 권한을 가진 로컬 `NetworkPlayerInfo`를 찾아 Ready 설정 | 로컬 플레이어 정보 탐색 실패 |
| 5 | 전체 준비 확인 | Host가 모든 참가자의 Ready 상태를 확인 | Ready 동기화 타임아웃 |
| 6 | 게임 씬 전환 | Host만 `LoadGameScene()` 호출 | 씬 전환 요청 실패 또는 지연 |
| 7 | 씬 동기화 | 양쪽 프로세스에서 GameScene이 실제 로드되었는지 확인 | GameScene 로드 타임아웃 |
| 8 | 캐릭터 스폰 | 현재 Runner의 플레이어 오브젝트가 정확히 2개인지 확인 | 플레이어 스폰 타임아웃 |
| 9 | phase 00 `bag-host-unheld-store-rejected` | Host가 들지 않은 아이템을 가방에 보관할 수 없는지 확인 | 미보유 아이템 보관 허용 또는 인벤토리 변경 |
| 10 | phase 01 `bag-host-picked-with-e` | Host의 아이템 줍기, held 상태·오브젝트 ID·hold point pose 확인 | 줍기 실패, held ID 또는 pose 불일치 |
| 11 | phase 02 `bag-host-stored-with-b` | Host가 든 아이템을 가방에 보관하고 용량·지갑이 반영되는지 확인 | 월드 아이템 잔존 또는 가방 상태 불일치 |
| 12 | phase 03 `bag-client-warning-hud-and-speed` | Client의 높은 가방 사용량에서 경고 HUD와 이동 속도 배율 확인 | HUD 색상·fill 또는 속도 배율 불일치 |
| 13 | phase 04 `bag-client-picked-with-e` | Client의 아이템 줍기, held 상태·오브젝트 ID·hold point pose 확인 | 줍기 실패, held ID 또는 pose 불일치 |
| 14 | phase 05 `bag-client-over-capacity-held` | 용량 초과 보관을 거부하고 Client가 아이템을 계속 들고 있는지 확인 | 초과 보관 허용 또는 held 상태 소실 |
| 15 | phase 06 `emoji-host-attached` | Host 관측에서 이모지 투사체의 부착 상태와 pose 확인 | 부착 상태 또는 pose 동기화 불일치 |
| 16 | phase 07 `emoji-client-attached` | Client 관측에서 이모지 투사체의 부착 상태와 pose 확인 | 부착 상태 또는 pose 동기화 불일치 |
| 17 | phase 08 `stage-end-host-bag-cleared-wallet-preserved` | 스테이지 종료 후 Host 가방은 비워지고 지갑은 보존되는지 확인 | 가방 잔존 또는 지갑 변경 |
| 18 | phase 09 `stage-end-client-bag-cleared-wallet-preserved` | 스테이지 종료 후 Client 가방은 비워지고 지갑은 보존되는지 확인 | 가방 잔존 또는 지갑 변경 |
| 19 | 완료 장벽 | 양쪽이 `*.ready` 파일을 만든 뒤 상대 완료를 확인 | 상대 프로세스 조기 종료 또는 지연 |
| 20 | 결과 및 종료 | 관측값을 JSON으로 저장하고 세션 정리 후 종료 | 결과 파일 기록 또는 세션 정리 문제 |

### 4.3. Client 접속 재시도

Host는 세션 생성 실패 시 즉시 명확한 실패를 반환합니다. Client는 Host 세션이 아직 검색되지 않는 초기 경쟁 조건을 고려하여 전체 제한 시간 안에서 1초 간격으로 참가를 재시도합니다.

### 4.4. 고정 대기 대신 상태 장벽 사용

접속 이후 로직은 임의의 긴 대기 시간을 사용하지 않습니다. 100ms 간격으로 실제 네트워크 상태를 확인하며, 조건이 충족되면 즉시 다음 단계로 이동합니다.

이 방식은 느린 환경에서도 허용된 제한 시간 안에서는 안정적으로 기다리고, 빠른 환경에서는 불필요한 시간을 소비하지 않습니다.

### 4.5. Additive 씬 로드 판정

Fusion Client에서는 GameScene이 로드되어도 Unity의 Active Scene이 TitleScene으로 남을 수 있습니다. 따라서 자동화는 `SceneManager.GetActiveScene()` 비교가 아니라 다음 조건으로 실제 로드 여부를 확인합니다.

```csharp
Scene scene = SceneManager.GetSceneByBuildIndex(sceneIndex);
return scene.IsValid() && scene.isLoaded;
```

이 판정은 Fusion의 추가 씬 로드 방식에서 발생하는 거짓 실패를 방지합니다.

### 4.6. 종료 경쟁 조건 방지

먼저 검증을 끝낸 프로세스가 즉시 Fusion 세션을 닫으면 다른 프로세스의 플레이어 수 또는 스폰 수 검증이 실패할 수 있습니다. 이를 막기 위해 양쪽은 모든 검증을 통과한 뒤 역할별 완료 마커를 생성하고, 상대 마커가 확인된 후에만 결과를 저장하고 세션을 종료합니다.

또한 플레이어 수와 스폰 수는 세션 종료 전에 관측한 값을 보존하여 JSON에 기록합니다.

---

## 5. 사용 방법

### 5.1. 사전 조건

실행 전에 다음 항목을 확인합니다.

1. Unity Editor에 현재 운영체제용 Standalone 빌드 지원 모듈이 설치되어 있어야 합니다. Windows Editor는 `StandaloneWindows64`, macOS Editor는 `StandaloneOSX`, Linux Editor는 `StandaloneLinux64`를 사용합니다.
2. `EditorBuildSettings`에 Title/Lobby 씬과 GameScene이 올바른 순서로 등록되고 활성화되어 있어야 합니다.
3. `RootLifetimeScope`의 `NetworkManager` 참조가 정상이어야 합니다.
4. Photon Fusion 접속에 필요한 네트워크 환경과 프로젝트 설정이 유효해야 합니다.
5. 동일 프로젝트의 다른 테스트 세션이나 오래된 Host/Client 프로세스가 실행 중이지 않아야 합니다.

### 5.2. 최초 실행 또는 코드 변경 후 실행

Unity 상단 메뉴에서 다음 항목을 선택합니다.

`GW_Devpirot > Tests > Multiplayer > Build And Run 2-Player Smoke`

이 메뉴는 현재 활성 빌드 씬을 사용하여 Development Build를 새로 만든 뒤 Host와 Client를 자동 실행합니다. 런타임 코드, 씬, 프리팹 또는 빌드 설정이 변경되었다면 이 메뉴를 사용해야 합니다.

### 5.3. 기존 빌드 재사용

코드와 빌드 콘텐츠 변경 없이 네트워크 테스트만 다시 수행할 때는 다음 메뉴를 사용합니다.

`GW_Devpirot > Tests > Multiplayer > Run Existing 2-Player Smoke`

기존 테스트 앱이 없으면 실행되지 않으며, 먼저 Build And Run을 수행하라는 오류가 출력됩니다.

### 5.4. 실행 중 강제 중지

`GW_Devpirot > Tests > Multiplayer > Stop Running Smoke`

오케스트레이터가 시작한 Host와 Client 프로세스만 종료하고 에디터 감시 이벤트를 해제합니다. 다른 Unity 또는 게임 프로세스를 전역 종료하지 않습니다.

### 5.5. 성공 확인

Unity Console에 다음 형식의 로그가 출력되면 전체 성공입니다.

```text
[MultiplayerTestOrchestrator] 2인 멀티플레이 스모크 테스트를 통과했습니다. 결과: Temp/MultiplayerTests/Runs/<실행 ID>
```

Console 로그만 보지 말고 해당 결과 폴더의 `host.json`과 `client.json`도 함께 보존하는 것을 권장합니다.

---

## 6. 명령행 구성

오케스트레이터는 각 프로세스를 다음 옵션으로 실행합니다.

```text
-batchmode
-nographics
-multiplayerTest
-role <host|client>
-session <동일한 세션 이름>
-resultPath <역할별 JSON 절대 경로>
-expectedPlayers 2
-timeout 45
-logFile <역할별 로그 절대 경로>
```

### 6.1. 자동화 전용 인자

| 인자 | 필수 | 기본값 | 설명 |
|---|---:|---:|---|
| `-multiplayerTest` | 예 | 없음 | 테스트 에이전트를 활성화하는 플래그 |
| `-role` | 예 | 없음 | `host` 또는 `client` |
| `-session` | 예 | 없음 | 두 프로세스가 공유할 Fusion 세션 이름 |
| `-resultPath` | 아니요 | `Application.persistentDataPath/multiplayer-test-result.json` | 프로세스 결과 JSON 경로 |
| `-expectedPlayers` | 아니요 | `2` | 기대 참가자 수. 2 이상의 정수만 허용 |
| `-timeout` | 아니요 | `45` | 프로세스 내부 전체 시나리오 제한 시간(초) |

`-batchmode`, `-nographics`, `-logFile`은 Unity Player 표준 명령행 옵션입니다.

### 6.2. 인자 검증 실패

`-multiplayerTest`가 없는 실행은 일반 게임 실행으로 간주하여 아무 작업도 하지 않습니다. 플래그는 있지만 역할이나 세션이 잘못된 경우에는 `IsSuccess: false`, `LastStep: "명령행 인자 검증"`인 결과를 기록하고 실패 코드로 종료합니다.

> 현재 에디터 메뉴 오케스트레이터는 인원수를 2명으로 고정하고 Host 1개와 Client 1개만 실행합니다. `-expectedPlayers`를 3 이상 지정하려면 그 수만큼 Client를 실행하는 별도 오케스트레이션 확장이 먼저 필요합니다.

---

## 7. 결과 파일 구조와 판정 기준

### 7.1. 실행 결과 폴더

```text
Temp/MultiplayerTests/Runs/<실행 ID>/
├── host.json
├── client.json
├── host.log
├── client.log
├── host.ready
├── client.ready
├── interaction-00-command.json ... interaction-09-command.json
├── interaction-00-host-observation.json ... interaction-09-host-observation.json
├── interaction-00-client-observation.json ... interaction-09-client-observation.json
└── interaction-00-verdict.json ... interaction-09-verdict.json
```

- `host.json`, `client.json`: 자동 판정 및 회귀 기록용 구조화 결과
- `host.log`, `client.log`: 실패 원인과 Unity/Fusion 로그 확인용
- `host.ready`, `client.ready`: 양쪽 프로세스의 검증 완료 장벽
- `interaction-XX-command.json`: Host가 게시하는 단계별 명령/기대 관측값
- `interaction-XX-host-observation.json`, `interaction-XX-client-observation.json`: 각 프로세스의 단계별 실제 관측값
- `interaction-XX-verdict.json`: Host가 게시하는 단계별 최종 판정

모든 JSON 아티팩트에는 `ProtocolVersion = 1`이 반드시 있어야 합니다. 읽는 쪽은 버전 필드가 없거나 값이 `1`이 아니면 파일을 거부하며, 이전 필드 이름이나 버전을 위한 폴백은 제공하지 않습니다.

JSON은 같은 폴더의 `<최종 파일명>.tmp-<고유 ID>`에 UTF-8(BOM 없음)로 먼저 기록한 뒤 원자적으로 게시됩니다. 새 파일은 이동으로 게시하고 기존 완료 파일은 `File.Replace`로 교체합니다. 교체가 실패하거나 플랫폼에서 지원되지 않으면 기존 완료 파일을 그대로 보존하고 예외를 전달하며, 임시 파일은 정리합니다. 삭제 후 이동이나 백업 파일 폴백은 사용하지 않습니다.

### 7.2. JSON 예시

```json
{
  "ProtocolVersion": 1,
  "IsSuccess": true,
  "Role": "Host",
  "SessionName": "GW_AUTO_20260715_010037_816",
  "LastStep": "완료",
  "Error": "",
  "PlayerCount": 2,
  "SpawnedPlayerCount": 2,
  "SceneIndex": 1,
  "InteractionChecksPassed": 10,
  "InteractionChecksTotal": 10,
  "InteractionFailureStep": "",
  "InteractionFailureObject": "",
  "PositionError": 0.0,
  "RotationError": 0.0,
  "ElapsedSeconds": 5.158
}
```

### 7.3. 필드 설명

| 필드 | 의미 |
|---|---|
| `ProtocolVersion` | 필수 자동화 JSON 프로토콜 버전. 현재 지원 값은 `1`뿐입니다. |
| `IsSuccess` | 해당 프로세스가 모든 상태 장벽을 통과했는지 여부 |
| `Role` | `Host`, `Client` 또는 인자 실패 시 `Unknown` |
| `SessionName` | 실행에 사용된 Fusion 세션 이름 |
| `LastStep` | 완료 또는 실패 직전까지 수행한 단계 |
| `Error` | 실패 예외 메시지. 성공 시 빈 문자열 |
| `PlayerCount` | 세션 종료 전에 관측한 `NetworkPlayerInfo` 수 |
| `SpawnedPlayerCount` | 세션 종료 전에 관측한 플레이어 캐릭터 수 |
| `SceneIndex` | 실제 로드가 확인된 GameScene 빌드 인덱스 |
| `InteractionChecksPassed` | 통과한 인게임 상호작용 판정 수 |
| `InteractionChecksTotal` | 실행한 인게임 상호작용 판정 수 |
| `InteractionFailureStep` | 실패한 상호작용 단계 이름 |
| `InteractionFailureObject` | 실패 오브젝트 종류와 Fusion Network ID |
| `PositionError` | 마지막 실패의 위치 오차(m) |
| `RotationError` | 마지막 실패의 회전 오차(도) |
| `ElapsedSeconds` | 해당 프로세스의 시나리오 수행 시간 |

### 7.4. 최종 합격 기준

다음 조건을 모두 만족해야 통과입니다.

1. `host.json`이 존재하고 현재 DTO로 읽혔으며 `ProtocolVersion == 1`, `IsSuccess == true`, `InteractionChecksPassed == 10`, `InteractionChecksTotal == 10`이어야 합니다.
2. `client.json`도 같은 네 가지 조건을 모두 만족해야 합니다.
3. `interaction-00`부터 `interaction-09`까지 모든 command, Host/Client observation, verdict JSON이 현재 DTO로 읽혀야 합니다.
4. 실행 폴더에 `.tmp-*` 파일이 남아 있지 않아야 합니다.
5. 두 프로세스가 오케스트레이터 제한 시간 70초 안에 결과를 생성해야 합니다.

운영 검수 시에는 추가로 양쪽 결과의 다음 값을 확인하는 것을 권장합니다.

- `PlayerCount == 2`
- `SpawnedPlayerCount == 2`
- `SceneIndex == NetworkManager.GameSceneIndex`
- `LastStep == "완료"`
- `Error`가 빈 문자열

---

## 8. 실패 분석 및 트러블슈팅

### 8.1. 분석 순서

1. Unity Console에서 오케스트레이터의 최종 로그를 확인합니다.
2. 가장 최근 `Temp/MultiplayerTests/Runs/<실행 ID>/`를 엽니다.
3. `host.json`과 `client.json`의 `LastStep`, `Error`를 비교합니다.
4. 실패한 역할의 `.log`에서 `[MultiplayerTestAgent]`, Fusion 오류, 예외를 검색합니다.
5. 결과 JSON 자체가 없다면 프로세스 시작, 크래시, 빌드 또는 오케스트레이터 타임아웃을 우선 조사합니다.

### 8.2. 대표 증상

| 증상 | 주요 확인 지점 |
|---|---|
| 기존 빌드가 없다는 오류 | 먼저 Build And Run 메뉴 실행 |
| Host 세션 생성 실패 | Photon 설정, 네트워크 연결, 중복 세션 이름, `NetworkManager.StartGameAsync()` 결과 |
| Client 접속 실패 | Host 로그, 세션 생성 완료 여부, 방 검색 및 Photon 연결 상태 |
| 참가자 동기화 실패 | `NetworkPlayerInfo` 스폰, Runner 필터, 기대 인원수 |
| Ready 단계 실패 | 로컬 입력 권한, `SetReady(true)`, `RoomState` 복제 |
| GameScene 단계 실패 | Build Settings 씬 순서, `GameSceneIndex`, Fusion 씬 로더 |
| 플레이어 스폰 실패 | `PlayerSpawner`, Player Prefab 등록, 서버 권한, `Runner.SetPlayerObject()` |
| 완료 장벽 실패 | 상대 역할의 JSON 및 로그, 프로세스 크래시, 결과 폴더 쓰기 권한 |
| 70초 오케스트레이터 타임아웃 | 양쪽 JSON 부재 원인, 프로세스 실행 여부, 내부 45초 실패 후 결과 기록 여부 |

### 8.3. 재실행 기준

- 네트워크 일시 오류만 의심되고 코드/씬 변경이 없다면 Existing Build로 재실행합니다.
- 런타임 코드, 씬, 프리팹, VContainer 등록 또는 빌드 설정을 변경했다면 반드시 Build And Run으로 새 빌드를 생성합니다.
- 반복 실패하면 결과 폴더를 삭제하기보다 실행 ID별 증거를 유지하여 Host와 Client의 실패 시점을 비교합니다.

---

## 9. 자동 테스트와 검증 범위

`MultiplayerTestScenarioTests` EditMode 테스트는 다음 항목을 검증합니다.

1. `-multiplayerTest`가 없을 때 일반 실행으로 무시되는지
2. 유효한 Host 인자가 DTO로 정확히 변환되는지
3. 역할이 누락된 실행이 명확하게 실패하는지
4. 결과 JSON의 필드 이름과 값 형식이 안정적인지

이 EditMode 테스트는 인자/결과 계약만 검증하며 실제 Fusion 접속을 대체하지 않습니다. 실제 네트워크 회귀 검증은 반드시 멀티프로세스 스모크 메뉴로 수행해야 합니다.

---

## 10. 유지보수 규칙

### 10.1. 성공 조건 변경

새 검증 단계를 추가할 때는 다음 순서를 유지합니다.

1. `m_lastStep`에 사람이 이해할 수 있는 한글 단계명을 기록합니다.
2. 실제 네트워크 상태를 확인하는 조건 메서드를 작성합니다.
3. `WaitUntilAsync()`를 통해 전체 시나리오 타임아웃과 취소 토큰을 적용합니다.
4. 성공에 필요한 관측값은 세션 종료 전에 저장합니다.
5. 결과 DTO 변경 시 EditMode JSON 계약 테스트와 본 문서를 함께 수정합니다.

### 10.2. 프로세스 수 확장

3인 이상으로 확장하려면 단순히 `-expectedPlayers`만 변경해서는 안 됩니다.

1. 오케스트레이터가 필요한 Client 프로세스 수를 생성하도록 변경합니다.
2. 역할별 결과 및 로그 파일 이름이 충돌하지 않도록 Client ID를 추가합니다.
3. 2개 파일에 고정된 완료 장벽을 참가자 수 기반으로 일반화합니다.
4. 모든 결과 파일을 순회하여 최종 성공을 집계합니다.
5. 프로세스 수에 맞춰 오케스트레이터 제한 시간을 재조정합니다.

### 10.3. 플랫폼 지원

`MultiplayerTestOrchestrator`는 Unity Editor가 실행 중인 운영체제에서 빌드 대상과 실행 파일 경로를 자동 선택합니다.

| Editor 플랫폼 | BuildTarget | 빌드 경로 | 실제 실행 경로 |
|---|---|---|---|
| Windows | `BuildTarget.StandaloneWindows64` | `Temp/MultiplayerTests/Build/<ProductName>-MultiplayerTest.exe` | 빌드 경로와 동일 |
| macOS | `BuildTarget.StandaloneOSX` | `Temp/MultiplayerTests/Build/<ProductName>-MultiplayerTest.app` | `<앱 경로>/Contents/MacOS/<ProductName>` |
| Linux | `BuildTarget.StandaloneLinux64` | `Temp/MultiplayerTests/Build/<ProductName>-MultiplayerTest` | 빌드 경로와 동일 |

지원되지 않는 Editor 플랫폼에서는 빌드 또는 실행 전에 `PlatformNotSupportedException`이 발생합니다. CI에서는 해당 운영체제의 Unity Standalone 빌드 지원 모듈, 실행 권한, `-batchmode -nographics` 실행 환경, 그리고 `Temp/MultiplayerTests/Runs/` 결과 수집을 준비해야 합니다.

### 10.4. 권장 후속 시나리오

우선순위에 따라 다음 자동화를 별도 시나리오로 확장할 수 있습니다.

1. 플레이어 이동·점프·웅크리기 입력 및 위치 동기화
2. 네트워크 물리 Props 상호작용과 권한 검증
3. Client 강제 종료 후 Host 잔존 상태 및 재접속
4. 비밀번호 방 생성·입장·오입력 거부
5. 3~4인 동시 접속 및 스폰
6. 패킷 지연·손실 환경에서의 타임아웃 및 복구
7. CI에서 빌드, 실행, JSON 수집 및 실패 아티팩트 업로드

---

## 11. 에디터 참조 및 이벤트 관리

### 11.1. Inspector 버튼 연결

추가로 연결해야 하는 `func_` 메서드는 없습니다. 모든 사용자 진입점은 Unity 상단 `MenuItem`으로 제공됩니다.

### 11.2. SerializeField 참조

멀티플레이 테스트 자동화가 새로 요구하는 `[SerializeField]` 참조는 없습니다. 테스트 에이전트의 `NetworkManager`는 VContainer 프로퍼티 주입을 사용합니다.

단, 프로젝트의 기존 `RootLifetimeScope`가 관리하는 `NetworkManager` 참조는 정상적으로 구성되어 있어야 합니다.

### 11.3. 이벤트 구독 및 해제

오케스트레이터는 테스트 시작 시 `EditorApplication.update`에 `MonitorProcesses`를 구독합니다. 테스트 완료, 강제 중지 또는 타임아웃 시 구독을 해제합니다.

런타임 테스트 에이전트는 네트워크 이벤트를 별도로 구독하지 않고 상태 기반 폴링을 사용합니다. VContainer 스코프가 해제되면 `Dispose()`에서 `CancellationTokenSource`를 취소하고 해제합니다.

---

## 12. 현재 검증 기준선

최초 구현 검증에서 실제 Host/Client 두 프로세스가 동일 Fusion 세션에 접속하고, 양쪽 모두 다음 결과를 기록하는 것을 확인했습니다.

- `ProtocolVersion: 1`
- `IsSuccess: true`
- `PlayerCount: 2`
- `SpawnedPlayerCount: 2`
- `SceneIndex: 1`
- `LastStep: "완료"`
- `InteractionChecksPassed: 10`
- `InteractionChecksTotal: 10`

이 기준선보다 참가자 수, 스폰 수 또는 씬 인덱스가 낮아진 경우 멀티플레이 핵심 진입 경로의 회귀로 판단해야 합니다. 단, Build Settings의 GameScene 인덱스를 의도적으로 변경했다면 문서와 기대값을 함께 갱신해야 합니다.

## 13. 인게임 상호작용 동기화 검증

외부 Host/Client 테스트는 GameScene 진입 후 다음 10개 타입 지정 단계를 아래 이름과 순서 그대로 검증합니다.

1. `bag-host-unheld-store-rejected`
2. `bag-host-picked-with-e`
3. `bag-host-stored-with-b`
4. `bag-client-warning-hud-and-speed`
5. `bag-client-picked-with-e`
6. `bag-client-over-capacity-held`
7. `emoji-host-attached`
8. `emoji-client-attached`
9. `stage-end-host-bag-cleared-wallet-preserved`
10. `stage-end-client-bag-cleared-wallet-preserved`

단계의 actor와 action은 `MultiplayerInteractionScenario.Phases`의 타입 지정 설명자를 따릅니다. 순서, 이름, 수량이 달라지면 실행을 거부합니다. 위치 오차는 `0.10m` 이하, 회전 오차는 `2도` 이하, 각 상태 전파는 `2초` 이내여야 합니다.

최종 결과 JSON에는 다음 진단 필드가 포함됩니다.

- `InteractionChecksPassed`: 통과한 상호작용 판정 수
- `InteractionChecksTotal`: 실행한 상호작용 판정 수
- `InteractionFailureStep`: 실패 단계 이름
- `InteractionFailureObject`: 실패 오브젝트 종류와 Fusion Network ID
- `PositionError`: 마지막 실패의 위치 오차(m)
- `RotationError`: 마지막 실패의 회전 오차(도)

정상 완료 기준은 Host와 Client 모두 현재 프로토콜로 파싱되고 `IsSuccess == true`, `InteractionChecksPassed == 10`, `InteractionChecksTotal == 10`이며 실패 단계와 오차 값이 비어 있거나 0이어야 합니다. 원시 문자열 포함 여부로 성공을 판정하지 않습니다. 실행 폴더의 `interaction-XX-command.json`, `interaction-XX-host-observation.json`, `interaction-XX-client-observation.json`, `interaction-XX-verdict.json`은 단계별 원인 분석 증거로 사용합니다.
