# Semari → _Game 폴더 통합 실행 결과 — 2026-11-08

승인된13개 AssetDatabase.MoveAsset 작업을 실행해 현행 본체184개와 이동 가능한 meta221개를 `_Game` 바로 아래로 통합했다. 운영 씬4개는 `Assets/_Game/Scenes/`에 모였고 기존 EXR 원본 폴더는 그대로다. 기존 부모4개로 병합한 뒤 비어 있는 원본 부모4개와 Semari root만 삭제했다. 충돌/덮어쓰기0이며 구현과 좁은 검증은 완료했고 main 독립 정적 리뷰가 남는다.

## 실행 경계와 원본

Task 시작 `.agents/AGENTS.md` 전체, actual profile/Core/Optimization Base/Karpathy/current CLI/worktree 규칙을 직접 재독했다. `confirmation_status=pending`을 유지했다. normal_checkout 물리 루트 `E:/Unity_workSpace/Projects/GW_Devpirot`, branch `work/semari-remaining-20261101`, 동일 Editor PID2560/port7800/Unity6000.3.26f1/exact projectPath/ready/compiling=false/stopped/Bootstrap 단독 clean/root5에서 auto-tick을 확인했다. helper/새 Editor/worktree는 만들지 않았다.

증거 루트는 `Temp/semari-game-folder-consolidation-20261108/execution/`이다. `baseline.json`은 시작4,799파일 SHA, `git-status-before.txt`는 사전 dirty, `backup/`은 module409파일 및 root.meta/목적지4parent.meta/설정/수정 원본이다. 계획 단계 `file-move-inventory.json`의 모든 source SHA·GUID와 목적지 존재 여부를 실제 API dry-run에서 재확인했다. 추측 reset이나 사용자 dirty 저장은 하지 않았다.

## 실제 API 이동13개

아래 from은 모두 `Assets/_Game/Semari/`, to는 모두 `Assets/_Game/` 기준이다. `move-receipts.jsonl`이 개별 API 성공 직후 기록한 실제13건이며 실제 파일 전체 매핑은 상위 `file-move-inventory.json`에 있다.

| from | to |
|---|---|
|Art|Art|
|Scripts|Scripts|
|Tests|Tests|
|Plugins|Plugins|
|Data/Animals|Data/Animals|
|Prefabs/Animals|Prefabs/Animals|
|Prefabs/SemariRootLifetimeScope.prefab|Prefabs/SemariRootLifetimeScope.prefab|
|Resources/SemariPhotonConfig.json|Resources/SemariPhotonConfig.json|
|Scenes/Bootstrap.unity|Scenes/Bootstrap.unity|
|Scenes/Level01.unity|Scenes/Level01.unity|
|Scenes/LevelEntry.unity|Scenes/LevelEntry.unity|
|Scenes/Lobby.unity|Scenes/Lobby.unity|
|link.xml|link.xml|

본체184개 중 제품 수정은 FusionSessionAdapter의 full scene path literal1개뿐이다. 나머지183본체와 meta221개는 SHA가 그대로다. 모든 이동 asset의 GUID를 meta와 API 양쪽으로 확인했다. Tests 폴더 GUID `e6653c59cf297440a8d22f5653651b3b`도 새 위치에 유지됐다. Bootstrap `39638a2fc12d82d4089076859edb51db`, Lobby `4dc5bc00b87ec45558ff05b2a8e7bbe1`, Level01 `a5858cf28a4b04431ba321a6429fbc60`, LevelEntry `b91b950dd257d4bc69bd203c1febf31e`는 씬/meta bytes와 함께 보존됐다. LevelEntry는 정상 Fusion 호환 호출 경로다.

## 승인된 폴더 identity retire5개

| 삭제한 exact folder | GUID |
|---|---|
|Assets/_Game/Semari/Data|35ed739c4f2284e4c997d6760ebd311d|
|Assets/_Game/Semari/Prefabs|c016ebefd83b34aa69d6bde5cef390f5|
|Assets/_Game/Semari/Resources|60ecda578ff2a4dabb8d43cad6ebb647|
|Assets/_Game/Semari/Scenes|9f38ccfe7ef174daa92abcfb1a49681b|
|Assets/_Game/Semari|964280881d489493a8a578dfabf1ffef|

