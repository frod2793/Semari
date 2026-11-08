# Semari 캐릭터 리소스 적용 Implementation Plan

> 구현 작업자: 사용자 지정 `gpt-6.1-sol` / `xhigh`. 코디네이터 검수 후 같은 작업자가 직접 구현한다. 추가 작업자·서브 에이전트를 만들지 않는다. 이 문서는 **조사·계획 산출물**이며 제품 구현 완료나 테스트 통과 보고가 아니다. 일반 writing-plans의 자동 파견·커밋·테스트 권고보다 이번 전달 패킷의 한 파일 작성·검증 권한이 우선한다.

> **2026-11-08 실행 갱신:** 코디네이터가 Task1~3을 승인했고 같은 작업자가 구현했다. 아래 원래 조사/권한 기록은 당시 시점의 기록으로 보존한다. 실제 변경·컴파일·원본/루트 보존·재실행·정적 포즈 관측과 not_run은 [구현 결과](semari-character-resources-2026-11-08-implementation.md)가 정본이다. 독립 정적 리뷰와 실게임 검증은 후속 단계다.

**Goal:** 새 Dog/Cat/Hamster 모델·재질을 실제 Semari 플레이어블 프리팹에 연결하고, 기존 클립을 재사용하는 새 Animator Controller와 이동 관측 표현을 만든다.

**Architecture:** 기존 `AnimalMotor`·`NetEntity`·`LevelNetSync`의 물리/네트워크 루트와 프로필을 유지한다. 각 기존 시각 자식 아래 Humanoid FBX를 연결하고, 작은 Unity 표현 어댑터 하나가 호스트 물리 및 클라이언트 보간 결과를 관측한다. 동일한 표현 상태를 쓰는 세 동물은 새 공용 Controller 하나를 공유한다.

**Tech Stack:** 실제 Editor Unity `6000.3.26f1`, CLI `1.0.0-beta.17`, 연결 Pipeline `0.10.0-exp.1`, 기존 Semari Adapters와 URP/Lit 자산. 새 패키지·셰이더·아키텍처 계층은 추가하지 않는다.

**Spec:** 사용자 최신 리소스 지시, `E:/Documents/카카오톡 받은 파일/Semari_261029.pdf`, [2026-10-30 게임 설계](../superpowers/specs/2026-10-30-semari-game-design.md), [2026-11-07 UI 실행 문서](../superpowers/plans/2026-11-07-semari-ui-261105.md), [현재 CLAUDE.md](../../CLAUDE.md)의 현행 사양/명명 부분. 2026년 10월 이전 기획서는 읽기·복원·상태 설계의 근거로 사용하지 않았다.

## 1. 승인 범위와 실행 환경

| 항목 | 실측 또는 고정 경계 |
|---|---|
| 이번 저장 허용 | 이 Markdown 한 파일. 읽기 조회용 C#와 JSON은 Git 비추적 `Temp/`에만 작성 |
| 이번 제품 변경 | 없음: 모델·meta·재질·클립·Controller·프리팹·씬 이동/수정 금지 |
| 실행 루트 | `normal_checkout`, 물리 `E:/Unity_workSpace/Projects/GW_Devpirot`; top-level 일치, git-dir/common-dir 모두 같은 `.git`, superproject 없음 |
| 브랜치/HEAD | `work/semari-remaining-20261101` / `520388fc21ed1c1cc14e4f77456de9ac8b6d39a0` |
| 프로필 | 실제 `.agents/config/project-profile.conf`의 `confirmation_status=pending` 유지. 감지된 layered_clean/DI/URP 후보를 새 아키텍처 승인으로 해석하지 않음 |
| Editor 의존 | 자산 조사에는 **의존**. 문서 자체의 제품 컴파일은 `N/A` |
| Editor identity | PID `2560`, discovery port `7800`, `project`와 `projectPath`가 위 물리 경로와 exact match, Unity `6000.3.26f1` |
| 준비 상태 | 각 주요 live 조회 전 `unity status --json`과 `unity command editor status --project-path <root> --json` 재확인: `ready`, `compiling=false`, `playMode=stopped` |
| 열린 씬 | `Assets/_Game/Scenes/TitleScene.unity` 하나, active/loaded, `isDirty=false`; 다른 씬을 열거나 저장하지 않음 |
| unattended | `unity command editor set_auto_tick --enabled true --project-path <root> --json`: 이미 enabled, interval 16ms 확인 |
| 금지 | ThirdParty/Photon/DecalCollider, ProjectSettings/Packages, 자격·AppId·토큰, 원본 FBX/meta 내용 변경·삭제·reset, commit/push/PR/install/mass cleanup |

조사 시작 Git 상태에는 DesignSource Cat/Dog FBX와 meta의 기존 수정, 새 Hamster·Walking·재질·텍스처·Anim_Test·루트 사본의 untracked 상태가 있었다. `NetworkProjectConfig.fusion`, `ProjectSettings/EditorBuildSettings.asset`, DecalCollider Renderers의 기존 dirty도 보호 대상이다. 이 조사에서 이 파일들을 복구하거나 정상화하지 않았다. 조회 전 원본 38개 파일의 SHA-256·GUID·바이트 수를 먼저 기록했고 조사 후 동일 해시를 대조했다(부록 A).

## 2. 현행 기획에서 가져올 수용 기준

추가 원본 PDF를 `pypdf`로 직접 읽었다. 물리 페이지 11개, SHA-256 `26329749adc4430a6f633fb941edf206d5c0162ea6acab8e69bc0f4c9dd1ab51`. 물리 p.5/p.9의 렌더도 직접 확인했다. 아래 페이지는 인쇄 번호가 아닌 **PDF 물리 페이지**다.

| 근거 | 이번 적용 |
|---|---|
| p.2/p.3/p.5 | Dog 큼·무거움·힘셈, Cat 중간 덩치/높은 점프, Hamster 아주 작음·빠름. 모델 높이는 기존 물리 높이 0.8/0.6/0.3에 맞춰 상대 크기를 전달 |
| p.5 | 이미지는 예시이며 동물별 다른 무늬 예정. 예시 그림을 복제하지 않고 제공된 D_Dog/D_Cat/D_Ham 텍스처를 사용 |
| p.6/p.7 | Dog 상자 밀기 → Cat 햄스터 탑승·점프·하차 → Hamster 열쇠 회수의 시인성. 실제 신호가 있는 이동·공중·착지·탑승을 표현하고 없는 동작을 허위 표시하지 않음 |
| p.9 | 2등신·로우폴리·과장 몸짓, 명도·윤곽·접지 그림자, 장식보다 높이/무게/틈 전달. 제공 모델을 보존하며 새 셰이더/아웃라인 효과를 이 작업에서 추가하지 않음 |
| p.10/p.11 | 플랫폼 변경 없음. 폐기된 파밍·재화·성장·금고·제한 시간·소통 자원 제한을 Controller 상태나 게임 규칙에 다시 넣지 않음 |
| 최신 UI 문서 P5-01/R10 | 1인칭은 로컬 renderer만 숨김. 모델 자식 추가 후 기존 LocalFollowCamera의 renderer 수집/복원 경로가 그대로 동작해야 함 |

프로필의 현재 속도는 Dog=3.5, Cat=3.5, Hamster=3이다. 원문의 상대 속도와 차이가 있지만 이번 작업에서 이동 밸런스를 재설계하지 않는다. 외형 높이·접지·무늬·forward만 조정하고 물리 수치는 보존한다.

## 3. 자산 실측

### 3.1 새 모델·리그

읽기 전용 `AssetDatabase`, `ModelImporter`, `AnimationUtility`, `SkinnedMeshRenderer.BakeMesh` 조회를 사용했다. BakeMesh는 새 임시 Mesh에만 출력하고 즉시 폐기했으며 모델 인스턴스/씬/원본을 수정하지 않았다. 모델별 Renderer와 재질 슬롯은 하나, BlendShape는 모두 0이다.

| DesignSource/Mesh 파일 | GUID | 정점/삼각형 | Transform/스킨 본 | Rig/Avatar | 내장 실클립 |
|---|---|---:|---:|---|---|
| `Cha_Dog.fbx` | `ce35a33ef505504418381b78144a1131` | 1370 / 1378 | 35 / 28 | Human, valid=true, human=true | **0** |
| `Cha_Cat.fbx` | `0513782f90a7bc846ac954babe76c055` | 1344 / 1338 | 36 / 28 | Human, valid=true, human=true | `Take 001`, 3.333333s |
| `Cha_Hamster.fbx` | `83f9a3652cc2d2b49b0fce09288cc6fb` | 1452 / 1422 | 27 / 25 | Human, valid=true, human=true | `Take 001`, 3.333333s |

세 모델 모두 `globalScale=1`, `useFileScale=true`, `isReadable=false`, `CreateFromThisModel`, sourceAvatar 없음. root bone은 `Bip001`이며 Pelvis/Spine/Spine1/Neck/Head와 양쪽 다리·발·팔·손의 Humanoid 매핑이 존재한다. Cat/Dog의 꼬리와 Footsteps/Nub 차이, Hamster의 짧은 꼬리·상이한 본 개수는 원본대로 둔다. 같은 본 이름이나 FBX byte 일치만으로 Generic 곡선 호환을 주장하지 않는다.

루트 `_Game/Cha_*.fbx`는 각각 위 모델과 FBX 바이트가 동일하지만 GUID와 importer 설정이 다르다. 세 루트 사본은 **Generic/NoAvatar**, 외부 재질 remap 없음, 내장 `Take 001`은 Transform 경로 곡선이다. DesignSource 모델은 Human이며 외부 전용 재질이 이미 연결돼 있다. 따라서 런타임은 DesignSource 모델을 직접 사용하고 루트 사본을 다시 import·리깅·복사하지 않는다. `Take 001`은 의미가 입증되지 않아 Idle/Jump로 이름 붙여 사용하지 않는다.

### 3.2 실제 정점 경계와 적용 크기

