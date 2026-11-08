# Semari 폴더 최적화 계획 — 2026-11-08

> 실행 갱신: main 승인으로 아래 최소1차/2차를 완료했다. 정확 도구3개 byte/SHA 보존 archive, 빈 폴더4개만 API 삭제, skip0, 재Apply 이동0/삭제0, 제품·씬·BuildSettings 불변을 확인했다. [실행 보고](semari-folder-optimization-2026-11-08-implementation.md)가 현재 결과이며 아래 미래형 문구는 실행 전 계획이다. 이후 사용자 신규 Semari→_Game 병합/Scenes 통합은 별도 읽기 계획에서 다루며 아직 실행하지 않는다.

## 현재 상태와 목표

씬 정리 작업을 끝낸 뒤 같은 Sol medium 작업자가 순차로 읽기 조사했다. **이 문서는 계획이며 폴더·자산·도구 파일 이동/삭제는 아직0건이다.** main 검수와 후속 구체 지시 후 실행한다. 사용자에게 사소한 명명 질문을 다시 하지 않는다.

목표는 빈 옛 경로와 폐기된 실행 도구를 분리해 탐색을 쉽게 하는 것이다. 측정한 런타임 성능 개선이나 메모리/빌드 크기 감소를 주장하지 않는다. 현행 Semari Art/Data/Prefabs/Scenes/Scripts/Tests 구조와 source/runtime 경계를 유지하고 namespace/assembly/런타임 리소스 경로를 재구성하지 않는다.

실행 루트 normal_checkout `E:/Unity_workSpace/Projects/GW_Devpirot`, 실제 profile pending이다. Phase 시작 AGENTS 전체를 다시 읽었고 같은 Core/Optimization Base/Karpathy/CLI/worktree 경계를 적용했다. 씬 작업 종료 Editor는 PID2560/port7800/6000.3.26f1/exact projectPath/ready/compiling=false/stopped/Bootstrap 단독 clean이다. 별도 worker/worktree/Editor 없이 조사했다.

## 측정 inventory

meta 제외 파일 수와 byte다. 원본은 `Temp/semari-folder-optimization-20261108/files.json`, folders.json, summary.json에 있다.

| 범위 | 파일 | bytes | 결정 |
|---|---:|---:|---|
|Assets/_Game 전체|591|410,006,022|아래 좁은 빈 폴더만 정리 후보|
|Assets/_Game/Semari|184|9,673,858|현행 핵심 구조 유지|
|Assets/_Game/Art_2D|230|310,256,091|UI·폰트·shader·원본 이미지 보존|
|Assets/_Game/Art_3D|9|282,868|기존 자산 보존|
|Assets/_Game/Data|53|66,232|소유권/소비자 확인 없이 합치지 않음|
|Assets/_Game/Prefabs|33|414,012|빈 UI 폴더만 후보|
|Assets/_Game/Resources|14|22,776|특수 로드 경계 그대로 유지|
|Assets/_Game/Scenes|3|42,520,661|남아 있는 조명 원본3개 보존, 빈 폴더 아님|
|Assets/_Game/_DesignSource|44|14,447,698|legacy source 원본 유지, 빈 Scenes 경로만 후보|
|Assets/Asset/Game/DesignSource|104|253,075,789|최근 source/캐릭터/Anim_Test 포함 전체 보존|
|AgentScripts|24|575,976|폐기 일회성3개만 archive 후보|

Assets/Asset/Game/DesignSource/Character는16개 본체 파일/3,516,037bytes이고, 폴더 API 하위 항목21개다. 원본38·캐릭터 적용48파일 보존 경계가 우선이므로 숫자만 맞추려고 삭제/재생성하지 않는다. Anim_Test.unity GUID2db0cbe36a9d30f46bede339211d957c도 별도 명시 보존한다.

## 1차 실행 제안: 폐기 도구3개 보관

