# Semari 레거시 UI 삭제 구현 — 2026-11-08

## 상태와 범위

A/B/C/D 승인 집합의 레거시 UI 잔존0을 확인했다. 씬 합집합36루트/509GO, OutGame UIDocument1+Missing1, 정확 자산9개와 meta9개를 삭제했다. 기존 Missing 참조의 저장 정규화7건도 코디네이터가 정확한 owner/field/old→0 범위로 승인했고 검증했다. 최종 유한 Play 1회를 마쳐 자동 로비 진입/현행 UI/정상 퇴장/새 warning·error0을 확인했다. 독립 최종 정적 리뷰는 코디네이터 소유다.

`normal_checkout`, `E:/Unity_workSpace/Projects/GW_Devpirot`, branch `work/semari-remaining-20261101`, 실제 profile `pending`이다. Editor 의존 작업으로 PID2560/port7800/6000.3.26f1/exact projectPath/ready/compiling=false/stopped를 확인하고 auto-tick을 활성화했다.

## A/B 결과

| 씬 | 삭제 루트 | 제거 GO | 제거 정상 컴포넌트 | 최종 Missing / dangling |
|---|---:|---:|---:|---|
| TitleScene | 9 | 253 | 746 | 0 / 0 |
| Semari_Lobby | 9 | 17 | 55 | 0 / 0 |
| Semari_Level01 | 5 | 5 | 15 | 0 / 0 |
| Semari_LevelEntry | 4 | 4 | 12 | 0 / 0 |
| GameScene (C 합집합) | 9 | 230 | 657 | 기존 비UI218 / 기존 재질21 |
| OutGameScene | 컴포넌트만 | 0 | 1 | 0 / 0 |

OutGame의 별도 Missing1 제거는 정상 컴포넌트 수에 포함하지 않는다. 씬 정상 컴포넌트 제거 합계1,486개 중 Title Entry1개는 새 bootstrap으로 이전했다. D의 7개 prefab 내용은341GO지만 중첩 source와 씬 instance가 겹치므로 씬509GO와 합산하여 객체 실체 수로 주장하지 않는다.

Title 컴포넌트 수에는 기존 정상 SemariTitleEntry의 이전 위치에서 제거가 포함된다. 동일 클래스는 새 SemariTitleBootstrap에 정상 복제했다. 새 GO/Transform/Entry 3항목을 추가하고 Start가 기존 가드 있는 LoadSceneAsync를 호출한다. 실패 때만 로그와 최소 IMGUI 재시도 버튼을 제공한다. 구 PLAY 필드/Configure는 제거했다. 기존 `AgentScripts/PatchSemariTitleEntry.cs`는 구 PLAY 생성용으로 이제 재실행 대상이 아니다.

Lobby 준비 버튼 GO822232207/문구 GO454081549를 SemariUi261105로 SetParent(true)하고 전후 world corner 4개의 오차 제곱 0.0001 이하를 검사했다. 참조 ID는 유지된다. 승인된 삭제 필드/리스너/구독/handler만 정리했고 card/ready/닉네임/swap/otherRoom/help/settings/Enter·Leave는 유지한다. 구 status를 소비하던 InviteStatusChanged 표시 구독도 제거했으며 ShareTextChanged의 초대 문자열 표시는 유지한다.

LevelHudView는 지정된 진단5개만 정리했다. Initialize 진단 인자는 `AgentScripts/BuildSemariLevel01Scene.cs:179` 호출자 호환으로 받되 사용하지 않는다. Objective/MyAnimal/emoji/camera/Restart/ReturnToRoom/Leave/ConnectionOverlay/Cleared/Aborted를 유지했다. LevelEntry는 진단4개만 정리하고 leave/return/DI 수명은 유지했다.

## 검증과 증거

증거 루트는 `Temp/semari-legacy-ui-removal-20261108/ab/`다.