`Renderer.localBounds`는 컬링 범위이므로 최종 크기 계산에 그대로 쓰지 않았다. 아래는 FBX 루트 좌표에서 BakeMesh 정점 전체를 변환한 현재 저장 포즈의 AABB다. 애니메이션 전 구간의 접지/실루엣 수용은 후속 승인 검증이 필요하다.

| 동물 | min (x,y,z) | size (x,y,z) | 제안 uniform scale | 시각 자식 local Y | 적용 높이/폭/깊이 |
|---|---|---|---:|---:|---|
| Dog | (-0.735680,-0.008967,-0.626774) | (1.471403,2.139634,1.090737) | 0.37389572 | 0.00335272 | 0.8 / 0.550151 / 0.407822 |
| Cat | (-0.360483,-0.004394,-0.316494) | (0.720988,1.145015,0.543836) | 0.52401060 | 0.00230250 | 0.6 / 0.377805 / 0.284976 |
| Hamster | (-0.213012,-0.002690,-0.136586) | (0.426025,0.617989,0.273172) | 0.48544553 | 0.00130585 | 0.3 / 0.206812 / 0.132610 |

計算은 `scale=profile.CapsuleHeight/bakedBounds.size.y`, `offsetY=-bakedBounds.min.y*scale`. `<Animal>Visual`에 uniform scale과 (0,offsetY,0)를 적용하고 FBX Model 자식은 local position=0, rotation=identity, scale=1로 둔다. 물리 루트 scale=1은 그대로다. 물리 높이·반지름보다 큰 소스 모델을 루트 scale로 줄이지 않는다.

Forward 제안은 Unity **+Z**, wrapper yaw=0°. 좌우 Foot→Toes의 수평 평균에서 +Z가 확인됐다(Dog z≈0.007412→0.138345, Cat 0.005188→0.096842, Hamster -0.018046→0.021234). 실제 이동 얼굴 방향은 후속 시각 확인 대상이다. 원본 `Bip001`의 (270,90,0) 로컬 회전을 손대지 않는다. Cat mountOffset (0,0.55,-0.05), 기존 카메라 offset/eyeHeight와 KeyPouch 위치를 함께 보존한다.

### 3.3 재질/텍스처

| 모델 | 재사용 Material | `_BaseMap` / `_MainTex` |
|---|---|---|
| Dog | `Character/Material/Cha_Dog_M.mat` (`87770cfadf7172d44abd58c1fc90306f`) | `Character/Texture/D_Dog.png` |
| Cat | `Character/Material/Cha_Cat_M.mat` (`878d08dbc6bb570419cce5a0e3621abc`) | `Character/Texture/D_Cat.png` |
| Hamster | `Character/Material/Cha_Hamster_M.mat` (`ad08a00608e07584a943c4a3ae97991c`) | `Character/Texture/D_Ham.png` |

위 상대 경로 기준은 `Assets/Asset/Game/DesignSource/`. 모두 `Universal Render Pipeline/Lit`, queue=2000, BaseColor=(1,1,1,1), texture scale=(1,1)/offset=0이며 해당 텍스처는 각 1024×1024다. 전용 모델 remap도 이미 일치한다. `sharedMaterials`에 같은 기존 자산을 연결하며 `.material`로 복제하지 않는다. 기존 `Cha_M.mat`와 `Cha_D.png`(1024×1024)는 별도 기존 자산으로 그대로 둔다. 머티리얼/텍스처 내용·import 설정 변경은 필요 없다.

### 3.4 전체 Assets 애니메이션 조사

전체 Assets에서 ModelImporter 자산 191개와 `.anim` 파일을 조회해 `__preview__`를 제외한 실클립 **195개**를 확인했다. 분류는 Tuned 55, 종별 Sources 28, UAL 45, Suriyun 55, Mixamo Models 6, 새 Walking 1, 여섯 신규 FBX의 내장 클립 합계 5다. 전체 목록은 부록 B에 고정했다. ThirdParty·Suriyun·UAL 원본에는 쓰기를 하지 않는다.

새 `Walking.anim`은 1.03333342s, 30fps, humanMotion=true, loopTime=true, Animator 타입의 루트 경로 Humanoid 곡선 145개다. object-reference binding과 AnimationEvent는 없다. 기존 Tuned Idle/JumpStart/Falling/Land도 Human, Animator 타입 루트 경로 곡선만 사용하며 object binding/event가 없다. 따라서 세 **유효 Humanoid Avatar에 대한 리타게팅 자격**이 확인됐다. 실제 포즈 품질·발 미끄러짐·거대 머리/팔 간섭까지 통과한 것은 아니다.

`Character/Anim/Walking.controller`는 파라미터 없이 `mixamo_com` 상태 하나가 Walking을 반복한다. `Scenes/Anim_Test.unity`는 DesignSource 세 모델과 이 Controller를 참조한다. 이 테스트 씬/Controller를 복사·개조해 런타임 Controller로 쓰지 않고 그대로 보존한다.

## 4. 실제 플레이어블 연결과 보호할 구조

| 대상 프리팹 | GUID | 기존 루트/시각 자식 |
|---|---|---|
| `Assets/_Game/Semari/Prefabs/Animals/Semari_Dog.prefab` | `ad2445d2e36854ee49f0232258106924` | Rigidbody, CapsuleCollider, NetEntity, AnimalMotor / `DogVisual` 기본 Capsule |
| `Assets/_Game/Semari/Prefabs/Animals/Semari_Cat.prefab` | `5450e2732306745edb094bc5c1d168be` | 위 + RiderMount / `CatVisual` 기본 Capsule |
| `Assets/_Game/Semari/Prefabs/Animals/Semari_Hamster.prefab` | `08dee17fe39e247f886e754473c3b62d` | 공통 루트 / `HamsterVisual` 기본 Capsule + 비활성 `KeyPouch` Sphere |

프로필 경로는 `Assets/_Game/Semari/Data/Animals/{Dog,Cat,Hamster}Profile.asset`. speed/jumpImpulse/mass/radius/height는 각각 Dog=(3.5,9,3,0.35,0.8), Cat=(3.5,8.4,1.5,0.22,0.6), Hamster=(3,1.2,0.5,0.12,0.3)다. 프리팹 root scale 모두1, Rigidbody FreezeRotation/useGravity=true, capsule center Y=height/2다. NetEntity Awake/Initialize가 초기 kinematic 상태를 제어하므로 prefab의 원래 isKinematic 값을 임의 바꾸지 않는다.

`Assets/_Game/Semari/Scenes/Semari_Level01.unity`의 `LevelNetSync.m_animalPrefabs`가 위 세 프리팹을 Dog/Cat/Hamster 순서로 직접 참조한다(fileID/GUID 확인). 씬의 프리팹 인스턴스나 독립 AnimalMotor 직접 배치는 없고, 플레이 시 `LevelNetSync.BeginLoad`가 역할별 prefab을 Instantiate한다. Entity id=100+slot, 3인 등록 장벽, 프로필 초기화 및 로컬 대상 Camera.Bind 순서가 이미 있다. 프리팹 GUID와 기존 루트 컴포넌트 fileID를 보존하면 **Level01 씬 저장 없이** 스폰 경로에 모델이 적용된다.

`AnimalMotor.Apply`는 권위 호스트에서만 Rigidbody 속도/MoveRotation/점프를 수행한다. `NetEntity.Render`는 클라이언트 kinematic Rigidbody에 보간 포즈를 적용하며 `LevelNetSync.Update`가 호출한다. `LocalFollowCamera.Bind`는 target.GetComponentsInChildren<Renderer>(true)를 수집한다. 따라서 Model이 prefab 안에서 미리 존재하면 새 SkinnedMeshRenderer도 1/3인칭 숨김/복원에 포함된다. 새 CameraAnchor나 카메라 리타게팅은 필요 없다.

Semari Scripts 전체에서 Animator/Animation 표현 어댑터를 찾지 못했다. `AnimalMotor.IsRiding`은 호스트 탑승뿐 아니라 `RiderMount.ApplyReplicatedRider`의 원격 복제에서도 갱신된다. 이를 재사용하고 별도 네트워크 애니메이션 프로토콜을 만들지 않는다.

레거시 `Assets/_Game/Prefabs/Players/Player_Dog.prefab`, `Player_Cat.prefab`는 기존 종별 Sources/OverrideController를 참조하며 **새 여섯 FBX를 쓰지 않는다**. 현재 두 prefab에 남은 메시/Avatar GUID `0e6e46df63539fa41ba221bd6461e276` 및 `8410ee11ab6c52046bdd6834affdc16c`는 AssetDatabase에서 경로가 비어 있다(기존 누락). Controller는 기존 `.../Clips/Tuned/Player_Dog.overrideController`, `Player_Cat.overrideController`로 해석된다. `Assets/_Game/Prefabs/Player.prefab`의 기존 모델은 Suriyun Chibi_Monkey다. 이 레거시 누락 복구나 Monkey 변경은 이번 세 동물 범위에 포함하지 않는다.

## 5. 폴더 정리: 단순한 소스 + 런타임 산출물 구분

### 선택과 대안

**권고:** 기존 DesignSource의 Mesh/Material/Texture/Anim을 소스 정본 위치로 유지한다. 루트에 떠 있는 미연결 Generic 사본 세 개만 같은 소스 트리의 `Mesh/UnassignedImports`로 옮겨 보존한다. 런타임 산출물은 Semari의 Controller 하나와 기존 animal prefab 세 개다. 별도 스킨 prefab, 종별 OverrideController, 리소스 레지스트리/로더/공용 프레임워크는 만들지 않는다.

소스를 전부 `_Game/Semari`로 옮기는 안은 기존 Anim_Test 및 아트 작업 경로에 불필요한 변화를 준다. 세 런타임용 FBX를 복제하는 안은 같은 바이트·GUID 중복을 더 늘리고 원본 importer 유지 조건과도 맞지 않는다. 세 개의 독립 Controller는 현재 동일한 상태 계약을 불필요하게 세 번 유지하게 하므로 공용 하나를 선택했다. 이는 이번 계획의 구현자 권고이며 아직 제품에 실행하지 않았다.

