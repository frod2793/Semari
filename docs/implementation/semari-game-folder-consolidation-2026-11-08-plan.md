# Semari → _Game 병합 및 운영 Scenes 통합 계획 — 2026-11-08

> 실행 결과 갱신: main 승인 후 API 이동13개/본체184개·meta221개 GUID 보존과 빈 source folder retire5개를 완료했다. 현재 scene4개는 `Assets/_Game/Scenes/`에 있으며 compile 오류0/씬 Missing0/자동 Lobby1인→Leave Offline0/재Apply 무변경을 확인했다. [실행 보고서](semari-game-folder-consolidation-2026-11-08-implementation.md)를 현재 결과로 읽고, 아래의 “읽기 단계/미실행/승인 필요” 표시는 승인 전 계획 시점의 기록으로 구분한다. main 독립 최종 리뷰가 남는다.

## 범위와 현재 상태

사용자 최신 지시인 “씬폴더가2개인데1개로통합하고샘마리폴더를아에게임폴더에”를 구체화했다. `Assets/_Game/Semari/**`의 내용을 `Assets/_Game/**`로 병합하고 운영 씬4개를 `Assets/_Game/Scenes/`에 모은다. Semari namespace/assembly명과 게임·물리·네트워크 계약은 유지한다. 이 단계는 **읽기 조사와 계획 작성뿐이며 통합 자산 이동/삭제/제품 경로 수정은0건**이다. main 검수 후 같은 구현자에게 실제 범위를 전달해야 한다.

앞선 ctx0400 최소 작업은 독립적으로 완료됐다: obsolete 도구3개 byte/SHA 보존 archive, 빈 폴더4개 삭제, 재Apply0/제품 무변경. [별도 실행 보고](semari-folder-optimization-2026-11-08-implementation.md)와 혼동하지 않는다. 그 결과 `_Game/Tests`는 현재 실제 disk/meta/API에서 없는 목적지다. 새 Semari Tests 폴더의 GUID를 가져올 수 있다.

새 Phase 시작에 AGENTS 전체와 actual profile을 다시 읽었다. `confirmation_status=pending`, `test_root=Assets/_Game/Semari/Tests`이며 아직 변경하지 않았다. normal_checkout 물리 경로 `E:/Unity_workSpace/Projects/GW_Devpirot`, 같은 PID2560/port7800/Unity6000.3.26f1/ready/compiling=false/stopped/Bootstrap 단독 clean을 유지했다. 별도 worker/Editor/worktree나 Play/test/build는 사용하지 않았다.

## 실제 크기와 충돌

module 본체184파일/9,673,858bytes, meta225파일을 포함한 내부409파일/9,695,701bytes다. Semari 루트의 외부 형제 `Semari.meta`는 별도다. 전체 exact file 매핑/byte/SHA/GUID는 `Temp/semari-game-folder-consolidation-20261108/file-move-inventory.json`과 all-meta-identities.json에 있다.

| source → destination(모두 Assets/_Game/) | 본체 파일 | 본체 bytes | 방식 |
|---|---:|---:|---|
|Semari/Art → Art|1|20,771|새 목적지, 폴더+meta GUID째 MoveAsset|
|Semari/Scripts → Scripts|112|908,594|새 목적지, 폴더+meta GUID째 이동|
|Semari/Tests → Tests|52|317,871|기존 빈 Tests 제거 완료, 원본 Tests GUID째 이동|
|Semari/Plugins → Plugins|6|7,815,077|새 목적지, 플러그인 import 경계 유지|
|Semari/Data 내용 → Data 내용|3|1,878|기존 parent에 child 단위 병합|
|Semari/Prefabs 내용 → Prefabs 내용|4|49,055|기존 parent에 child 단위 병합|
|Semari/Resources 내용 → Resources 내용|1|65|기존 parent에 파일 단위 병합, key 유지|
|Semari/Scenes 내용 → Scenes 내용|4|560,095|4scene와 각 meta만 개별 이동|
|Semari/link.xml → link.xml|1|452|linker 내용/메타 GUID 그대로 파일 이동|

본체 파일 목적지 충돌은0이다. 충돌4건은 동일 parent의 `Data.meta`, `Prefabs.meta`, `Resources.meta`, `Scenes.meta`뿐이다. **이 네 목적지 폴더를 source 폴더로 덮어쓰지 않는다.** 기존 destination parent GUID/meta를 유지하고 source child를 옮긴 뒤 비어 있는 source parent만 마지막에 삭제하는 안이다.

