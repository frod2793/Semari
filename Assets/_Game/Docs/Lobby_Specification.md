# 로비(Lobby) 시스템 상세 명세서

본 문서는 로비 시스템의 핵심 기능과 객체 간의 관계를 정의합니다.

---

## 🛠️ 주요 기능 (Functional Specification)

| 기능 이름 | 담당 소스 코드 | 설명 |
| :--- | :--- | :--- |
| **방 생성 (Host)** | `NetworkManager.cs` | 새로운 세션을 생성하고 호스트 권한으로 게임을 시작합니다. |
| **방 참가 (Join)** | `NetworkManager.cs` | 세션 목록에서 선택하거나 랜덤 매칭을 통해 세션에 참가합니다. |
| **플레이어 목록 관리** | `NetworkManager.cs`, `LobbyUI` | 세션에 소속된 모든 플레이어의 정보를 업데이트하고 UI에 표시합니다. |
| **맵/아이템 선택 및 준비** | `LobbyUI` | 게임 시작 전 필요한 설정(맵 선택, 아이템 선정 등)을 조율합니다. |

---

## 📊 클래스 구조 (Class Diagram)

```mermaid
classDiagram
    class NetworkManager {
        -NetworkRunner m_runner
        -Dictionary m_spawnedPlayerInfos
        +StartGameAsync(GameMode mode)
        +JoinRandomSession()
        +OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    }

    class LobbyUIViewModel {
        -PlayerStatsDTO m_playerData
        +OnConnectClicked()
        +UpdatePlayerList()
    }

    class LobbyUIView {
        -LobbyUIViewModel m_viewModel
        +RenderPlayerList()
        +OnStartButtonClicked()
    }

    class NetworkInputData {
        +Vector2 Move
        +NetworkButtons Buttons
        +float Yaw
    }

    NetworkManager "1" -- "1" LobbyUIViewModel : 관측
    LobbyUIViewModel "1" -- "1" LobbyUIView : 바인딩
    LobbyUIViewModel "1" -- "0..*" PlayerStatsDTO : 데이터 전송
```

---

## 📦 데이터 전송 객체 (DTO)

### `PlayerStatsDTO`
- **목적**: 씬 전환 및 로비 동기화 시 플레이어의 핵심 데이터를 캡슐화합니다.
- **필드**: `Level`, `Exp`, `Nickname`, `SelectedCharacterID`.

---
*Created by: Senior Client Developer Agent*