- backup/: 제품8파일과 meta 원본. initial-hashes.json: 기존 tracked/untracked 4,978파일 SHA256. changed-existing-files.json: 승인 제품8파일만 변경. 캐릭터21/source38/새Art/ThirdParty/Photon/DecalCollider/ProjectSettings/Packages/Anim_Test 등 기존 사용자 변경은 시작 바이트와 동일하다.
- before-0..3.json / validate-0..3.json / differences-0..3.json: API 정상 객체/type/필드/활성/transform/asset 참조 비교. 지정 삭제 집합·필드와 의도한 자식 목록/ready parent 외 차이0. 재로드 임시 핸들 `.m_FileID/.m_PathID`만 별도 제외하며 GlobalObjectId 참조 비교는 유지한다.
- bindings-1..3.json: 실제 View 선언 직렬화 참조와 배열 항목 모두 non-null. Unity 내부의 정상 null prefab bookkeeping 필드는 제품 필드와 구별한다.
- compile-final.json: script recompile_status up_to_date/failed=false/errors=[]/compilationFailed=false. 실제 domain compile도 completed/failed=false를 확인했다. 최상위 unity recompile HTTP400은 실패이며 성공 증거로 쓰지 않는다.
- validate-final-raw.json / idempotent-raw.json: script run 실제 메모리 컴파일 성공, 삭제 대상0/Missing0/dangling0. Apply 재실행은 대상0으로 저장·추가변경 없이 끝난다.
- runtime-initial-raw.json: Title에서 버튼 조작 없이 Semari_Lobby 도달, bound=true, 실제 점유1. lobby-screen.png: source=screen 1280x720 실제 Game view. 기존 미완성 아트/빈 자리 표시는 이번 범위에서 확장하지 않았다.
- runtime-ui-raw.json: 기존 onClick으로 help/settings/otherRoom open-close 확인. runtime-offline-raw.json: 기존 Leave 후 Offline/occupied0/bound=true.
- play-console-raw.json: 시작 cursor222 이후 새 warn/error0. 이전 로그와 CLI 구명칭 오류가 누적 버퍼에 있어 전체 counts0이라는 주장은 하지 않는다.
- Play stop 후 Title 단독 clean/root5. 모든 씬 조작은 finally로 원래 SceneManagerSetup 복원.

현행 명령: `unity command script run --file AgentScripts/RemoveSemariLegacyUi.cs --entry RemoveSemariLegacyUi.<entry> --project-path E:/Unity_workSpace/Projects/GW_Devpirot --json`. Inspect/Apply/Validate/Runtime/RuntimeUi/Leave/InspectRemaining/InspectSources를 실제 컴파일·실행했다. 구 run_script/editor_status는 script run/editor status로 이름이 바뀌었다.

## C/D 사전 조사와 추가 승인 근거

remaining-live.json/remaining-proposal.json/source-live.json은 API 읽기 결과다. GameScene의 기존 C11루트는 193GO/내부 Missing5이며 씬 전체 기존 Missing228이다. 정상 외부 참조는 Canvas/InGameHUD 자식 목록뿐이고 살아있는 제품 script consumer0이다. 누락 컴포넌트의 옛 필드는 live SerializedObject로 볼 수 없어 복원/추정하지 않는다.

C11루트만 삭제하면 InteractionPanel(5GO), InGameHUD의 CluePanel/EmojiFeedPanel/Crosshair/InfoIcon 등 구 UI가 남아 추가 승인을 받았다. 부모 포함 합집합으로 삭제했고 Canvas/EventSystem/물리·게임 기반/다른 root는 보존했다. 비UI Missing은 이번 UI 작업으로 고쳤다고 주장하지 않는다.

OutGameScene에 기존 정적 inventory가 놓친 정상 UIDocument2016233064가 있었다. UIManager GO2016233063의 Missing1과 sourceAsset MainTitle.uxml의 실제 Title/Start/Option/Credit 구 메뉴를 직접 확인했다. 추가 승인으로 UIDocument와 해당 Missing만 제거했고 GO/Transform/Camera/Light는 남겼다.

D 사전 직접 소비자: Player_Text (TMP)/RoomList는 A/B 후0. 다른6source/리소스 자산은 C 및 구 Resources UI prefab을 순서대로 제거한 뒤 소비자0이 됐다. Resources 동적 로드 부재의 완전 증명은 아니며 이 특정9자산의 실측 근거를 검수한 명시 삭제 승인에 따라 진행했다. 승인 집합 외 원본 아트/일반 폴더는 삭제하지 않았다.

