# 스테이지·로딩·인게임 배치 후속 검토

현재 상태는 아래 표가 정본이며, 이 절 이후의 이전 검토는 당시 기록이다. 원본 아트 미확보로 배경·동물·이모지는 임시 색상 도형과 문자이며 PDF 아트와 다르다. 로비의 흰 닉네임 입력은 기존 독립 보조 입력으로 남아 원문과 다르다.

| 요구 | 현재 근거와 한계 |
|---|---|
| P1-01 | 자동 입장 실제 네트워크 not_run |
| P1-02 | 카드 닉네임 분리와 16자 fixture 확인; 실제 저장·동기화 not_run |
| P1-03 | fake 3슬롯 동물 표시 확인; 실제 입장순 배정 not_run |
| P1-04 | 나·교환·READY를 분리한 fixture 확인; 실접속 not_run |
| P1-05 | 3인 준비에 따른 실제 전환 not_run |
| P1-06 | 로비 모달의 raycast 차단·닫기 및 입력 hit fixture 확인; 브라우저 복사·실접속 not_run |
| P1-07 | 임시 색상·문자; 원본 아트 미확보 |
| P2-01 | 수신 snapshot fixture의 좌하단 패널 확인; 실제 교환 not_run |
| P2-02 | 발신 대기 snapshot fixture 확인; 실제 응답 not_run |
| P3-01 | fake 동일 투표에서 개·냥·햄 우정렬, 두 투표의 빈틈없는 우정렬을 두 해상도에서 확인; 색상 문자는 임시 동물 표현 |
| P3-02 | 로컬 fake 클리어 별 표시 및 미클리어 별 비표시 확인; 실제 로컬 저장 격리 not_run |
| P3-03 | 동일 투표 snapshot과 요청 버튼 fixture 확인; 실제 세 명 합의·로딩 전환 not_run |
| P3-04 | 7행 생성과 scroll 끝의 7번째 행 완전 표시를 두 해상도에서 확인; 1번만 실행 가능 |
| P3-05 | 왼쪽 목록·별·투표 표시의 rect와 텍스트 겹침 검사 확인; 원본 목록·동물 아트 미확보 |
| P4-01 | fake 100%·2/3에서 대기, fake 3/3 완료 상태에서 패널 숨김 확인; 실제 전원 로딩 장벽 not_run |
| P4-02 | 전체 불투명 패널 및 하단 중앙 막대·Loading의 두 해상도 bounds와 0/55/100% fake 상태 확인; 원본 배경·막대 아트 미확보 |
| P5-01 | fake ViewModel과 pointer click으로 1인칭 초상 표시·3인칭 숨김 확인; 실제 카메라 전환과 게임플레이 not_run |
| P5-02 | 상단 중앙 제목·힌트 백판과 일반/긴 fixture 텍스트의 두 해상도 bounds·넘침·상호 겹침 검사 확인; 실제 스테이지 실행 not_run |
| P5-03 | 네 이모지 버튼의 pointer hit와 fake 포트 요청 4건, 선택 색상 확인; 실제 P2P 전달·반복 사용 not_run |
| P5-04 | 하단 네 슬롯에 따봉 문자·X·도형 위쪽 화살표·물음표 placeholder와 선택 색상 표시; 원본 아트 미확보 |

PlayMode `capture game_view --source screen` 증거는 `Temp/semari-ui-layout-review/`의 `stage-final-1920.png`, `stage-final-720.png`, `stage-novote-*`, `stage-long-*`, `loading-zero-final-1920.png`, `loading-final-1920.png`, `loading-full-final-1920.png`, `loading-zero-720.png`, `loading-final-720.png`, `loading-full-720.png`, `loading-done-*`, `hud-final2-*`, `hud-third-final-720.png`, `hud-long-720.png`다. 이 화면은 실제 View/ViewModel에 fake 포트와 snapshot을 주입한 격리 fixture이며 실제 네트워크나 완성된 게임 플레이를 뜻하지 않는다. 긴 제목은 테스트용 catalog로 주입한 대표 사례이며 무한 길이의 가독성을 보장하지 않는다.

