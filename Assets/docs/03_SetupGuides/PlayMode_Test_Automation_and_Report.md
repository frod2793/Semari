# GW_Devpirot 전체 기능 PlayMode 테스트 자동화 및 리포트

> [!NOTE]
> **폐기 안내 (Deprecation Notice)**<br>
> 본 문서에 기재된 과거 보고 기록 중 미션 시스템(`MissionGenerator`, `MissionProgressLogic`, `PlayerMissionHandler`, `MissionManager` 등) 관련 항목은 폐기된 과거 구조에 대한 기록으로, **현재 요구사항이나 활성 시스템이 아닙니다.** 과거 기록 보존을 위해 삭제하지 않고 유지합니다.

작성일: 2026-07-15  
작성자: 윤승종  
대상 Unity: 6000.3.16f1  
대상 플랫폼: Standalone macOS / Unity Editor

## 1. 목적

이 문서는 GW_Devpirot의 런타임 기능 목록, Unity Test Framework 구성, 실제 Host/Client 멀티프로세스 자동화 로직, 실행 방법과 2026-07-15 검증 결과를 한곳에 기록한다.

테스트 계층은 다음처럼 분리한다.

- EditMode: Unity 프레임이나 실제 NetworkRunner가 필요 없는 순수 C# 계산, DTO, 정책 검증
- PlayMode: 실제 프리팹, 씬 직렬화 참조, NetworkRunner Single 모드, 물리 충돌, RPC, UI 상태 및 설정 저장 검증
- 멀티프로세스: 독립된 Host/Client 실행 파일 두 개로 실제 세션 참가, 인원 동기화, 플레이어 스폰, 씬 전환 검증

## 2. 프로젝트 기능 목록과 테스트 구성

| 기능 영역 | 프로젝트 기능 | 자동 검증 |
|---|---|---|
| 부트스트랩·DI | Root/Lobby/Game LifetimeScope, 개발 자동 시작, 씬 수명주기, VContainer 네트워크 오브젝트 주입 | 빌드 씬 계약, TitleScene·GameScene 스크립트 의존성, 타이틀 단일 NetworkManager |
| 설정·저장 | 감도, 마스터/BGM/SFX 볼륨, 해상도·품질·전체화면, 입력 리바인딩, JSON 저장·로드·초기화 | 임시 격리 파일 저장·재로드·초기화, 설정 이벤트와 패널 상태 |
| 로비·방 | 타이틀, 메인, 방 목록, 방 생성, 암호방, 빠른 참가, 대기실, 준비, 방장 시작, 나가기, 로딩 | 패널 씬 계약, 비밀번호 정책, 방 잠금·참가, 닉네임·세션 DTO, 대기실 ViewModel, 필수 SerializeField |
| 네트워크 | Runner 생성·종료, 연결 상태 FSM, 참가·퇴장, 세션 목록, 연결 실패 매핑, 입력, 씬 로드, Host Migration 대응 | 생명주기·정책 EditMode, Single Runner PlayMode, 실제 Host/Client 2인 스모크 |
| 플레이어 | 이동, 달리기, 점프, 웅크리기, 서기 공간 검사, 중력, 카메라 회전, 킥·강킥, 입력 동기화 | 이동·카메라 계산, 입력 필드 정합성, Player 프리팹 전체 기능 컴포넌트 계약 |
| 애니메이션 | 이동 비율, Grounded, Jump, FreeFall, Crouch, PickUp, Kick, StrongKick, 속도 파라미터 | ViewModel 상태·트리거, Animator 파라미터·Controller·Humanoid·Translation DoF 검증 |
| 인벤토리 | 6칸 손 슬롯, 스택, 선택 우선 배치, 순환 탐색, 가득 참, 소비, 드롭, 가방, 무게, 지갑·정산 | 실제 NetworkRunner에서 추가·스택·선택·드롭·가방·정산·UI 자동 바인딩 |
| 장착 | 선택 슬롯의 EquipPrefab 생성, 손 Transform 부착, 역스케일 보정, 물리·충돌 비활성화 | Player 프리팹 장비 배선과 인벤토리 선택 통합 흐름 |
| 상호작용 | Raycast 탐지, 안내 문구, 손 획득, 가방 보관, 들기·놓기, 카드 투척·회수 | InteractionViewModel 표시·숨김, 픽업 RPC, 실패 원자성 |
| 이모지 카드 | 월드 카드 획득, 핫바 선택, 장착, 투척·소모, 비행 회전, 발사자 충돌 제외, 벽·바닥 부착, 데칼, 동적 Rigidbody 부모 부착, 회수, 회수 한도, 플레이어별 최대 12개, HUD 피드·맵 이벤트 | `InventoryLogicPrecisionTest`, `FeatureAssetContractPlayModeTests`, HUD 로직 테스트, 실제 2인 네트워크 스모크 |
| Props | 상자·배럴 집기, 놓기·던지기, 서버 권위 중력, 충돌 모드, 데미지, 폭발, 드롭 테이블, 지연 Despawn | NetworkRigidbody·Interpolation Target·인터페이스·권한 제어 계약 |
| 미션·스테이지 | 미션 생성·분배, 조건 공개, 행동·시간 조건, 완료, 게이트 개방, 늦은 참가자 상태 복원 | MissionGenerator·MissionProgressLogic, GameScene 미션·StageManager 의존성 |
| 게임 흐름 | Waiting → Playing → Ending FSM, 게임 시계, 종료 정산, 로비 복귀, 테스트 모드 | GameManager FSM·TickTimer·서버 권한 정적 검증, HUD 시계 로직 |
| 인게임 UI | HUD 단서·지갑·가방·시계, 이모지 피드·맵, 미니맵, 인벤토리, 상호작용, 미션, 일시정지, 설정 | HUD 계산·피드, UI 모델, 일시정지 네트워크 시간 유지, GameScene UI 의존성 |
| 에디터 도구 | 테스트 실행 메뉴, 멀티프로세스 빌드·실행, 애니메이션·레이어·픽업 검사 | 에디터 메뉴와 결과 XML, verify 스킬 통합 검사 |

