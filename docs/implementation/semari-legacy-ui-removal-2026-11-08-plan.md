# Semari 레거시 UI 선택 삭제 계획

> 2026-11-08 최종 구현 갱신: A/B와 추가 승인 C/D를 적용했다. 승인 집합은 씬36루트/509GO와 OutGame UI 컴포넌트2개, 정확 UI 자산9개+meta이며 잔존0이다. 실제 compile 및 승인된 유한 Play/참조·보존/재실행 검증을 완료했다. 기존 GameScene 비UI Missing218/재질 참조 누락21과 승인된 기존 Missing 참조7건의 Unity 저장 정규화는 별도 명시했다. 상세 결과는 `semari-legacy-ui-removal-2026-11-08-implementation.md`를 따른다. 아래 원래 조사/미승인 표현은 실행 전 역사이며 현재 승인·실행 상태를 대신하지 않는다.

> 실행자는 프로젝트 하네스와 이 계획을 다시 읽고, 코디네이터의 다음 구현 지시 후에만 적용한다. 현재 산출물은 읽기 inventory/계획이며 새로운 UI 삭제는 실행하지 않았다.

**Goal:** 2026-11-05 UI 기획에 없는 옛 메뉴·4인 로비·재화/인벤토리·중복/디버그 UI를 선택 제거하면서 현행 3인 게임의 입력·세션·로딩·기본 복귀를 유지한다.

**Architecture:** 현행 Presentation의 삭제된 표시 참조와 콜백만 함께 정리한다. 네트워크·Core·물리·캐릭터·DI의 동작을 바꾸지 않는다. Title의 정상 bridge를 최소 자동 로비 진입으로 수용하고 새 옛 스크립트 복구 클래스를 만들지 않는다.

**Tech Stack:** 실제 Unity 6000.3.26f1, Unity CLI/Pipeline 0.10.0-exp.1, C# 및 Unity scene/prefab API. 프로필은 pending이므로 감지된 Layered/Clean/VContainer 등의 선택을 새 승인으로 확정하지 않는다.

**Spec:** `E:/Documents/카카오톡 받은 파일/Semari_UI_261105.pdf` 물리 5페이지, `Semari_261029.pdf` 물리 11페이지를 직접 읽었다. 2026년 10월 이전 기획은 근거로 사용하지 않는다. UI 5페이지는 렌더된 그림까지 모두 확인했다.

## 현재 조사 경계와 증거

실행 루트 normal_checkout `E:/Unity_workSpace/Projects/GW_Devpirot`, branch `work/semari-remaining-20261101`. PID 2560/port 7800/version 6000.3.26f1 exact projectPath, ready/compiling=false/stopped, TitleScene 단독 clean을 확인했다. `.agents/AGENTS.md` 전체 직접 재독, 실제 pending 보존, Core/Optimization Base/Karpathy와 현행 CLI 두 가이드를 적용했다. 재사용 가능한 새 Editor 자동화는 아직 만들지 않았다.

새 조사에서는 scene/prefab/YAML을 읽기만 했다. YAML 수동 수정, 새 Runtime, 씬 열기/저장, UI 삭제를 하지 않았다. 기존 Missing 정리의 Play 검증 결과와 이번 조사 실행 권한을 혼동하지 않는다. 기존 scene UI의 실제 렌더/로비 동작은 직전 Missing 정리 검증에서 관측했으나, 새 삭제안의 runtime 검증은 `not_run`이다.

증거 폴더 `Temp/semari-legacy-ui-removal-20261108/`:

- `pdf-text.txt`, `ui-page-1.png`~`ui-page-5.png`: PDF 직접 추출 및 시각 확인.
- `inventory.json`: 6 scene와 소유 prefab의 GO fileID/계층/활성/컴포넌트/직렬화 필드 및 prefab instance 원본 연결.
- `scene-ui-inventory.txt`, `candidate-summary.txt`, `bindings.txt`: 사람이 읽을 요약.
- `local-field-consumers.json`: 같은 asset의 fileID 소비자와 직렬화 필드 경로.
- `all-assets-ui-prefab-consumers.json`: Assets 전역 `.unity/.prefab/.asset/.cs/.json`의 UI prefab GUID 소비자 조회.
- `inspection-source-hashes.json`: 조사한 scene/UI prefab/관련 View C#의 현재 해시.

