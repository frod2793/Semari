# Semari UI 261105 구현 진행

## 현재 상태

사용자가 승인한 PDF 5페이지·20개 요구의 임시 uGUI/TMP 구현과 T1~T5 코드·씬·프리팹 정적 대조를 진행했다. 코디네이터의 T5 독립 정적 검수에서 직렬화 참조와 기존 객체 보존 및 누적 컴파일 증거를 확인했고, 준비 카드 문구 한 건을 이번에 보완했다. 준비 카드 문구 보완 후 최종 guard 컴파일은 exit 0, C# 오류 0, 입력 SHA-256 전후 일치다. Unit/EditMode/PlayMode, 런타임·시각·3인 통신·브라우저·빌드·CI는 `not_run`이며 실제 동작 PASS를 뜻하지 않는다. 원본 아트·사용권과 배포 URL은 `unknown`이다.

Pipeline 최신 유지 하네스 지시에 따라 `Packages/manifest.json`과 `Packages/packages-lock.json`의 기존 `com.unity.pipeline` 항목만 0.10.0-exp.1로 갱신하는 예외가 승인됐고 다른 패키지 변경은 없다.

## 원문 요구와 구현 연결

| 원문 | 실제 코드·자산 연결 및 미확인 |
|---|---|
| P1-01 | RoomEntryRequest/LobbyViewModel의 자동 Create·Join과 로비 씬; 실행 not_run |
| P1-02 | LobbyRoster/LobbyUiUseCase와 닉네임 입력·저장 버튼; 3인 확정 not_run |
| P1-03 | 호스트 로스터 자동 동물 배정; 입장 순서 실접속 not_run |
| P1-04 | 기존 슬롯 텍스트 3개와 임시 카드 백판·교환 버튼·READY; 시각 not_run |
| P1-05 | 호스트 준비 조건과 StageSelectionView; 동시 3인 not_run |
| P1-06 | 초대/코드 복사·선택 텍스트·다른 방/도움말/설정·좌하단 상태/코드 연결; 브라우저 not_run |
| P1-07 | 로고 글자·카드·버튼 등 임시 Image/TMP; 원본 unknown |
| P2-01 | 로비 교환 패널 문구/네/싫어요와 호스트 스냅샷; 네트워크 not_run |
| P2-02 | 로비 동일 패널의 발신 대기 표시; 응답·만료 실측 not_run |
| P3-01 | StageSelectionView의 Dog→Cat→Hamster 색상 Image와 우측 정렬; 시각 not_run |
| P3-02 | 개인 클리어 저장과 행 별 표시; 개인 격리 실측 not_run |
| P3-03 | 호스트 동일 투표와 기존 레벨 장벽; 3인 실측 not_run |
| P3-04 | ScrollRect와 7행 catalog; Level01만 실행 가능, 나머지 준비 중; 스크롤 관측 not_run |
| P3-05 | 목록 백판·별 문자·아이콘 여백; 원본 unknown, 화면 겹침 not_run |
| P4-01 | 기존 LevelLoadBarrier와 LevelBegin, 상시 Root LoadingOverlayView; 런타임 not_run |
| P4-02 | Root 전체 화면 패널·빈 track·filled sprite 및 준비 수 텍스트; 진행률 관측 not_run |
| P5-01 | LocalFollowCamera yaw/pitch, LevelHudView 시점 버튼·로컬 초상; 시각 not_run |
| P5-02 | 확정 stage catalog 제목/힌트의 기존 HUD 중앙상단 참조; 실측 not_run |
| P5-03 | 42/43 host 승인과 4개 반복 이모지 버튼; 실제 3인 not_run |
| P5-04 | 4개 임시 색상 Image와 한글 라벨·선택 표시; 원본 unknown 및 시각 not_run |


## 최종 검수 보완

- 공유 `LobbyViewModel.FormatSlot`에서 각 준비된 카드에 `READY!`를 표시한다. 로비와 레벨 진입 화면이 같은 포맷 함수를 사용한다. 슬롯 이벤트 기반 회귀 테스트 소스는 작성했으며 실행은 `not_run`이다.
- 첫 컴파일은 테스트에서 다른 어셈블리의 internal 메서드를 직접 호출해 CS0117로 exit 6이었다. 테스트를 공개 슬롯 이벤트 경로로 고친 뒤 동일 물리 root의 guard 컴파일은 exit 0, C# 오류 0, Tundra 성공 및 입력 해시 전후 일치다.
- T4 재검수 당시 이전 T4 scratch 원본 로그를 같은 이름으로 덮어쓴 이력은 보존한다. 이전 결과는 당시 보고·독립 검수 기록에, 이후 T4 검수 결과는 별도 scratch 파일에 남겼다.