| source parent GUID(마지막에 retire 제안) | 기존 destination parent GUID(유지) |
|---|---|
|Data:35ed739c4f2284e4c997d6760ebd311d|9baaab237877747ba86f767f91d1472e|
|Prefabs:c016ebefd83b34aa69d6bde5cef390f5|a307912f72b779d4396730697ea8f82f|
|Resources:60ecda578ff2a4dabb8d43cad6ebb647|47f39e969e875164aae0bd0b5a4ae3b9|
|Scenes:9f38ccfe7ef174daa92abcfb1a49681b|9c53962885c2c4f449125a979d6ad240|

이 retire4건과 최종 빈 Semari root GUID964280881d489493a8a578dfabf1ffef는 단일 destination parent와 동시 보존할 수 없는 **폴더 identity 예외**로 main의 구현 승인에 명시해야 한다. 현재 API 정상 folder consumer는 이5개뿐 아니라 조사한 module9폴더 모두0이다. source parent를 참조하는 새 DefaultAsset/Addressable/문자열 caller가 발견되면 갱신/유지 선택을 main에 보고하고 멋대로 alias/복제하지 않는다. 자산 본체와 이동 가능한 meta221개는 GUID/byte 보존이 목표다.

Tests 목적지에 GUID29412762023f682458758825cae7aa5f가 API의 최근 삭제 캐시로 보일 수 있으나 실제 folder/meta는 없다. 이를 충돌로 잘못 보거나 되살리지 않는다. 이동할 원본 Tests GUID는 e6653c59cf297440a8d22f5653651b3b다. live meta/IsValidFolder/실제 내용으로 확인한다.

## 정확 MoveAsset 작업13개

아래 순서는 논리 목록이며 batch import 중 assembly는 함께 이동한다. 기존 경로가 사용자 변경으로 달라졌거나 목적지가 새로 생기면 overwrite하지 않는다.

| from | to |
|---|---|
|Assets/_Game/Semari/Art|Assets/_Game/Art|
|Assets/_Game/Semari/Scripts|Assets/_Game/Scripts|
|Assets/_Game/Semari/Tests|Assets/_Game/Tests|
|Assets/_Game/Semari/Plugins|Assets/_Game/Plugins|
|Assets/_Game/Semari/Data/Animals|Assets/_Game/Data/Animals|
|Assets/_Game/Semari/Prefabs/Animals|Assets/_Game/Prefabs/Animals|
|Assets/_Game/Semari/Prefabs/SemariRootLifetimeScope.prefab|Assets/_Game/Prefabs/SemariRootLifetimeScope.prefab|
|Assets/_Game/Semari/Resources/SemariPhotonConfig.json|Assets/_Game/Resources/SemariPhotonConfig.json|
|Assets/_Game/Semari/Scenes/Bootstrap.unity|Assets/_Game/Scenes/Bootstrap.unity|
|Assets/_Game/Semari/Scenes/Lobby.unity|Assets/_Game/Scenes/Lobby.unity|
|Assets/_Game/Semari/Scenes/Level01.unity|Assets/_Game/Scenes/Level01.unity|
|Assets/_Game/Semari/Scenes/LevelEntry.unity|Assets/_Game/Scenes/LevelEntry.unity|
|Assets/_Game/Semari/link.xml|Assets/_Game/link.xml|

각 이동은 AssetDatabase.MoveAsset으로 meta를 함께 처리한다. 위 네 scene GUID는 Bootstrap39638a2fc12d82d4089076859edb51db / Lobby4dc5bc00b87ec45558ff05b2a8e7bbe1 / Level01a5858cf28a4b04431ba321a6429fbc60 / LevelEntryb91b950dd257d4bc69bd203c1febf31e 그대로다. LevelEntry는 정상 Fusion 호환 caller가 있어 계속 유지한다.

기존 `_Game/Scenes/GameScene/`의 EXR3개(42,520,661bytes)와 폴더/meta는 건드리지 않는다. 이는 현행 game scene이 아니라 별도 조명 원본이다. 아티스트 `Assets/Asset/Game/DesignSource/Scenes/Anim_Test.unity`도 다른 source 경계로 보존한다. 따라서 “운영 씬4개 한 Scenes 폴더”와 아티스트 source scene 보존은 양립한다.