정적 scene 레코드 수(실제 runtime 객체 수 아님): Title 115 GO/UI 108, Lobby 104/101, Level01 75/39, LevelEntry 10/7, GameScene 457/97, OutGameScene 3/0. Title은 prefab 확장 시 실제 261개 GO임을 앞 작업에서 확인했다. stripped prefab 레코드 때문에 정적 수를 삭제 객체 수로 사용하면 안 된다.

## 유지 기준: PDF 물리 페이지 매핑

| 근거 | 현행 유지 대상 | 근거/소비자 |
|---|---|---|
| UI p1 | LobbyCanvas/SemariUi261105의 카드 1/2/3, 닉네임·편집 펜·본인·READY, 초대/방 코드/다른 방, 도움말/설정 | LobbyView의 m_slotTexts/m_card*·m_nickname*·m_invite*·m_otherRoom*·m_help*·m_settings* |
| UI p1 | 기존 RoomPanel/Button_준비와 Text_준비 | 이름은 옛 부모 아래지만 실제 현행 준비 버튼이다. m_readyButton/m_readyLabel로 소비되므로 삭제 금지, 먼저 현행 root 아래로 API reparent |
| UI p2 | SemariUi261105/교환 요청과 네/싫어요/대기 텍스트 | LobbyView BindUi261105/func_OnSwap*와 ViewModel 상태 이벤트 |
| UI p3 | 스테이지 선택/ScrollRect/Viewport/Content/비활성 행 템플릿 | StageSelectionView가 런타임 7행, 개인 별, 우측 개/냥/햄 투표 아이콘을 생성. 비활성 템플릿도 유지 |
| UI p4 | SemariRootLifetimeScope.prefab/LoadingOverlay261105 전체 | LoadingOverlayView의 m_panel/m_progress/m_readyText, root scope DI 등록. local progress/준비 인원 표시이므로 옛 Title LoadPanel과 구별 |
| UI p5 | LevelHUD/힌트 백판/Objective | m_objectiveText. 상단 스테이지 정보/힌트 표시 |
| UI p5 | LevelUi261105/내 동물 초상/MyAnimal, UI_따봉/UI_엑스/UI_위쪽/UI_물음표, UI_1인칭/UI_3인칭 | LevelHudView의 portrait/emoji/camera 버튼 참조와 기존 콜백 유지 |
| 게임 p8, 정상 복구 동작 | LevelHUD Restart/ReturnToRoom/Leave, ConnectionOverlay, ClearedPanel/AbortedPanel/AbortedReason | 재시도·정상 세션 종료/중단 복귀·연결 상태 복구의 현재 동작. 이름이 기획서에 없다는 이유만으로 제거하지 않음 |
| 기반 객체 | 모든 현행 EventSystem/Canvas/CanvasGroup/DI scope/LevelNetSync/카메라/Input/roomstate/physicsroots | UI 표시에 종속된 불필요 graphics만 선택 삭제하며 기반 객체는 보존 |

게임 PDF 물리 p11은 파밍/재화/성장 제거, 금고 제한시간 탈출→퍼즐/전원 출구, 카드 횟수 제한 제거를 명시한다. 마이크 소통 자체를 금지하지 않으므로 `VoiceSettings`라는 이름만으로 현행 설정·네트워크 전체를 삭제하지 않는다. 삭제 후보는 옛 Title/GameScene 소비의 이전 SettingsPanel instance이며 현행 SemariUi261105/설정은 별도 구현이다.

## 자산 GUID

| asset | GUID |
|---|---|
| Assets/_Game/Scenes/TitleScene.unity | 39638a2fc12d82d4089076859edb51db |
| Assets/_Game/Semari/Scenes/Semari_Lobby.unity | 4dc5bc00b87ec45558ff05b2a8e7bbe1 |
| Assets/_Game/Semari/Scenes/Semari_Level01.unity | a5858cf28a4b04431ba321a6429fbc60 |
| Assets/_Game/Semari/Scenes/Semari_LevelEntry.unity | b91b950dd257d4bc69bd203c1febf31e |
| Assets/_Game/Scenes/GameScene.unity | 99c9720ab356a0642a771bea13969a05 |
| Assets/_Game/Scenes/OutGameScene.unity | 09141cfc9e144a64cbd926ea7b98d1ab |