### exact from → to 이동표

다음 세 이동만 후속 구현 대상으로 제안한다. FBX와 기존 meta를 **한 AssetDatabase.MoveAsset 작업**으로 이동한다. `.meta`를 따로 이동·재생성하거나 importer를 변경하지 않는다. 목적지가 있거나 원본 해시가 바뀌면 해당 이동을 멈추고 원본을 유지한다. 내용/메타 불변 금지는 경로 정리를 위한 이 승인된 MoveAsset 외의 변경을 허용하지 않는다.

| From | To | 보존 GUID |
|---|---|---|
| `Assets/_Game/Cha_Dog.fbx` | `Assets/Asset/Game/DesignSource/Character/Mesh/UnassignedImports/Cha_Dog.fbx` | `a3de5f4406dcbd64e8760ffd54524c47` |
| `Assets/_Game/Cha_Cat.fbx` | `Assets/Asset/Game/DesignSource/Character/Mesh/UnassignedImports/Cha_Cat.fbx` | `8fbd4fb5ac997ef409812768480f0b75` |
| `Assets/_Game/Cha_Hamster.fbx` | `Assets/Asset/Game/DesignSource/Character/Mesh/UnassignedImports/Cha_Hamster.fbx` | `5a34b5a667a7e484eb11271b52d5d951` |

各 FBX에 대응하는 `from.fbx.meta → to.fbx.meta`도 동일하며 GUID·파일 내용 SHA-256를 전후 대조한다. 새 `UnassignedImports` 폴더의 meta만 Unity가 생성한다. **실제 중복 바이트는 보존**한다. 삭제나 GUID 합치기는 사용자 원본 보호 범위를 넘으므로 하지 않는다.

나머지 `Assets/Asset/Game/DesignSource/Character/{Mesh,Material,Texture,Anim}/**`와 `.../Scenes/Anim_Test.unity`는 **현재 경로 → 현재 경로(유지)**다. 특히 현재 dirty인 정본 Cat/Dog 및 새 Hamster의 FBX/meta를 이동·리깅·재질 재추출·SaveAndReimport하지 않는다. 기존 Tuned/Source 애니메이션과 레거시 Controller도 경로를 유지한다.

전체 Assets의 prefab/scene/asset/controller direct dependency 검사와 텍스트 GUID 역검색에서 루트 Generic 사본 세 개의 소비자는 0개, DesignSource 정본의 소비자는 Anim_Test 하나였다. Assets/AgentScripts의 `Assets/_Game/Cha_` 문자열 소비자도 없었다. 이는 현재 직렬화/코드 조사 결과이며 미래 사용자 작업이나 외부 도구의 경로 사용까지 부정하는 것은 아니다. 구현 시작 시 같은 검사를 다시 한다.

제안 계층은 다음과 같다.

```text
Assets/Asset/Game/DesignSource/Character/
  Mesh/Cha_Dog.fbx, Cha_Cat.fbx, Cha_Hamster.fbx   # 기존 Humanoid 정본
  Mesh/UnassignedImports/Cha_*.fbx               # 기존 Generic 사본 이동 보존
  Material/Cha_*_M.mat, Cha_M.mat                # 기존 자산 그대로
  Texture/D_*.png, Cha_D.png                     # 기존 자산 그대로
  Anim/Walking.anim, Walking.controller          # 기존 원본 그대로
Assets/_Game/Semari/
  Art/Characters/Controllers/Semari_Animal.controller  # 새 공용 산출물 하나
  Prefabs/Animals/Semari_{Dog,Cat,Hamster}.prefab      # 기존 GUID 유지
```

## 6. 정확한 구현 파일과 시각 계층

| 구분 | 정확한 경로 / 변경 책임 |
|---|---|
| Create | `AgentScripts/PatchSemariCharacterResources.cs`: 이 범위 전용 재실행 가능한 builder, `Inspect()` 읽기/`Apply()` 적용/`Validate()` 읽기 검증 entry |
| Create | `Assets/_Game/Semari/Scripts/Adapters/Level/AnimalAnimationPresenter.cs` + Unity 생성 meta: 이동 관측→Animator만 담당 |
| Modify | `Assets/_Game/Semari/Scripts/Adapters/Level/AnimalMotor.cs`: 기존 private 상태를 노출하는 `public bool IsPlaying => m_isPlaying;` 읽기 전용 프로퍼티 한 개만 추가. 물리/접지/권위 로직 변경 없음 |
| Create | `Assets/_Game/Semari/Art/Characters/Controllers/Semari_Animal.controller` + Unity 생성 meta/필요 폴더 meta |
| Modify via builder | 위 Semari animal prefab 세 개, 원래 GUID와 root/body/collider/Motor/NetEntity/RiderMount/Profile 참조 보존 |
| Move via AssetDatabase | 5절의 루트 Generic 사본 세 개와 기존 meta만 |
| No change | Profile 3개, Level01/Title/Anim_Test 및 다른 씬, LocalFollowCamera, LevelNetSync, 기존 builder 전체, 원본 material/texture/anim/FBX importer |

builder는 `PrefabUtility.LoadPrefabContents`/`SaveAsPrefabAsset`/`UnloadPrefabContents`의 try/finally와 `PrefabUtility.InstantiatePrefab`을 사용한다. 기존 `<Animal>Visual` GameObject 이름은 유지하되 **그 기본 도형의 MeshFilter/MeshRenderer만 제거**하고 그 자식을 새 nested FBX `Model`로 둔다. 부모 시각 자식의 기존 도형용 비균일 scale/위치를 3.2절 값으로 교체한다. 원본 사용자 아트를 제거하는 작업과 구분한다.

```text
Semari_Cat (기존 scale=1, Rigidbody/Capsule/NetEntity/Motor/RiderMount)
  CatVisual (기존 자식 재사용, 모델 보정 위치/균일 scale)
    Model (기존 Cha_Cat.fbx의 nested instance, Humanoid Animator)
```

Dog/Hamster도 같은 구조다. Hamster `KeyPouch`는 원래 root의 sibling/참조/활성 제어 그대로 유지한다. Presenter는 root의 별도 표현 컴포넌트이고 Animator는 Model에만 둔다. 중복 Model/Animator/Presenter를 만들지 않으며 기존 root 컴포넌트를 재생성하지 않는다. builder 전체 재실행으로 Level01을 재건하거나 BuildSettings를 쓰지 않는다.

빌더가 모든 serialized 참조를 설정한다. 수동 Inspector 연결/`func_` 버튼 추가는 없다. 새 코드의 클래스·모든 메서드는 한국어 XML/[작성자] 윤승종, private 필드는 `m_`, 기존 Semari namespace/Allman 스타일을 따른다. mutable static/Singleton·DI 새 등록·Core Unity 의존성을 추가하지 않는다.

## 7. 새 Controller 계약과 실제 클립 매핑

Controller는 `AnimatorController.CreateAnimatorControllerAtPath`와 Editor API로 **처음부터 생성**한다. 기존 Walking/PlayerAnimator/OverrideController를 복사하거나 수정하지 않는다. Base Layer 하나, weight=1, default Idle, AvatarMask 없음, 모든 상태 writeDefaults 값은 일관되게 true로 둔다. 기존 클립 자산을 직접 참조하고 신규 `.anim`/클립 복제/곡선 수정은 하지 않는다.

| 상태 | 실제 Motion 경로 | 길이/loop | 용도 |
|---|---|---|---|
| Idle | `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Idle.anim` | 2.50000024s / true | 세 동물 공통 중립 대기 |
| Walk | `Assets/Asset/Game/DesignSource/Character/Anim/Walking.anim` | 1.03333342s / true | 제공된 보행 재사용 |
| JumpStart | `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/JumpStart.anim` | 0.24s / false | 상승 시작, 이후 마지막 포즈 유지 가능 |
| Falling | `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Falling.anim` | 2.50000024s / true | 하강/공중 루프 |
| Land | `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Land.anim` | 0.24s / false | 관측된 착지 |
| RidingIdle | 위 Idle와 같은 자산 | 2.50000024s / true | 햄스터 탑승 중 중립 대기 재사용. **전용 탑승/앉기 클립이라고 주장하지 않음** |

Idle GUID=`2dad5f7193c9fdb45a8f9002203e0dd9`, Walking=`f1ae10d8f26f9ba49bebbbd5829bb863`, JumpStart=`59f86a741ced53a47b257a7a2653c5dc`, Falling=`65b6b730996774b41ae568fef99b1bc1`, Land=`4d52dd7ab09056140a589cb15c105dd1`; 독립 `.anim`의 local fileID는 7400000이다. `Walking`을 Idle/Jump로 대신 표시하지 않는다.

| 파라미터 | 타입 / 기본값 | 정확한 의미 |
|---|---|---|
| Speed | Float / 0 | 실제 수평 표시 이동 m/s ÷ 해당 프로필 MoveSpeed, 0~1 clamp, 0.1s damping |
| VerticalSpeed | Float / 0 | 표시된 root 위치 변화의 y/dt, m/s. 입력 Jump 버튼이 아님 |
| Grounded | Bool / true | 자기 Rigidbody/trigger를 제외한 발밑 지면 관측. 탑승은 별도 상태가 우선 |
| IsRiding | Bool / false | 기존 AnimalMotor.IsRiding(호스트 및 원격 복제 모두) |

전이 우선순위: IsRiding 최상위 → 공중 상승/하강 → 착지 → 지상 이동. 기본 전이 duration=0.08s, hasExitTime=false, canTransitionToSelf=false다. 구체 계약은 다음과 같다.