## 정상 소비자와 특별 경계

api-dependencies-and-importers.json은9폴더/184자산/PluginImporter5개/BuildProfile0의 실제 읽기 결과다. module 밖의 정상 자산 consumer는 `Assets/_Game/Data/VContainerSettings.asset` → `SemariRootLifetimeScope.prefab` 한 건이다. prefab GUID3815b6ecf0b9b49f1a89b7e938ed64c1을 유지하므로 이 설정 asset의 바이트 수정은 필요 없다. prefab/scene/Script GUID 참조를 수동 YAML로 치환하지 않는다.

- Resources: SemariPhotonConfig.json의 상대 key는 전후 `SemariPhotonConfig`로 같다(resources-key-mapping.json). 기존 Resources/Data/UI/DOTweenSettings 및 Credit/Option/Lobby UXML을 덮거나 지우지 않는다. 정적 dependency만으로 동적 로드의 완전 부재를 증명하지 않으므로 실제 Resources key와 프로덕션 Resources.Load를 대응시킨다.
- Plugins: macOS/libdatachannel.dylib, Windows/x86_64/datachannel.dll, WebGL의 SemariDevConfig/SemariRoomEntry/SemariRtc.jslib, THIRD_PARTY_NOTICES.md를 byte와 importer meta 그대로 이동한다. native binary2개는 Editor/해당OS 활성, WebGL jslib3개는 WebGL만 활성이고 anyPlatform=false다. plugin-byte-manifest.json과 importer JSON을 전후 대조한다. DllImport 이름/libdatachannel/datachannel/__Internal/export명은 변경하지 않는다. SDK 재빌드·설치/바이너리 교체 권한은 없다.
- asmdef5개: Semari.Core / Semari.Adapters / Semari.Presentation / Semari.Composition / Semari.Tests.EditMode의 파일 GUID, name, references, platform flags를 유지한다(assembly-identities.json). namespace/assembly rename0이며 Editor/test 경계를 넘기지 않는다.
- link.xml: API GUID63b6f84d6b4aa4f92a916fde4c06f8be, TextScriptImporter다. 실제 meta도 존재하며 내용은 PhotonWebSocket/Photon3Unity3D의 type 보존 규칙이다. assembly/type 이름은 경로가 아니므로 그대로다.
- Avatar/retarget/subasset: Source 캐릭터 FBX/clip/Avatar는 module 밖 원본을 보존한다. 현재 module의 Art/Data/Animals/Prefabs/Animals는 GUID 참조와 serialized byte를 유지하며 importer 재작성/캐릭터 빌더 재실행을 하지 않는다.

## 제품·도구 경로 수정의 exact manifest

경로 문자열 조사는 slash/backslash와 Path.Combine/Join-Path 형태를 포함했다. path-reference-inventory.json과 proposed-path-edit-manifest.json이 실제 줄/내용 원본이다. **제품 C# 수정은 이동 후 `Assets/_Game/Scripts/Adapters/Network/FusionSessionAdapter.cs`의 LevelEntryScenePath 한 literal**이다. Lobby/Level01 이름만 로드하는 나머지 제품은 변경하지 않는다. 테스트52개는 현재 하드코딩된 module 경로 literal0이고 내용 변경 없이 이동한다.

현재 경로를 고칠 운영 도구16개(모두 AgentScripts/):

| 파일 | 갱신 범위 |
|---|---|
|BuildSemariLevel01Scene.cs|module root 및 builder/query path literals|
|BuildSemariLobbyCards261105.cs|Lobby scene path literals|
|BuildSemariLobbyScene.cs|module/scene folder constants|
|ConfigureSemariWindowsNativePlugin.cs|PluginImporter target path|
|OrganizeSemariScenes20261108.cs|m_new 목적지4개만; m_old 역사적 맵/과거 receipt 불변|
|PatchSemariCharacterResources.cs|runtime module root만; Assets/Asset/Game/DesignSource 원본 경로 불변|
|PatchSemariLobbyUi261105Layout.cs|Lobby scene paths|
|PatchSemariStageHud261105Layout.cs|Lobby/Level01 scene paths 및 root|
|RunSemariUiAfterCleanup20261108.ps1|운영 Bootstrap/검증 경로|
|RunSemariUiRuntimeAudit.ps1|운영 Lobby 경로|
|VerifySemariDevConfig.cjs|이동한 WebGL plugin path|
|VerifySemariRoomEntry.cjs|이동한 WebGL plugin path|
|VerifySemariRtcBridge.cjs|이동한 WebGL plugin path|
|VerifySemariUi261105Layout.cs|scene/query path literals|
|VerifySemariUiAfterCleanup20261108.cs|운영4scene/query path constants|
|BuildSemariWindowsNativeSdk.ps1|LibDataChannelApi.cs 및 Windows plugin target 경로2개만|

