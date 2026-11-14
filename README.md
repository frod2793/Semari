# GW Devpirot

> **Semari 현재 상태 (2026-11-14):** Unity `6000.6.9f1`. 실Photon 매칭 + WebRTC 리슨 서버로 **Standalone(macOS) 3인과 WebGL(WebGPU·WebGL2) 3인**이 로비 → 스테이지 선택 → Level01 → 이동·점프·원격 애니메이션 동기화 → 호스트 탭 숨김 일시정지/재개까지 실제 빌드에서 확인됐다. UI 시안 1113 적용, WebGL 배포 빌드 `DiskSizeLTO` 고정. 미검증: 서로 다른 인터넷 환경(TURN relay 미활성), Windows 장비, 다른 브라우저·모바일, 퍼즐 전체 완주. 이전 기록: [진행 상황·다음 작업(2026-11-01)](docs/implementation/2026-11-01-semari-progress-and-next-tasks.md).

**Semari(세마리)** 는 강아지·고양이·햄스터 세 동물이 각자의 능력을 합쳐 스테이지를 탈출하는 3인 협동 퍼즐 게임입니다. PC 브라우저(WebGL)를 주 대상으로 하며 macOS·Windows Standalone과 함께 플레이할 수 있습니다. 저장소에는 이전 잠입·탈출 프로젝트(Photon Fusion 기반)의 코드와 문서가 보존되어 있습니다.

## 주요 흐름

`스플래시 → 타이틀 → 멀티플레이 로비 → 맵 로딩 → 인게임 → 결과 화면`

- 로비에서 방을 생성하거나 목록의 방에 참가합니다.
- 플레이어별 단서와 시작 이모지 카드를 바탕으로 금고 조건을 추론합니다.
- 이모지 카드를 숫자키 1~6으로 선택 즉시 발사하거나 휠/좌클릭으로 위치, 위험, 행동 의도를 동료에게 전달합니다.
- 부착된 이모지 카드는 미니맵 동적 마커로 추적되며 생명주기(부착, 폭발, 회수)가 동기화됩니다.
- 전리품을 가방에 넣어 재화를 획득하며, 총 무게에 따라 이동 속도가 실시간 HUD 감속 게이지로 반영됩니다.
- 중량물(Crate)은 2인 정족수 협동 운반 시스템을 지원합니다.
- 금고 개방 후 출구 전용 스폰 포인트에서 시작한 플레이어들이 탈출구가 활성화되면 탈출합니다.

## 개발 환경

