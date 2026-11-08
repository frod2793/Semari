# Semari 캐릭터 리소스 구현 결과 — 2026-11-08

승인된 [계획 Task 1~3](semari-character-resources-2026-11-08-plan.md)을 같은 `gpt-6.1-sol` / `xhigh` 작업자가 구현했다. 세 플레이어블 prefab에 제공된 스킨·전용 재질·자기 Humanoid Avatar를 연결하고, 기존 다섯 클립을 사용하는 공용 Controller를 새로 만들었다. 구현과 아래 컴파일·자산 계약 검사는 완료했으며 **코디네이터의 독립 정적 리뷰는 후속 단계**다. 실제 플레이/3인 네트워크/Player Build 통과 보고가 아니다.

## 1. 실제 변경 파일

| 구분 | 경로 |
|---|---|
| 생성 | `AgentScripts/PatchSemariCharacterResources.cs` |
| 생성 | `Assets/_Game/Semari/Scripts/Adapters/Level/AnimalAnimationPresenter.cs` 및 `.meta` |
| 최소 수정 | `Assets/_Game/Semari/Scripts/Adapters/Level/AnimalMotor.cs`: 한국어 XML과 `public bool IsPlaying => m_isPlaying;`만 추가 |
| 생성 | `Assets/_Game/Semari/Art/Characters/Controllers/Semari_Animal.controller` 및 `.meta` |
| Unity 폴더 meta 생성 | `Assets/_Game/Semari/Art.meta`, `Assets/_Game/Semari/Art/Characters.meta`, `Assets/_Game/Semari/Art/Characters/Controllers.meta`, `Assets/Asset/Game/DesignSource/Character/Mesh/UnassignedImports.meta` |
| PrefabUtility 패치 | `Assets/_Game/Semari/Prefabs/Animals/Semari_Dog.prefab`, `Semari_Cat.prefab`, `Semari_Hamster.prefab` |
| 문서 | 기존 계획의 실행 상태 갱신 및 이 결과 문서 생성 |

파일 이동은 아래 세 건뿐이다. 기존 meta도 AssetDatabase.MoveAsset이 함께 이동했고 파일 내용과 GUID가 그대로다.

| From | To | 유지 GUID |
|---|---|---|
| `Assets/_Game/Cha_Dog.fbx` | `Assets/Asset/Game/DesignSource/Character/Mesh/UnassignedImports/Cha_Dog.fbx` | `a3de5f4406dcbd64e8760ffd54524c47` |
| `Assets/_Game/Cha_Cat.fbx` | `Assets/Asset/Game/DesignSource/Character/Mesh/UnassignedImports/Cha_Cat.fbx` | `8fbd4fb5ac997ef409812768480f0b75` |
| `Assets/_Game/Cha_Hamster.fbx` | `Assets/Asset/Game/DesignSource/Character/Mesh/UnassignedImports/Cha_Hamster.fbx` | `5a34b5a667a7e484eb11271b52d5d951` |

각 `from.fbx.meta → to.fbx.meta`도 동일하다. FBX 복제/삭제·GUID 합치기는 없고 중복 바이트는 보존했다. 현재 Assets 전체의 direct dependency 검사에서 세 Generic 사본의 소비자는 적용 전후 모두 0개였다. 정본 Humanoid 모델·meta·외부 재질 remap·텍스처·클립·기존 Controller는 수정하지 않았다.

## 2. 기존 루트와 참조 보존 결과

각 기존 `<Animal>Visual`의 도형 MeshFilter/MeshRenderer만 제거하고, 그 아래 `Model`이라는 nested 정본 FBX instance 하나를 넣었다. wrapper의 scale/Y 보정은 계획값을 사용했다. root scale=1, 기존 physics/network/게임 컴포넌트, Cat RiderMount, Hamster KeyPouch는 그대로다. 프리팹 meta 바이트/GUID도 그대로다.

| 동물 | 기존 root fileID | Rigidbody fileID | CapsuleCollider fileID | NetEntity fileID | AnimalMotor fileID |
|---|---|---|---|---|---|
| Dog | 6537078506774059567 | 5757343617864384757 | 7503293742642135412 | 6993220586859307310 | 1413238073471558828 |
| Cat | 5434095969904404307 | 6352449098008160421 | 6276659392897349265 | 7676007792837568094 | 1711439957913590405 |
| Hamster | 6562248730755979920 | 1937710059667970974 | 8614532770069204175 | 1889354169435260009 | 5527046753307731792 |