compile/Validate 성공 후 `Retire`를 호출했다. 각 삭제 직전 actual GUID/백업 meta SHA 일치, disk entries0, API children0, 정상 dependency consumer0을 다시 확인한 `retire.json`/`retire-raw.json`이 있다. AssetDatabase.DeleteAsset만 사용했으며 다른 부모로 올라가지 않았다. 기존 목적지 Data/Prefabs/Resources/Scenes의4parent.meta bytes는 변경하지 않았다. 기존 folder GUID를 새 것으로 덮거나 retired GUID를 복원하지 않았다.

## 정확 문자열·문서·설정 갱신

`path-edits.json`은20파일의 원본/결과 SHA와 desired bytes를 기록한다. 제품1개는 `Assets/_Game/Scripts/Adapters/Network/FusionSessionAdapter.cs`의 `LevelEntryScenePath` → `Assets/_Game/Scenes/LevelEntry.unity`이다. namespace/assembly/게임 규칙/물리/네트워크 payload/AppVersion 변경은0이다.

AgentScripts16개는 계획대로 실제 active path literal만 바꿨다:

- BuildSemariLevel01Scene.cs, BuildSemariLobbyCards261105.cs, BuildSemariLobbyScene.cs
- ConfigureSemariWindowsNativePlugin.cs, BuildSemariWindowsNativeSdk.ps1
- OrganizeSemariScenes20261108.cs: m_new4개만 변경, m_old 역사적 매핑 보존
- PatchSemariCharacterResources.cs: runtime root만 변경, 아티스트 source 경로 보존
- PatchSemariLobbyUi261105Layout.cs, PatchSemariStageHud261105Layout.cs
- RunSemariUiAfterCleanup20261108.ps1, RunSemariUiRuntimeAudit.ps1
- VerifySemariDevConfig.cjs, VerifySemariRoomEntry.cjs, VerifySemariRtcBridge.cjs
- VerifySemariUi261105Layout.cs, VerifySemariUiAfterCleanup20261108.cs

README/CLAUDE의 현행 물리 경로·씬 목록과 README 현재 tree만 갱신했다. 역사적 진행 기록/doc/evidence와 Archive3개는 보존했다. actual `.agents/config/project-profile.conf`는 test_root 한 줄만 `Assets/_Game/Tests`로 바뀌었고 pending/architecture/source_root/다른 모든 bytes는 그대로다. 하네스·스킬 파일은 수정하지 않았다.

BuildSettings는 API의 새4path/기존 GUID/기존 enabled/Bootstrap→Lobby→Level01→LevelEntry 순서를 반영하고, 재승인된 정확 m_Scenes 블록 fallback으로 디스크에 영속화했다. 파일 전체 결과는 원본에서 네 `path: Assets/_Game/Semari/Scenes/` 접두사만 바꾼 bytes와 정확히 같다. config2개·BOM/EOL/header/씬 블록 밖 bytes는 동일하다. 시작 SHA `b394915679dab8748d4c06ee41dbf25843a4303e321c095f66856fa188b57aaf`, 결과 SHA `7523ccc13bae31f6c99c84be825471010b99476767a1ce75ae84e9889312c047`이다. 다른 settings/Packages는 불변이며 전체 SaveAssets/SaveProject는 호출하지 않았다. BuildProfile은0이다.

## 실제 검증 결과

새 `AgentScripts/ConsolidateSemariGame20261108.cs`는 Inspect/Apply/Validate/Retire/ValidateAfterRefresh와 좁은 Runtime/Leave만 제공한다. 모든 메서드는 Korean XML/작성자 윤승종, private m_, Allman이다. 자동화는 Assets 밖 file-backed `unity command script run`으로만 memorycompile/실행했다. API 이동과 디스크 C# 변경을 한 batch로 묶고 StopAssetEditing/AllowAutoRefresh를 finally로 보장했다.

`inspect-raw.json`의 dry-run은 이동13/파일409/충돌0/Missing0이다. 실제 이동 후 자동 Unity compile/domain reload가 일어나 codeLoadCount6→7이 되었고 같은 PID/path/version/ready/compiling=false를 다시 확인했다. `script recompile`은 up_to_date, `recompile-status.json`은 failed=false/errors[]/compilationFailed=false다. 새 automation의 최종 memorycompile diagnostics[]/success=true이며 실제4scene API preview 계약과 Missing0/필수 UI참조 non-null을 before/after 동일 비교했다.

경로만 바뀐10개 C# 운영도구도 `--dry-run true`로 실제 memorycompile만 했고 오류0이다. BuildSemariLobbyScene의 기존 TMP enableWordWrapping CS0618 경고2개는 원본과 같은 줄이며 범위 밖이라 보존했다. cjs3개는 node --check, ps1 3개는 PowerShell Parser 오류0이다(`tool-syntax-summary.json`). SDK/전체 UI audit/기존 빌더 본체는 실행하지 않았다. 제품 runtime 새warn/error0과 이 builder compile 경고2개는 구별한다.