아래 GO fileID는 해당 scene GUID와 조합한 식별자다. prefab은 scene instanceID + source GUID/fileID를 병기한다. 실제 API 적용 때 GlobalObjectId/계층/컴포넌트 계약을 함께 검사하고 이름 하나로 Find하여 삭제하지 않는다.

## A. 다음 구현으로 제안하는 현행 진입·로비 정리

### TitleScene: 옛 메뉴를 거치지 않는 직접 로비 진입

UI p1은 첫 진입이 로비이고 이전 PLAY/OPTION/GUIDE 메뉴 페이지가 없다. 제안은 **기존 SemariTitleEntry를 자동 진입 bridge로 수용**하는 안이다. BuildSettings의 첫 씬 교체는 이미 dirty인 ProjectSettings를 건드리므로 제안하지 않는다.

- 기존 `SemariTitleEntry` component fileID 664366722를 API로 UI 하위에서 같은 scene의 최소 bootstrap GO로 옮기거나 정상 컴포넌트를 새 bootstrap GO에 복제한 후 기존 컴포넌트를 제거한다. Start에서 기존 guarded LoadSceneAsync 경로를 호출하고 버튼 필요 조건만 제거한다. `m_playButton` 필드/Configure/RestoreButton은 새 UI 없이 필요한 최소 코드로 축소한다. 중복 로드 방지와 실패 로그는 유지한다.
- 그 후 아래 legacy graphics branch만 API 삭제한다. `[GameUI]` Canvas 자체(fileID 1604814397), EventSystem, Camera, Spline, Systems는 이번 UI 선택 삭제에서 유지한다. Canvas는 비어 있어도 즉시 자동 로비 로딩이 실행돼 빈 Title에서 멈추면 안 된다.
- 기존 PLAY persistent listener는 기존 버튼과 함께 의도적으로 제거된다. 이번 Missing 정리에서 보존한 연결을 자동 진입 routing으로 대체하는 것은 **다음 구현 지시 후** 적용할 변경이며 현재는 보존돼 있다.

| scene hierarchy 삭제 root | GO fileID | 영향 |
|---|---:|---|
| [GameUI]/Title_panel 전체 | 664366719 | PLAY/OPTION/GUIDE, GuidePanel, Logo, version 포함. bridge 선이동 필수 |
| [GameUI]/Main_panel | 532813138 | 옛 매칭/Host/방 목록/닉네임 메뉴. 현재 정상 소비자 없음 |
| [GameUI]/RoomListPanel | 840208452 | browser scroll 및 RoomList instance 포함 |
| [GameUI]/CreateRoomPanel | 2066037808 | 옛 max players/password/quickjoin 입력 |
| [GameUI]/waitingRoomPanel | 1265048069 | 옛 4카드/시작/나가기/Ready/roomcode 포함. 현행 로비의 3카드와 별개 |
| [GameUI]/LoadPanel | 1958768513 | 옛 loading graphics. root의 현행 LoadingOverlay는 유지 |
| [GameUI]/RoomPasswordPanelController | 1519051356 | 옛 roomname/password 모달 |
| [GameUI]/SplashPanel | 282672216 | 이미 비활성인 옛 splash |
| [GameUI]/SettingsPanel | instance 2107399647 | source bc539125e9ee247aaba2a95749b3323c, root GO 5685732601946053375. instance만 삭제 |

Title 카드 source GUID `26045e95b93285e40bdde4e2a2ae6c3e`, root GO `3361927321716430642`; instance `87503666`(Player_Text), `1817168655`(Slot2), `104838431`(Slot3), `654933214`(Slot4). 모두 waitingRoomPanel 삭제에 포함하며 추가 중복 삭제하지 않는다. RoomList source GUID `135612a4f5cfec248977af99c4d0f695`, root GO `771125498025022703`, instance `8043690981267581766`은 RoomListPanel 삭제에 포함한다.

현재 Title의 정상 persistent Button 호출은 PLAY→SemariTitleEntry.func_OnPlayClicked 한 건뿐이다. 나머지 이전 UI callbacks는 Missing 정리로 제거된 옛 컴포넌트이고 복원하지 않는다. Systems의 빈 옛 매니저 GO는 UI 삭제에 필요하지 않으므로 그대로 둔다.