## 3. PlayMode 테스트 픽스처

| 픽스처 | 수 | 검증 내용 |
|---|---:|---|
| `InventoryLogicPrecisionTest` | 17 | 인벤토리, 픽업, 이모지 선택·투척·비행·부착·회수·회수 한도·가득 참 |
| `FeatureAssetContractPlayModeTests` | 9 | 빌드 씬, Title/Game 씬 의존성, Player/Emoji/Props 프리팹, ItemDatabase |
| `RuntimePresentationPlayModeTests` | 7 | 설정 저장·초기화, 오디오·패널 이벤트, 상호작용 UI, 플레이어 목록, 일시정지, 애니메이션 |
| `TitleSceneStabilityTest` | 5 | 전역 NetworkManager 단일성, 설정 UI, 테스트 모드, 유휴 Runner, 로비 직렬화 참조 |
| `NetworkRoomLockAndJoinTest` | 3 | 암호방 생성, 잘못된 암호 거절, 올바른 암호 참가 |
| `NetworkManagerNicknameSyncTest` | 2 | NetworkManager와 SessionContext 닉네임 양방향 동기화 |
| `RoomWaitingPanelViewModelTest` | 2 | 표시 이름 우선순위, 구독 해제 |
| `DecalAlignmentPrecisionTest` | 2 | 모서리·꼭짓점 데칼 법선 정밀도 |
| `InventoryUISyncTest` | 1 | 로컬 플레이어 인벤토리 UI 자동 바인딩 |
| 합계 | 48 | 전체 통과 기준 |

## 4. 이모지 카드 자동 테스트 로직

### 4.1 획득·선택·장착

1. Single 모드 `NetworkRunner`를 시작한다.
2. 실제 `Player.prefab`을 네트워크 스폰하고 `PlayerInventory`를 찾는다.
3. 실제 `ItemDatabase.asset`과 이모지 카드 데이터를 사용한다.
4. `world_card.prefab`을 스폰하고 `ItemPickup.RPC_Collect`를 실행한다.
5. 지정 슬롯, 스택, `RecoveryCount`와 월드 오브젝트 Despawn을 확인한다.
6. 선택 슬롯 변경과 `PlayerEquipment` 필수 참조를 확인한다.

### 4.2 투척·비행·부착

1. 선택한 이모지 카드의 `ProjectilePrefab`을 실제 네트워크 스폰한다.
2. 초기 조준 방향, 투척 힘, 상승 힘과 로컬 Y축 회전 각속도를 확인한다.
3. 플레이어와 투사체의 모든 Collider 쌍이 충돌 제외되었는지 확인한다.
4. Default/Environment/Map 표면 충돌 후 `IsStuck`, Rigidbody 정지, 데칼 상태를 확인한다.
5. 프리팹 계약으로 Flying Graphic, Decal Graphic, Flying Collider, NetworkRigidbody3D를 확인한다.

### 4.3 회수·제한

1. 회수 성공 시 `RecoveryCount + 1` 상태로 인벤토리에 들어오고 월드 카드는 제거되어야 한다.
2. 다음 회수 횟수가 `MaxRecoveryCount`보다 크면 보상 없이 월드 카드만 제거되어야 한다.
3. 손 슬롯이 가득 차면 인벤토리를 변경하지 않고 부착 카드를 월드에 유지해야 한다.
4. `RecoveryCount`가 다른 동일 ItemID는 별도 스택으로 유지한다.
5. 플레이어별 부착 카드 12개 제한과 HUD `OnEmojiUsed` 흐름은 코드·에셋 계약 및 HUD 로직 테스트로 회귀를 감시한다.

## 5. 멀티프로세스 자동화 로직

`MultiplayerTestOrchestrator`가 Host와 Client 실행 파일을 각각 별도 프로세스로 실행한다. 각 프로세스의 `MultiplayerTestAgent`는 명령행 DTO를 읽고 다음 순서로 진행한다.

