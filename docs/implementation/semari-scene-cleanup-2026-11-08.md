# Semari 씬 정리 — 2026-11-08

## 최종 결과

현행4씬을 GUID/scene/meta 바이트 그대로 이동했고 레거시4씬과 추가 승인된 LightingData1개를 meta와 함께 API 삭제했다. LevelEntry는 정상 Fusion 호환 caller가 있어 유지했다. 실제 컴파일 완료/errors0, builder compile·GUID/원본/씬 계약·메모리/디스크 BuildSettings 검증 성공이다. 재실행 이동0/삭제0, Refresh·재Apply·Play 뒤 제품/설정 바이트 추가 차이0이다.

최종 Play는1회: Bootstrap에서 클릭 없이 새 Lobby 도달, View bound=true, 카드/닉네임/READY/본인/교환 참조 각각3개 non-null, 실제 점유1로 정상 대기했다. 기존 Leave 후 Offline=true/점유0, 새 warning/error0(cursor309 이후)을 확인하고 Bootstrap 단독 clean/root5로 정지 복원했다. Level01은 read-only 정상 참조/StageCatalog 대응만 검사했고 3인 gate를 위조하지 않았다.

기존4,981파일 중 승인 범위 밖4,944파일 SHA256 차이0이다. 새 캐릭터 적용48파일·source38·Art/anim/controller/물리/NetEntity/카메라·ThirdParty/Photon/DecalCollider·Packages·다른 설정/기존 dirty를 보존했다. 전체 레포 Missing 검사나 옛 GameScene 게임 동작 복구를 완료했다고 주장하지 않는다.

## 승인 계획 및 작업 경계

사용자 지시: 레거시 씬을 제거하고 최신 씬의 이름을 정리한다. 코디네이터가 구체 경로와 구현/검증 범위를 승인했고 동일 Sol medium 작업자가 직접 수행한다. normal_checkout `E:/Unity_workSpace/Projects/GW_Devpirot`, branch `work/semari-remaining-20261101`, HEAD520388fc, 실제 profile pending이다.

작업 시작 시 AGENTS 전체/Core/Optimization Base/Karpathy/current CLI/worktree 가이드를 직접 재독했다. PID2560/port7800/Unity6000.3.26f1/exact projectPath/ready/compiling=false/stopped/Title 단독 clean/root5와 auto-tick을 확인했다. 원본/meta와 기존 dirty의 SHA256을 먼저 보존했다. 구현 파일 생성은 파견 작업자가 맡고 별도 helper/worktree/Editor를 만들지 않는다.

| 원본 씬 | 승인 결과 | GUID |
|---|---|---|
|Assets/_Game/Scenes/TitleScene.unity|Assets/_Game/Semari/Scenes/Bootstrap.unity|39638a2fc12d82d4089076859edb51db|
|Assets/_Game/Semari/Scenes/Semari_Lobby.unity|Assets/_Game/Semari/Scenes/Lobby.unity|4dc5bc00b87ec45558ff05b2a8e7bbe1|
|Assets/_Game/Semari/Scenes/Semari_Level01.unity|Assets/_Game/Semari/Scenes/Level01.unity|a5858cf28a4b04431ba321a6429fbc60|
|Assets/_Game/Semari/Scenes/Semari_LevelEntry.unity|Assets/_Game/Semari/Scenes/LevelEntry.unity|b91b950dd257d4bc69bd203c1febf31e|
|Assets/_Game/Scenes/GameScene.unity|삭제|99c9720ab356a0642a771bea13969a05|
|Assets/_Game/Scenes/OutGameScene.unity|삭제|09141cfc9e144a64cbd926ea7b98d1ab|
|Assets/_Game/_DesignSource/Scenes/SampleScene.unity|소비자0 확인 후 삭제|7ebf8b42b2f7d446b99b5360a1434e73|
|Assets/_Game/_DesignSource/Scenes/TestMap_01.unity|소비자0 확인 후 삭제|0d437c0d306fa2a47bbc2344fb70a041|

LevelEntry는 FusionSessionAdapter.StartLevelAsync의 정상 build-index/LoadScene 호출이 남아 있으므로 삭제하지 않고 호환 씬으로 유지한다. production PhotonP2PSessionAdapter는 StageCatalog의 Level01을 사용한다. network gate/payload/AppVersion/물리/현재 UI/캐릭터 동작은 변경하지 않는다.

실행 순서: 원본과 소비자 검사→6개 제품 C# 및 실제 운영 도구의 씬 리터럴만 갱신→AssetDatabase.MoveAsset 네 씬 이동→EditorBuildSettings API로 Bootstrap/Lobby/Level01/LevelEntry 순서→승인된 정확 레거시 자산 삭제→동일 Editor 컴파일/GUI 없는 API 계약 검사→제한 Play1회 자동Lobby/3카드/실제1인 대기/LeaveOffline0→stop clean Bootstrap 복원이다.