### Semari_Lobby: 재사용된 준비 버튼을 살린 선택 삭제

공통 접두사 `SemariLobbyLifetimeScope/LobbyCanvas/`.

| 삭제 후보 | GO fileID | 현재 정상 소비자 및 선행 정리 |
|---|---:|---|
| RoomPanel/Button_강아지 | 1435510492 | LobbyView.m_animalButtons[0] 및 Dog callback |
| RoomPanel/Button_고양이 | 469674178 | m_animalButtons[1] 및 Cat callback |
| RoomPanel/Button_햄스터 | 647337333 | m_animalButtons[2] 및 Hamster callback |
| RoomPanel/Button_Start | 2046286911 | m_startButton, StartButtonChanged. UI mode에서 이미 숨김 |
| RoomPanel 빈 부모 | 1948826026 | 먼저 Button_준비 GO 822232207(컴포넌트822232209)와 Text_준비 GO454081549(컴포넌트454081551)를 SemariUi261105로 API reparent. m_roomPanel 표시 필드는 정리 |
| Text_Offline | 1843288427 | TMP1843288429, m_statusText. 현재 InRoom/접속 진단 status 표시. 방 코드 자체는 현행 초대 정보에 남김 |
| SemariUi261105/다른 방 선택/Input_RoomCode | 667203203 | TMP_InputField667203205 = 옛 m_roomCodeInput |
| SemariUi261105/다른 방 선택/Button_방 만들기 | 219004709 | Button219004711 = 옛 m_createButton |
| SemariUi261105/다른 방 선택/Button_참가 | 1913426035 | Button1913426037 = 옛 m_joinButton |

현행 `다른 방 선택/방 코드` GO1298493075, `버튼_참가` GO134364516, `버튼_새 방` GO1634647854, `버튼_닫기` GO975613683은 m_otherRoom*로 연결돼 있으므로 유지한다. 닉네임 입력과 현재 카드의 이름/READY/나/교환, 설정의 나가기·시점은 유지한다.

필수 C# 수정은 `Assets/_Game/Semari/Scripts/Presentation/Lobby/LobbyView.cs` 하나다. 삭제한 m_roomCodeInput/m_createButton/m_joinButton/m_statusText/m_roomPanel/m_animalButtons/m_startButton 참조, 해당 Bind 필수 조건·Add/RemoveListener·옛 private callbacks·이벤트 구독/표시 handler를 함께 제거한다. **m_readyButton/m_readyLabel, card 상태, BindUi261105, m_otherRoom* callbacks와 session Enter/Leave는 유지**한다. ViewModel/UseCase/Photon adapter의 상태·3인 게이트 API는 변경하지 않는다. status 제거로 성공 진단 문구가 사라지는 것은 의도한 결과이며, 현재 초대 상태/오류 표시까지 필요한지 메인 정적 리뷰에서 확인하고 새로운 창을 만들지 않는다.

## B. 현행 Level UI의 디버그 표시 정리

`Assets/_Game/Semari/Scenes/Semari_Level01.unity`, 공통 root `LevelHUD`.

| 삭제 후보 | GO fileID / TMP fileID | 소비자 |
|---|---|---|
| KeyStatus | 1082853034 / 1082853035 | LevelHudView.m_keyStatusText, KeyStatusChanged |
| DoorStatus | 2076631579 / 2076631580 | m_doorStatusText, DoorStatusChanged |
| ExitCount | 1444427196 / 1444427197 | m_exitCountText, ExitCountChanged |
| RetryCount | 515570295 / 515570296 | m_retryCountText, RetryCountChanged |
| Status | 1578937668 / 1578937669 | m_statusText, StatusTextChanged |

이들은 상시 debug 문자열이며 UI p5의 상단 힌트/portrait/emoji와 별개다. `Assets/_Game/Semari/Scripts/Presentation/Level/LevelHudView.cs`에서 대응 필드/필수 Bind 조건/구독/handler만 제거한다. Initialize 기존 호출자 호환을 위해 기존 파라미터 시그니처는 유지하고 삭제된 표시 인자를 무시하는 최소안이 가능하다. ViewModel/네트워크 상태 발행 API는 유지한다. 실제 모든 C# Initialize 호출자는 적용 전 다시 검색하며 없음을 확인하지 않고 시그니처를 변경하지 않는다.

