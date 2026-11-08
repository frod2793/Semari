# Semari Missing Script 컴포넌트 정리 — 2026-11-08

작성자: 윤승종

## 범위와 결과

스크립트 복구·stub·GUID 재연결 없이 실제 null MonoBehaviour만 Unity API로 제거했다. 최초 승인 대상 TitleScene은 36개 객체의 missing 37개에서 0개가 되었고, 추가 승인된 세 source prefab은 별도로 5개에서 0개가 되었다. 합계 42회 컴포넌트 제거이며, source와 scene instance의 중복 표현을 포함하므로 서로 다른 스크립트 종류 42개라는 뜻은 아니다.

| 대상 | Missing 전→후 | 객체 수 보존 | 정상 컴포넌트 보존 |
|---|---:|---:|---:|
| Assets/_Game/Scenes/TitleScene.unity | 37→0 | 261 | 763 |
| Assets/_Game/Prefabs/RoomList.prefab | 1→0 | 6 | 19 |
| Assets/_Game/Prefabs/Player_Text (TMP).prefab | 1→0 | 7 | 22 |
| Assets/_Game/Prefabs/UI/SettingsPanel.prefab | 3→0 | 112 | 305 |

전체 scene 누락 위치/개수는 `Temp/semari-title-missing-20261108/before.json`의 `missing` 배열에 있다. 주요 위치는 Title_panel, Play/Setting/Guide 버튼, Main_panel, RoomListPanel, CreateRoomPanel, waitingRoomPanel의 네 카드 및 버튼, LoadPanel, SettingsPanel/VoiceSettings(2개), RoomPasswordPanelController, SplashPanel, Systems의 옛 매니저들이다. source prefab은 RoomList 루트 1, Player_Text 루트 1, SettingsPanel 루트 1 및 VoiceSettings 2개다.

## 적용과 보존 증거

`AgentScripts/RemoveSemariTitleMissingScripts.cs`의 Inspect/Apply/Validate 및 ApplySourcePrefabs를 `unity command script run --file ... --entry ... --project-path E:/Unity_workSpace/Projects/GW_Devpirot --json`으로 실제 메모리 컴파일 후 실행했다. `GetMonoBehavioursWithMissingScriptCount`와 `RemoveMonoBehavioursWithMissingScript`, `EditorSceneManager.SaveScene`, `PrefabUtility.LoadPrefabContents/SaveAsPrefabAsset/UnloadPrefabContents`를 사용했다. YAML은 비교용으로만 읽었고 직접 수정하지 않았다.

TitleScene 원본은 `TitleScene.before.unity`와 `TitleScene.api-backup.unity`, prefab 원본과 meta는 `prefab-0/1/2.before.prefab/.meta`로 증거 폴더에 보관했다. scene의 정상 객체/컴포넌트 GlobalObjectId, 계층/순서/활성/태그/레이어/staticFlags, 모든 정상 컴포넌트 EditorJsonUtility 직렬화 값은 before/after 및 재로드 후 동일했다. 따라서 transform, 정상 필드, Button listener도 동일하다.

source prefab은 API 제거 전후 같은 편집 인스턴스의 정상 컴포넌트 ID/type/직렬화 값과 객체 속성을 비교했다. 저장된 파일도 독립 비교하여 삭제된 MonoBehaviour fileID 1/1/3개 이외에 새 ID가 없고, 정상 블록은 동일함을 확인했다. Player_Text의 정상 `m_Name:` 줄 8개에는 Unity 저장에 따른 말미 공백만 추가되었다. GUID/meta는 바이트 동일하다. 상세는 `prefab-fileid-validation.json`이다.

scene 저장으로 누락 컴포넌트용 불필요한 stripped GameObject 직렬화 레코드가 정리되었지만, 실제 hierarchy 객체는 261개 그대로다. prefab instance의 missing 제거 override는 유지했으며 unpack이나 GameObject 삭제를 하지 않았다. source 수정 후 clean 재로드에서도 정상 scene snapshot과 누락 0이 유지돼 추가 scene 저장은 필요하지 않았다.