모든 대상은 Assets 밖의 AgentScripts C# 파일이다. Unity GUID 대상이 아니며, 정확 파일 이동으로 byte/SHA를 유지한다. 아래 목적지 충돌이 있으면 덮어쓰지 않는다. 새 일반 archive 프레임워크/자동 분류 시스템은 만들지 않는다.

| exact from | exact to | bytes | 근거 |
|---|---|---:|---|
|AgentScripts/PatchSemariTitleEntry.cs|AgentScripts/Archive/LegacyUi20261108/PatchSemariTitleEntry.cs|13,318|삭제된 PLAY·Title UI 전제, 제거된 Configure 호출 포함|
|AgentScripts/RemoveSemariTitleMissingScripts.cs|AgentScripts/Archive/LegacyUi20261108/RemoveSemariTitleMissingScripts.cs|12,149|삭제된 Title/source UI Missing 정리의 일회성 도구|
|AgentScripts/RemoveSemariLegacyUi.cs|AgentScripts/Archive/LegacyUi20261108/RemoveSemariLegacyUi.cs|52,940|이전 UI 삭제 완료 기록용, 현재 삭제된 Game/OutGame 경로도 전제|

archive-candidates.json에 각 SHA256과 호출자 조사 결과를 기록했다. 현재 제품/AgentScripts 코드 호출자는 세 파일 모두0이며, 언급은 과거 구현 보고서뿐이다. 과거 docs/Temp 명령·raw evidence·원본 hash는 치환하지 않는다. 현재 이 계획의 from→to 표가 새 위치 안내를 맡는다. current README나 활성 .ps1 invoker 수정은 이 세 파일에 대해 현재0건이다. 새 caller가 생기면 그 exact path만 후속 갱신 목록으로 main에 보고한다.

효과: AgentScripts 루트24파일 중 폐기 도구3개(78,407bytes)를 눈에 띄는 보관 폴더로 분리한다. 파일 내용·디스크 총량은 줄이지 않고 실수로 폐기 도구를 실행할 가능성과 탐색 부담을 낮춘다. 이 archive 코드는 프로젝트 현행 검증용이 아니라 역사적 재현 자료다.

유지할21개 도구 목록은 retained-agent-tools.json에 있다. 현행 빌더/레이아웃 패치/네트워크/RTC/Windows 도구와 이번 OrganizeSemariScenes20261108은 그대로 둔다. 이들의 옛 UI 생성 전제 여부가 별도 검토되더라도 이번 계획에서 임의로 삭제/전체 재작성하지 않는다.

## 2차 실행 제안: 정확 빈 폴더4개

현재 실제 disk/API 하위0인3개와 자식 삭제 후에만 비는 부모1개다. meta가 있다는 이유로 고아 취급하지 않으며 등록된 정상 폴더 GUID를 검사했다. 실행 직전에도 disk entries0 / AssetDatabase children0 / 정상 GUID 소비자0 / 제품의 문자열 경로 소비자0을 다시 확인한다. 새 사용자 파일이 있으면 해당 대상만 보존하고 main에 보고한다.

| 순서 | exact 삭제 후보(폴더+그 meta만) | GUID | 현재 상태 |
|---:|---|---|---|
|1|Assets/_Game/Prefabs/UI|5ee56d2369a3040dfa431f5cf64c2ea1|disk0/API0/정상 소비자0, 문자열 언급은 archive 예정 obsolete2개뿐|
|2|Assets/_Game/Tests|29412762023f682458758825cae7aa5f|disk0/API0/정상 소비자0, 현행 Semari/Tests와 별개|
|3|Assets/_Game/_DesignSource/Scenes/SampleScene|4dac8a19941404552b658ceb873462fd|disk0/API0/정상 소비자0, 새 source 경로와 별개|
|4|Assets/_Game/_DesignSource/Scenes|75eb9ad7894ac4dcda61d25a58368799|현재 빈 SampleScene 자식1개 포함, 위3 실행 후 재검사0일 때만 삭제|