## C/D 적용 및 추가 raw 비교

코디네이터 승인 msg_75a8bf8449f9에 따라 GameScene 기존11후보+InteractionPanel+InGameHUD 전체를 합집합으로 만들어 상위9루트/230GO/정상컴포넌트657개를 제거했다. UI 하위 Missing10도 함께 사라져 GameScene은228→218이며, 기존 비UI 재질 dangling21은 그대로다. Canvas 자식0/Graphic0, 외부 정상 소비자0, API 정상 상태 차이0이다. OutGame은 UIDocument1개+Missing1만 제거했고 GO/Transform/Camera/Light를 보존해 Missing0이다.

정확 D9자산+meta는 AssetDatabase.DeleteAsset으로 순차 제거했다. 삭제 직전 각각 전체 AssetDatabase 직접 소비자0, 코드 정확 로드키/Addressable 설정 검색0을 기록했다. cd/delete-0..8.json은 GUID·실제파일/meta SHA256, cd/backup은 원본이다. 삭제 순서는 승인된 Resources 구UI prefab→6source prefab→MainTitle/OutGamePanel이다. Assets/ProjectSettings/Packages의 삭제 GUID 잔존 검색0이다. 범위 외 폰트/스프라이트/USS/모델/폴더 meta는 보존했다.

cd/validate-raw.json/cd-final-validate-raw.json/idempotent-raw.json: 실제 builder 메모리 컴파일 및 실행 성공. 재Apply 대상0/추가 자산삭제0이고 idempotence-hash-differences.json은[]다. cd/compile-after.json: 실제 재컴파일 completed/failed=false/errors=[]/compilationFailed=false이다. 기존4,978 baseline 차이는 승인된 제품10파일+문서plan1+9asset/meta18개=29개뿐이다.

첫 GameScene 저장에서는 Fusion의 sceneSaving bake가 정상 NetworkObject73개의 배열을 재작성했다. 이는 cd/failed-bake-differences.json에 보존하고 정확 최초 백업 바이트를 FileUtil.ReplaceFile로 복원했다. YAML을 수동 편집하지 않았다. Fusion의 공개 OnBakeScene/Handled 훅을 저장 동안만 등록하고 finally 해제한 뒤 재적용하여 배열 크기·실제 정상 참조를 포함한 API 상태 차이는0이다. 패키지/네트워크 소스는 수정하지 않았다.

추가 raw YAML **읽기 비교**에서 retained 문서의 의미 있는 차이13건을 확인했다(cd/raw-retained-field-deltas.json). 6건은 기존 Missing UI manager1377829905의 삭제 UI 필드가 Unity 삭제에 의해0으로 정리된 것이다. 나머지7건은 정상 Fusion.NetworkObject5개의 NetworkedBehaviours 원소가 기존 Missing 컴포넌트 fileID를 가리켰으나 원래 API에서 null이었고 Unity 씬 저장이 이를 fileID0으로 정규화했다. 코디네이터가 msg_3e6665612810에서 이 정확한7건만 승인했다. 모든 raw fieldID/바이트가 불변이라는 주장은 하지 않는다.

| owner fileID | 배열 index | 기존 Missing target → 저장 값 |
|---|---:|---|
|104652015|0|104652016 → 0|
|328666927|0|328666925 → 0|
|328666927|1|1641999054 → 0|
|328666927|2|1505986867 → 0|
|1312140496|0|1312140497 → 0|
|1612083767|0|1612083765 → 0|
|1777985898|0|1777985896 → 0|

cd/missing-normalization-evidence.json과 missing-normalization-api-verified.json은 각 원본 target의 m_Script GUID/이전 class 문자열, 실제 AssetDatabase GUID 해석 시 script/class 부재, 원본/최종 SerializedObject null을 매핑한다. cd/network-object-array-verification.json은 73개 정상 NetworkObject 전부의 NetworkedBehaviours/NestedObjects 배열 길이·살아있는 참조·순서 동일을 확인했다. 임시 PreserveNetworkBake 이벤트 핸들러가 실제 invocation list에서 해제됐음도 API 확인했다. SDK 소스는 영구 변경하지 않았다.