이 도구들의 제품 기능/UI/설정 동작을 고치거나 전체 재작성하지 않는다. BuildWindows SDK script의 경로 수정은 실행/빌드 허가가 아니다. `AgentScripts/Archive/LegacyUi20261108/**`와 과거 docs/evidence/raw 결과는 일괄 치환하지 않는다. 진단 메시지/역사적 식별 맵의 옛 문자열은 별도 분류할 수 있다.

현재 README.md의 물리 module/scene 목록·tree, CLAUDE.md의 현재 씬 경로만 새 `_Game/` 기준으로 갱신한다. current-doc-reference-inventory.json의 과거 구현 보고서는 당시 증거여서 수정하지 않는다. 이 계획/후속 구현 보고서에 from→to mapping을 남긴다.

actual `.agents/config/project-profile.conf`의 **test_root 한 줄만** `Assets/_Game/Semari/Tests` → `Assets/_Game/Tests`로 갱신할 계획이다. pending/architecture/source_root/다른 key는 동일하며 confirmed로 승격하지 않는다. 구현 단계 main이 정확 키 쓰기 권한을 함께 지정해야 한다. AGENTS/하네스/스킬 전체 치환은 없다.

## BuildSettings

enabled 순서 Bootstrap/Lobby/Level01/LevelEntry, GUID4개, config2개, BOM/EOL/header와 씬 목록 밖 bytes를 유지하고 path 접두사만 `_Game/Scenes/`로 갱신한다. BuildProfile 자산은 현재0이다. 구현 직전 다시 존재 여부를 확인하고 새 profile이 있으면 해당 실제 파일의 자동 GUID 추종/직접 path field를 검사해 main에 보고한다.

앞 작업에서 EditorBuildSettings.scenes 메모리4개가 디스크에 저장되지 않은 실제 증거가 있다. 우선 씬 목록 API로 반영하고, 필요한 경우 앞서 검수된 **정확 EditorBuildSettings.asset의 m_Scenes 블록만** 조건부 쓰는 fallback을 사용할 계획이다. 이 권한은 구현 단계에 main이 다시 명시해야 하며 현재는 쓰지 않았다. 원본 SHA/경계 유일성/줄끝·BOM/header/config 불변과 다음 Refresh 이후 memory/disk 일치를 검증한다. SaveProject/전체 SaveAssets로 사용자 dirty를 저장하지 않는다.

## 권장 이동 순서와 중단점