초기 stage 캡처에서 행 너비 1000이 viewport 850을 초과해 투표 표시가 잘리는 문제를 실측해 LayoutGroup의 자식 너비 제어를 켰다. 최종 rect는 1920 기준 viewport·행 850, 세 투표 표시 x=747/799/851, 720 기준 viewport·행 566.67이며 두 투표만 있을 때도 오른쪽에 모였다. 7행 끝은 두 크기 모두 viewport 안에 완전히 들어왔고 첫 실행 가능 행 pointer click은 fake 투표 요청 1회였다. HUD 초기 검사는 objective와 왼쪽 상태의 rect 겹침을 보고해 상태를 옮겼으며 최종 일반·긴 텍스트 검사는 두 크기에서 겹침·넘침을 보고하지 않았다. 로딩 패널은 1920×1080 및 1280×720 전체를 덮고 막대는 각각 x=510..1410 및 x=340..940의 하단 중앙에 있다.

`PatchSemariStageHud261105Layout.cs`의 dry-run은 diagnostics 0이었고 파일 기반 CLI로 기존 씬과 Root 프리팹을 저장했다. 앞선 근거 불명 Root 위치 세 건은 이번 builder의 Loading 진입점에서 명시적으로 재현하고 불투명 배경 및 두 해상도 rect를 검증했다. HEAD 및 작업 직전 baseline 대비 YAML 문서 ID의 누락·타입 변경은 세 자산 모두 0이며 `stage-hud-ids-final.json`에 기록했다. 스테이지 2개, HUD 18개·이모지 4개, 로딩 3개 직렬화 참조를 확인했다. `script recompile_status`는 completed, failed=false, errors=[]이며 외부 AgentScript dry-run도 성공했다. 자동 도메인 리로드 중 `unity recompile`이 HTTP 400을 반환한 일이 있었으나 Editor ready/compilationFailed=false 확인 후 명시 재컴파일 완료 결과를 따로 확보했다.

Editor는 정확한 물리 root의 Unity 6000.3.26f1 PID 47076, stopped·compiling false이며 TitleScene은 clean 복원했다. 하네스를 직접 재독하고 pending profile과 기존 사용자 dirty 파일을 보존했으며 Unity CLI 및 Orca 보고를 사용했다. 실제 3인 통신·게이트·카메라·게임 플레이, 브라우저 복사, 모든 유니코드 glyph, 빌드·CI는 not_run이다.

---

# 아래는 이전 시점의 작업 이력
# 로비 카드 표시 보완

기존 `m_slotTexts`와 버튼·콜백을 유지하면서 ViewModel의 읽기 전용 확정 snapshot과 로컬 ID를 통해 동물 이름, 카드 하단 닉네임, READY와 나 표시를 분리했다. 기존 수정 버튼을 본인 닉네임 백판의 연필 도형으로 표시하고, 로컬 슬롯이 바뀌면 해당 카드로 이동한다. 교환 버튼은 각 카드의 오른쪽 위에 배치했고 원문 문구 `준비 완료!`, `다른 방 가기`를 적용했다. 닉네임 입력 상자는 기존 보조 입력으로 남으며 연필 버튼이 저장을 요청한다. 원본 동물 그림·로고·배경·아이콘은 미확보여서 색상 도형과 한글 텍스트는 placeholder다.

동일한 fake 3인 snapshot의 변경 전 `p1-final-1920.png`와 변경 후 `cards-final-1920.png`, 실제 1280×720 `cards-final-720.png`는 `Temp/semari-ui-layout-review/`의 PlayMode Game View screen 캡처다. `cards-long-final-1920.png`, `cards-long-final-720.png`는 16자 W 이름 및 READY 변경 snapshot이다. 양 해상도에서 닉네임 16자, TMP overflow 없음, READY와 나 표시의 위치·상태 및 활성 버튼 bounds/겹침 검사가 문제를 보고하지 않았다. 같은 ViewModel을 유지한 상태에서 fake LobbyPort가 새 snapshot을 발행해 이름·READY를 바꾸는 경우도 확인했다. 두 번째 슬롯을 로컬로 바꿀 때 나 표시와 연필 버튼이 해당 카드로 옮겨졌고 EventSystem raycast에서 버튼 hit 및 interactable을 확인했다. 16자 W는 장문 대표 사례이며 모든 유니코드·결합 문자와 누락 glyph를 보장하지 않는다.

씬 변경 전 HEAD와 카드 보완 직전의 YAML 문서 ID를 메모리에서 수집해 변경 후 대조했다. 각 기준 398개 ID 중 누락 0, 타입 변경 0이며 변경 후 450개로, 신규 UI 요소가 추가됐다(`cards-final-ids.json`). 기존 단일 참조 34개·배열 9개와 카드 배열 5개·원소 15개를 Editor에서 확인했다. 새 `BuildSemariLobbyCards261105.cs`는 dry-run diagnostics 0 후 실제 적용·저장했고 제품 C# 재컴파일은 completed 오류 0이었다. TitleScene은 clean 복원, Editor는 동일 물리 root PID 47076, stopped·compiling false이며 테스트용 Game View 크기를 원래대로 복원했다.