## 삭제 자산 GUID

| 정확 자산 | GUID |
|---|---|
|Art_2D/Demo_TemporaryUIAndMockups/Resources/=====[UI]==============.prefab|5616c6b368a1a4b8581bdbd0eb3db9a0|
|Prefabs/Player_Text (TMP).prefab|26045e95b93285e40bdde4e2a2ae6c3e|
|Prefabs/RoomList.prefab|135612a4f5cfec248977af99c4d0f695|
|Prefabs/UI/SettingsPanel.prefab|bc539125e9ee247aaba2a95749b3323c|
|Prefabs/player_Text (TMP) 1.prefab|2bc42ab0748f96d409aa35f050ee898e|
|Prefabs/Slot Prefab.prefab|ff2a6484a1c50cf4d99742a6c67ccd40|
|Prefabs/UI/EmojiFeedEntry.prefab|0879d35264b2d4b8d803bee1123a118a|
|Resources/MainTitle.uxml|c15593796dc8b484b85ddbca46066317|
|Resources/OutGamePanel.asset|7fef96223b815e343aeeaa70d25cafea|

전체 경로는 모두 Assets/_Game/ 접두사다. 각 meta도 정확히 제거했다. consumer-0..8.json/loading-0..8.json은 각각[]이다. remaining-deleted-guid-references.json도[]이다. 미확정 추가 UI 대상은 발견하지 않았다.

## 최종 Play와 보존 확인

C/D 이후 최종 Play는1회만 실행했다. final-runtime-connected-raw.json에서 Title 자동→Semari_Lobby/bound=true/occupied1/모든 현재 field non-null을 확인했다. 다른 방 버튼은 기존 OpenOtherRoomAsync가 LeaveAsync 완료 후 모달을 여는 흐름이다. 즉시 열림을 기대한 검사 helper가 먼저 실패했으나 제품 변경 없이 같은 Play에서 비동기 완료를 확인했다(final-async-other-room-raw.json, async-other-room-verified.json). final-runtime-ui-complete-raw.json은 help/settings/otherRoom 세 모달 open-close 성공이다. 이 검사 실패를 실제 UI 실패나 성공으로 숨기지 않는다.

final-leave-raw.json/final-runtime-offline-raw.json: 기존 Leave 호출 뒤 Offline/occupied0. final-play-console-after.json: cursor222 이후 새 warn/error 항목0, 현재 Console error0/warning0, compilationFailed=false. 이전 누적 counts는 별도다. final-lobby-screen.png는 실제 다른 방 모달이 열린 screen 캡처이고, A/B lobby-screen.png는1인 기본 로비 캡처다. 파일에 있는 방 코드를 로그/보고에 옮기지 않았다.

final-scenes.json/final-editor-status.json: Title 단독 clean/root5, PID2560/port7800/exact projectPath/6000.3.26f1/ready/compiling=false/stopped. CLI job/백그라운드 Editor 작업을 남기지 않았다.

final-protected-hashes.json: 시작 baseline4,978개 중 승인된 제품10파일, plan1파일, 삭제 asset/meta18개만 차이. 캐릭터/Art/source/ThirdParty/ProjectSettings/Packages/Anim_Test/동물 motor·presenter를 포함한 별도 보호1,486파일 SHA256 차이0이다. 삭제 UI 원본만 최신 정확 승인 예외이며 캐릭터 스킨 결과와 나머지 사용자 dirty는 보존됐다.

신규 Inspector 수동 할당과 persistent 버튼 연결은 없다. 정상 View의 Bind/Unbind 생명주기와 기존 func_ 리스너 연결/해제를 유지하고 삭제된 표시 구독만 정리했다. bootstrap은 builder로 저장돼 추가 사용자 조작이 필요 없다.

## not_run 및 하네스

3인 연결/stage gate 통과/Level Play/Player Build/전체 tests/외부 CI/설치/commit/push는 not_run. 실제1인 대기만 관측하고 가짜 peer를 만들지 않았다. SDK 자격증명/AppId/roomcode는 로그에 출력하지 않았다. 화면 캡처의 초대 UI 코드를 보고문에 옮기지 않는다.