- 어느 상태든 IsRiding=true면 RidingIdle. 해제 후 Grounded=true면 Idle로, 공중이면 VerticalSpeed에 맞춰 JumpStart/Falling으로 간다.
- Idle→Walk: Grounded=true, Speed>0.05, !IsRiding. Walk→Idle: Grounded=true, Speed<0.03(히스테리시스).
- 지상 상태/하차 후 Grounded=false이고 VerticalSpeed>0.1이면 JumpStart, 그 외 공중은 Falling. JumpStart는 비루프이며 VerticalSpeed<=0.1까지 유지 후 Falling으로 간다. 낙하 중 다시 상승하면 새 관측된 바운스에 한해 JumpStart로 전이 가능하다.
- JumpStart/Falling→Land는 false→true 접지 복귀에서만 수행한다. Land는 normalized exit time=1 이후 Speed>0.05면 Walk, 아니면 Idle. 이 동안 새 공중/탑승 조건은 즉시 우선한다.
- 랜딩을 위한 추가 bool/trigger를 늘리지 않는다. Presenter는 원시 접지/비접지 값이 0.06s 연속 유지된 뒤 Grounded를 전환하며, Controller는 해당 공중 상태에서의 Grounded=true를 소비한다. 이보다 짧은 지면 떨림은 공중 진입/착지를 만들지 않는다.

원본들에는 RootT/RootQ 및 일부 MotionT/MotionQ가 있지만 `Animator.applyRootMotion=false`를 강제한다. `OnAnimatorMove`로 root/Rigidbody를 쓰지 않는다. Animator updateMode=Normal, cullingMode=AlwaysAnimate로 1인칭 renderer 비활성에서도 상태를 유지한다. Model의 Avatar는 각 자기 FBX의 유효 Avatar를 사용하고 다른 동물의 Avatar를 공유하지 않는다.

### 전용 동작의 부재와 선택하지 않는 클립

새 리소스에는 이름/용도가 확인된 Idle/Jump/Push/탑승/볼주머니 전용 클립이 없다. 기존 라이브러리에는 Idle/점프/착지, UAL `Armature|Push_Loop`, PickUp/Sit 계열 등이 있지만 **존재와 현재 Semari의 동작 계약 충족은 별개**다. 현재 원격에서 확정된 pushing/pickup 단발 신호가 없고 Push_Loop의 loopTime도 false이므로 별도 Push/Pickup 상태를 입력 추측으로 만들지 않는다. 기획 p.7의 밀기·열쇠 동작은 기존 물리/KeyPouch 표시로 보존하고 전용 동물 클립 시각 완성은 남은 콘텐츠 위험으로 기록한다. 전용 탑승·하차·볼 부풀리기·이모지 몸짓으로 확인된 클립도 없으며 BlendShape=0이다. 과거 전투/카드 던지기/Monkey 동작을 새 제품 기능으로 복구하지 않는다.

## 8. 최소 Presenter 설계

정확한 타입은 `Semari.Adapters.Level.AnimalAnimationPresenter : MonoBehaviour`, builder 연결 메서드는 `Configure(AnimalMotor motor, Animator animator, AnimalProfile profile, CapsuleCollider capsule)`다. 참조는 일회 캐싱하고 Animator hash는 정수로 캐싱한다. 프레임별 Find/GetComponent/LINQ/문자열/배열 할당·로그는 하지 않는다.

- `LateUpdate`에서 `motor.Entity.Body.position`의 실제 변화량을 읽는다. 호스트 로컬/호스트가 시뮬레이션하는 원격 동물/클라이언트의 보간 동물을 같은 계산으로 처리한다. kinematic 클라이언트의 linearVelocity나 로컬 입력만으로 걷기를 구동하지 않는다. `LevelNetSync.Update`의 보간 뒤에 읽는 순서다.
- 발밑 SphereCastNonAlloc은 한 번 할당한 RaycastHit[16]을 재사용한다. 기존 Motor와 같은 발 기준·반지름/법선 조건(radius×0.9, 발 위 radius+0.08에서 아래0.18, normal.y>=0.5, QueryTriggerInteraction.Ignore)을 사용하고 자기 attachedRigidbody는 제외한다. 0.06s 접지 안정화로 보간 떨림을 줄인다. 이 조회는 애니메이션 표시만 결정한다.
- IsRiding이면 수평/수직 표시 속도를0으로 하여 운반자의 움직임이 탑승자의 걷기가 되지 않게 한다. 기존 캐리어/하차/KeyPouch 로직은 건드리지 않는다.
- 새 read-only `motor.IsPlaying`이 false이면 Animator.speed=0으로 현재 포즈를 정지하고 위치 관측 기준을 매 프레임 갱신한다. true면 speed=1로 복귀한다. `CanAct`/IsHost는 원격 표현을 끄는 조건으로 사용하지 않는다.
- 첫 프레임·OnEnable·dt<=0·dt>0.2s는 관측 기준을 다시 잡고 속도0으로 시작한다. 순간 이동 판정은 `delta.magnitude > profile.MoveSpeed * dt * 3 + profile.CapsuleHeight`이며 이 경우 이동/점프 연출을 재생하지 않고 기준만 재설정한다. 실제 접지 상태에 맞게 안정화한다. 스폰/리스폰/하차가 걷기 최대 속도로 번쩍이지 않아야 한다.
- OnDisable은 캐시된 관측 상태를 초기화하고 Animator를 정지한다. C# 이벤트 구독은 필요 없으며 별도 이벤트 버스·DI·네트워크 상태 추가도 없다. 필수 참조 누락은 초기화 때 한 번 진단하고 표현만 비활성화한다.

권위 판정/운동학/게임 규칙은 기존 Core·Motor에 그대로 남는다. ground query 중복은 세 표현 인스턴스의 제한된 비용이지만 측정 없이 성능 개선을 주장하지 않는다. GRD/Occlusion/STP/LOD·품질·텍스처 압축·Read/Write 설정은 변경하지 않는다(이번 최적화 적용은 not_applicable, 목표기기 성능 측정은 unknown/not_run).

## 9. 다음 구현 단계와 단계별 수용

사용자가 이미 전체 작업 모델과 '알아서 진행'을 승인했으며, 이번 조사 단계는 코디네이터 검수로 넘긴다. 사소한 재질/폴더 선택을 다시 사용자에게 묻지 않는다. 구현 시작 시 이 하네스와 원본 해시를 다시 직접 읽고 이번 검수 결과를 적용한다.

### Task 1 — 원본 보존 검사와 세 사본 정리

**Files:** `AgentScripts/PatchSemariCharacterResources.cs`, 5절 MoveAsset 3쌍, Unity 생성 폴더 meta. **depends_on:** 계획 검수.

- [x] `Inspect()`에서 root/editor identity·열린 씬 dirty·38개 원본 해시·목적지 충돌·GUID 참조를 재확인한다. 사용자의 새 편집이면 해당 자산만 멈추고 코디네이터에 질문한다.
- [x] `Apply()`에서 정확한 세 MoveAsset만 수행한다. 목적지가 이미 동일 GUID면 재실행으로 간주하고 건너뛰며 다른 자산이면 중단한다.
- [x] 이동 후 FBX/meta SHA-256와 GUID, Generic/NoAvatar 설정, 참조 소비자가 유지되는지 확인한다. bytes가 바뀌면 원본을 추측 복원하지 말고 관련 범위를 중지·보고한다.

**수용:** 복사/삭제0, 경로 이동3, GUID 변경0, 원본 content/meta byte 변경0, 정본/Anim_Test/Profile/보호 dirty 변경0.

### Task 2 — 새 Controller와 표현 코드

**Files:** 위 builder, 새 Presenter.cs/meta, AnimalMotor.cs read-only property, 새 공용 Controller/meta. **depends_on:** Task1의 source/clip identity 확인.

- [x] 7절의 여섯 상태/네 파라미터/정확한 다섯 Motion으로 Controller를 새로 만든다. 기존 Controller가 있으면 이번 builder 소유임을 확인하고 해당 산출물만 갱신하며 unrelated controller를 덮지 않는다.
- [x] 8절의 위치 관측 Presenter와 `IsPlaying` read-only 프로퍼티를 구현한다.
- [x] 동일 Editor에서 `unity recompile --project-path <root> --json`의 실제 지원 인자를 확인하여 컴파일한다. 또는 발견된 `unity command script recompile`→`script recompile_status`를 사용하고 Console 오류를 확인한다. 타 checkout 결과로 대체하지 않는다.
- [x] `Validate()`로 상태/조건/클립 identity, rootMotion=false 설정 예정값, 누락 참조를 대조한다. 이 읽기 검사를 런타임 통과로 기록하지 않는다.

**수용:** 새 클립0, 기존 clip/controller diff0, 컴파일 오류0, 네트워크/물리/직렬화 기존 필드 변경0.

### Task 3 — 기존 prefab에 모델 연결

**Files:** 위 builder 및 Semari_Dog/Cat/Hamster.prefab/meta. **depends_on:** Task2 컴파일.

- [x] 세 prefab을 PrefabUtility로 각각 편집하고 원래 root/컴포넌트/프로필 fileID를 보관한다.
- [x] 기본 도형 Renderer/Filter만 제거하고 `<Animal>Visual/Model`에 지정된 nested Humanoid FBX, scale/ground offset, 전용 sharedMaterial, 각 Avatar와 공용 Controller를 설정한다.
- [x] root Presenter에 Motor/Model Animator/Profile/Capsule 참조를 builder가 연결하고 세 prefab만 저장한다.
- [x] 다시 읽어 GUID/fileID/물리/마운트/KeyPouch/Level01의 원래 prefab 참조와 다섯 클립의 유효성을 대조한다. `Apply()` 재실행 시 중복 Model/Presenter0을 확인한다.

**수용:** 실제 플레이어블 세 prefab 모두 새 스킨, rootMotion=false, root scale/물리/권위/기존 참조 불변, Level01/Title/Anim_Test 저장0. 기본 capsule 시각 renderer 잔존0.

### Task 4 — 코디네이터 독립 정적 리뷰와 범위 내 검증