Restart/ReturnToRoom/Leave의 실제 콜백은 유지한다. ConnectionOverlay, AbortedReason, ClearedPanel/AbortedPanel은 연결 종료/복귀 및 정상 상태 화면이어서 삭제하지 않는다. 기존 4emoji 알림과 selected 상태도 유지한다. UI root 1663349703/LevelHudView1663349704, hint root1822753440, LevelUi261105183483766, LevelNetSync1310325339, Input/카메라/물리 root는 보존 계약 대상이다.

### LevelEntry 호환 화면

`Assets/_Game/Semari/Scenes/Semari_LevelEntry.unity`, 접두사 `SemariLevelEntryLifetimeScope/LevelEntryCanvas/`.

삭제 후보는 `Text_레벨 진입 — 게임플레이 미구현` GO647337333/TMP647337335 및 `Text_슬롯 0/1/2: 빈 자리` GO1631890246/822232207/454081549(TMP 각각 +2)이다. 모두 구 handoff 진단 표시다. `LevelEntryView.cs`의 m_statusText/m_slotTexts 필수 검사와 해당 표시 구독/handler를 제거해야 한다. Canvas GO947627390/View947627392, 나가기 Button GO2046286911, scope GO543247155 및 ReturnToLobbyRequested/Leave 수명은 유지한다.

현재 RootLifetimeScope는 PhotonP2PSessionAdapter를 등록하고 StageCatalog는 Semari_Level01을 사용한다. 그러나 FusionSessionAdapter.cs는 여전히 LevelEntryScenePath를 참조하고 BuildSettings에도 LevelEntry가 남아 있다. **LevelEntry scene/DI/View/나가기 자체 삭제나 네트워크 routing 교체는 이 계획에 포함하지 않는다.** 이 호환 화면의 진단 graphics만 지우는 방식으로 빈 Title에 갇히는 종류의 routing 변경을 피한다.

## C. 옛 GameScene/OutGameScene: 읽기 조사 결과, 실제 삭제 보류

직전 지시는 이 두 scene를 UI와 참조 읽기까지만 허용했다. 다음 목록은 후속 삭제 후보 inventory이며 이번 다음 A/B 구현에 자동 포함하지 않는다. GameScene 전체나 Canvas/물리/금고 로직을 삭제하지 않는다.

공통 prefix `=====[UI]==============/Canvas/`:

| 후보 hierarchy | GO fileID | 정상/누락 class 및 영향 |
|---|---:|---|
| InGameHUD/WalletPanel | 1790212493 | 재화. InGameHUDView 필드 소비 |
| InGameHUD/BagPanel | 2126406723 | 가방/무게. InGameHUDView 필드 소비 |
| InventoryPanel | 1679519264 | InventoryUI, Slot Parent1353895263 및 Slot Prefab 소비 |
| MissionUIViewPanel | 1706647119 | MissionUIView, 옛 금고/미션 설명 |
| TestMisson_Button | 998088747 | MissionDebugUIView 및 debug button |
| RoundResultLayer | 1573736712 | RoundResultView, RewardAmounts1709561151, 4개PlayerCards2057663299 포함. 옛 재화보상 결과 UI |
| InGameHUD/ClockPanel | 854498425 | 제한시간 탈출 시계 |
| InGameHUD/MinimapPanel | 1546658653 | 8인 marker/옛 미니맵. 현행 3animal UI와 별도 |
| pausePanel | 481266282 | PauseMenuView, player list 및 settings/exit callbacks |
| Pause_Button | 1507089012 | pause callback |
| Setting Penal | prefab instance7292445008246834901 | source SettingsPanel. GameScene instance만 후보 |

InteractionPanel GO913078870과 InGameHUD GO229415561 자체는 보류한다. 현재 legacy gameplay 소비와 UI가 결합돼 있으며, 이번 자료에서 관련 옛 `InGameHUDView/InventoryUI/RoundResultView/PauseMenuView/MissionUIView` C# 파일은 Assets에서 발견되지 않았다. **복구 코드를 만들지 않고**, 삭제 전 실제 연결 컴포넌트의 live SerializedObject와 외부 소비자를 확인해야 한다. 원본 missing이 존재할 가능성과 정상 컴포넌트 여부를 정적 class 문자열만으로 확정하지 않는다.