하네스 핵심 준수: Task 시작 AGENTS 직접 전체 재독, 실제 pending/Core+Optimization Base/Karpathy, CLI exact identity/auto-tick, helper 미생성, 기존 dirty·캐릭터 보존, YAML 수동 편집 없음, PrefabUtility/AssetDatabase/씬 API, 미실행 not_run 구분. Claude hook 설치만으로 Codex 강제 실행을 주장하지 않는다. 독립 정적 리뷰는 코디네이터 소유다.

## 실패 수집

```yaml
id: 2026-11-08-ui-cleanup-cli-and-snapshot
status: verified
tags: [unity-cli, serializedobject, snapshot]
symptoms: [구 명령 실패, snapshot 오탐, 검사 builder 임시 컴파일 실패]
error_signatures: ["No command named 'editor_status'", "HTTP 400: Bad Request", "보존 상태 차이", "CS1061"]
```

- 증상: 구 명령/파라미터 거부, 최상위 recompile HTTP400, 재로드 임시 핸들/새 자식 차이, builder 없는 Snapshot 속성 CS1061, 내부 prefab null이 제품 참조로 오인됨.
- 환경: Windows/설치된 Unity CLI/Unity6000.3.26f1.
- 원인: 명령 개편, 임시 핸들 재할당, API 속성 확인 누락, 선언 필드와 내부 필드 미구별. HTTP400 내부 원인은 미확정.
- 해결: 현행 명령 탐색, script recompile_status 실제 completed/up_to_date/errors0 증거, 전역 ID 비교와 임시 핸들 구별, 실제 GetSlot/IsOffline 사용, 선언 필드로 검사 제한.
- 검증: apply-raw/2와 초기 validate raw에 실패 보존, 최종 Validate/Apply/Runtime/UI 성공. HTTP400 자체 소멸은 주장하지 않고 대체 compile 증거만 사용한다.
- 재발 방지: 현행 파라미터/API 확인 후 사용, 검사 예외와 제품 상태 구별.
- 승격 상태: 미승격.

```yaml
id: 2026-11-08-scene-save-fusion-bake-and-async-ui-check
status: verified
tags: [unity, fusion, scene-saving, async-ui]
symptoms: [UI 삭제 저장 시 네트워크 배열 재작성, 다른 방 모달 즉시 판정 실패]
error_signatures: ["C 정상 상태 보존 차이: 73", "otherRoom 열기 실패"]
```

- 증상: C 씬 저장이 UI 외 NetworkObject73개의 배열 길이/순서를 변경하고, 연결 상태의 다른 방 버튼 검사 helper가 비동기 퇴장을 기다리지 않아 실패했다.
- 환경: Unity6000.3.26f1/기존 Fusion NetworkObjectPostprocessor/현행 LobbyView.OpenOtherRoomAsync.
- 원인: 공개 sceneSaving bake가 누락 NetworkBehaviour를 배열에서 제거한다. 다른 방 모달은 원래 LeaveAsync 완료 후 표시된다.
- 해결: 해당 씬의 최초 백업 바이트를 정확 복원하고 승인된 C 저장 동안만 공개 OnBakeScene.Handled 훅으로 기존 배열 상태를 보존한 뒤 finally 해제했다. 모달은 같은 최종 Play에서 비동기 퇴장 완료 후 표시/닫기를 확인했다. 제품/ThirdParty 코드를 바꾸거나 두 번째 최종 Play를 시작하지 않았다.
- 검증: failed-bake-differences.json의73차이→복원/재적용→differences-0.json=[] 및 network-object-array-verification.json의73배열 일치, missing-normalization-api-verified.json의 훅 해제 확인. raw 기존 Missing 참조7건은 별도 승인 예외로 남겼다. final-runtime-ui-raw.json의 조기 실패→final-async-other-room-raw.json 및 final-runtime-ui-complete-raw.json 성공, 최종 Console 새warn/error0이다.
- 재발 방지: scene save callback의 부작용을 정상 상태 snapshot과 비교하고, 비동기 UI의 완료 조건에서 검사한다.
- 승격 상태: 미승격.