## 초기 증거와 정지점

`Temp/semari-scene-cleanup-20261108/`에 baseline4,981파일 SHA256, initial-git-status, backup 원본 파일/meta, references-before.json, before.json, inspect-raw.json을 기록했다. builder Inspect는 실제 메모리 컴파일/실행 성공, 네 현행 씬 Missing0/선언 UI참조 non-null, BuildProfile자산0이다.

샘플 두 씬은 _Game/_DesignSource의 2026-03~05 원본이며 API 전역 소비자0이다. 새 Assets/Asset/Game/DesignSource/Scenes/Anim_Test 및 캐릭터 적용 자산과 경로/내용이 구분된다. 샘플 폴더와 그 안의 다른 데이터/폴더 meta는 삭제하지 않는다.

GameScene의 정상 자산 소비자로 `Assets/_Game/Scenes/GameScene/LightingData.asset` 하나가 확인됐다. GUID2edb2086adfc0004b900f8961669b02e이며 반대 방향의 API 소비자는 GameScene뿐이었다. 코디네이터 추가 승인 msg_792c28f4aac6으로 이 정확 자산/meta만 함께 삭제했다. 폴더와 ReflectionProbe/Lightmap exr 등 나머지 베이크 원본은 그대로 남겼다.

운영 코드의 정상 씬 리터럴은 전달받은6파일과 일치하고 추가 생산 consumer는 없다. AgentScripts에서 경로가 남은 builder/검증 도구를 inventory했다. RemoveSemariLegacyUi/RemoveSemariTitleMissingScripts/PatchSemariTitleEntry는 앞선 일회성 삭제·구 PLAY/Missing 복구 전제 helper라 obsolete로 보고하고 임의 삭제/전체 재작성하지 않는다. 과거 docs/Temp 원본과 해시는 치환하지 않는다.

## 코드·도구·문서 변경 명세

제품은 다음6파일의 씬 이름/path 문자열만 바꿨다: Presentation/Title/SemariTitleEntry.cs, Presentation/Level/LevelHudView.cs, Presentation/LevelEntry/LevelEntryView.cs, Adapters/Network/Photon/PhotonP2PSessionAdapter.cs, Core/Domain/StageCatalog.cs, Adapters/Network/FusionSessionAdapter.cs(모두 Assets/_Game/Semari/Scripts/ 접두사). 실제 StageCatalog의 playable stage1 SceneName은 Level01이다. 게임 규칙/네트워크 프로토콜/AppVersion/페이로드는 그대로다.

활성 도구10개는 BuildSemariLevel01Scene, BuildSemariLobbyCards261105, BuildSemariLobbyScene, PatchSemariLobbyUi261105Layout, PatchSemariStageHud261105Layout, TestSemariUi261105Runtime, VerifySemariUi261105Layout, VerifySemariUiAfterCleanup20261108의 .cs와 RunSemariUiAfterCleanup20261108/RunSemariUiRuntimeAudit의 .ps1이다. 경로/이름 literal만 갱신했고 도구를 재빌드/전체 실행하지 않았다. old-literal-scan.json의 제품 C# 기능 리터럴 잔존0이며, obsolete3개/이번 migration 맵/진단 메시지의 옛 label은 별도 분류했다.

README의 현재 BuildSettings목록/모듈 scene목록/구조 경로와 CLAUDE의 현재 씬 진입 경로만 갱신했다. 과거 구현 문서/검증 원본/하네스/obsolete helper는 변경하지 않았다. 새 자동화는 AgentScripts/OrganizeSemariScenes20261108.cs이며 Inspect/Apply/Validate와 해당 태스크의 읽기·검증 entry를 제공한다. 기존 Inspector 연결이나 이벤트 수명은 바뀌지 않았고 추가 사용자 수동 할당은 없다.

## BuildSettings 영속화와 승인 예외

EditorBuildSettings.scenes API의 메모리 목록은4개로 바뀌었으나 디스크 파일은 처음6개 상태로 남았다. 단일 객체 SaveAssetIfDirty도 디스크를 바꾸지 않았고 InternalEditorUtility serializer는 이미 persistent인 객체를 거부했다. 성공으로 숨기지 않고 메모리/디스크 불일치와 Console 오류를 기록했다.

코디네이터 msg_2c718abef67c의 정확한 fallback 예외에 따라 **ProjectSettings/EditorBuildSettings.asset의 m_Scenes 시작부터 m_configObjects 직전 블록만** 파일 기반 builder에서 썼다. 원본 SHA가 backup과 같거나 이미 승인된 결과와 같을 때만 허용하며 키 경계 유일성, 승인4개 path/GUID/enabled/order, 실제 asset 존재, 물리 경로를 검사한다. BOM/원래 줄끝을 유지하고 header/config/나머지 byte 동일을 검사했다. 씬/prefab/controller YAML 수동 편집 금지는 유지했다. SaveProject/SaveAssets로 다른 dirty를 저장하지 않았다.