이 값들은 패치 전후 동일하다. 기존 root Transform fileID와 직렬화 값, 각 root component의 모든 직렬화 필드, 참조의 GUID/fileID, Cat RiderMount fileID=`2757170701280163557` 및 그 참조, KeyPouch의 GameObject/Transform/Renderer/Filter 값까지 최초 baseline과 대조했다. 비교에는 세션별 instanceID 대신 영구 GUID/fileID를 썼다.

Profile 3개의 바이트, 질량·속도·점프·collider·mountOffset, 카메라·LevelNetSync 소스, Level01·Title·Anim_Test 씬이 모두 원래와 동일하다. 특히 Level01은 저장하지 않았으며 기존 `m_animalPrefabs`의 동일 Motor fileID/GUID를 통해 새 시각을 스폰한다. source FBX/meta를 포함한 원본 **38/38 파일은 이동 경로를 반영한 SHA-256·GUID가 불변**이다. 추가 보호 baseline **283/283 파일**(기존 애니메이션/설정/씬/dirty Photon/DecalCollider 포함)도 바이트가 동일하다.

## 3. 새 Controller와 Presenter

Controller GUID는 `21c94cf03176e4c41b8c9d824d85ec8f`이며 새 NativeFormatImporter userData에 소유 표식 `Semari.CharacterResources.20261108.v1`을 기록했다. 첫 Apply에서만 생성했다. 기존 Walking/PlayerAnimator/OverrideController는 복사하거나 수정하지 않았다.

| Controller 계약 | 실측 |
|---|---|
| Layer | Base Layer 하나, weight=1, mask 없음, default Idle |
| 상태 | Idle / Walk / JumpStart / Falling / Land / RidingIdle — 6개 |
| 파라미터 | Speed, VerticalSpeed(Float), Grounded, IsRiding(Bool) — 4개 |
| Motion | Tuned Idle/JumpStart/Falling/Land와 제공 Walking — 기존 자산 5개 직접 참조 |
| 전이 | 일반 전이 17개 + AnyState→RidingIdle 1개, 0.08s, self transition 금지 |
| 착지 | Land의 Idle/Walk 복귀만 exitTime=1, 공중/탑승은 즉시 우선 |
| Animator | 각자 자기 Avatar, applyRootMotion=false, Normal/AlwaysAnimate |
| 개수 | 세 prefab 모두 Model1 / Animator1 / root Presenter1 |

Humanoid 클립 자격·binding/event 부재를 재확인했다. RidingIdle는 기존 Idle의 중립 대기 재사용이며 전용 탑승/앉기 클립으로 표시하지 않았다. source Take 001이나 Walking을 Idle/Jump로 바꿔 사용하지 않았다. 전용 밀기/탑승/하차/볼주머니 동작이나 새 클립은 만들지 않았다.

Presenter는 LateUpdate에서 실제 Rigidbody 위치 변화를 읽는다. 입력·IsHost·CanAct를 원격 보행 여부로 쓰지 않으며 기존 보간 Update 이후 관측한다. 정지·탑승·재활성화·스폰/리스폰·긴 프레임·플레이 단계 전환에 관측 기준을 재설정한다. ground query는 기존 Motor와 같은 SphereCast 조건의 NonAlloc 읽기이며 physics 값을 쓰지 않는다. 참조/Animator hash/배열은 캐시한다. 새 이벤트 구독·DI·wire·Core 변경은 없다.

실행 중 정한 세부 판단은 다음과 같다. 모두 표현 또는 Editor 빌더에 한정한다.

- FixedUpdate 사이의 zero-delta frame이 상승 종료로 보이지 않도록 표시 수직 속도에 0.06s 평활화를 사용한다. 실제 수평 정지가 0.08s 유지되면 Speed를 즉시0으로 하며, 평상시 Speed damping은 계획의 0.1s다. 의미 있는 이동/일시정지 품질은 실제 플레이 검증 전까지 미확인이다.
- Animator에는 `<=` 조건이 없어 0.1f의 바로 다음 float인 `0.10000001f`에 Less를 사용한다. Land의 Speed<=0.05도 같은 방법이다. float 비교 경계에서 조건의 빈 구간을 만들지 않는다.
- 빌더는 최초 baseline/적용 후 SHA를 Temp에 기록해 사용자가 나중에 바꾼 prefab을 덮어쓰지 않는다. 정상 재실행에서는 소유 Controller와 이미 적용된 prefab을 읽어 검증하고 재생성/저장하지 않는다. Temp 기준 파일이 없는 다른 checkout에 무조건 적용하는 일반 변환 도구로 설계하지 않았다.