| 구분 | 구성 |
| --- | --- |
| Engine | Unity `6000.6.9f1` |
| Networking | Photon Realtime(매칭·시그널링) + WebRTC DataChannel 리슨 서버(호스트 권위) — [구조](#멀티플레이-구조-리슨-서버) |
| Web Graphics | WebGPU 우선, WebGL2 폴백 / 배포 빌드 `DiskSizeLTO` + Brotli |
| DI | VContainer |
| Async | UniTask |
| Animation | DOTween |
| Input | Unity Input System |
| Rendering | URP |
| Target OS | WebGL (PC 브라우저, 주 대상), macOS, Windows — Android는 대상 아님 |

## 시작하기

1. Unity Hub에서 Unity `6000.6.9f1`(Web·Mac Build Support 포함)을 설치합니다.
2. 이 저장소 루트를 Unity 프로젝트로 엽니다.
3. 패키지 임포트와 스크립트 컴파일이 끝날 때까지 기다립니다.
4. Build Settings에 등록된 씬 순서를 확인합니다.

   1. `Assets/_Game/Scenes/Bootstrap.unity` — 실행 진입점, 로비 자동 이동
   2. `Assets/_Game/Scenes/Lobby.unity`
   3. `Assets/_Game/Scenes/Level01.unity`
   4. `Assets/_Game/Scenes/LevelEntry.unity` — 기존 Fusion 어댑터 호환 경로

5. Photon Realtime App ID(`Resources/SemariPhotonConfig`, 로컬 `~/.semari` 설정)가 팀 환경과 일치하는지 확인한 뒤 실행합니다. WebGPU는 보안 컨텍스트(HTTPS 또는 `localhost`)에서만 켜지며 그 외에는 WebGL2로 실행됩니다.

## 멀티플레이 구조 (리슨 서버)

Semari는 **방을 만든 플레이어(호스트)가 게임 서버를 겸하는 리슨 서버 방식**입니다. 별도 게임 서버는 없고, Photon은 방 찾기와 연결 정보 중계에만 씁니다. 실제 게임 데이터는 WebRTC로 호스트와 각 참가자가 1:1로 주고받습니다(참가자끼리는 직접 연결하지 않는 star 구조).

```mermaid
flowchart LR
    subgraph Photon["Photon Realtime (무료 범위)"]
        M["방 생성·방 코드 참가<br/>SDP/ICE 시그널링 중계<br/>게임 패킷 0"]
    end

    subgraph Host["호스트 (방장) — 서버 겸 플레이어"]
        HS["권위 시뮬레이션<br/>물리·퍼즐·레벨 판정"]
    end

    A["참가자 A<br/>입력 전송 · 보간 표시"]
    B["참가자 B<br/>입력 전송 · 보간 표시"]

    HS <-. "시그널링 (WebGL은 WSS)" .-> M
    A <-. "시그널링" .-> M
    B <-. "시그널링" .-> M

    A -- "입력 30Hz" --> HS
    B -- "입력 30Hz" --> HS
    HS -- "스냅숏 20Hz (위치·상태)" --> A
    HS -- "스냅숏 20Hz (위치·상태)" --> B
```

**연결 순서**

```mermaid
sequenceDiagram
    participant H as 호스트
    participant P as Photon Realtime
    participant C as 참가자
    H->>P: 방 생성 (방 코드 발급)
    C->>P: 방 코드로 참가 (?room=코드 / --room-code)
    P-->>H: 참가자 입장 알림
    H->>P: WebRTC offer (SDP)
    P->>C: offer 중계
    C->>P: answer + ICE 후보
    P->>H: answer·ICE 중계
    H-)C: DataChannel 연결 (ctrl id0 · state id1)
    Note over H,C: 이후 게임 데이터는 Photon을 거치지 않음
    C-)H: 입력 (30Hz)
    H-)C: 스냅숏 (20Hz), 클라이언트는 약 100ms 보간
```

| 구분 | 내용 |
|---|---|
| 판정 권위 | 호스트 단독 (물리·퍼즐·Ready·스테이지 투표·레벨 로드 장벽) |
| 전송 | WebRTC DataChannel 2개 — `ctrl`(신뢰·순서, 로비·레벨 제어) / `state`(입력·스냅숏) |
| 플랫폼별 RTC | WebGL: 브라우저 `RTCPeerConnection` + `SemariRtc.jslib` / Standalone: libdatachannel 네이티브. 같은 wire 포맷이라 혼합 방 가능 |
| 호스트 이탈 | 게임 종료 (Host Migration 없음) |
| 호스트 일시정지 | 호스트 탭 비가시·링크 정지 시 참가자에게 "호스트 일시정지" 표시, 복귀 시 재개. 데스크톱 창 포커스 상실만으로는 멈추지 않음 |
| NAT | 현재 STUN만 사용. 서로 다른 인터넷 환경 대비 TURN relay는 설계만 있고 비활성 |
| 활성 어댑터 | `PhotonP2PSessionAdapter` (`SemariRootLifetimeScope`에 등록). `FusionSessionAdapter`는 롤백용 보존 |

상세: [P2P 상세 설계](docs/architecture/semari-p2p-design.md) · [P2P 흐름도](docs/architecture/semari-p2p-flow.mmd) · [리슨 서버 다이어그램 원본](docs/architecture/semari-listen-server.mmd)

## Semari 모듈 (신규 아키텍처)

`Assets/_Game/`에 위치하며, WebGL(PC 브라우저)·Windows·macOS 크로스 멀티플레이(전원 WebGL 방 포함)를 목표로 하는 독립 모듈입니다.
현재 활성 구현 스택은 Photon Realtime 매칭·시그널링 + WebRTC 호스트 권위 P2P(libdatachannel Native / Browser DataChannel), UniTask, VContainer이며, Hexagonal Architecture(Ports & Adapters, Clean Architecture)와 UI MVVM 패턴을 적용합니다. [Photon 무료 매칭 + 호스트 권위 P2P 목표](docs/architecture/semari-cross-platform-networking.md)는 Standalone·WebGL 호스트와 혼합 3인을 포함합니다. 현재 STUN only이며 무료 TURN 조건·G-RELAY와 실플랫폼 검증은 남아 있습니다. 기존 Fusion 로비 어댑터는 보존합니다. [현재 통합·다음 작업](docs/implementation/2026-11-01-semari-progress-and-next-tasks.md).

> **범위 구분 안내**: 기존 모듈의 `NetworkManager` 규칙은 레거시/기존 시스템에만 적용되며, Semari 모듈은 `NetworkManager` 싱글톤을 사용하지 않고 `ISessionPort` / `PhotonP2PSessionAdapter` 및 VContainer DI 기반의 Hexagonal 아키텍처를 독립적으로 따릅니다. `FusionSessionAdapter`는 보존 경로입니다.

### 계층 구조 (`Assets/_Game/`)

- `Scripts/Core/` (`Semari.Core.asmdef`): 도메인 엔티티·상태(`SessionPhase`, `RoomState`), 포트 인터페이스(`ISessionPort`), 유스케이스(`SessionCoordinator`, `CreateRoomUseCase`, `JoinRoomUseCase`, `LeaveSessionUseCase`). Unity 엔진 비의존(`noEngineReferences: true`).
- `Scripts/Adapters/` (`Semari.Adapters.asmdef`): Photon Realtime/P2P 세션·Native/Browser RTC·레벨 물리/복제 연동 계층. 기존 `FusionSessionAdapter`·`SemariRunnerCallbacks`도 보존.
- `Scripts/Presentation/` (`Semari.Presentation.asmdef`): UI View/ViewModel (`LobbyView`, `LobbyViewModel`). 화면 바인딩 및 사용자 인터랙션 처리.
- `Scripts/Composition/` (`Semari.Composition.asmdef`): DI 조립 계층 (`SemariRootLifetimeScope`, `SemariLobbyLifetimeScope`).
- `Prefabs/`, `Scenes/`, `Tests/EditMode/`: 모듈 전용 프리팹(`SemariRootLifetimeScope.prefab`), 씬(`Bootstrap.unity`, `Lobby.unity`, `Level01.unity`, 호환 `LevelEntry.unity`), 회귀 테스트(`Semari.Tests.EditMode.asmdef`).

### 진행 상태

1. **1단계 (로비 최소 수직 기능) — 구현 완료**
   - 구현 범위: 방 생성(호스트), 방 코드 참가(클라이언트), 나가기, 세션 상태 및 인원 수 표시.
   - 검증 상태: C# 소스 작성 및 Unity 배치 컴파일(`Tundra build success`, exit code 0) 검증 완료. 단위/통합 테스트 실행 및 Photon 실접속 검증은 미실행(`not_run`).
   - 상세 내용: [`docs/implementation/semari-lobby-implementation.md`](docs/implementation/semari-lobby-implementation.md) 참조.
2. **2단계 (3인 슬롯 · 동물 선택 · 준비 · 호스트 시작 · 최소 Semari_LevelEntry 씬) — 기본 로비 구현 · 컴파일 확인 완료 (런타임 `not_run`)**
   - 구현 범위: 3인 고정 슬롯, 동물(강아지·고양이·햄스터) 선택 및 중복 방지, 준비 완료 토글, 호스트 레벨 시작, 최소 `Semari_LevelEntry` 씬 전환 및 세션 복귀/이탈 처리, ReliableData 기반 무위빙 동기화.
   - 검증 상태: C# 소스 작성, 배치 컴파일(exit 0, `Tundra build success`, `error CS` 0, Semari `warning CS` 0), 빌더 구문 dry_run 진단(0 diagnostics, compileMs 752) 및 Unity 에디터 상주 빌더 실행(`BuildSemariLobbyScene.Run` ok, 씬/프리팹/BuildSettings 직렬화 완료) 완료. 단위/통합 테스트 실행 및 Photon 실접속 검증은 미실행(`not_run`).
   - 현재 상태 및 폰트 차이 수용 예외: 기본 로비 구현·컴파일 확인 완료 / 런타임 `not_run`. 사전 사용자 수정 파일(`EF_jejudoldam SDF.asset`)이 HEAD로 되돌려진 사실(baseline SHA 불일치)은 보존하되, 사용자 지시 무시(2026-10-29)에 따라 `EF_jejudoldam SDF.asset` 원본 복구를 생략하고 해당 차이는 승인 예외로 수용하여 복구 대기를 종료함(AC1: 폰트 차이 사용자 수용 예외, 나머지 보존 확인).
   - 상세 내용: [`docs/implementation/semari-basic-lobby-implementation.md`](docs/implementation/semari-basic-lobby-implementation.md) 참조.
3. **P2P 인게임 네트워크 — N3·N4·N5b/c·N6 코드 통합·검수 완료 / N7 실플랫폼 미완료 (2026-11-01)**
   - parent 반영: Native 후속 결함·Browser/E-N7, 독립 Realtime/CAS/TTL0/손실 정책·Hub, physics/input/snapshot/HUD, Root DI·Level01·동물 프리팹3·프로필3·macOS universal SDK/고지. N7 정적 레벨·오프라인 로비 원본 PNG 3장도 보존했다.
   - 실제 증거: Unity `6000.3.26f1` C# error0·Semari warning0, N3 관련53/N4 관련49는 당시 원본 결과다. N6는219개 중218 pass·emoji 기대1 fail 후 해당1개만 별도 pass이며 단일219/219 XML이 아니다. 실제 Native2peer·물리·PlayMode DI·WebGL 스크립트55 assemblies는 관측했으나 실Photon·Player Build 증거는 아니다.
   - 다음 순서·커밋 선택 기준: [진행 상황과 다음 작업](docs/implementation/2026-11-01-semari-progress-and-next-tasks.md). Realtime 로컬 설정·무료 TURN 조건/G-RELAY·Windows 장비가 필요하며, Windows 장비는 사용자가 아직 없다고 확정했다. 실혼합3인·browser host·relay·Player Build·성능은 미검증이고 기존 전체 goal은 `blocked`다. 위 1·2단계와 과거 보고서는 각 당시 기록이다.
   - 상세 문서: 상세 설계 [`docs/architecture/semari-p2p-design.md`](docs/architecture/semari-p2p-design.md), 실행 계획 [`docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md`](docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md), 구현 보고서 [`docs/implementation/semari-p2p-implementation.md`](docs/implementation/semari-p2p-implementation.md).
4. **실빌드 3인 멀티 검증 · 애니메이션 · UI · Unity 6.6 (2026-11-13~14)**
   - 햄스터 전용 애니메이션, 걷기 루트 이동 순간이동 수정, 공용 Animator 전이 고착 수정, 비포커스 창 원격 애니메이션 동기화.
   - 로비 Ready 무반응(캡션 Raycast 차단), 호스트 비포커스 전체 정지, 로비 복귀 0/0 표기, 3인칭 카메라 가림 수정.
   - WebGL 참가 실패 수정(`SemariRtc.jslib` TextEncoder 런타임 초기화·로비 메시지 길이 검사), WebGL 미지원 셰이더 4종 스트리핑(WebGL2 변형 한정).
   - UI 시안 1113(랜딩·교환 신청·스테이지 선택·로딩) 적용, Unity `6000.6.9f1` 업그레이드(WebGPU 우선 + WebGL2 폴백), WebGL 배포 `DiskSizeLTO` 고정(wasm 57.67→45.91MB).
   - 실제 증거: EditMode 372/372, PlayMode 6/6, Standalone·WebGPU·WebGL2 각 3인 Level01 녹화. 계획·근거: `docs/superpowers/plans/2026-11-13-*.md`, `2026-11-14-semari-unity66-upgrade.md`.

## 프로젝트 구조

```text
Assets/_Game/
├── Art/                 # 현행 캐릭터 컨트롤러
├── Art_2D/              # UI, 아이콘, 폰트
├── Art_3D/              # 모델, 머티리얼, 물리 리소스
├── Audio/
├── Data/                # 기존 데이터 및 Animals 프로필
├── Input/
├── Materials/
├── Plugins/             # native / WebGL 플러그인
├── Prefabs/             # 기존 프리팹 및 Animals / SemariRootLifetimeScope
├── Resources/           # 기존 UXML 및 SemariPhotonConfig
├── Scenes/              # Bootstrap / Lobby / Level01 / 호환 LevelEntry, 기존 EXR 원본
├── Scripts/
│   ├── Core/
│   ├── Adapters/
│   ├── Presentation/
│   └── Composition/
├── Settings/
├── Tests/EditMode/      # Semari EditMode 테스트
└── _DesignSource/
```

## 문서

- **Semari 아키텍처 및 설계**
  - [Semari Hexagonal 아키텍처 채택](docs/architecture/semari-hexagonal.md): Hexagonal Clean Architecture + MVVM 계층 설계 및 asmdef 의존 규칙
  - [Semari 기본 로비 상세 설계](docs/architecture/semari-basic-lobby.md): 3인 슬롯, 동물 선택, 준비, 호스트 시작 및 ReliableData 동기화 설계
  - [Semari 기본 로비 흐름도](docs/architecture/semari-basic-lobby-flow.mmd): 로비 상태 머신 및 네트워크 메시지 흐름 다이어그램
- **Semari 계획 및 구현 보고**
  - [Semari 현재 진행 상황과 다음 작업](docs/implementation/2026-11-01-semari-progress-and-next-tasks.md): N3~N6 통합·N7 오프라인 관측, 실제 검증 원본과 재개 조건, 체크포인트 범위
  - [Semari 기본 로비 구현 보고서](docs/implementation/semari-basic-lobby-implementation.md): 2단계 3인 슬롯·동물·준비·시작 및 진입 씬 구현 및 검증 결과
  - [Semari 기본 로비 구현 계획서](docs/superpowers/plans/2026-10-29-semari-basic-lobby.md): 2단계 구현 계획 및 수용 조건 (사용자 전체 승인 완료)
  - [Semari 1단계 구현 보고서](docs/implementation/semari-lobby-implementation.md): 방 생성·참가·나가기 최소 수직 기능 구현 및 컴파일 검증 결과
- **Semari 원본 기획 자료와 인게임 계획 (2026-10-30, 계획 단계 — 승인 대기, 미구현)**
  - [Semari 원본 PDF 보관소](docs/references/semari/README.md): 기획서 `Semari_261029.pdf`, 능력·장치 PDF 원본 사본과 해시·사양 우선순위
  - [Semari 기획서 정리](docs/superpowers/specs/2026-10-30-semari-game-design.md): 요구 ID `G-xx`, PDF 페이지별 독립 정리
  - [Semari 캐릭터 능력·인게임 장치 정리](docs/superpowers/specs/2026-10-30-semari-character-abilities-devices.md): 요구 ID `A-xx`, 기획서와의 상호 비교표
  - [Semari 인게임 구현 계획](docs/superpowers/plans/2026-10-30-semari-ingame-implementation.md): 요구 추적표, 현재 구현 gap, P0~P6 단계 계획, 미확정 결정표
  - [Semari 인게임 흐름도 (계획)](docs/architecture/semari-ingame-flow.mmd): 로비부터 첫 퍼즐·재시작·클리어/이탈까지 흐름과 의존
  - [Semari 크로스 플랫폼 네트워크 토폴로지 비교](docs/architecture/semari-cross-platform-networking.md): WebGL·Windows·macOS 혼합, 전원 WebGL 방 요구, Photon 매칭 + P2P 확정과 과거 Dedicated/Shared/Fusion Host 비교 (전송·relay 서비스 검증 대기)
  - [Semari P2P 상세 설계](docs/architecture/semari-p2p-design.md): libdatachannel 네이티브 + WebGL 브라우저 DataChannel 공통 wire, Photon Realtime 매칭·시그널링, 호스트 권위 복제, 무료 relay fail-closed 정책
  - [Semari P2P 실행 계획](docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md): 승인 게이트, 예외 E-N1~E-N7, Task DAG(N1~N7), 수용 조건 AC-N-01~20 (진행 중 — 실상태는 재개 체크포인트 참조)
  - [Semari P2P 재개 체크포인트](docs/implementation/semari-p2p-resume-checkpoint.md): N3~N7 레인별 실상태, 원 Task 증거, 재개 순서, `not_run` 목록
  - [Semari P2P 구현 보고서 (N1·N2)](docs/implementation/semari-p2p-implementation.md): N1 계약 고정 및 N2 공통 Wire·프로토콜 순수 C#·EditMode 테스트 소스 구현, 배치 컴파일(`V-N1`) 및 메인 정적 리뷰 결과
  - [Semari P2P 흐름도](docs/architecture/semari-p2p-flow.mmd): 매칭→시그널링→핸드셰이크→레벨 로드 장벽→플레이→예외 정책 시퀀스
- **기존 문서**
  - [리뉴얼 기본 규칙 전체 준수 보고서](docs/renewed-core-rules-compliance.md): 기존 프로젝트 기본 규칙 준수 보고서

> **협업 및 역할 안내 (2026-11-01)**: Semari 개발은 Claude Opus(설계 및 계획), 사용자 지정 Codex 현재 기본모델·강도(구현), 메인(조율 및 독립 정적 리뷰)의 역할을 분리합니다. 2026-10-31 Antigravity quota 중단은 과거 기록으로 보존하며 구현자 선택 대기는 해소됐습니다. 이번 문서 구현자는 Markdown 2파일만 작성하고, 메인이 독립 검수·정확 선택 stage·commit·`origin/dev` push를 담당합니다. [현재 상태·증거·미실행 범위](docs/implementation/2026-11-01-semari-progress-and-next-tasks.md)를 기준으로 읽습니다. 모든 개발 로그와 문서는 한글로 기록합니다.

## 테스트

Unity Test Runner에서 **EditMode**와 **PlayMode** 테스트를 실행합니다. Windows CLI에서는 Unity 에디터 실행 파일로 직접 테스트할 수 있습니다.

```powershell
& "E:\Unity_workSpace\Install\6000.3.26f1\Editor\Unity.exe" -batchmode `
  -projectPath "E:\Unity_workSpace\Projects\GW_Devpirot" `
  -runTests -testPlatform EditMode -testResults "editmode.xml" -logFile "editmode.log"
```

2026-09-20 최종 검증 기준으로 EditMode `647/647`, PlayMode `147/147`, 2인 멀티플레이 자동화 `19/19`가 통과했습니다. (2인 자동화 결과는 `Artifacts/Automation/multiplayer_2player_verification.json` 참조).

> **과거 기록 안내**: 위 수치는 기존 프로젝트의 과거 검증 기록이며, Semari 모듈이나 현재 리비전의 검증 증거가 아닙니다. 테스트 실행은 사용자가 명시적으로 요청한 범위에서만 Unity CLI 및 Pipeline을 우선하여 실행하며, 현재 작업에서는 테스트를 실행하지 않습니다(`not_run`).

## 코드 규칙

- 공개 타입·메서드·프로퍼티는 `PascalCase`를 사용합니다.
- private 필드는 `m_` 접두사와 `camelCase`를 사용합니다.
- 비동기 처리에는 UniTask를 우선 사용합니다.
- UI는 View와 ViewModel을 분리하고, 기존 모듈의 네트워크 상태는 `NetworkManager`를 통해 관리합니다. (단, Semari 모듈은 `ISessionPort` 및 VContainer 어댑터 구조를 독립적으로 따릅니다.)
- 네트워크 물리 프리팹은 시각 자식 Transform을 Fusion 보간 대상으로 지정합니다.
- 기능 변경은 해당 EditMode 회귀 테스트를 함께 추가하거나 갱신합니다.

## Git 규칙

- 기능 작업은 목적이 드러나는 브랜치에서 진행합니다.
- 커밋 메시지는 한글로 작성합니다.

```text
기능: 로비 방 목록 갱신
수정: 멀티플레이 참가 복구
테스트: 이모지 시작 로드아웃 계약 갱신
```