1. Task 재시작에 AGENTS/current pending/물리 Editor identity를 확인하고 baseline 전체 SHA, 원본409파일/225meta/루트meta/목적지4parent meta/설정·profile·17path 파일을 백업한다. 새 충돌/사용자 dirty가 있으면 중단하고 main에 exact path를 보고한다. backup은 Temp 전용 evidence이고 새 _Source 복사본을 제품 트리에 만들지 않는다.
2. AssetDatabase batch 편집/auto-refresh 제어를 finally로 쌍 맞춰 사용한다. Plugins·Art·Data/Prefabs children·Resources·link.xml 및 네 scene를 MoveAsset하고, Scripts와 Tests는 폴더 GUID째 함께 이동한다. 소스 또는 목적지 손실/새 충돌이면 그 지점에서 추가 이동을 멈추고 이미 완료된 operation receipt를 기록한다.
3. 실제 이동된 제품 Fusion literal1개와 위16도구 path만 갱신한다. README/CLAUDE 현재 경로, exact test_root 키, BuildSettings scene path만 갱신한다. 아직 source Data/Prefabs/Resources/Scenes 및 Semari root의 빈 meta는 유지해 초기 rollback 경계를 남긴다.
4. batch 종료 후 Refresh/import/compile은 통합된 구조에서 한 논리적 변경 묶음으로 수행한다. 개별 자산마다 강제 재컴파일하지 않는다. assembly명/GUID 참조를 보존해 경로 변경만으로 수집돼야 한다. reload 중 CLI 인스턴스 소실은 다른 Editor로 대체하지 않고 동일 identity 재확정/상태 확인 후 진행한다. 외부 응답 대기는3분 상한이다.
5. compile 오류/import 또는 GUID/byte/정상 참조 차이가 있으면 Play를 시작하지 않는다. 원본 추측 reset/하네스·package 수정으로 우회하지 않는다. 완료 operation과 사용자 변경이 없는 대상을 분리해 main과 API 역이동 범위를 결정한다. AssetDatabase.MoveAsset 역방향도 목적지 충돌0/현재SHA 일치일 때만 가능하다.
6. 아래 검증이 끝난 후 비어 있는 source parent4개와 Semari root를 다시 검사해 정상 folder consumers0/disk·API내용0일 때만 DeleteAsset한다. source parent GUID retire5건을 exact 예외로 기록한다. 그 뒤 rollback은 folder GUID 복원까지 포함하므로 자동 신GUID 재생성/전체 git reset을 하지 않고 main에 증거와 함께 요청한다.
7. 원래 열린 Bootstrap을 새 `_Game/Scenes/Bootstrap.unity` 경로로 finally 복원한다. 동물/게임 씬을 임의로 저장하거나 user dirty를 덮지 않는다.

## 구현 승인에 필요한 정확 쓰기 범위

- file-move-inventory.json의184본체/225meta 매핑 및 exact-move-operations.json의13개 API 이동, 마지막 source parent/root5개(meta 포함) retire 예외.
- proposed-path-edit-manifest.json의 제품1+활성도구16개 path literal, README/CLAUDE 현재 경로, `.agents/config/project-profile.conf` test_root 한 key, EditorBuildSettings의 네 path/필요한 한 블록 fallback만.
- 제안 자동화 `AgentScripts/ConsolidateSemariGame20261108.cs`와 후속 구현 보고서/현재 계획 갱신/Temp evidence. 아직 생성하지 않았다. 별도 framework는 만들지 않는다.
- 나머지 Assets/Asset/Game/DesignSource 및 최근 source38/character48/원본UI/폰트/모델/클립/셰이더/EXR3개/ThirdParty/Packages/기타설정/이전 evidence는 보존한다.

## 구현 후 최소 검증 제안 / 현재 not_run

GUID→새path184개와 각 meta/scene/prefab/importer bytes 불변(허용된 Fusion literal 제외), destination4parent meta 불변, retire folder GUID5개만 예외, 충돌/복제0을 검사한다. module 밖 source/character/EXR/ThirdParty/설정의 hash도 baseline과 대조한다. Assets/_Game/Semari 잔존 live path literal0과 archive/역사적 맵 잔존을 구별하고 test_root pending 보존 및 BuildSettings disk/API 네 path/config/order를 확인한다.

Resources key와 PluginImporter5개·native binary2개/jslib3개, asmdef5개 name/reference/platform 및 link.xml 내용을 전후 대조한다. 정상 VContainerSettings prefab GUID 참조가 새 위치로 해석되고 현행 네 scene Missing0/필수 UI 참조 non-null, StageCatalog Level01 대응을 읽기로 검사한다. 전체 repo Missing 해결을 주장하지 않는다.

동일 Editor 실제 compile/builder memorycompile 뒤, 승인받은 좁은 Play1회만 새 Bootstrap 자동Lobby/카드3/실제1인 정상대기/새warn-error0→기존Leave Offline0→stop clean Bootstrap 복원으로 제안한다. 3인 gate 위조/전체3client/Level Play/Player Build/전체tests/CI/install/Git stage·commit·push·PR는 실행하지 않는다.

현재 단계에서는 위 이동/경로수정/설정쓰기/제품compile/Play/테스트/빌드는 모두 **not_run**이다. 읽기 InspectConsolidation.cs만 Temp에서 memorycompile/실행했고 제품 테스트 통과로 해석하지 않는다. 읽기 Phase의 Assets/설정/AgentScripts hash 불변을 기록한다. 하네스 직접 재독/actual pending/CoreOptimization/Karpathy/CLI exact identity/순차 무helper/원본 보존/권한 경계를 준수했다.