## 4. 실행한 검증과 영수증

증거 루트는 `Temp/semari-character-resources-20261108/`다. 이 폴더는 로컬 증거이며 커밋·외부 CI 증거가 아니다.

| 실행 | 실제 결과 / 증거 파일 |
|---|---|
| 선행 원본 inventory | 38파일 불변 확인 후 `original-inventory.json`, `protected-baseline.json`(283파일) 보관 |
| Editor identity | normal_checkout, 물리 `E:/Unity_workSpace/Projects/GW_Devpirot`, PID2560/port7800/Unity6000.3.26f1, exact projectPath, ready/compiling=false/stopped |
| unattended | auto_tick enabled, interval16ms |
| 실제 제품 컴파일 | `unity recompile --project-path <root> --timeout 60 --json`: success/up_to_date, errors0/warnings0; `script recompile_status`: failed=false, compilationFailed=false — `recompile-final.json`, `recompile-status-final.json` |
| builder dry-run | memory compile success/diagnostics=[]/실행0 — `builder-dry-run.json` |
| Inspect | 원본38/루트계약/사본 consumer0 — `inspect.json`, `inspect-receipt.json` |
| 첫 Apply | memory compile/실행 success, controller/prefab/원본 계약 통과 — `apply-1-receipt.json` |
| 두 번째 Apply | success/diagnostics=[], duplicate0; 비교한 런타임 자산10개 바이트 전부 불변 — `apply-2-receipt.json`, `idempotence-before.json`, `idempotence-result.json` |
| 최종 Validate | success/diagnostics=[], 원본38·루트 보존·6/4/5 Controller·3 skins·GUID·필수 참조 통과 — `validate.json`, `validate-final-receipt.json` |
| Console | 작업 전 cursor8에 과거 구 명령 이름 오류 하나가 있었음. 이후 새 error0, 최종 groundTruth consoleErrors0/compilationFailed=false — `console-errors-before.json`, `console-errors-final.json` |
| 최종 씬 | TitleScene 단독 loaded/active/clean, PlayMode stopped — `scenes-final.json` |
| 전체 보호 바이트 | 283/283 불변 — `protected-final-result.json` |

제품 코드가 자동 import/compile된 동일 Editor에서 Presenter 타입을 builder가 참조하고 memory compile/Apply까지 수행했다. 최종 recompile의 실제 상태는 **up_to_date**이며, 이를 별도 테스트 스위트가 수행됐다는 뜻으로 쓰지 않는다.

## 5. 제한된 읽기 포즈 미리보기

PlayMode에 진입하지 않았다. `PreviewRenderUtility`의 격리 씬에 세 prefab의 임시 instance를 만든 뒤 `AnimationMode.SampleAnimationClip`으로 다섯 실제 클립을 샘플링했다. 원본 씬/자산에는 샘플링하지 않았다. 임시 Mesh/Texture 및 preview를 finally에서 폐기하고 AnimationMode를 종료했다. 기존 previewSceneCount는 **1→1**, AnimationModeAfter=false, TitleScene은 계속 clean이었다.

초기 같은 프레임의 SkinnedMeshRenderer 렌더가 빈 이미지/이전 포즈를 보였고 BakeMesh 측정에 조상 배율을 두 번 곱한 문제가 있어 그 초기 자료는 크기·품질 통과 증거에서 제외했다. 미리보기용 구운 Mesh를 직접 그리는 경로와 예열 뒤 Idle 재캡처로 정적 스냅샷을 확인했다. 이 변경은 Temp 도구에만 있으며 제품 모델/Controller/Renderer는 바꾸지 않았다.

유효 스냅샷은 `preview-static-{idle,walk,jumpstart,falling,land}.png`, 측정은 `preview-static-poses.json`, 실행 영수증은 `preview-static-final-receipt.json`이다. 평가18회/고유 animal×clip15개, 최종 PNG5개를 직접 확인했다. 이미지 배치는 왼쪽 Hamster/가운데 Cat/오른쪽 Dog다. 카메라는 동물의 +Z 정면을 본다.

| Idle 정적 샘플 | 구운 표시 높이 | 발밑 minY |
|---|---:|---:|
| Dog | 0.785149m | 0.014609m |
| Cat | 0.588467m | 0.010261m |
| Hamster | 0.296711m | 0.006183m |