**Files:** 이 문서의 실제 결과 갱신 및 승인된 대상만. **depends_on:** Task1~3.

- [ ] 원본 해시와 Git status를 전수 대조하여 Task 변경과 시작부터 있던 dirty를 구분한다. Photon/DecalCollider/ProjectSettings/Packages를 되돌리거나 포함하지 않는다.
- [ ] 마지막 논리적 변경 묶음의 동일 실행 루트 Unity 컴파일·Console 결과와 builder Validate 결과를 코디네이터에 전달한다.
- [ ] 아래 미래 실행 명세 중 코디네이터가 **현재 허용한 항목만** 실행하고 나머지는 not_run으로 남긴다. 중요한 리뷰 수정은 같은 구현자가 맡는다.

### 병렬성 결정

문서/디스크 읽기 및 독립 소스 읽기는 배치 가능하다. 구현은 한 builder·세 자산의 GUID 이동·공용 Controller·동일 Editor/AssetDatabase가 공유 핫스팟이고 Task2→Task3 의존이 있어 **한 구현자 순차 실행**이 적합하다. 사용자 추가 파견 금지가 우선하며 새 worktree/worker/Editor를 만들지 않는다. 상태/검증 권한을 병렬화 이유로 넓히지 않는다.

## 10. 검증 실행 상태와 미래 수용 명세

| 항목 | 이번 결과 | 구현 후 실행 조건/기대 |
|---|---|---|
| PDF/현행 문서 직접 읽기 | 수행 | 물리 p.2/5/7/9와 상대크기/동작 시인성 대조 |
| 원본 content/GUID/meta inventory | 38파일 선기록·후대조 수행 | 매 적용 전 다시 검사, 이동 후에도 byte/GUID 불변 |
| AssetDatabase/rig/clip/dependency 읽기 | 수행: 191모델·195실클립·세 prefab/Avatar/재질 | prefab/Model/Avatar/clip 참조 누락0, Controller 계약 일치 |
| 조회 C# 컴파일 | Temp file-backed script run의 in-memory 컴파일/실행 success, diagnostics=[] | 재사용 builder/제품 코드 추가 때 필수 실제 컴파일 |
| 제품 컴파일 | **N/A: 문서만 변경** | Presenter/Motor 구현 뒤 필수 동일 root recompile+Console 오류0 |
| 하네스 린트/Unit/EditMode/PlayMode 전체 | **not_run** | 별도 현재 요청 범위를 지정받은 경우만 |
| 실제 로컬/원격 이동·네트워크 관측 | **not_run** | 별도 승인 후 아래 이동·원격·정지 수용을 확인 |
| 포즈 sampling/시각·씬·카메라 런타임 | **not_run** | 별도 승인 후 세 Avatar에서 Idle/Walk/상승/하강/착지/탑승, +Z/접지/텍스처/카메라 확인 |
| Player Build/CI/플랫폼 실행 | **not_run** | 이번 범위 없음, 계획/구현 승인으로 자동 포함하지 않음 |
| Git stage/commit/push/PR/install | **not_run** | 이번 금지 |

미래 관측의 구체 수용조건은 아래와 같다. 현재 테스트를 작성/실행한 것으로 해석하지 않는다.

1. **Stopped/BlockedMotion:** 이동 입력이 있어도 실제 위치가 안 바뀌면 Idle, 실제 수평 이동이면 Walk, 정지 후 0.2s 이내 Idle. 로컬 입력 없는 원격 동물도 보간 이동에 맞춰 Walk가 된다.
2. **AirAndLanding:** 안정된 비접지와 실제 상승→JumpStart, 하강/낙하→Falling, 안정된 접지 복귀→Land 한 번. 0.06s 미만 지면 경계 떨림/평지 이동에 착지가 반복되지 않는다.
3. **Mounted/Teleport/Pause:** 탑승 Hamster는 운반 중 Walking이 되지 않는다. 리스폰/하차/스폰/긴 프레임 재개에서 속도 spike가 없다. Loading/일시정지/Cleared 동안 시각 애니메이션이 동작을 계속하지 않는다.
4. **AuthorityRoot:** 애니메이션 재생 전후 Rigidbody 위치/속도/회전과 collider/profile/mountOffset의 주체는 그대로다. rootMotion/OnAnimatorMove에 의한 추가 이동0, 네트워크 wire 변경0이다.
5. **VisualAndCamera:** 높이 Dog0.8>Cat0.6>Hamster0.3, 바닥 정지 포즈의 발 접지 오차 목표 ±0.03m, 얼굴이 이동 +Z를 향함, 전용 무늬 식별 가능, Cat/Hamster 탑승 관통 확인. 1인칭은 본인 SkinnedMeshRenderer/KeyPouch만 숨기고 3인칭/재바인드에서 원래 enabled 상태를 복원한다.

높이/바닥 수치는 기존 collider에 맞춘 이번 제안값이며 원문에 있던 정확한 물리 치수라고 주장하지 않는다. 시각 회귀가 있으면 원본 importer/리그를 고치지 않고 **승인된 시각 wrapper 보정만** 재검토한다. 라이브 네트워크·PlayerBuild/전체 테스트가 없으므로 그 동작을 검증 완료로 주장하지 않는다.

## 11. 위험, 도구 실패 기록과 인계

- 세 모델의 Humanoid 자격은 확인했지만 기존 보편 클립이 이 짧은 팔다리·큰 머리에서 좋은 포즈를 내는지는 미확인이다. 손/발 비율·꼬리 추가 본 움직임·발 미끄러짐은 후속 시각 위험이다.
- canonical Dog에는 내장 실클립이 없고 Cat/Hamster의 Take 001 의미도 미확정이다. 고유 동작 클립이 부족한 상태를 숨기지 않는다. 탑승/볼주머니/밀기/열쇠 회수의 전용 동물 연출은 이번 제안에서 완성됐다고 주장하지 않는다.
- 기존 루트 Generic 사본은 삭제할 수 없으므로 정리 후에도 중복 바이트가 남는다. 현재 사용자 편집 변화가 생기면 관련 자산만 보류한다.
- 레거시 Player_Dog/Cat의 누락된 옛 모델 GUID는 기존 부채이며 이번 자산으로 임의 복구하지 않는다. 오래된 문서의 파일 위치/confirmed/MCP 설명도 운영 기준으로 복원하지 않는다.

실패 처리 규칙은 `.agents/docs/troubleshooting/README.md`의 색인/양식을 직접 읽고 적용했다. 한 파일 write scope를 지키기 위해 별도 `.agents` 사례/색인은 수정하지 않고 아래에 같은 고정 라벨로 기록한다.

**사례: CLI 구 명령 이름** (`id: 2026-11-08-unity-cli-command-renames`, `status: verified`, tags: unity/cli)

- 증상: `No command named 'editor_status' is available. It was renamed: run 'unity command editor status'.`
- 환경: Windows PowerShell, CLI 1.0.0-beta.17 / Pipeline 0.10.0-exp.1.
- 원인: 문서/패킷의 구 명령명과 설치 CLI의 현재 명령 트리 차이.
- 해결: `unity commands`/대상 `unity command --query`로 발견한 `editor status`, `script run`, `scene list_open` 경로 사용.
- 검증: 구 명령 거절 → 실제 명령 발견 → 같은 root의 editor status ready/compiling=false 수신.
- 재발 방지: 새 단계마다 설치 버전/명령 schema를 먼저 확인한다.
- 승격 상태: 미승격.

**사례: Windows inline eval 인용부호 손실** (`id: 2026-11-08-powershell-unity-eval-quotes`, `status: verified`, tags: powershell/cli)

- 증상: GUID 문자열의 따옴표가 전달 과정에서 사라져 `CS1003`/`Invalid real literal` 등 조회 컴파일 실패.
- 환경: PowerShell의 native CLI 인자 전달, 짧은 GUID 조회 eval.
- 원인: diagnostics.source에 실제 코드의 GUID가 문자열이 아닌 토큰으로 보인 것으로 인용부호 손실 확인.
- 해결: `Temp/SemariLegacyGuidQuery.cs` 파일 기반 script run으로 같은 조회 실행.
- 검증: inline 조회 실패 → 파일 기반 실행 → success=true/diagnostics=[]/두 누락 GUID 및 두 Controller 경로 반환. 제품 코드 컴파일 오류가 아니며 자산 mutation 없음.
- 재발 방지: 인용이 필요한 C#는 파일 기반 조회를 사용한다.
- 승격 상태: 미승격.

**사례: 로컬 Python 출력/선택 라이브러리** (`id: 2026-11-08-python-readonly-query-environment`, `status: verified`, tags: python/windows)

- 증상: PDF emoji 출력 `UnicodeEncodeError: cp949`; 선택적인 PNG 치수 조회에서 `ModuleNotFoundError: No module named 'PIL'`; 문서 검사 스크립트의 한글 구분자가 PowerShell stdin 파이프에서 손실돼 `IndexError` 발생.
- 환경: Windows Python, pypdf 설치됨/Pillow 없음.
- 원인: 콘솔 출력 인코딩 및 선택 패키지 미설치.
- 해결: 해당 shell 프로세스의 PYTHONIOENCODING=utf-8로 PDF 읽기 재실행; PNG 치수는 표준 라이브러리 struct의 IHDR 읽기로 대체; 문서 검사는 ASCII Markdown 구분자와 UTF-8 파일 읽기를 사용, 설치 없음.
- 검증: 전체11페이지 텍스트 출력과 네 PNG의 1024×1024 반환 확인; 수정한 문서 검사의 실제 결과는 아래 최종 확인에 기록.
- 재발 방지: 읽기 작업에 필요한 기존 도구/표준 라이브러리를 우선한다.
- 승격 상태: 미승격.

**사례: 문서 검사의 표 행 범위** (`id: 2026-11-08-document-inventory-row-scope`, `status: verified`, tags: documentation/query)