OutGameScene GUID09141cfc9e144a64cbd926ea7b98d1ab은 GO `Main Camera`392207206, `Directional Light`497451836, `UIManager`2016233063 세 개이며 직렬화된 Canvas/UI graphics는 없다. 이름만으로 UIManager 또는 scene를 삭제할 근거가 없으므로 삭제 목록 없음.

## D. UI prefab 원본 삭제 여부

| prefab asset / GUID | 현재 소비자 | 결정 |
|---|---|---|
| Assets/_Game/Prefabs/Player_Text (TMP).prefab / 26045e95b93285e40bdde4e2a2ae6c3e | TitleScene의 4 instance | 우선 scene instance 삭제. 그 뒤 전역 GUID/Resources/Addressables/문자열 로딩 소비자가 0임을 API dependency로 확인한 경우에만 asset+meta 삭제 후보 |
| Assets/_Game/Prefabs/RoomList.prefab / 135612a4f5cfec248977af99c4d0f695 | TitleScene | 위와 동일 |
| Assets/_Game/Prefabs/UI/SettingsPanel.prefab / bc539125e9ee247aaba2a95749b3323c | TitleScene, GameScene, Art_2D/.../Resources/=====[UI]==============.prefab | 공용 source 삭제 금지. Title instance만 먼저 제거 |
| Assets/_Game/Prefabs/player_Text (TMP) 1.prefab / 2bc42ab0748f96d409aa35f050ee898e | GameScene, 위 Resources UI prefab | source 유지, legacy instance 후속 조사 |
| Assets/_Game/Prefabs/Slot Prefab.prefab / ff2a6484a1c50cf4d99742a6c67ccd40 | GameScene, 위 Resources UI prefab | source 유지 |
| Assets/_Game/Prefabs/UI/EmojiFeedEntry.prefab / 0879d35264b2d4b8d803bee1123a118a | GameScene, 위 Resources UI prefab | 현행 고정4emoji와 다른 구현이지만 shared 소비자 남아 source 유지 |
| Assets/_Game/Semari/Prefabs/SemariRootLifetimeScope.prefab / 3815b6ecf0b9b49f1a89b7e938ed64c1 | Assets/_Game/Data/VContainerSettings.asset | 현행 root/loading, 전체 보존 |

`Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/=====[UI]==============.prefab`은 기존 원본 UI/art 리소스 보존 경계다. 읽기 소비자로만 기록하며 폴더 DeleteAsset/원본 아트 삭제를 하지 않는다. 위 GUID 검색은 직렬화/코드 상수 검색이며, dynamic loading이 절대 없음을 증명하지 않는다. 따라서 기본 실행안은 **원본 prefab 파일을 남기고 scene instance를 지우는 것**이다. unused asset 삭제가 실제 화면 정리에 필요하지 않다.

## 구현 파일과 실행 순서

메인 검수/다음 지시로 정확 범위를 확정한 후 같은 작업자가 적용한다. 현재 작성한 계획 자체는 이 파일과 Temp 증거만 write한다.