이번 작업 시작 전에 이미 존재한 Root 프리팹의 로딩 텍스트·막대 등 위치 3건은 이전 시도에서 하단 로딩 배치를 저장한 이력이 있으나 복원 시도 후 다시 보인 경위는 확정하지 못했다. 이번 카드 task에서 프리팹을 수정하지 않았고 해당 P4 변경은 별도 builder와 실제 로딩 화면 검증 근거가 없어 미검증 상태로 메인에 인계한다. 작업 시작 전 dirty였던 EditorBuildSettings는 HEAD와 CRLF 정규화 후 내용이 동일했으며 사용자 변경으로 추정해 보존했다.

실제 네트워크 입장·교환·닉네임 변경 및 사용자 입력, 모든 유니코드 이름, P3~P5, 빌드·CI는 not_run이다. 하네스 재독, pending 프로필 보존, 명시 프로젝트 Unity CLI와 Orca 보고, clean TitleScene 및 기존 사용자 dirty 파일 보존을 지켰다. 스냅샷 표시를 검증하는 fixture는 fake 데이터이며 실제 접속 증거가 아니다.

---
# 로비 P1/P2 후속 배치 검토

기존 로비 씬의 UI 객체를 제자리에서 이동하고 색을 조정했다. 세 카드는 왼쪽에, 초대·다른 방·준비는 오른쪽 아래에, 도움말·설정은 오른쪽 위에, 교환 수신·대기 패널과 코드 관련 요소는 왼쪽 아래에 두었다. 기존 코드 입력·생성·참가는 다른 방 모달로, 기존 나가기 버튼은 설정 모달의 보조 항목으로 옮겼으며 기존 다른 방 버튼의 퇴장 순서와 View 콜백은 바꾸지 않았다.

`PatchSemariLobbyUi261105Layout.cs`의 file-backed dry-run은 diagnostics 0으로 성공했고 실제 적용을 저장했다. 기존 GameObject 91개의 fileID 누락 0과 View의 단일 참조 34개·배열 원소 9개가 유효함을 확인했다. 원본 component fileID의 변경 전 목록은 수집하지 못해 그 항목의 전후 동일성은 **not_run**이다. 코드상 component 생성·삭제는 하지 않았다. 적용 전 SHA-256은 `Temp/semari-ui-layout-review/lobby-hash-before.json`, 적용 후 SHA-256 및 GameObject ID 대조는 `lobby-ids-after.json`이다.

카메라와 EventSystem이 있는 비네트워크 복제 fixture에 실제 LobbyView와 LobbyViewModel을 연결하고 fake 포트의 점유 3명·두 명 READY 스냅샷 및 교환 수신·대기 스냅샷을 발행했다. `p1-final-1920.png`, `p2-receiving-final-1920.png`, `p2-waiting-final-1920.png`와 `p1-actual720.png`, `p2-receiving-actual720.png`, `p2-waiting-actual720.png`는 PlayMode Game View screen 캡처다. Screen 크기를 각각 1920×1080과 1280×720으로 확인했으며 두 크기의 각 상태에서 활성 버튼 화면 경계·버튼 상호 겹침·활성 TMP 넘침 검사는 문제를 보고하지 않았다. 이는 모든 Graphic 쌍이나 긴 최대 길이 닉네임을 망라한 검사는 아니다.

두 해상도에서 EventSystem raycast와 pointer click으로 다른 방 모달을 열고 배경 입력 차단과 닫힘, 기존 코드 입력의 hit 및 interactable을 확인했다. 설정 모달도 열린 다음 프레임에 배경 raycast 차단과 닫힘을 확인했다. 최초 같은 프레임의 설정 모달 raycast는 등록 전 `blocked=False`였으며, 열린 상태를 다음 CLI 호출에서 검사하면 `blocked=True`였다. 1280 고정 크기 검증용 Game View 임시 크기는 제거하고 원래 1920 선택으로 복원했다.

이전 `lobby-before.png`는 제품 View를 비활성화한 빈 슬롯 fixture이므로 변경 전 실제 ViewModel 상태와의 동등 비교는 아니다. 동등한 3인 상태의 변경 전 캡처는 **not_run**이다. 따라서 캡처만으로 before/after의 상태별 비교를 완료했다고 주장하지 않는다. 개별 원본 아트 부재로 배경·로고·동물 초상·펜/교환 아이콘·별도 닉네임 백판은 여전히 임시 텍스트나 도형이며 PDF와 시각적 차이가 크다. 기존 단일 슬롯 텍스트가 동물·닉네임·READY·나를 함께 표시하므로 원문처럼 독립 배치되지 않는다.

