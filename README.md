# GW Devpirot

Unity와 Photon Fusion 기반의 협동 멀티플레이 잠입·탈출 게임 프로젝트입니다. 플레이어는 각자 받은 단서를 공유하고, 금고 조건을 해결해 귀중품을 확보한 뒤 체포 시간 전에 탈출해야 합니다.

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
| Engine | Unity `6000.3.26f1` |
| Networking | Photon Fusion 2 |
| DI | VContainer |
| Async | UniTask |
| Animation | DOTween |
| Input | Unity Input System |
| Rendering | URP |
| Target OS | Windows, macOS, WebGL (PC 브라우저) |

## 시작하기

1. Unity Hub에서 Unity `6000.3.26f1`을 설치합니다.
2. 이 저장소 루트를 Unity 프로젝트로 엽니다.
3. 패키지 임포트와 스크립트 컴파일이 끝날 때까지 기다립니다.
4. Build Settings에 등록된 씬 순서를 확인합니다.

   1. `Assets/_Game/Scenes/TitleScene.unity`
   2. `Assets/_Game/Scenes/GameScene.unity`
   3. `Assets/_Game/Scenes/OutGameScene.unity`

5. Photon Fusion App ID 등 네트워크 설정이 팀 환경과 일치하는지 확인한 뒤 실행합니다.

## Semari 모듈 (신규 아키텍처)

`Assets/_Game/Semari/`에 위치하며, WebGL(PC 브라우저)·Windows·macOS 크로스 멀티플레이(전원 WebGL 방 포함)를 목표로 하는 독립 모듈입니다.
현재 구현 스택은 Photon Fusion 2, UniTask, VContainer이며(제품에서 Fusion 계속 사용은 확정 아님. 제품 네트워크 토폴로지는 [Photon 매칭 + 호스트 권위 P2P 확정](docs/architecture/semari-cross-platform-networking.md) — Standalone·WebGL 모두 호스트 가능, Photon 무료 범위 우선, 직접 P2P 우선 + 실패 시 무료 범위 relay 폴백 허용, P2P 전송·relay 서비스는 미선정. 현재 로비는 Fusion Host/Client로 구현됨), Hexagonal Architecture(Ports & Adapters, Clean Architecture)와 UI MVVM 패턴을 적용합니다.

> **범위 구분 안내**: 기존 모듈의 `NetworkManager` 규칙은 레거시/기존 시스템에만 적용되며, Semari 모듈은 `NetworkManager` 싱글톤을 사용하지 않고 `ISessionPort` / `FusionSessionAdapter` 및 VContainer DI 기반의 Hexagonal 아키텍처를 독립적으로 따릅니다.

### 계층 구조 (`Assets/_Game/Semari/`)