1. 역할, 고유 세션명, 결과 경로, 예상 인원, 제한 시간을 읽는다.
2. Host가 세션을 생성하고 ready 신호를 기록한다.
3. Client가 동일 세션에 참가한다.
4. 양쪽 모두 `ActivePlayers == 2`가 될 때까지 제한 시간 안에서 대기한다.
5. Host가 게임 씬 로드를 요청한다.
6. 양쪽 모두 게임 씬 인덱스와 스폰된 플레이어 수 2를 확인한다.
7. 각 프로세스가 JSON 결과와 로그를 실행 폴더에 기록한다.
8. 둘 중 하나라도 실패·시간 초과·비정상 종료이면 전체 실행을 실패 처리한다.

## 6. 사용 방법

### 6.1 Unity 메뉴

- 전체 PlayMode: `GW_Devpirot > Tests > Run All PlayMode`
- 이모지 카드 전체: `GW_Devpirot > Tests > Run Emoji Card Lifecycle Fixture`
- 에셋·씬 계약: `GW_Devpirot > Tests > Run Feature Asset Contracts`
- 설정·UI·애니메이션: `GW_Devpirot > Tests > Run Runtime Presentation Fixture`
- 네트워크 방: `GW_Devpirot > Tests > Run Network Room Fixture`
- 타이틀 안정성: `GW_Devpirot > Tests > Run Title Stability Fixture`
- 기존 빌드 2인 실행: `GW_Devpirot > Tests > Multiplayer > Run Existing 2-Player Smoke`
- 빌드 후 2인 실행: `GW_Devpirot > Tests > Multiplayer > Build And Run 2-Player Smoke`
- 실행 중단: `GW_Devpirot > Tests > Multiplayer > Stop Running Smoke`

### 6.2 결과 위치

- PlayMode NUnit XML: `Temp/GW_Devpirot-PlayMode-TestResults.xml`
- 멀티프로세스 결과: `Temp/MultiplayerTests/Runs/<실행시각>/host.json`, `client.json`, `host.log`, `client.log`

## 7. 2026-07-15 테스트 리포트

| 실행 | 결과 | 통과 | 실패 | 건너뜀 | 실행 시간 |
|---|---|---:|---:|---:|---:|
| EditMode 전체 | PASS | 80 | 0 | 0 | 3.395초 |
| PlayMode 전체 | PASS | 48 | 0 | 0 | 14.380초 |
| Feature Asset Contracts | PASS | 9 | 0 | 0 | 0.359초 |
| 2-Player Host | PASS | 예상 2명 / 스폰 2명 / 씬 1 | 0 | 0 | 5.455초 |
| 2-Player Client | PASS | 예상 2명 / 스폰 2명 / 씬 1 | 0 | 0 | 5.432초 |

멀티프로세스 증거 폴더: `Temp/MultiplayerTests/Runs/20260715_022218_329`

### 발견 및 수정된 결함

- 최초 확장 PlayMode 실행에서 `NewEmojiCard.asset`의 `m_decalSprite`가 비어 있어 실패했다.
- 카드 아이콘을 데칼 스프라이트로 연결하고 `m_maxRecoveryCount`를 5로 지정했다.
- 수정 후 ItemDatabase 에셋 계약과 전체 PlayMode 테스트가 통과했다.

## 8. verify-implementation 통합 검증

| 검증 스킬 | 상태 | 결과 |
|---|---|---|
| verify-lobby-navigation | PASS | 중앙 패널 전환, ESC 닫기, 커서 복구, DOTween 피드백 확인 |
| verify-inventory-system | PASS | 직렬화 필드, FormerlySerializedAs, ID 캐시와 누락 로그 확인 |
| verify-ingame-core | PASS | Networked FSM, 서버 권한, TestMode, TickTimer 확인 |
| verify-data-persistence | PASS | DTO POCO, 비싱글톤 SessionContextService, Newtonsoft JSON 확인 |
| verify-sound-system | PASS·권고 1 | 설정 DTO·이벤트·UI 바인딩은 정상. 실제 AudioMixer 적용은 후속 기능 권고 |
| verify-player-mechanics | PASS | 입력 소비, Fake Null 예외, Animator 파라미터, private 필드 규칙 확인 |
| verify-network-physics | PASS | Props NetworkRigidbody·보간·권한 확인. RunnerSimulatePhysics3D는 실제 Runner 생성 시 동적 부착 |
| verify-animation-system | PASS | Humanoid, Translation DoF, Motion, Controller 참조 확인 |

## 9. 유지보수 규칙

- 새 런타임 기능은 순수 계산 테스트와 PlayMode 통합 테스트를 함께 추가한다.
- 새 씬 매니저나 View는 `FeatureAssetContractPlayModeTests`의 씬 의존성 목록에 추가한다.
- 새 이모지 카드는 고유 ID, Icon, WorldPrefab, ProjectilePrefab, DecalSprite, 0 이상의 MaxRecoveryCount를 가져야 한다.
- 새 Props는 NetworkObject, Rigidbody, NetworkRigidbody3D, Collider, InteractableProp과 Interpolation Target을 가져야 한다.
- 네트워크 변경 후에는 PlayMode 전체와 2-Player Smoke를 모두 실행한다.
- 테스트 실패 시 결과를 삭제하거나 완화하지 말고, 실제 런타임 데이터·프리팹·코드 결함을 먼저 확인한다.