동일 Editor `unity recompile`은 up_to_date, 오류 0이며 외부 AgentScripts는 별도 dry-run으로 컴파일했다. 실제 네트워크 입장·교환·준비, 장문 입력, 나머지 P3~P5, 빌드·CI는 not_run이다. TitleScene은 clean으로 복원하고 Editor는 stopped로 유지했다. 하네스 직접 재독, pending 프로필 보존, Unity CLI 우선 및 Orca 보고를 지켰고, 임시 크기 제거 인자와 리플렉션 조회 실패는 이 보고서에 기록한다(하네스 파일 변경 금지로 사례 파일은 추가하지 않음).

---
# Semari UI 261105 배치 검토 (미완료)

PDF 5페이지의 렌더와 텍스트를 직접 확인했다. PDF에 포함된 6개 이미지는 각각 완성 화면 전체가 합성된 이미지이며 개별 UI 원본이 아니다. Assets와 전달 폴더의 관련 이미지·PSD·AI·ZIP 파일명 검색에서는 개별 원본 후보를 찾지 못했다. 원본 배경, 로고, 동물 초상, 별, 이모지의 경로와 사용권은 미확보다.

1920×1080의 `Temp/semari-ui-layout-review/lobby-before.png`는 실제 PlayMode Game View screen 캡처이나 제품 스크립트를 끈 비네트워크 복제 fixture이므로 실제 연결·준비·동물 표시 상태의 증거가 아니다. 이 화면에서 카드가 화면 중앙에 넓게 배치되고 초대·다른 방과 준비가 원문의 우하단에 모여 있지 않다. 기존 동물 버튼이 겹쳐 보이나 fixture에서 View의 표시 상태를 적용하지 않았으므로 실제 런타임 결함으로 확정하지 않는다. 임시 제자리 배치의 두 해상도 캡처 `lobby-after-1920.png`, `lobby-after-1280.png`는 시험 결과이며 해당 씬 변경은 다른 상태 검증이 부족하여 원복했다. 캡처의 검은 배경은 fixture에 카메라를 포함하지 않은 결과다.

| 요구 | 상태 |
|---|---|
| P1-01~03 | not_run: 자동 입장, 닉네임, 배정의 실제 동작 |
| P1-04 | not_run: 나/교환/READY 실제 표시 조건; fixture는 빈 슬롯 |
| P1-05~06 | not_run: 전원 준비, 버튼, 코드, 모달 동작 |
| P1-07 | 미충족: 원문 아트 미확보, 로비 상대 배치 차이 관찰 |
| P2-01~02 | not_run: 요청·대기 상태와 실제 좌하단 배치 |
| P3-01~05 | not_run: 정렬·별·합의·스크롤·배치 |
| P4-01~02 | not_run: 전원 로딩 게이트·하단 막대 |
| P5-01~04 | not_run: 시점·힌트·이모지 동작 및 배치 |

수정 시도에서 기존 builder가 생성 UI를 재생성해 객체 보존 조건에 맞지 않음을 확인하여 저장 결과를 원복했다. 제자리 수정 시도도 다섯 화면 및 모달 검증이 완료되지 않아 원복했다. 실제 제품 코드·씬·프리팹 변경은 남기지 않았고, 검증 fixture 스크립트와 캡처만 남겼다. 기존 사용자 변경인 Photon 설정 및 DecalCollider 파일은 건드리지 않았다.

동일 프로젝트 Editor PID 47076, Unity 6000.3.26f1, ready, compiling false, PlayMode stopped, auto-tick enabled를 확인했다. TitleScene은 clean으로 복원했다. `unity recompile`은 up_to_date, errors 0이지만 제품 수정의 검증 성공이 아니다. 테스트, 나머지 네 화면의 캡처, bounds·스크롤·모달 차단, 실접속, 빌드 및 CI는 not_run이다.

하네스: 실행 루트 지침·pending profile·Core/Optimization·Karpathy·CLI/worktree를 확인했고 Editor는 명시 경로의 CLI로 제어했다. 두 구형 명령과 PowerShell 인코딩에 의한 script 실행 실패 및 pdfimages 부재를 만났으며 색인을 확인하고 현행 명령/대체 추출로 진행했다. 하네스 파일 수정 금지 범위에 따라 troubleshooting 사례 파일은 추가하지 않았다. 완료 조건을 충족하지 못했다.