- 증상: 부록만 세려던 검사에 본문의 이동표·프리팹 표까지 포함돼 전체 행 수 assertion 실패.
- 환경: 이 계획 Markdown의 읽기 전용 Python 검사.
- 원인: `| Assets`로 시작하는 모든 표 행을 전수 계산한 검사 범위 오류.
- 해결: 마지막 두 부록 섹션을 분리해 원본 파일/클립 행을 각각 센다.
- 검증: 기존 전체 행 assertion 실패 → 부록 단위 수정 → 원본38/클립195행 및 원본38개 해시·문서 상대링크3개 대조 완료(exit0).
- 재발 방지: 본문과 inventory의 검사 범위를 명시적으로 분리한다.
- 승격 상태: 미승격.

최종 조사 대조: 원본38파일의 SHA-256 불변, 부록 A 38행/부록 B 195행, 문서 상대링크3개 존재를 확인했다. 마지막 Editor 재조회에서도 동일 PID2560/port7800/6000.3.26f1/물리 경로 exact match/ready/compiling=false/playMode=stopped, TitleScene 하나 clean을 확인했다. 조회를 위해 detach/background job을 제출하지 않았고 제품 코드/자산/씬은 수정하지 않았다. 임시 조회 C#의 in-memory 컴파일과 문서 대조를 제품 컴파일·테스트 통과로 대신하지 않는다.

완료 전 하네스 핵심 규칙: 실행 루트 `.agents/AGENTS.md` 직접 재독, 실제 pending 보존, Core/OptimizationBase·CLI/worktree/parallel/Karpathy·writing-plans·verification-before-completion 적용, CLI/Pipeline만 사용, 추가 파견0, 제품/원본 수정0, 한 문서 write scope, 미실행 not_run 구분을 준수한다. Codex에서 보호 hook이 강제 실행됐다는 증거는 없으므로 **unknown**이며 설치만으로 보호를 주장하지 않는다.

다음 구현 권고는 **이동3건 + 공용 새 Controller1개 + Presenter1개/읽기 프로퍼티1개 + 기존 prefab3개 patch**다. 코디네이터가 이 문서와 원본 byte/GUID 보존·공중/탑승 신호 설계를 정적 검수한 뒤 같은 작업자에게 구현을 지시하면 된다. 문서만으로 테스트·실네트워크·시각·Player Build 검증 권한을 확대하지 않는다.

## 부록 A. 원본 선기록 inventory

아래 SHA-256은 조회 시작 전에 기록한 실제 파일 전체 값이다. meta 행도 포함하여 사용자 원본 보존을 검수할 수 있게 한다.

| ?? | bytes | GUID | SHA-256 |
|---|---:|---|---|
| `Assets/_Game/Cha_Cat.fbx` | 585216 | `8fbd4fb5ac997ef409812768480f0b75` | `79e23a998ec5c99cf83cedb1f70ee65732720aa5d1ad84211df1154d3af877a2` |
| `Assets/_Game/Cha_Cat.fbx.meta` | 2891 | `8fbd4fb5ac997ef409812768480f0b75` | `159c48885facfd7a7046154ac202785f253c6068b6d2e90ba0410649944f4854` |
| `Assets/_Game/Cha_Dog.fbx` | 573024 | `a3de5f4406dcbd64e8760ffd54524c47` | `3d84d65fc3899cd8cacf70c8a4a703faad899c5a63f8a61e686bdaf28655b691` |
| `Assets/_Game/Cha_Dog.fbx.meta` | 2891 | `a3de5f4406dcbd64e8760ffd54524c47` | `1289cbec354e19d7ef7d6243cba7b23c9277a5cd0616a3e25a4f5df34c92c549` |
| `Assets/_Game/Cha_Hamster.fbx` | 164720 | `5a34b5a667a7e484eb11271b52d5d951` | `022dfea3673e0e35e6147c90cfc55033b1ef9b3582a9873dff6c13b748b4e782` |
| `Assets/_Game/Cha_Hamster.fbx.meta` | 2891 | `5a34b5a667a7e484eb11271b52d5d951` | `766a6c36db89dd4d8150b157415d06a54a7e2b3165754a27bd810267c3b4fb37` |
| `Assets/Asset/Game/DesignSource/Character/Anim.meta` | 172 | `41e51565ffcc60d4f9ce458243a5b625` | `de9b8d7613e2670fa9ba2b9ea6cf3d238e53bfd60f73d4f3edbb77193a3d6a70` |
| `Assets/Asset/Game/DesignSource/Character/Anim/Walking.anim` | 623158 | `f1ae10d8f26f9ba49bebbbd5829bb863` | `0a5f5947e1b38abd434ab3dc2c8c13bb0d2ea015b6db433a4da476c11cfc3ac6` |
| `Assets/Asset/Game/DesignSource/Character/Anim/Walking.anim.meta` | 188 | `f1ae10d8f26f9ba49bebbbd5829bb863` | `fde5f409fd2a4b304d841895b3f7d056d10d249d4a1e5d270df9763e3a46544c` |
| `Assets/Asset/Game/DesignSource/Character/Anim/Walking.controller` | 2027 | `35560c5629347da47a48f0d104a06594` | `895b1da849b3a49fca52fd506ecb62e5abb822aaaba6fc837f762e5eb0a3fa77` |
| `Assets/Asset/Game/DesignSource/Character/Anim/Walking.controller.meta` | 188 | `35560c5629347da47a48f0d104a06594` | `54975c403fdfb2e4eb02b377aa9586149aa6b6c6af5233926254a201428a0bb1` |
| `Assets/Asset/Game/DesignSource/Character/Material.meta` | 177 | `c0fd34f4be0f72b40ac18f0f1645d0c1` | `772eb26afc4168ee3faaa8a09b25db5c0fae67d4dc9de379febd6579090dd3bf` |
| `Assets/Asset/Game/DesignSource/Character/Material/Cha_Cat_M.mat` | 3796 | `878d08dbc6bb570419cce5a0e3621abc` | `660754cf30c0f6c92f1936a44b987c9a7639450c851c83f91b6b2ab41932bb4f` |
| `Assets/Asset/Game/DesignSource/Character/Material/Cha_Cat_M.mat.meta` | 188 | `878d08dbc6bb570419cce5a0e3621abc` | `85897fb29b8555f3ef8cde0d3738e44545a6c2a458d4d16e4f63f03e01e39754` |
| `Assets/Asset/Game/DesignSource/Character/Material/Cha_Dog_M.mat` | 3796 | `87770cfadf7172d44abd58c1fc90306f` | `acd1c1114be8c50efd4f2278d0c45b2c977f4ca0a53aa05d099d65dc7d89875a` |
| `Assets/Asset/Game/DesignSource/Character/Material/Cha_Dog_M.mat.meta` | 188 | `87770cfadf7172d44abd58c1fc90306f` | `10d34f9f3cfd4a6c017693906dd5e5f3d10005dce425a06db71b1b1bb3719b3b` |
| `Assets/Asset/Game/DesignSource/Character/Material/Cha_Hamster_M.mat` | 3800 | `ad08a00608e07584a943c4a3ae97991c` | `6eb59f6f26af2f7421cc8e4af3f6c92b7c2b4702f788f0b8bdc46062330382b8` |
| `Assets/Asset/Game/DesignSource/Character/Material/Cha_Hamster_M.mat.meta` | 188 | `ad08a00608e07584a943c4a3ae97991c` | `43a787be222f6b02dae913604e43dbb23fa4239b0be96ee595ac3d3789bffd84` |
| `Assets/Asset/Game/DesignSource/Character/Material/Cha_M.mat` | 3925 | `c514e254c3584874991579a53826b38a` | `537f8d787c98ac932aa12eb07a9013e26d67486b95b9ab2c2f510e604db8559e` |
| `Assets/Asset/Game/DesignSource/Character/Material/Cha_M.mat.meta` | 193 | `c514e254c3584874991579a53826b38a` | `b9c9fe157f8009141354b9b3c4270f61402d8b417d3c9dcce3d438aea748d27f` |
| `Assets/Asset/Game/DesignSource/Character/Mesh.meta` | 177 | `5177576f32abdb74ba879e3d29ff5a54` | `06ba5f1d0b207aee003b9ccfad3764f2cc4ff5cd297f517950f445458b7e9c8e` |
| `Assets/Asset/Game/DesignSource/Character/Mesh/Cha_Cat.fbx` | 585216 | `0513782f90a7bc846ac954babe76c055` | `79e23a998ec5c99cf83cedb1f70ee65732720aa5d1ad84211df1154d3af877a2` |
| `Assets/Asset/Game/DesignSource/Character/Mesh/Cha_Cat.fbx.meta` | 2961 | `0513782f90a7bc846ac954babe76c055` | `cc7d44e4c366b0f059159ffbbb0c9b32b6912dc9274d5bb4e547dd27fc3b3586` |
| `Assets/Asset/Game/DesignSource/Character/Mesh/Cha_Dog.fbx` | 573024 | `ce35a33ef505504418381b78144a1131` | `3d84d65fc3899cd8cacf70c8a4a703faad899c5a63f8a61e686bdaf28655b691` |
| `Assets/Asset/Game/DesignSource/Character/Mesh/Cha_Dog.fbx.meta` | 2968 | `ce35a33ef505504418381b78144a1131` | `4347f34400135392bba6b13725c0d3534db3cfb97bd0f609af0d7a9d7c3d14b2` |
| `Assets/Asset/Game/DesignSource/Character/Mesh/Cha_Hamster.fbx` | 164720 | `83f9a3652cc2d2b49b0fce09288cc6fb` | `022dfea3673e0e35e6147c90cfc55033b1ef9b3582a9873dff6c13b748b4e782` |
| `Assets/Asset/Game/DesignSource/Character/Mesh/Cha_Hamster.fbx.meta` | 2961 | `83f9a3652cc2d2b49b0fce09288cc6fb` | `998998cd296f9365e1592dfc764a95c3af6d83f3bd8e2a0f412bb07fd3bd2435` |
| `Assets/Asset/Game/DesignSource/Character/Texture.meta` | 177 | `3f191cc7e68e4eb45874ee32e7a85eb2` | `3e532bbf83ce8334d325cf96b14cbff13f459e61d3f670d7d1fa3b6cd4a9d1c7` |
| `Assets/Asset/Game/DesignSource/Character/Texture/Cha_D.png` | 52650 | `5aac2202df2c9de4e98a7524d0840007` | `215b8f65be4a8facb0d486ad33b6d8a303e5a45950a86e033091fa2cc1412dd5` |
| `Assets/Asset/Game/DesignSource/Character/Texture/Cha_D.png.meta` | 2762 | `5aac2202df2c9de4e98a7524d0840007` | `6f3dccd648a20c313856dc738e31b996f844b9d7d0e77b48b79443151f9ac2c2` |
| `Assets/Asset/Game/DesignSource/Character/Texture/D_Cat.png` | 43157 | `65329f44ec1955741900433d92a401ee` | `64a49f90661a7ec5813cd51e87d97685f4491c14a7d0422cf881e9bc8de7349a` |
| `Assets/Asset/Game/DesignSource/Character/Texture/D_Cat.png.meta` | 2652 | `65329f44ec1955741900433d92a401ee` | `7bf34709defe2bfc2e7e4eb12fad763fe8da70c20ed4bef978a5649c4ebcb912` |
| `Assets/Asset/Game/DesignSource/Character/Texture/D_Dog.png` | 51631 | `66f2258460dd8de41b0a5b408a91f631` | `7a66a79ab4205ac4b13e58ed5e9ff87b3319853f4db5b67adfc4637242a1e66e` |
| `Assets/Asset/Game/DesignSource/Character/Texture/D_Dog.png.meta` | 2652 | `66f2258460dd8de41b0a5b408a91f631` | `8b5b089fe84a7fe17e6f164914b40faacc7a054c087f0a86bcdcba6f8677114c` |
| `Assets/Asset/Game/DesignSource/Character/Texture/D_Ham.png` | 82177 | `df2432f83a7798946b66724369b24214` | `6a89376e0a2510d2f21f11bdb28c9e998d7a98fa6f21270ffee4fffb47c98cd6` |
| `Assets/Asset/Game/DesignSource/Character/Texture/D_Ham.png.meta` | 2652 | `df2432f83a7798946b66724369b24214` | `87fdad59d3fbfad7b8c9622102c43634a89587c8bc9ae2e7e7259e05d88f4e0b` |
| `Assets/Asset/Game/DesignSource/Scenes/Anim_Test.unity` | 19363 | `2db0cbe36a9d30f46bede339211d957c` | `9cad0c011c04f3a44d2589264dc5600a30085614a4a20c62bafd036789b488c0` |
| `Assets/Asset/Game/DesignSource/Scenes/Anim_Test.unity.meta` | 155 | `2db0cbe36a9d30f46bede339211d957c` | `b9e4bd0b82c16927f2db4cc57705d06b4574cc0921b08349cd4ee4481bcbbe71` |