build-settings-preservation.json은 기존 파일이 HEAD와 달랐음(시작 user dirty), 씬 블록 외 byte/의미 동일, Input System config2개 동일을 기록한다. persist-fallback-raw.json은 최초쓰기, idempotent-final-raw.json은 이동0/삭제0, build-settings-persist-result.json은 재쓰기false이다. refresh-validate-raw.json/validate-post-play-raw.json에서 다음 Refresh와 Play 이후에도 메모리·디스크4개 목록과 설정 보존을 다시 확인했다. 기존 EOL 차이를 전체 정규화하지 않았다.

vHierarchy Data.asset의 sceneDatas_byGuid.keys에 남은 GameScene GUID 문자열1건은 정상 runtime/dependency 소비자가 아닌 기존 빈 편집기 표시 캐시다. 코디네이터가 보존 예외를 승인했고 ThirdParty 파일 SHA256을 그대로 유지했다. deleted-guid-reference-classification.json에서 정상 살아있는 참조0과 비live editor cache1을 구분한다. 전역 모든 문자열이0이라고 주장하지 않는다.

## 최종 증거와 Editor 상태

Temp/semari-scene-cleanup-20261108/의 before.json/backup은 원본 및 API 계약, literal-change-manifest.json은6제품+10도구 변경 파일과 전후SHA, lighting-before.json/lighting-pair-consumers-before-delete.json은 순환쌍 외 소비자0이다. 각 샘플/OutGame/GameScene 삭제 직전 API 소비자0도 기록했다. 샘플의 직접 의존24개는 구 _DesignSource mesh/material 등이며 새 캐릭터/Anim_Test/Semari 의존이 없다.

compile-raw.json/compile-final-raw.json: completed/failed=false/errors=[]/compilationFailed=false. inspect/apply/validate-post-play raw: diagnostics[]/실제 메모리 컴파일·실행 성공. validate.json은4GUID→새path/scene·meta SHA동일/현행 씬 Missing0/정상 UI 참조와 root/component 계약 동일을 기록한다.

runtime-connected-raw.json/runtime-offline-raw.json/console-after-play.json/play-stop-raw.json은 승인된1회 Play의 실제 결과다. lobby-screen.png는 source=screen 실제1280×720 캡처다. 코드/보고에는 방 코드·자격증명을 옮기지 않았다. 이전 실패 로그 누적 counts와 새 Play 오류 수를 구별했다.

final-scenes.json/final-editor.json: Bootstrap 단독 clean/root5, PID2560/port7800/6000.3.26f1/exact projectPath/ready/compiling=false/stopped. 최종 검증 후에도 이 상태이며 Editor job/추가 Editor를 남기지 않았다. protected-hash-verification.json은 범위 밖4,944파일 차이0, post-refresh-reapply-play-hash-differences.json은[]이다.

## 현재 검증 범위

허용: 동일 Editor compile/builder memory compile, GUID/byte/meta 보존, 삭제GUID참조0, BuildSettings의 scene목록 외 설정/입력config 동일, 최신 literal/원본보호 hash, read-only Level01 계약, 좁은 Play1회이다. 전체tests/3인/Level Play/Player Build/CI/install/commit/push/PR는 not_run이다. 이전 GameScene Missing218이 씬 삭제로 제거돼도 전체 repo Missing 검사를 완료했다고 주장하지 않는다.

하네스 핵심 준수: 직접 AGENTS 재독/actual pending/Core+Optimization Base/Karpathy/current CLI identity/auto-tick, 구현 worker 소유 및 Orca 질문·승인·보고, helper 미생성/순차 Editor, 미저장 씬·기존 dirty·원본/meta 백업과 해시 보존, API 자산 이동/삭제, 한 파일 한 블록의 명시 fallback 예외만 적용, not_run 구분. Claude hook 설치를 Codex 강제 실행 증거로 주장하지 않는다.

## 실패 수집

```yaml
id: 2026-11-08-powershell-inline-eval-quotes
status: collected
tags: [powershell, unity-cli, quoting]
symptoms: [짧은 읽기 eval의 문자열 따옴표가 전달 중 소실됨]
error_signatures: ["CS0118", "Assets is a namespace but is used like a variable"]
```

- 증상: 짧은 GetDependencies 읽기 eval이 CS0118/CS0103으로 거부됐다.
- 환경: Windows PowerShell/Unity CLI.
- 원인: native 인수 전달 중 C# string literal 따옴표 소실이 diagnostics source에서 관측됐다.
- 해결: 파일 기반 builder만 사용한다. 인라인 eval 재시도/패키지 변경은 하지 않는다.
- 검증: 파일 기반 Inspect는 diagnostics0/성공이다. 인라인 인수 escaping 자체 재검증은 not_run이다.
- 재발 방지: 정확한 파일 기반 script run을 우선한다.
- 승격 상태: 미승격.