## 과거 작업 이력 (작성 시점 상태)

- 원문 목표: PDF 5페이지의 20개 요구를 임시 uGUI/TMP 표현으로 실제 기능에 연결한다. R1~R10은 원문에 없는 권장 정책이다.
- T1a: 로스터·이름·교환·준비·스테이지 투표 Core 상태를 추가했다.
- T1b: UI 포트·유즈케이스, 13~17번 wire, 호스트 처리와 버전 분리를 구현 중이다. 독립 검수와 최종 컴파일 증거가 필요하다.
- 테스트 실행·런타임·시각 검증·빌드·CI·Photon 접속은 `not_run`이다.
- T2~T5 화면·로딩·HUD·씬 연결이 남았으며 최종 기능 완성을 주장하지 않는다.
- T1b 최종 대상 경로 CLI 컴파일: exit 0, C# 오류 0, 입력 SHA-256 사전·사후 일치. 테스트 소스는 작성했으나 실행하지 않았다. 연결·경합의 독립 정적 리뷰와 실기기 검증이 남는다.
- T2 부분 구현: 진입 파서·로컬 설정·초대 복사·랜딩 명령/표시를 추가했다. 코드 충돌만 재시도하기 위해 승인된 ISessionPort.cs, SessionOperationResult.cs, CreateRoomUseCase.cs, PhotonP2PSessionAdapter.cs 결과 전달 경로를 확장했다.
- 컴파일 최종 명령 exit 0, success=true, C# 오류 0, 입력 해시 일치. 다만 실행 직전 타 Editor 4개임에도 조건 분기 없이 명령을 실행해 4프로세스 예산 확인 규칙을 위반했다. 타 Editor 종료·잠금 제거는 하지 않았다.
- JavaScript 구문 검사는 통과했고 테스트 실행·런타임·3인 접속·브라우저 검증은 not_run이다. T2의 테스트 명세, UI 기능 완성도 및 T1b 일부 서식의 독립 검수가 남는다.
- T2 후속: 다른 방 참가·생성·닫기, 도움말/설정 닫기, 선택 가능한 코드·공유 URL 표시를 View 코드에 연결했다. 새 직렬화 참조는 T5 씬 패치가 필요하다. 초기 진입 1회·충돌 한정 3회·복사 취소/거절·Dispose의 회귀 테스트 소스를 추가했으며 실행은 not_run이다.
- 이전 컴파일의 4 Editor 예산 위반은 유효한 절차 실패로 보존한다. 재발 방지를 위해 Unity 실행과 같은 프로세스의 guard가 실제 Unity 주 프로세스 수를 메모리에서 확인하고 4 이상이면 Unity를 실행하지 않도록 했다. 기존 위반 당시 컴파일 성공을 안전 절차 통과로 간주하지 않는다.
- Orca 재시작 후 기존 구현자 provider session을 복구해 T3 파일 작업을 진행했다. 7행 스테이지 선택(1개만 실행 가능), 로컬 별 표시, 기존 로딩 장벽의 준비 집계 및 18번 상태 패킷, 선택 ID 기반 씬 로드와 Root 로딩 표시 코드를 연결했다. T2 다른 방 콜백의 지연 완료 수명 확인을 위해 승인받은 LobbyViewModel.IsDisposed 읽기 전용 프로퍼티를 추가했다.
- T3 대상 물리 root의 guard 적용 Unity batch compile exit 0, Tundra 성공, C# 오류 0, 입력 SHA-256 전후 일치. EditMode·PlayMode·3인 접속·시각 검증·빌드·CI는 권한 밖 not_run. T3 새 View와 직렬화 참조의 씬/Root prefab 배치는 T5에서 수행한다. 이전 Editor 예산 위반 기록은 유지한다.
- T4 파일 수준 구현: 로컬 1/3인칭과 yaw·pitch, 원래 렌더러 상태 복구, 확정 스테이지 제목·힌트 및 로컬 클리어 기록, 42/43 이모지 요청과 호스트 승인·2초 HUD를 연결했다. T3 리뷰 보완으로 투표한 동물만 Dog→Cat→Hamster 순으로 우측에 빈틈없이 정렬하고 텍스트 여백을 확보했다. 신규 HUD 참조와 한글 TMP 라벨·색상 Image의 씬 배치는 T5에 남는다.
- T4 대상 root guard 적용 compile exit 0, error CS 0, 입력 SHA-256 전후 일치. 테스트 실행·실제 3인·시각·빌드·CI는 not_run이며 실제 화면과 통신 완료를 주장하지 않는다. 과거 Editor 예산 위반 기록은 그대로 보존한다.
- T4 독립 검수 보완: reliable ordered ctrl에서 플레이어별 마지막 이모지 request/event sequence만 저장해 중복·역순을 거절하고 새 세대에서 초기화한다. 유효한 순차 요청의 횟수·쿨다운 제한은 없다. 변경 후 별도 guard 컴파일 exit 0, C# 오류 0, 입력 해시 전후 일치; 테스트 실행은 not_run이다.