기존 SemariTitleEntry bridge, SplashPanel 비활성 상태, PLAY의 `func_OnPlayClicked` 영구 리스너 1개 및 m_playButton 연결을 보존했다. `PatchSemariTitleEntry.cs`는 인계된 CS0104를 해결하는 `Object`→`UnityEngine.Object` 한 곳만 수정했다. 신규 게임 코드·복구 코드·인스펙터 할당은 없다.

## 승인된 검증

실행 루트는 normal_checkout, 물리 경로는 `E:/Unity_workSpace/Projects/GW_Devpirot`, branch는 `work/semari-remaining-20261101`이다. ProjectVersion과 exact-match Editor는 Unity 6000.3.26f1, PID 2560, port 7800이며 Pipeline은 0.10.0-exp.1이다. editor status의 projectPath exact match, ready/compiling=false/stopped, TitleScene 단독 clean을 작업 전과 재개 시 확인하고 auto-tick을 켰다.

최초 scene-only 정리 뒤 Play 진입에서는 source prefab 역직렬화에 따른 missing 경고 8건이 잔존했다. 이는 PlayerCardSlot 인스턴스 4개, RoomList, SettingsPanel, VoiceSettings 2건이며 source 원본의 missing 5개와 구별된다. 코디네이터에게 정확한 세 prefab의 최소 추가 제거를 요청하고 승인받아 적용했다.

최종 재현은 Console clear 없이 cursor/session을 기록한 뒤 새 로그만 조회했다. `final-console-start.json` 이후 Title Play 진입, 실제 기존 PLAY PointerClick 경로, Semari_Lobby 활성, 기존 Leave와 Play stop까지 같은 Console session/cursor 221이며 reset=false/dropped=false다.

| 구간 | 새 missing | 새 warning 전체 | 새 error |
|---|---:|---:|---:|
| 최종 TitleScene Play 진입 | 0 | 0 | 0 |
| PLAY→Semari_Lobby 기본 UI 관측 | 0 | 0 | 0 |
| Leave 및 Play stop/편집 복귀 | 0 | 0 | 0 |

이는 새 로그 구간 결과다. Console의 과거 경고/오류가 지워졌거나 누적 전체 오류 수가 0이라는 의미는 아니다.

실제 PLAY는 reachable=true, 실제 리스너 1개이며 `Semari_Lobby`가 단독 active 씬이 됐다. ViewModel 주입, 온라인 Lobby 단계, 실제 플레이어 1/3, 강아지/나 카드와 빈 자리 2개, 닉네임, 초대/방 코드/다른 방/준비/도움말/설정 텍스트를 관측했다. Level01은 로드하지 않았고 3인 게이트 우회나 가짜 peer를 만들지 않았다. 게임 뷰 screen 캡처는 `final-title-play.png`, `final-lobby-play.png`다. 원본 로비 캡처는 당시 방 코드를 포함하므로 외부 공유 시 마스킹이 필요하며, JSON 텍스트 증거는 `[ROOM]`으로 마스킹했다.

기존 Leave 핸들러를 호출해 IsOffline=true, occupied=0을 확인한 다음 Play를 정지했다. 최종 상태는 ready, compiling=false, stopped, TitleScene 단독 active/clean이다. 실제 C# builder 메모리 컴파일 diagnostics=[]/success=true, 기존 Patch builder도 CS0104 수정 후 실제 Validate/ClickPlay/InspectLobby 진입 성공이다. `unity recompile`은 up_to_date, failed=false, errors=[]/warnings=[]다.

## 변경 범위와 not_run