- [ ] 1. 하네스 전체 재독, actual profile pending/normal_checkout 확인, exact Editor status 및 모든 열린 scene clean 확인, auto-tick, Console cursor 확보. dirty 발견 시 보존하고 scene 덮어저장 중지.
- [ ] 2. 승인 scene/C# 각각 원본 사본과 SHA256, GUID/meta/fileID/정상 component snapshot, 외부 필드 참조를 보관. `AgentScripts/RemoveSemariLegacyUi.cs`를 후속 승인 시 새로 만들고 Inspect/Apply/Validate 분리. 파일 기반 run_script 실제 컴파일을 먼저 수행.
- [ ] 3. `SemariTitleEntry.cs`의 auto Start 최소 변경과 bootstrap 이전을 준비하고 정상 로딩 계약을 확보한 후 Title의 명시 root 9개만 scene API 삭제·저장. listener 대상이 사라진 정상 Button이 남지 않는지 검사.
- [ ] 4. `LobbyView.cs`의 제거 대상 참조/구독만 정리. 기존 ready GO를 SemariUi261105에 world/anchored 위치 보존 reparent하고 기존 불필요 branch와 중복 입력/버튼/status를 API로 삭제·저장. 현행 카드, ready/otherRoom/swap/settings 참조는 non-null 계약.
- [ ] 5. `LevelHudView.cs` 표시 참조 5개를 정리하고 Level01의 지정 GO5개만 삭제. Field/callback null을 방치하지 않고 Bind gate가 정상 UI까지 막지 않게 한다. LevelEntryView.cs도 지정 diagnostic graphics4개만 제거하고 나가기/return lifecycle 유지. 네트워크/physics source는 무변경.
- [ ] 6. 원본 source prefab은 기본 보존. GameScene/OutGameScene은 읽기 유지. asset 삭제 확대가 필요하면 정확 소비자와 대상만 메인에게 전달한다.
- [ ] 7. 동일 Editor `unity recompile --project-path ... --json`, 모든 builder entry 실제 메모리 컴파일. scene API 재로드 후 missing0/외부 danglingfield0/기반 객체·캐릭터 해시 동일·삭제 white-list 외 정상 객체/type/필드/활성/Transform 동일 검증.
- [ ] 8. 메인에게 삭제 목록/정상 보존/필드 listener 정리/컴파일·미실행 검증을 보고하고 독립 리뷰를 받는다. 전체 테스트·3인·빌드·외부CI·설치·commit/push는 요청 없으므로 not_run.

### 후속 구현의 정확 C# 후보

1. `Assets/_Game/Semari/Scripts/Presentation/Title/SemariTitleEntry.cs`: 자동 bootstrap와 버튼 참조 제거만.
2. `Assets/_Game/Semari/Scripts/Presentation/Lobby/LobbyView.cs`: 위 명시 old controls/status 필드 및 수명 구독 제거만.
3. `Assets/_Game/Semari/Scripts/Presentation/Level/LevelHudView.cs`: diagnostic 표시 5개 필드/구독 제거만, 필수 게임/세션 controls 유지.
4. `Assets/_Game/Semari/Scripts/Presentation/LevelEntry/LevelEntryView.cs`: slot/status diagnostics만 제거, leave/return lifecycle 유지.
5. 후속 승인 시 `AgentScripts/RemoveSemariLegacyUi.cs` 신규 자동화.

`SemariRootLifetimeScope.cs`, `Semari*LifetimeScope`, `StageSelectionView`, `LoadingOverlayView`, ViewModel/Core/Photon/Fusion/동물 모터·Presenter·모델, ProjectSettings/Packages는 변경 제안 대상이 아니다. 원본 아트/씬의 사용자 변경도 보존한다.

## 후속 검증 제안과 현재 not_run

검증 실행 권한은 다음 지시에 따르며 이 계획이 권한을 추가하지 않는다. 권장 승인 범위는 짧은 Play: Title 자동→Lobby 첫 진입, 3카드/닉네임/나/준비/초대/다른방/교환팝업/설정 시점 기본 관측, 새 missing/error, Leave→offline0→Playstop/Title clean이다. Level UI는 scene/SerializedObject 검사와 현재 정상 입력 연결 검사를 먼저 수행하고, 3인 없이 강제로 stage gate를 넘기거나 가짜 peer를 생성하지 않는다.

이번 조사 C# 제품 변경 없음: 컴파일 N/A. inventory Python 세 파일은 실제 실행 완료이며 출력 JSON/텍스트 생성 확인. PDF text 출력의 Windows cp949 emoji 실패는 추출/렌더 완료 후 콘솔 출력만 실패한 것으로 파일 UTF-8 읽기 및 `python -X utf8`로 해결했다. Missing cleanup의 컴파일/Runtime 성공은 별도 보고서 `semari-missing-components-cleanup-2026-11-08.md`에 있다.

하네스 핵심 준수: 직접 재독/actual pending/Core+Optimization Base/Karpathy/CLI exact identity, Orca 수신 지시로 범위 구분, helper 미생성/공유 Editor 직렬 사용, 원본 및 dirty 보존, 조사 write 범위 준수. 이번 신규 runtime/UI 삭제/테스트·빌드·CI·설치·commit/push는 not_run. 보호 hook의 Codex 강제 실행을 주장하지 않는다.