- T5: `BuildSemariLobbyScene.PatchLobbyUi261105`, `PatchRootLoadingOverlay261105`, `BuildSemariLevel01Scene.PatchLevelUi261105`만 공식 background `script.run`으로 적용·저장했다. 로비의 카드·초대·교환·다른 방·도움말·설정·스크롤 선택, Root 상시 로딩 구독자와 별도 패널, 레벨 초상·시점·이모지 참조를 연결했다. 최초 dry-run의 씬 보존 조건 거절 후 clean 미저장 기본 씬을 보존하는 additive 방식으로 조정했다. 세 자산에 원래 있던 GameObject 식별자는 삭제되지 않았고 기존 한글 폰트 디렉터리 28파일 SHA가 유지됐다.
- 로딩 패널 Canvas sortingOrder=1000, 화면 전체 stretch 및 빈 track/기본 Unity UI sprite의 Filled 자식을 사용한다. 로비의 sibling 순서는 일반 컨트롤 → 선택 패널 → 교환/다른 방/도움말/설정 순서이고, 후자의 전체 화면 modal은 입력을 차단한다. 레벨 HUD의 초상 안에 기존 자기 동물 텍스트를 유지한다. 해당 구성은 정적 확인이며 시각·실행 결과가 아니다.
- 기존 Pipeline 최신 유지 하네스 지시로 코디네이터가 `Packages/manifest.json`, `Packages/packages-lock.json`의 `com.unity.pipeline` 항목만 예외 승인했다. 공식 `unity pipeline install --force --package-version 0.10.0-exp.1` 및 Unity 재해석 후 두 항목과 PackageCache가 0.10.0-exp.1이며 다른 패키지 변경은 없었다. 누적 컴파일 exit 0, C# 오류 0, 입력 SHA 전후 일치; 각 저장 script.run의 내·외부 성공과 asset/font hash를 scratch에 보존했다.
- 리소스 인벤토리: P1 배경·로고·동물/닉네임 카드·버튼, P2 요청 팝업, P3 목록·별·투표 표시, P4 배경/바, P5 초상·이모지·힌트는 임시 색상 Image 및 한글 TMP다. 원본 파일·원본 크기·투명도·사용권은 모두 `unknown`; Unity 기본 UI sprite는 로딩 fill에만 사용했다. 기존 `BMJUA_ttf SDF.asset`을 참조하며 원본 또는 atlas를 수정하지 않았다.
- 여전히 `not_run`: Unit/EditMode/PlayMode·런타임·씬 Inspector·화면/해상도·3인 네트워크·브라우저 클립보드·빌드·CI. 기존 사용자 데이터와 과거 4 Editor 예산 위반 기록을 보존하며 메인 독립 정적 검수가 남는다.
- T5 보완 적용 후 카드 3개의 기존 텍스트 객체는 보존하고 임시 색상 Image 백판을 연결했다. 추가 `script.run` 저장 후 원래 GameObject fileID 삭제 0건을 정적 대조했으며, 27개 신규 로비 단일 참조·교환 버튼 3개·HUD 단일 참조 5개·이모지 버튼 4개·Root 단일 참조 3개가 비어 있지 않다. 신규 builder 진입점의 마지막 서식 정리 후 두 dry-run도 각각 내·외부 성공했으며 실제 씬·프리팹 세 자산은 이 전에 저장한 동등한 로직으로 생성됐다. Unity가 직렬화한 빈 YAML 필드의 후행 공백은 `git diff --check`에 보고되며 직접 YAML 수정 금지에 따라 그대로 보존했다.