empty-folder-candidate-identities.json의 meta는172/180/180/180bytes, 합계712bytes다. 원본 meta/SHA/GUID를 먼저 백업한 뒤 AssetDatabase.DeleteAsset(exactFolder)만 사용한다. 일반 재귀 폴더 삭제나 meta 단독 filesystem 삭제는 하지 않는다. 위 목록 밖 부모로 올라가며 자동 정리하지 않는다.

빈 폴더 문자열 조사에서 SampleScene prefix는 이번 migration 도구의 삭제된 SampleScene.unity 식별 맵에도 나타난다. 이는 폴더를 런타임 로드하는 caller가 아니다. 실제 경로·GUID 객체 소비자는0이며 역사적 맵은 유지한다. API 원본은 asset-database-query.json, 문자열 분류는 empty-folder-string-references.json이다.

효과: 씬이 있는 것처럼 보이는 옛 빈 경로와 쓰이지 않는 테스트/UI 폴더를 제거한다. 현행 자산 본체0개/제품 C#0개 변경이 목표이며, 성능 개선은 측정하지 않는다.

## 보존·제외 대상

| 정확 대상/경계 | 조사 결과 | 유지 이유 |
|---|---|---|
|Assets/_Game/Scenes/GameScene|ReflectionProbe-0.exr/Lightmap-0_comp_light.exr/Lightmap-1_comp_light.exr,42,520,661bytes|정적 소비자0이어도 조명 원본 삭제는 승인하지 않음|
|위 세 EXR GUID|2fc63e04c9ad8364b8f980941e232901 / a5d9bec007144ab46b3e95993a00d54c / 3e0f27b1479b5314781b965d368dad12|lighting-data companion 삭제와 원본 텍스처 삭제를 구별|
|Assets/_Game/Scenes|API 하위4개(폴더1+EXR3)|비어 있지 않아 제거/상위 정리하지 않음|
|Assets/_Game/Resources/Credit.uxml / Option.uxml / Lobby.uxml|각 정적 API 소비자0, GUID c3687516b4ccb334b8b1972a26afd7e0 /6471c227dd171b649a64919db4ed1b34 /374493c0fd479cd47822facfed50f6d2|Resources 동적 로드/원본 UI 보존 경계, 이번 삭제 제안에 넣지 않음|
|Assets/_Game/Resources 및 Semari/Resources|런타임 설정/로드 경계|Resources 상대 key나 설정 자동 로드 변경 금지|
|Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources|그림 원본의 Resources 경계|폴더 재배치로 key/동작을 바꾸지 않음|
|Assets/Asset/Game/DesignSource 전체|source UI/mesh/material/Character/Anim_Test|최근 원본과 작업 결과 보존|
|Assets/_Game/_DesignSource의 Material/Mesh/Lighting/Texture/stuff|구 source 자산44개 일부|시기/이름만으로 obsolete 삭제하지 않음|
|Semari Art/Data/Prefabs/Scenes/Scripts/Tests/Plugins, link.xml|현행 핵심/RTC·Native 플랫폼 경계|namespace/assembly/Editor/플러그인 import/리소스 수명을 재구성하지 않음|
|Assets/_Game/.DS_Store(8,196bytes) 및 다른 .DS_Store|OS 메타데이터, 별도 asset GUID 없음|이번 최소안은 폴더와 폐기 도구만; 파일 housekeeping은 제안에서 제외|
|ThirdParty/Plugins/Packages/.agents/.git/Library/Temp/Logs/UserSettings/ProjectSettings|변경 금지|씬 작업의 좁은 설정 예외를 폴더 작업으로 확대하지 않음|

특수 경계(Resource/Editor/asmdef 등)에 속한116개 파일은 special-path-boundaries.json에 기록했다. 경계를 넘는 이동은 제안0건이다. 유효 meta의 disk 대상 부재는 조사 scope에서0건이었다. 이는 전체 repo missing-script/외부 GUID 완전성 검사 통과를 뜻하지 않는다.

