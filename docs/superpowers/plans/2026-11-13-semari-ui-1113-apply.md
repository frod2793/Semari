# SEMARI UI 1113 적용 계획

> 승인: 사용자 요청의 적용 가능 범위 구현·관련 EditMode/레이아웃·실제3인 빌드 검증; worker 단독 실행, 커밋/푸시 금지.

기준 dev d9b9c588, WebGL 주 대상/Standalone. 물리 루트 `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, Unity6000.3.26f1. .agents/AGENTS.md 직접 재독; 기존 DS_Store2/recovered 문서 보존. Unity CLI/Pipeline exact-root만 사용하고 Rabbit_Rush는 조작하지 않는다.

## 화면 대응과 적용 판단

| 시안 | 현재 구현 | 적용 | 제한/미적용 |
|---|---|---|---|
|001 랜딩|Lobby.unity/LobbyView/SemariUi261105|흰 배경, 로고/태그라인, 카드/ME/닉네임/교환/Ready 리본, 버튼/방코드/도움말·설정. Canvas1920x1080|프로필 PNG는 배경만 있음; 얼굴 원본 없음 → 제공된 동물 실루엣+이름으로 역할 구분. 정확한 시안 폰트 미제공 → 기존 BMJUA SDF. 시안의 작은 준비완료 버튼은 같은 위치의 버튼 상태 대안으로 해석; 중복 행동 버튼은 만들지 않음|
|002 받은 교환|LobbyView.SwapPromptChanged/수락·거절 기존버튼|전체 dim, 받은 panel, 네!/싫어요, 동적 상대닉네임·문구, 원형 대기 표시|호스트 deadline과 클라이언트 동기 시계가 View에 없어 시간 감소 게이지는 미적용; 추정 카운트다운 금지|
|003 보낸 교환|같은 SwapPanel의 waiting 상태|대기 panel/동적 문구/회전 spinner, 응답 버튼 비노출|도메인 교환/만료 규칙 변경 없음|
|004 스테이지|StageSelectionView/ViewModel/ScrollRect행 template|제목/색면 배경/행 이미지/번호/동물 투표아이콘/개인 클리어별/선택·클리어 상태 Sprite|시안 우측3개 축소 COMPLETE는 상태 예시로 해석하여 중복 가짜 클리어목록 미생성. 기존7개 stage와 준비중 상태 유지(4개가 보이고 스크롤). clear는 실제 HasCleared만 사용|
|005~007 로딩|Root.prefab/LoadingOverlay261105/LoadingOverlayView|008 깨끗한 배경 원본, LOADING 글씨, 빈 바/3색 full bar를 기존 LocalProgress에 Filled 연결; 준비수·실패 안내 보존|005~007은1081px 높이 시안;1920x1080 기준 배치. 가짜 진행/최소 대기시간을 넣지 않음|
|008 로딩 배경|개별 배경 파일 없음|클린1920x1080 PNG 원본을 추가 리소스로 복사|39개 개별PNG + 클린시안008 1개 =40개 바이트 동일 복사|
|009·010 일러스트|특정 UI대응 없음|조사만|1024x765 일러스트로 별도 적용 위치 미지정; 기본 로딩의008을 사용|

## 정확한 파일과 책임

- `Assets/_Game/Art_2D/UI_1113/**`: 원본40개 및 Unity Sprite 메타; UI Sprite(single),2048,무압축,alpha,fullrect로 설정. byte SHA256 보존.
- `AgentScripts/ApplySemariUi1113.cs`: 기존 객체/참조를 재사용하는 additive-scene/LoadPrefabContents API 패치 + 검증. YAML 수작업 금지, 열린 dirty/대상 씬 보존.
- `Assets/_Game/Scenes/Lobby.unity`, `Assets/_Game/Prefabs/SemariRootLifetimeScope.prefab`: 해당 UI 배치/직렬화 참조만 API 저장. Root 실제 경로는 기존 빌더 상수로 재확인.
- `LobbyView.cs`: Sprite 상태·동물 역할 그림/ME·Ready 버튼·교환 panel/대기 회전·닉네임 입력 표시 바인딩만 보완; VM/도메인·네트워크 규칙 불변.
- `StageSelectionView.cs`, `StageSelectionViewModel.cs`: 제공된 row/투표/별 이미지와 로컬확정선택 표시(LocalPlayerId 읽기 속성만).
- `Assets/_Game/Tests/EditMode/Ui1113LayoutTests.cs`: 실제 Sprite/scene/prefab 참조·레이아웃·raycast/진행바 계약; 관련 기존 VM/UiRules 테스트 함께 실행.

## 순서와 증거

1. 원본40개 복사/해시검증 → Unity API Sprite import 및 표시 바인딩 최소 수정.
2. file-backed 패치로 Lobby/Root UI 저장 → compile0과 scene/reference/geometry검증. 기존 VerifySemariUi261105Layout의 fixture/Audit 경로를 재사용해 겹침·잘림 확인(실제 네트워크 증거와 분리).
3. LobbyViewModelTests/LobbyUiRulesTests/LobbyUiUseCaseTests/StageSelectionViewModelTests/LoadingOverlayViewModelTests 및 새 레이아웃 EditMode 실행.
4. WebGL Development 빌드 후 격리3페이지로 로비→교환 거절/수락→Ready→스테이지 투표→실제 로딩 캡처; frame별 캡처는 제품 상태 주입 없이 브라우저 녹화에서 추출.
5. `~/Downloads/Semari_테스트영상_20261113/ui_1113/` 비교이미지/README·로그·auto변경 목록. 자동 PNG.meta/ProjectSettings는 되돌리지 않고 의도 변경과 분리. Player/우리 Editor 종료.

## 원본 리소스 ↔ ASCII 별칭

| 원본 | UI_1113 별칭 |
|---|---|
| SEMARI_로고.png | `logo.png` |
| 교환 신청_받은 유저_N.png | `swap_decline.png` |
| 교환 신청_받은 유저_Y.png | `swap_accept.png` |
| 교환 신청_받은 유저_로딩_게이지.png | `swap_timer_fill.png` |
| 교환 신청_받은 유저_로딩_배경.png | `swap_timer_bg.png` |
| 교환 신청_받은 유저_박스.png | `swap_received_panel.png` |
| 교환 신청_배경.png | `swap_overlay.png` |
| 교환 신청_요청 유저_대기 중.png | `swap_spinner.png` |
| 교환 신청_요청 유저_박스.png | `swap_waiting_panel.png` |
| 랜딩_다른 방 가기.png | `other_room.png` |
| 랜딩_도움말.png | `help.png` |
| 랜딩_설정.png | `settings.png` |
| 랜딩_준비 완료.png | `ready_ribbon.png` |
| 랜딩_준비완료 박스.png | `ready_button_done_bg.png` |
| 랜딩_준비완료.png | `ready_button_done_label.png` |
| 랜딩_준비하기 박스.png | `ready_button_bg.png` |
| 랜딩_준비하기.png | `ready_button_label.png` |
| 랜딩_초대하기.png | `invite.png` |
| 랜딩_캐릭터 교환 요청.png | `swap_icon.png` |
| 랜딩_플레이어 닉네임.png | `nickname_bg.png` |
| 랜딩_플레이어 닉네임_이름 수정.png | `nickname_edit.png` |
| 랜딩_플레이어 프로필1.png | `profile_dog.png` |
| 랜딩_플레이어 프로필2.png | `profile_cat.png` |
| 랜딩_플레이어 프로필3.png | `profile_hamster.png` |
| 랜딩_플레이어 프로필_본인_색상1.png | `self_dog.png` |
| 랜딩_플레이어 프로필_본인_색상2.png | `self_cat.png` |
| 랜딩_플레이어 프로필_본인_색상3.png | `self_hamster.png` |
| 로딩_글씨.png | `loading_label.png` |
| 로딩_미완료 바.png | `loading_empty.png` |
| 로딩_완료 바.png | `loading_full.png` |
| 스테이지 선택_기본_선택O.png | `stage_selected.png` |
| 스테이지 선택_기본_선택X.png | `stage_idle.png` |
| 스테이지 선택_선택 표시_강아지.png | `stage_vote_dog.png` |
| 스테이지 선택_선택 표시_고양이.png | `stage_vote_cat.png` |
| 스테이지 선택_선택 표시_햄스터.png | `stage_vote_hamster.png` |
| 스테이지 선택_제목.png | `stage_title.png` |
| 스테이지 선택_클리어_별.png | `stage_star.png` |
| 스테이지 선택_클리어_선택O.png | `stage_cleared_selected.png` |
| 스테이지 선택_클리어_선택X.png | `stage_cleared_idle.png` |
| 시안 _2026-11-13-22-18-01 008.png | `loading_background.png` |

## 실행 결과 (2026-11-13 최종)

진행도100% — 적용 가능한 UI와 승인된 Standalone 3인 검증 완료; WebGL 런타임 검증은 미완료로 구분한다.

| 항목 | 실제 결과·증거 |
|---|---|
|원본/직렬화|40/40 SHA256 동일; Sprite API import, additive scene/LoadPrefabContents 저장. YAML 직접 편집 없음|
|컴파일/회귀|최종 compile completed/failed=false/errors=[]; 관련 EditMode 중복 제외53건 PASS(실행54건: UI4+Lobby48+Stage1+Loading1, Lobby 필터의 UI1중복). 최종 표시 회귀 보강 UI4/4 PASS. 기존 VerifySemariUi261105Layout.Audit screen848x958/buttons10, bounds/overlap/overflow 없음|
|실제 UI에서 발견·수정|닉네임 초안 덮임 RED→GREEN; 준비 라벨이 버튼의 형제라 PNG와 중복, 새 로고가 기존 Stage panel보다 뒤에 추가되어 겹침, 재실행 시 새 RoomCode 라벨까지 비활성화되는 문제를 원인 지점에서 수정. 표시 회귀 RED1→GREEN4|
|WebGL 빌드|FAIL:22.00초/errors2/warnings12. SDK csc /shared가 Unity.VisualScripting.Core 등 컴파일 중 SwitchConstantValueHelper.CompareSwitchCaseLabelConstants MissingMethodException. 실패 Player rsp에 Assets/Plugins/Roslyn 참조 없음; 원인 확정 또는 UI 오류로 단정 금지. 승인된 고유 /shared 인수 격리는 CS2007로 거부되어 해당 BuildPlayer는 시작되지 않음|
|임시 상태 복원|uWindowCapture2개 Importer의 serialized/dirty/meta/native instance exact 복원. 추가 컴파일 인수는 API로 원값 복원 후 빈 WebGL map entry도 SerializedObject API로 제거; ProjectSettings 전체 바이트가 격리 전 snapshot과 동일함을 확인. SDK/공유 compiler/Rabbit 프로세스 조작 없음|
|Standalone|첫 Development 성공107.52초/errors0/warnings112; 시각 결함 수정 후 승인된 재빌드 성공20.63초/errors0/warnings114. 외부 출력 /tmp/semari-ui1113/Semari-UI1113.app. 기존 Runtime Pipeline 입력 도구를 빌드 옵션 extraScriptingDefines로 이 검증 빌드에만 포함; PlayerSettings 영구 define 변경 없음|
|3인 실측|RM7QFL3/3 접속→교환 요청의 송신/수신 화면→거절 후 유지→재요청/수락 후 Cat/Dog 역할·색·ME 전환→각 Ready와 리본→Stage 투표 아이콘→실제 Loading progress/준비3/3→세 Player 모두 Level01. ViewModel 상태 강제·가짜 진행 없음|
|런타임 로그|각3 Player console error0, 원본 Player log exception/error/fatal/not supported 문자열0. 검증 빌드 Pipeline의 baked signing key 없음 경고1씩(method push 미사용); 최종 Build114경고와 별개|
|증거|~/Downloads/Semari_테스트영상_20261113/ui_1113/: 시안/실제 비교5장(3840x1120), actual 원본화면1920x1080, 3인 합성 ui_1113_multi_session.mov35.99초/1920x360, README·로그·변경목록|
|정리|우리3 Player/runtime quit 및 우리 GW Editor/editor quit(저장/폐기 없음) 완료. Rabbit Editor64666/88177 exact projectPath와 ready 유지. Library 복구 원본/clone은 /tmp/semari-ui1113/Library-corrupt-original 및 Library-corrupt-backup 보존|

의도 변경91파일은 evidence/intended-files.txt에 정확 목록; 기존 DS_Store2/recovered 문서3개 보존. 자동 변경152파일은 기존 PNG.meta150개, ProjectSettings.asset(WebGL batching/패키지 define 갱신), Decal_card.mat(SHADOWCASTER 비활성 항목 제거)이며 UI 의도분이 아니고 되돌리지 않았다. PerformanceTestRun 임시 JSON은 Editor 종료 과정에서 패키지가 정리하여 최종 dirty에 없다.

시안과의 제한: 얼굴 원본/정확 폰트 없음으로 제공 실루엣+기존 BMJUA를 사용; 로딩 하단은 클린008 원본을 쓰므로 시안의 추가 흰 페이드와 다르고 실제 준비수/실패 안내가 남는다. 동기 deadline이 View에 없어 원형 표시는 불확정 대기이며 가짜 카운트다운을 만들지 않았다. 009/010 별도 일러스트 위치, 가짜 COMPLETE 목록은 미적용.

not_run: 최종 WebGL Player/브라우저3인(빌드 컴파일러 실패), 초대 복사·다른 방·도움말·설정의 실제 UI 클릭 회귀(기존 콜백/참조 보존 정적 확인), 전체 PlayMode/Android/외부 CI(이번 UI 검증 범위 아님). 전체 diff-check는 Unity 직렬화가 생성한 빈 YAML 값의 후행 공백으로 실패하며 C# diff-check는 통과; YAML 수동 정리는 하지 않았다.

하네스 준수: 구현 worker 단독, CLI/Pipeline exact-root, 무포커스 입력·자기 Player 창 ScreenCaptureKit 캡처, API 자산 편집, 미검증 PASS 금지, 커밋/푸시 없음, Rabbit_Rush 조작 없음.