PluginImporter5개 전체 JSON은 경로 정규화 후 전후 동일하다. macOS/Windows native2개, WebGL jslib3개와 meta SHA, 활성 OS/CPU, DllImport 이름을 보존했다. Resources key `SemariPhotonConfig`, asmdef5개 name/GUID/reference/platform flags, link.xml type 내용은 동일 bytes다. VContainerSettings bytes 불변 및 GUID3815b6ecf0b9b49f1a89b7e938ed64c1이 새 prefab 위치로 resolve되는 실제 dependency를 확인했다. StageCatalog의 기존 `Level01` 대응도 확인했다.

허용된 Play는1회만 실행했다. 새 Bootstrap에서 자동으로 `Assets/_Game/Scenes/Lobby.unity`에 도달했고 view bound=true, slot/nickname/ready/self/swap array 각각3개 non-null, 실제 occupied1/offline=false였다(`runtime-connected.json`). 화면1280×720은 `lobby.png`로 기록·확인했다. 기존 Leave callback 후 occupied0/offline=true(`runtime-offline.json`), stop 후 새경로 Bootstrap 단독 clean/root5 복귀했다. runtime/postplay-console은 cursor309 이후 새warn/error entries[]였다. 1인 대기이며3인 gate를 위조·스킵하지 않았다.

마지막 API Refresh/Validate와 Inspect 재실행이 성공했다. 최종 Apply 재실행은 이동0/문자열수정0/삭제0/settings wroteThisRun=false였다. 재실행 전후 hashes 추가차이0을 별도 기록했다. 초기 baseline4,799개 중 retired5와 별도 승인된 settings/plan2개를 제외한4,792개는 이동 mapping/literal 예외를 반영해 모두 SHA 일치했고 예상 밖 추가파일0이다(`protected-verification.json`). 기존 사용자 dirty와 Art/character48/source38/Anim_Test/아바타/클립/폰트/material/물리/NetEntity/camera/ThirdParty/Photon/DecalCollider/Resources UXML/EXR3개42,520,661bytes/.DS_Store/기존 raw 자료를 그대로 보존했다.

## 중간 실패와 한계

초기 자동화 생성 시 메서드 추출이 선언 대신 첫 호출을 선택해 memorycompile CS0111을 냈다. declaration 정규식으로 고친 뒤 실행 전 diagnostics[]를 확인했다. 제품 파일에는 이 실패로 변경이 없었다.

첫 Apply는13이동·20path 갱신 후 StartAssetEditing 내부의 새경로 AssetPathToGUID 캐시가 갱신되지 않아 설정 저장 직전 검사에서 중단됐다(`apply-raw.json`). finally import 후 GUID가 정상화됐고, 설정 API/영속화를 import 뒤로 옮겨 새파일 덮어쓰기 없이 Apply를 재개했다(`apply-resume-raw.json`). 실제 이동13건은 개별 receipt가 증명하며 재개 결과 moved0을 최초 이동0으로 오해하지 않는다. Play 직후 첫 관측은 아직 비동기 씬 전환 중이어서 Lobby 조건을 충족하지 않았고 같은 Play에서 전환 완료 후 재관측했다. 추가 Play는 하지 않았다. 사례는 execution/troubleshooting.md에 기록했다.

이번 검증은 이동·경로·선택 scene/UI 계약 및 실제1인 로비에 한정한다. 전체 repo Missing 검사/전체 제품 동작/실혼합3client/Level Play/Player Build/전체tests/CI/install/Git stage·commit·push·PR는 **not_run**이다. 성능·빌드 크기 개선 수치를 주장하지 않는다.

하네스 핵심 준수: 매 Task 직접 재독/actual pending/CoreOptimization/Karpathy, 사용자 승인된 같은 Sol medium 구현 worker의 단독 실행·Orca 보고, CLI 우선·동일 physical Editor gate/autotick, 최소 경로 수정·API 이동/삭제·수동 scene YAML 금지, 원본/dirty/hash 보존, 실제 compile·범위 검증·not_run 구분을 지켰다. 최종 Editor는 PID2560/port7800/6000.3.26f1/exact project/ready/compiling=false/stopped/Bootstrap 단독 clean이며 main 독립 최종 리뷰가 남는다.
