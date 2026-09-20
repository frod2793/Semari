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

## 문서

- [리뉴얼 기본 규칙 전체 준수 보고서](docs/renewed-core-rules-compliance.md)

## 개발 환경

| 구분 | 구성 |
| --- | --- |
| Engine | Unity `6000.3.21f1` |
| Networking | Photon Fusion 2 |
| DI | VContainer |
| Async | UniTask |
| Animation | DOTween |
| Input | Unity Input System |
| Rendering | URP |

## 시작하기

1. Unity Hub에서 Unity `6000.3.21f1`을 설치합니다.
2. 이 저장소 루트를 Unity 프로젝트로 엽니다.
3. 패키지 임포트와 스크립트 컴파일이 끝날 때까지 기다립니다.
4. Build Settings에 등록된 씬 순서를 확인합니다.

   1. `Assets/_Game/Scenes/TitleScene.unity`
   2. `Assets/_Game/Scenes/GameScene.unity`
   3. `Assets/_Game/Scenes/OutGameScene.unity`

5. Photon Fusion App ID 등 네트워크 설정이 팀 환경과 일치하는지 확인한 뒤 실행합니다.

## 프로젝트 구조

```text
Assets/_Game/
├── Art_2D/              # UI, 아이콘, 폰트
├── Art_3D/              # 모델, 머티리얼, 물리 리소스
├── Data/                # ItemData, 데이터베이스, 로드아웃
├── Prefabs/             # 플레이어, 아이템, 네트워크 프리팹
├── Scenes/              # Title / Game / OutGame 씬
├── Scripts/
│   ├── 00_Systems/      # 공통 시스템, DI, 서비스
│   ├── 01_Managers/     # 게임 진행 및 전역 관리
│   ├── 02_Network/      # Fusion 세션·로비·Runner 관리
│   ├── 03_Player/       # 이동, 상호작용, 인벤토리
│   ├── 04_Items/        # 아이템 및 전리품 로직
│   ├── 06_UI/           # UI View / ViewModel
│   └── 08_Props/        # 문, 금고 등 월드 오브젝트
└── Tests/EditMode/      # EditMode 회귀 테스트
```

## 테스트

Unity Test Runner에서 **EditMode**와 **PlayMode** 테스트를 실행합니다. Windows CLI에서는 Unity 에디터 실행 파일로 직접 테스트할 수 있습니다.

```powershell
& "E:\Unity_workSpace\Install\6000.3.21f1\Editor\Unity.exe" -batchmode `
  -projectPath "E:\Unity_workSpace\Projects\GW_Devpirot" `
  -runTests -testPlatform EditMode -testResults "editmode.xml" -logFile "editmode.log"
```

2026-09-20 최종 검증 기준으로 EditMode `647/647`, PlayMode `147/147`, 2인 멀티플레이 자동화 `19/19`가 통과했습니다. 2인 자동화 결과는 `Artifacts/Automation/multiplayer_2player_verification.json`에서 확인할 수 있습니다.

## 코드 규칙

- 공개 타입·메서드·프로퍼티는 `PascalCase`를 사용합니다.
- private 필드는 `m_` 접두사와 `camelCase`를 사용합니다.
- 비동기 처리에는 UniTask를 우선 사용합니다.
- UI는 View와 ViewModel을 분리하고, 네트워크 상태는 `NetworkManager`를 통해 관리합니다.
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