제공 스킨의 무늬와 상대크기, 샘플된 걷기/상승/하강/착지 포즈 구분을 확인했다. Idle 발밑은 계획의 ±0.03m 안이다. **정적 샘플은 실게임 Animator 전이·물리 이동·전체 클립 구간의 접지·1인칭 숨김·원격 보간의 검증을 대체하지 않는다.** 특히 AnimationMode의 클립 root-body 샘플과 실제 applyRootMotion=false 재생은 같은 증거가 아니다.

## 6. not_run과 남은 작업

- 하네스 린트/전체 Unit·Integration/EditMode/PlayMode 테스트, 실제 로컬 플레이·1/3인칭 전환, 실제 3인 P2P/원격 이동·탑승·리스폰 검증: `not_run`.
- Player 실행/Player Build/Unity CI/플랫폼 변경/새 패키지 설치/Git stage·commit·push·PR: `not_run`.
- 동작 표현의 기준은 기존 물리 튜닝이다. 원문의 상대 속도와 다른 프로필 수치도 그대로이며 이번 구현에서 밸런스를 고치지 않았다.
- 새 동물 전용 Push/Board/Dismount/Pouch/제스처 클립 및 BlendShape는 확보되지 않았다. 원래 물리/KeyPouch 기능을 유지했으며 고유 연출 완성은 주장하지 않는다.
- 기존 레거시 Player_Dog/Cat 모델 GUID 누락과 Monkey 경로는 보존했다. 폐기 기획이나 전투/파밍/금고 기능을 복원하지 않았다.

다음 단계는 코디네이터의 독립 정적 리뷰다. 승인된 후속 런타임 범위에서는 계획의 Stopped/BlockedMotion, AirAndLanding, Mounted/Teleport/Pause, AuthorityRoot, VisualAndCamera 수용조건을 실제 플레이로 확인하면 된다. 이번 자산 계약·정적 포즈 결과만으로 네트워크·시각 최종 완료를 판정하지 않는다.

## 7. 미리보기 트러블슈팅 기록

`id: 2026-11-08-unity-preview-skin-frame-and-scale`, `status: verified`(격리 정적 스냅샷 출력 해결안에 한정), tags: unity/editor/preview.

- 증상: 최초 Idle PNG가 비고 다른 clip PNG가 동일한 이전 포즈를 보임; 샘플 BakeMesh 경계의 모델 상대 크기가 실제 구분과 어긋남.
- 환경: Unity6000.3.26f1/URP, CLI script run 한 Editor frame에서 여러 animation sample과 PreviewRenderUtility render.
- 원인: 샘플된 bone/mesh와 동기 SkinnedMeshRenderer 렌더 결과가 달랐고, BakeMesh 결과에 이미 포함된 Animator 조상 배율을 world matrix에서 다시 곱한 측정 오류를 확인했다. GPU/Editor 내부 캐시의 정확한 원인은 미확정이다.
- 해결: 제품은 그대로 두고 Temp preview에서 구운 정적 Mesh를 로컬 renderer 배율로 직접 그림; 리소스가 준비된 뒤 Idle을 다시 캡처.
- 검증: 초기 빈/이전 포즈 이미지 및 부정확한 경계 기록 → 최소 미리보기 경로 변경 → 5개 이미지에서 세 스킨·서로 다른 포즈 및 올바른 상대 크기/Idle minY 확인, preview1→1/AnimationMode=false/보호283파일 불변 재확인.
- 재발 방지: 일괄 정적 캡처는 같은 프레임의 스킨 렌더를 실제 게임 재생 증거로 간주하지 않고, 표시 Mesh 좌표계와 조상 scale을 분리해서 기록한다.
- 승격 상태: 미승격. 별도 `.agents` 사례/색인은 승인 write scope 밖이므로 수정하지 않았다.

## 8. 하네스 준수

Task 시작에 실행 루트 `.agents/AGENTS.md`를 직접 다시 읽고 실제 pending을 보존했다. Core/OptimizationBase·Karpathy·현행 CLI/worktree/parallel 가이드, executing-plans·systematic-debugging·완료 전 검증 원칙을 승인 범위에서 적용했다. CLI/Pipeline·AssetDatabase/PrefabUtility/AnimatorController API만 사용했고 YAML 수동 편집·원본 변경·추가 worker·서브 에이전트·새 Editor·커밋은 없었다. 공유 Editor/AssetDatabase 및 Task 의존 때문에 한 작업자 순차 실행을 유지했다. 코드·모든 메서드는 한국어 XML/윤승종, private m_ 규칙을 따랐다. Inspector 수동 연결·func_ 버튼·이벤트 구독/해제 추가는 없다. 보호 hook이 Codex에서 강제 실행됐다는 증거는 `unknown`이며 설치로 추정하지 않는다.
