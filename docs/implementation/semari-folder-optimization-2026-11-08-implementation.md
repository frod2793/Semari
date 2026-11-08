# Semari 최소 폴더 정리 실행 — 2026-11-08

main이 검수한 계획의 최소1차/2차만 실행했다. 도구3개를 원본 byte 그대로 보관 이동했고 빈 폴더4개를 삭제했다. skip0이다. 이 결과와 새 사용자 요청의 Semari→_Game 병합 조사는 별도 범위이며 병합은 아직 실행하지 않았다.

Task 시작 AGENTS 전체와 actual pending/Core+Optimization Base/Karpathy/current CLI/worktree 규칙을 직접 재독했다. normal_checkout `E:/Unity_workSpace/Projects/GW_Devpirot`, PID2560/port7800/6000.3.26f1/exact projectPath/ready/compiling=false/stopped/Bootstrap 단독 clean/root5 및 auto-tick을 다시 확인했다. 원본/기존 dirty를 최신 baseline4,974파일로 기록했다.

## 실제 보관 이동

| from | to | SHA256(전후 동일) |
|---|---|---|
|AgentScripts/PatchSemariTitleEntry.cs|AgentScripts/Archive/LegacyUi20261108/PatchSemariTitleEntry.cs|07e2a9afc7f241ce1aeb1128adf1832900fcadfd4b366e6130504e34055629f2|
|AgentScripts/RemoveSemariTitleMissingScripts.cs|AgentScripts/Archive/LegacyUi20261108/RemoveSemariTitleMissingScripts.cs|324a03d7303780ac2c1785945047ad3eb859cbfb0b4f04e7f1eaf43bdf0763ce|
|AgentScripts/RemoveSemariLegacyUi.cs|AgentScripts/Archive/LegacyUi20261108/RemoveSemariLegacyUi.cs|ff9ab927e14d88d06fa0f8ca7c4f440a9e74cd235a489f3c6a37baa2d5229a9a|

합계78,407bytes를 이동했고 내용은 고치지 않았다. Assets 밖의 C#이므로 Unity GUID/import 대상이 아니며 GUID를 만들어 주지 않았다. workspace resolved absolute 경로와 각 ancestor의 reparse/junction 부재를 확인한 뒤 native File.Move를 사용했다. 목적지 덮어쓰기는 없었다. old path는 없고 new path가 존재한다.

세 도구의 정상 제품/활성 스크립트 caller는 전후0이다. 현재 보관 경로 mapping은 이 표로 안내한다. 과거 docs와 Temp 실행 명령·raw hash는 그대로다. 활성 빌더/레이아웃/네트워크/RTC/Windows/현행 검증 도구는 그대로 두고 OptimizeSemariFolders20261108.cs만 이번 자동화로 추가했다. 폐기 도구는 역사적 자료로 분류해 현재 검증 대상으로 실행하지 않았다.

## 실제 빈 폴더 삭제

| 순서 | 삭제한 exact folder+meta | GUID |
|---:|---|---|
|1|Assets/_Game/Prefabs/UI|5ee56d2369a3040dfa431f5cf64c2ea1|
|2|Assets/_Game/Tests|29412762023f682458758825cae7aa5f|
|3|Assets/_Game/_DesignSource/Scenes/SampleScene|4dac8a19941404552b658ceb873462fd|
|4|Assets/_Game/_DesignSource/Scenes|75eb9ad7894ac4dcda61d25a58368799|

각 삭제 직전 actual GUID, disk entries0, AssetDatabase children0, 정상 GUID 소비자0, runtime 문자열 소비자0을 검사했다. 4번은3번 삭제 후에 실제로 비었음을 확인했다. 원본 meta4개(합계712bytes)는 backup/SHA로 보존했다. AssetDatabase.DeleteAsset만 사용하고 다른 부모로 올라가는 재귀 정리/메타 단독 삭제는 하지 않았다. obsolete archive와 migration map의 문자열은 역사적 식별자로 분류했다.

## 검증과 보존

증거는 `Temp/semari-folder-optimization-20261108/execution/`에 있다. initial-hashes.json/initial-git-status.txt는 새 baseline, backup은3도구와4meta 원본, before.json은 SHA/소비자/씬4개 GUID·scene/meta hash/BuildSettings SHA다.

Inspect/Apply/Validate는 동일 Editor에서 `unity command script run --file AgentScripts/OptimizeSemariFolders20261108.cs --entry OptimizeSemariFolders20261108.<entry> --project-path E:/Unity_workSpace/Projects/GW_Devpirot --json`으로 실제 메모리 compile/실행했다. 각 diagnostics[]/성공이다. apply-raw.json은3이동/4폴더삭제와 직전 검사, validate-final-raw.json은 모든 postcondition 성공, idempotent-raw.json은 재실행 이동0/삭제0이다. 재실행 뒤 파일 hash 추가 차이0도 확인했다.

Bootstrap/Lobby/Level01/LevelEntry의 path/GUID/scene/meta bytes, EditorBuildSettings 전체 bytes(SHA b394915679dab8748d4c06ee41dbf25843a4303e321c095f66856fa188b57aaf)와 순서/config는 그대로다. 제품 코드/namespace/assembly/Resources/Editor/플러그인 경계를 변경하지 않았다. 제품 compile은 N/A이며 새 Editor 자동화만 memory compile했다.

Scenes/GameScene의3EXR42,520,661bytes, Resources의 Credit/Option/Lobby UXML, 중복27그룹, 최근 source38/character48/Anim_Test/Art/texture/font/material/clip, ThirdParty/Photon/DecalCollider/.agents/Packages/다른 설정과 기존 user dirty, .DS_Store를 모두 보존했다. 새 폴더 병합 지시가 있더라도 이 단계에서 별도 이동/삭제하지 않았다.

최종 Editor는 같은 PID2560/port7800/version6000.3.26f1/exact 프로젝트, ready/compiling=false/stopped/Bootstrap 단독 clean이다. 새 Play/전체tests/3인/Player Build/CI/install/Git stage·commit·push·PR는 not_run이다. 제품 성능 개선이나 대규모 용량 절감은 주장하지 않는다.

하네스 핵심 준수: 직접 재독/actual pending/CoreOptimization/Karpathy/CLI exact gate/autotick, 구현 worker 소유·Orca 승인/보고, helper 미생성·Editor 순차, 최신 원본/dirty/hash 보존, 정확 승인 path와 native/API 경계, 실패 없는 실제 memorycompile/재실행 결과 및 N/A/not_run 구분. scene 단계의 설정 fallback 권한을 이번 폴더 작업으로 확대하지 않았다. main의 독립 최종 리뷰가 남는다.