## 중복본 판정

두 source/runtime 범위에서 byte-identical 그룹27개를 찾았다(exact-byte-duplicates.json). 이 중26그룹은 meta identity가 다르다(duplicates-with-importer-identities.json). 예를 들어 Demo mockup/Resources PNG와 별도 source의 같은 그림, Audio의 두 WAV가 있다. 서로 다른 GUID/TextureImporter 또는 source 보존 목적을 갖는 자산이므로 파일명·바이트 일치만으로 하나를 삭제하거나 참조를 합치지 않는다. 중복 제거 제안0건이다. 모델/Avatar/retargeting/subasset clip에는 더 강한 의미 검사가 필요하며 이번 계획에서 제외했다.

## 후속 실행·검증의 최소안

1. Task 시작 AGENTS/actual profile/최신 scope를 다시 읽는다. 현재 제품·씬·도구·meta 원본 SHA를 확보하고 사용자 변경이 있으면 보존한다.
2. archive 세 파일만 백업 후 exact from→to로 이동한다. 코드 내용/이름을 바꾸지 않는다. 모든 목적지가 없는지 확인한다. 활성 invoker0이라는 조사 결과를 직전에 다시 확인한다.
3. 네 빈 폴더를 위 순서로 처리한다. AssetDatabase 내용·disk 내용·GUID/문자열 소비자0이 모두 맞는 대상만 DeleteAsset한다. 새 자산이 있으면 해당 폴더를 건너뛰고 보고한다.
4. 이번 계획의 경로 표/결과만 갱신한다. 과거 docs/implementation/superpowers의 원본 실행 명령이나 Temp evidence는 고치지 않는다. doc-tool-reference-inventory.json의13개 문서는 역사적 인용/현행 지침을 구별할 조사 목록이며 일괄 치환 대상이 아니다.
5. 이동된 세 C# SHA동일, 다른 제품/source/설정 hash 동일, 새지점 파일 존재/old path 부재, 지운 폴더/meta만 없음, 기존 GUID정상 참조와 current invoker 불변을 검사한다. 제품 코드/씬 변경0이면 Unity 제품 컴파일은 N/A이며 Editor 자동화 builder의 실제 메모리 구문 확인만 한다.
6. 재실행 추가이동0/추가삭제0을 검사하고 Editor를 기존 clean Bootstrap 상태로 남긴다. 이 좁은 폴더 정리만을 이유로 새 Play/전체tests/Player Build/CI/install/commit/push를 실행하지 않는다.

조사 단계에서 추가 Runtime/테스트/빌드/설치/Git 쓰기는 not_run이며, 제품 컴파일도 폴더 조사에는 N/A다. 읽기 API용 임시 InspectFolders.cs만 Temp에 두었고 실제 memorycompile/실행은 read-query-raw.json에 기록했다. 이것은 제품 테스트 통과 증거가 아니다.

## 남길 위험과 수용 기준

아카이브의 기존 문자열/역사적 문서가 가리키는 옛 path는 보존될 수 있다. 이 표로 mapping을 추적하며 전체 텍스트 잔존0을 주장하지 않는다. 빈 폴더는 user 생성 지점일 수 있어 실행 직전 재검사가 필수다. Resources의 정적 소비자0은 임의 동적 로드 부재를 완전히 증명하지 않는다. 미사용으로 보이는 원본과 binary동일 자산은 보존한다.

수용 기준은 루트 폐기 도구3개 분리, 조건 충족 빈 폴더4개만 제거, 원본/최근 제품/현재 Semari 구조/Resources·Editor·asmdef·plugin 경계 불변이다. 실제 이동/삭제는 main 검수 후 별도 실행 지시까지 pending이다. 하네스 핵심(직접 재독/actual pending/승인 scope/CLI 읽기/원본 hash/순차 작업/not_run/미실행 명시)을 준수했고 Claude hook 실행을 추정하지 않았다.