## 부록 B. 전체 Assets의 실클립 목록

`__preview__` 제외 195개. 파일 경로와 subclip 이름을 함께 식별자로 사용한다. 길이/curve 수는 AnimationUtility 조회 결과이고 목록에 있다는 사실만으로 새 Semari 상태에 채택하지 않는다.

| Asset ?? | ?? clip ?? | ? | Human | loopTime | curves |
|---|---|---:|---|---|---:|
| `Assets/Asset/Game/DesignSource/Character/Anim/Walking.anim` | `Walking` | 1.033333 | true | true | 145 |
| `Assets/Asset/Game/DesignSource/Character/Mesh/Cha_Cat.fbx` | `Take 001` | 3.333333 | true | false | 137 |
| `Assets/Asset/Game/DesignSource/Character/Mesh/Cha_Hamster.fbx` | `Take 001` | 3.333333 | true | false | 132 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@ATK1.fbx` | `ATK1` | 0.458334 | true | true | 329 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@ATK2.fbx` | `ATK2` | 0.791667 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@ATK3.fbx` | `ATK3` | 1.000000 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Alert.fbx` | `Alert` | 0.958333 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Angry.fbx` | `Angry` | 0.958333 | true | true | 356 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Block.fbx` | `Block` | 0.791667 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Bow.fbx` | `Bow` | 1.208333 | true | true | 356 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Cute1.fbx` | `Cute1` | 0.916667 | true | true | 356 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Damage.fbx` | `Damage` | 0.791667 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Dash.fbx` | `Dash` | 1.000000 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@DieA.fbx` | `DieA` | 2.041667 | true | false | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@DieB.fbx` | `DieB` | 1.208333 | true | false | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@DieC.fbx` | `DieC` | 2.041667 | true | false | 329 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@DigA.fbx` | `DigA` | 1.416667 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@DigB.fbx` | `DigB` | 1.416667 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Hi.fbx` | `Hi` | 0.958334 | true | true | 356 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Idle02.fbx` | `Idle02` | 0.958333 | true | true | 356 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Idle03.fbx` | `Idle03` | 0.958333 | true | true | 356 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Idle05.fbx` | `Idle05` | 0.958333 | true | true | 356 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@IdleA.fbx` | `IdleA` | 2.875000 | true | true | 329 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@IdleB.fbx` | `IdleB` | 1.250000 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@IdleC.fbx` | `IdleC` | 4.541668 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Jump.fbx` | `Jump` | 1.208334 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Make_A.fbx` | `Make_A` | 1.208334 | true | true | 356 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Make_B.fbx` | `Make_B` | 1.208334 | true | true | 356 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Move.fbx` | `Move` | 0.791667 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Move_L.fbx` | `Move_L` | 0.791666 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Move_R.fbx` | `Move_R` | 0.791668 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@No.fbx` | `No` | 0.958333 | true | true | 356 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@NormalATK.fbx` | `NormalATK` | 0.791667 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Quadruped_Chiling.fbx` | `Quadruped_Chiling` | 0.958333 | true | true | 387 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Quadruped_Eating.fbx` | `Quadruped_Eating` | 0.958333 | true | true | 387 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Quadruped_Idle.fbx` | `Quadruped_Idle` | 0.958333 | true | true | 387 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Quadruped_Run.fbx` | `Quadruped_Run` | 0.458333 | true | true | 387 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Quadruped_Walk.fbx` | `Quadruped_Walk` | 0.833333 | true | true | 387 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Run.fbx` | `Run` | 0.500000 | true | true | 329 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Run_L.fbx` | `Run_L` | 0.500001 | true | true | 329 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Run_R.fbx` | `Run_R` | 0.541667 | true | true | 329 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Shoot.fbx` | `Shoot` | 0.625000 | true | true | 329 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Sit.fbx` | `Sit` | 0.666668 | true | false | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Sleep.fbx` | `Sleep` | 2.041667 | true | false | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Swiming.fbx` | `Swiming` | 0.583333 | true | true | 387 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Swoon.fbx` | `Swoon` | 1.208334 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Tired.fbx` | `Tired` | 1.000000 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Victory.fbx` | `Victory` | 0.791666 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Walk.fbx` | `Walk` | 1.000000 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Walk_L.fbx` | `Walk_L` | 1.000000 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Walk_R.fbx` | `Walk_R` | 1.000000 | true | true | 353 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Worship.fbx` | `Worship` | 2.458334 | true | true | 356 |
| `Assets/Suriyun/Animations/Pspsps Animations/Character Animations/Anim_Chibi@Yes.fbx` | `Yes` | 1.250000 | true | true | 356 |
| `Assets/Suriyun/Pspsps/FBX/Accessory/Whirligig_A.fbx` | `Whirligig_Animation` | 0.541667 | false | true | 10 |
| `Assets/Suriyun/Pspsps/FBX/Environment/Butterfly_A.fbx` | `Butterfly_Animation` | 6.291667 | false | true | 30 |
| `Assets/Suriyun/Pspsps/FBX/Environment/Flower_A.fbx` | `Flower_Animation` | 2.041667 | false | true | 10 |
| `Assets/Suriyun/Pspsps/FBX/Environment/Grass_A.fbx` | `Grass_Animation` | 2.041667 | false | true | 10 |
| `Assets/Suriyun/Pspsps/FBX/Environment/Tree_A.fbx` | `Tree_Animation` | 2.041667 | false | true | 10 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchBackward.anim` | `CrouchBackward` | 2.000000 | true | true | 125 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchBackward_Cat.anim` | `CrouchBackward_Cat` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchBackward_Dog.anim` | `CrouchBackward_Dog` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchBackward_Monkey.anim` | `CrouchBackward_Monkey` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchIdle.anim` | `CrouchIdle` | 2.933333 | true | true | 139 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchIdle_Cat.anim` | `CrouchIdle_Cat` | 2.933333 | true | true | 124 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchIdle_Dog.anim` | `CrouchIdle_Dog` | 2.933333 | true | true | 124 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchLeft.anim` | `CrouchLeft` | 2.000000 | true | true | 125 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchLeft_Cat.anim` | `CrouchLeft_Cat` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchLeft_Dog.anim` | `CrouchLeft_Dog` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchLeft_Monkey.anim` | `CrouchLeft_Monkey` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchRight.anim` | `CrouchRight` | 2.000000 | true | true | 125 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchRight_Cat.anim` | `CrouchRight_Cat` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchRight_Dog.anim` | `CrouchRight_Dog` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchRight_Monkey.anim` | `CrouchRight_Monkey` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchWalk.anim` | `CrouchWalk` | 2.000000 | true | true | 125 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchWalk_Cat.anim` | `CrouchWalk_Cat` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchWalk_Dog.anim` | `CrouchWalk_Dog` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/CrouchWalk_Monkey.anim` | `CrouchWalk_Monkey` | 2.000000 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Falling.anim` | `Falling` | 2.500000 | true | true | 145 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Idle.anim` | `Idle` | 2.500000 | true | true | 145 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/JumpStart.anim` | `JumpStart` | 0.240000 | true | false | 151 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Kick.anim` | `Kick` | 1.033333 | true | false | 130 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Land.anim` | `Land` | 0.240000 | true | false | 150 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/PickUp.anim` | `PickUp` | 2.366667 | true | false | 130 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/ProneCrawl.anim` | `ProneCrawl` | 1.200000 | true | true | 102 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/ProneCrawl_Monkey.anim` | `ProneCrawl_Monkey` | 1.200000 | true | true | 102 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/ProneIdle.anim` | `ProneIdle` | 1.600000 | true | true | 102 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/SitIdle.anim` | `SitIdle` | 1.666667 | true | true | 70 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/SitIdle_Cat.anim` | `SitIdle_Cat` | 1.666667 | true | true | 70 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/SitIdle_Dog.anim` | `SitIdle_Dog` | 1.666667 | true | true | 70 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/SitIdle_Monkey.anim` | `SitIdle_Monkey` | 1.666667 | true | true | 70 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/SitMove.anim` | `SitMove` | 1.100000 | true | true | 70 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/SitMove_Cat.anim` | `SitMove_Cat` | 1.100000 | true | true | 70 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/SitMove_Dog.anim` | `SitMove_Dog` | 1.100000 | true | true | 70 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/SitMove_Monkey.anim` | `SitMove_Monkey` | 1.100000 | true | true | 70 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Sprint.anim` | `Sprint` | 0.666667 | true | true | 141 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Sprint_Monkey.anim` | `Sprint_Monkey` | 0.666667 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/StrongKick.anim` | `StrongKick` | 1.733333 | true | false | 130 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/ThrowCard.anim` | `ThrowCard` | 0.420000 | true | false | 24 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/ThrowCardProne.anim` | `ThrowCardProne` | 0.420000 | true | false | 30 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Walk.anim` | `Walk` | 0.933333 | true | true | 125 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkBackward.anim` | `WalkBackward` | 0.933333 | true | true | 125 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkBackward_Cat.anim` | `WalkBackward_Cat` | 0.933333 | true | true | 169 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkBackward_Dog.anim` | `WalkBackward_Dog` | 0.933333 | true | true | 169 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkBackward_Monkey.anim` | `WalkBackward_Monkey` | 0.933333 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkLeft.anim` | `WalkLeft` | 0.933333 | true | true | 125 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkLeft_Cat.anim` | `WalkLeft_Cat` | 0.933333 | true | true | 169 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkLeft_Dog.anim` | `WalkLeft_Dog` | 0.933333 | true | true | 169 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkLeft_Monkey.anim` | `WalkLeft_Monkey` | 0.933333 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkRight.anim` | `WalkRight` | 0.933333 | true | true | 125 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkRight_Cat.anim` | `WalkRight_Cat` | 0.933333 | true | true | 169 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkRight_Dog.anim` | `WalkRight_Dog` | 0.933333 | true | true | 169 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/WalkRight_Monkey.anim` | `WalkRight_Monkey` | 0.933333 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Walk_Monkey.anim` | `Walk_Monkey` | 0.933333 | true | true | 165 |
| `Assets/_Game/Art_2D/Animations/Player/Models/Pick Up Item.fbx` | `mixamo.com` | 1.200000 | false | false | 340 |
| `Assets/_Game/Art_2D/Animations/Player/Models/Picking Up.fbx` | `mixamo.com` | 9.500001 | false | false | 340 |
| `Assets/_Game/Art_2D/Animations/Player/Models/X Bot@Chapaeu De Couro.fbx` | `Chapaeu De Couro` | 3.433333 | true | false | 130 |
| `Assets/_Game/Art_2D/Animations/Player/Models/X Bot@Kicking.fbx` | `Kicking` | 1.033333 | true | false | 130 |
| `Assets/_Game/Art_2D/Animations/Player/Models/X Bot@Meia Lua De Compasso.fbx` | `Meia Lua De Compasso` | 1.733333 | true | false | 130 |
| `Assets/_Game/Art_2D/Animations/Player/Models/X Bot@Picking Up.fbx` | `Picking Up` | 2.366667 | true | false | 130 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Crawling.fbx` | `Crawling_Cat` | 1.200000 | true | true | 152 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Fast Run.fbx` | `FastRun_Cat` | 0.600000 | true | true | 145 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Idle.fbx` | `Idle_Cat` | 1.933333 | true | true | 146 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Jumping.fbx` | `Falling_Cat` | 0.466667 | true | false | 151 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Jumping.fbx` | `JumpStart_Cat` | 0.400000 | true | false | 151 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Jumping.fbx` | `Jumping_Cat` | 1.900000 | true | false | 151 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Jumping.fbx` | `Land_Cat` | 0.733333 | true | false | 151 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Kick.fbx` | `Kick_Cat` | 1.333333 | true | false | 150 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Punch.fbx` | `Punch_Cat` | 1.400000 | true | false | 146 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Running Jump.fbx` | `RunningJumpStart_Cat` | 0.333333 | true | false | 146 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Running Jump.fbx` | `RunningJump_Cat` | 0.766667 | true | false | 146 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Running.fbx` | `Running_Cat` | 0.533333 | true | true | 148 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Throw.fbx` | `Throw_Cat` | 0.666667 | true | false | 146 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Walking.fbx` | `Walking_Cat` | 1.033333 | true | true | 145 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Crawling.fbx` | `Crawling_Dog` | 1.200000 | true | true | 152 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Fast Run.fbx` | `FastRun_Dog` | 0.600000 | true | true | 145 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Idle.fbx` | `Idle_Dog` | 1.933333 | true | true | 146 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Jumping.fbx` | `Falling_Dog` | 0.466667 | true | false | 151 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Jumping.fbx` | `JumpStart_Dog` | 0.400000 | true | false | 151 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Jumping.fbx` | `Jumping_Dog` | 1.900000 | true | false | 151 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Jumping.fbx` | `Land_Dog` | 0.733333 | true | false | 151 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Kick.fbx` | `Kick_Dog` | 1.333333 | true | false | 150 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Punch.fbx` | `Punch_Dog` | 1.400000 | true | false | 146 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Running Jump.fbx` | `RunningJumpStart_Dog` | 0.333333 | true | false | 146 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Running Jump.fbx` | `RunningJump_Dog` | 0.766667 | true | false | 146 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Running.fbx` | `Running_Dog` | 0.533333 | true | true | 148 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Throw.fbx` | `Throw_Dog` | 0.666667 | true | false | 146 |
| `Assets/_Game/Art_2D/Animations/Player/Sources/Dog/Cha_Dog@Walking.fbx` | `Walking_Dog` | 1.033333 | true | true | 145 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|A_TPose` | 2.500000 | true | false | 141 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Crouch_Fwd_Loop` | 2.000000 | true | true | 141 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Crouch_Idle_Loop` | 2.933333 | true | true | 139 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Dance_Loop` | 1.000000 | true | false | 143 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Death01` | 2.400000 | true | false | 152 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Driving_Loop` | 1.666667 | true | false | 138 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Fixing_Kneeling` | 5.200000 | true | false | 152 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Hit_Chest` | 0.333333 | true | false | 145 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Hit_Head` | 0.433333 | true | false | 145 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Idle_Loop` | 2.500000 | true | true | 145 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Idle_Talking_Loop` | 2.933333 | true | true | 144 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Idle_Torch_Loop` | 1.266667 | true | true | 146 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Interact` | 2.000000 | true | false | 146 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Jog_Fwd_Loop` | 0.933333 | true | false | 141 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Jump_Land` | 1.266667 | true | false | 150 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Jump_Loop` | 2.500000 | true | true | 145 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Jump_Start` | 1.333333 | true | false | 151 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|PickUp_Table` | 0.833333 | true | false | 148 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Pistol_Aim_Down` | 0.166667 | true | false | 146 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Pistol_Aim_Neutral` | 0.166667 | true | false | 146 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Pistol_Aim_Up` | 0.166667 | true | false | 148 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Pistol_Idle_Loop` | 1.666667 | true | true | 147 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Pistol_Reload` | 1.666667 | true | false | 146 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Pistol_Shoot` | 0.633333 | true | false | 147 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Punch_Cross` | 1.000000 | true | false | 146 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Punch_Jab` | 0.866667 | true | false | 147 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Push_Loop` | 2.666667 | true | false | 145 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Roll` | 1.466667 | true | false | 149 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Roll_RM` | 1.466667 | true | false | 149 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Sitting_Enter` | 1.300000 | true | false | 146 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Sitting_Exit` | 1.033333 | true | false | 147 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Sitting_Idle_Loop` | 1.666667 | true | true | 141 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Sitting_Talking_Loop` | 2.933333 | true | false | 142 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Spell_Simple_Enter` | 0.533333 | true | false | 147 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Spell_Simple_Exit` | 0.433333 | true | false | 147 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Spell_Simple_Idle_Loop` | 2.100000 | true | true | 148 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Spell_Simple_Shoot` | 0.500000 | true | false | 148 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Sprint_Loop` | 0.666667 | true | false | 141 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Swim_Fwd_Loop` | 1.333333 | true | false | 145 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Swim_Idle_Loop` | 3.333333 | true | true | 141 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Sword_Attack` | 1.533333 | true | false | 148 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Sword_Attack_RM` | 1.533333 | true | false | 148 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Sword_Idle` | 1.666667 | true | true | 142 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Walk_Formal_Loop` | 1.333333 | true | true | 143 |
| `Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx` | `Armature\|Walk_Loop` | 1.333333 | true | true | 143 |
| `Assets/_Game/Cha_Cat.fbx` | `Take 001` | 3.333333 | false | false | 280 |
| `Assets/_Game/Cha_Dog.fbx` | `Take 001` | 3.333333 | false | false | 270 |
| `Assets/_Game/Cha_Hamster.fbx` | `Take 001` | 3.333333 | false | false | 20 |