- `Scripts/Core/` (`Semari.Core.asmdef`): 도메인 엔티티·상태(`SessionPhase`, `RoomState`), 포트 인터페이스(`ISessionPort`), 유스케이스(`SessionCoordinator`, `CreateRoomUseCase`, `JoinRoomUseCase`, `LeaveSessionUseCase`). Unity 엔진 비의존(`noEngineReferences: true`).
- `Scripts/Adapters/` (`Semari.Adapters.asmdef`): Fusion 세션 어댑터(`FusionSessionAdapter`, `SemariRunnerCallbacks`) 등 외부 네트워크 기술 연동 계층.
- `Scripts/Presentation/` (`Semari.Presentation.asmdef`): UI View/ViewModel (`LobbyView`, `LobbyViewModel`). 화면 바인딩 및 사용자 인터랙션 처리.
- `Scripts/Composition/` (`Semari.Composition.asmdef`): DI 조립 계층 (`SemariRootLifetimeScope`, `SemariLobbyLifetimeScope`).
- `Prefabs/`, `Scenes/`, `Tests/EditMode/`: 모듈 전용 프리팹(`SemariRootLifetimeScope.prefab`), 씬(`Semari_Lobby.unity`), 회귀 테스트(`Semari.Tests.EditMode.asmdef`).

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
3. **P2P 인게임 네트워크 — 전체 미완료 (2026-11-01 Codex 구현자 지정 해소, 현재 parent 체크포인트 문서 정리)**
   - parent 반영: N1 계약(14개), N2 Wire(8개)·프로토콜(5개)·테스트, N3a Native 초기(`RtcEventQueue`·`LibDataChannelApi`·`NativeRtcDriver`), N5a Core 레벨 규칙.기본 3인 로비·`Semari_LevelEntry`와 함께 HEAD 이후 미커밋 상태이며, P2P 실플레이 연결은 미완료다. 2026-10-31 Unity `6000.3.26f1` EditMode `Semari.Tests.EditMode` `97/97` 관측은 과거 증거이며, import `.meta` 6개 생성으로 최종 `change_id` 권위 미확정(이번 새 테스트 아님).
   - 미반영·미완료: N3b 브라우저 드라이버(child 승인, parent 미반영), Native 후속(partial), Native SDK 빌드, N4·N5b·N5c·N6 본 통합·N7. Photon AppId는 연결 단계(`N4`)에서 설정 예정. 실접속·relay·WebGL·빌드·성능 실측 `not_run`.
   - 현재 parent 커밋 포함·제외 기준과 다음 순서: [2026-11-01 개발 상태](docs/implementation/2026-11-01-semari-development-status-and-next-steps.md), [재개 체크포인트](docs/implementation/semari-p2p-resume-checkpoint.md). Goal 도구 상태를 이 문서로 변경하지 않는다.
   - 상세 문서: 상세 설계 [`docs/architecture/semari-p2p-design.md`](docs/architecture/semari-p2p-design.md), 실행 계획 [`docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md`](docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md), 구현 보고서 [`docs/implementation/semari-p2p-implementation.md`](docs/implementation/semari-p2p-implementation.md).

## 프로젝트 구조

```text
Assets/_Game/
├── Art_2D/              # UI, 아이콘, 폰트
├── Art_3D/              # 모델, 머티리얼, 물리 리소스
├── Data/                # ItemData, 데이터베이스, 로드아웃
├── Prefabs/             # 플레이어, 아이템, 네트워크 프리팹
├── Scenes/              # Title / Game / OutGame 씬
├── Scripts/             # 기존 게임 로직 및 시스템
│   ├── 00_Systems/      # 공통 시스템, DI, 서비스
│   ├── 01_Managers/     # 게임 진행 및 전역 관리
│   ├── 02_Network/      # Fusion 세션·로비·Runner 관리
│   ├── 03_Player/       # 이동, 상호작용, 인벤토리
│   ├── 04_Items/        # 아이템 및 전리품 로직
│   ├── 06_UI/           # UI View / ViewModel
│   └── 08_Props/        # 문, 금고 등 월드 오브젝트
├── Semari/              # [신규] Hexagonal Clean + MVVM 모듈
│   ├── Prefabs/         # Semari 전용 프리팹
│   ├── Scenes/          # Semari_Lobby 씬 등
│   ├── Scripts/         # Core / Adapters / Presentation / Composition
│   └── Tests/EditMode/  # Semari 전용 EditMode 테스트
└── Tests/EditMode/      # 기존 모듈 EditMode 회귀 테스트
```

## 문서

- **Semari 아키텍처 및 설계**
  - [Semari Hexagonal 아키텍처 채택](docs/architecture/semari-hexagonal.md): Hexagonal Clean Architecture + MVVM 계층 설계 및 asmdef 의존 규칙
  - [Semari 기본 로비 상세 설계](docs/architecture/semari-basic-lobby.md): 3인 슬롯, 동물 선택, 준비, 호스트 시작 및 ReliableData 동기화 설계
  - [Semari 기본 로비 흐름도](docs/architecture/semari-basic-lobby-flow.mmd): 로비 상태 머신 및 네트워크 메시지 흐름 다이어그램
- **Semari 계획 및 구현 보고**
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

> **협업 및 역할 안내 (2026-11-01)**: Semari 개발은 Claude Opus(설계 및 계획), 사용자 지정 Codex 기본모델(구현), 메인(조율 및 독립 정적 리뷰)의 역할을 분리합니다. 2026-10-31 Antigravity quota 중단은 과거 기록으로 보존하며, 현재 구현자 선택 대기는 해소됐습니다. 이번 작업자는 문서 정리만 수행하고, Git stage·commit은 사용자 승인을 받은 메인이 처리합니다. 모든 개발 로그와 문서는 한글로 기록합니다.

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