이번 시작 기준 해시 비교에서 기존 파일 변경은 TitleScene, 위 세 prefab, PatchSemariTitleEntry.cs만이다. 신규 파일은 RemoveSemariTitleMissingScripts.cs와 이 보고서다. 캐릭터 모델/컨트롤러/Presenter/모터, source38 자료, Photo/DecalCollider, ProjectSettings, Packages, Anim_Test 등 나머지 기존 파일의 시작 해시는 동일했다. 증거는 `files-start.json`, `changed-since-start.json`이다. Git HEAD diff에는 인계 전 변경이 섞이므로 이번 변경 증거로 사용하지 않는다.

하네스 린트, 전체/Unit/Integration/EditMode/PlayMode 테스트 스위트, 3인 검증, build, 외부 CI, 설치, commit/push는 `not_run`이다. 이번 PlayMode 수동 재현만 승인 범위에서 실행했다. 메인 독립 정적 리뷰는 코디네이터 소유이며 이 보고서가 대신하지 않는다.

하네스 핵심 준수: `.agents/AGENTS.md` 직접 전체 재독, actual profile pending 보존, Core/Optimization Base/Karpathy 적용, CLI·Pipeline만 사용, Orca ask로 범위 확대 승인, helper worker 미생성, dirty/기존 변경 보존, 승인 범위 검증 및 not_run 구분을 지켰다. 보호 hook 설치를 Codex의 실제 강제 증거라고 주장하지 않는다. 병렬 작업은 단일 Editor/공유 scene 수정의 기계적 제거 범위여서 사용하지 않았다.

## 트러블슈팅 기록

허용 write 범위 밖 `.agents/docs/troubleshooting`은 수정하지 않고 해당 README 양식으로 여기 기록한다.

### scene-only 제거 뒤 prefab missing 경고 잔존

`id: 2026-11-08-prefab-source-missing-after-scene-cleanup`, `status: verified`, `tags: [Unity, prefab, missing-script]`, `symptoms: [scene 누락 0이나 Play 진입 경고 잔존]`, `error_signatures: [The referenced script on this Behaviour]`

- 증상: scene 37→0 및 재로드 정상인데 Play 진입에 새 경고 8건.
- 환경: Windows, Unity 6000.3.26f1, Pipeline 0.10.0-exp.1.
- 원인: scene instance override 제거 이후에도 source prefab의 실제 null MonoBehaviour 5개 잔존.
- 해결: 추가 승인된 세 source prefab만 API로 null 컴포넌트 제거.
- 검증: 최초 console-title.json의 8건→source 검사 1+1+3→최종 새 로그 warning/error/missing 모두 0.
- 재발 방지: scene 누락 수와 source prefab 누락 수, warning 인스턴스 수를 구별해 검사.
- 승격 상태: 미승격.

### CLI 이름 및 증거 도구 차이

`id: 2026-11-08-cli-command-name-drift`, `status: verified`, `tags: [CLI, Windows]`, `symptoms: [문서의 구명령 미지원]`, `error_signatures: [No command named set_autotick, Unknown flag --from]`

- 증상: 문서의 `unity list`/`set_autotick --enable` 및 Orca check의 --from이 거부됐다.
- 환경: 현재 설치된 Windows Unity/Orca CLI.
- 원인: 현행 명령은 `unity command` 목록, `editor set_auto_tick --enabled`, `orca orchestration check --terminal`이다.
- 해결: CLI의 실제 help/command manifest를 확인해 현행 명령 사용.
- 검증: auto-tick enabled 응답과 Orca 메시지 수신 성공.
- 재발 방지: 문서 예시와 설치 CLI가 다르면 실제 help를 권위로 확인.
- 승격 상태: 미승격.

증거 수집 중 git quoted Unicode 경로는 -z/UTF-8 subprocess로, PowerShell Tee UTF-16 출력은 BOM 기반 decode로 수정했다. prefab 파일 비교의 첫 엄격 실패는 Player_Text의 말미 공백 8곳뿐임을 diff로 확인하고 말미 공백만 정규화해 재검증했다. 제품 자산은 이 처리로 수정하지 않았다.
