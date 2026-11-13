# Semari 팀플 자료 ↔ 저장소 대조와 사양 정렬 계획

- 작성일: 2026-11-13 · 작성: 계획자(읽기 전용) · 기준 HEAD: `a377a816` (`dev`, normal checkout `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`)
- 사용자 요청(원문): "/Users/woodenshield/Downloads/팀플 안에있는 리소스파일 및 계획서들 다 보고 구현 및 시스템 사양에 맞출 계획 수립 이미 되어있는거도있음 / 또한 햄스터 캐릭터 전용 애니메이션도 있어서 그거도 적용해주셈 / 그냥 애니메이션 패키지의 경우 공통으로 적용되는 애니메이션"
- 사양 권위: 인게임 규칙은 `Semari-인게임-사양서.pdf` v0.1. 2026-10-30 이전 사양은 파기.
- 프로필: `.agents/config/project-profile.conf`는 `confirmation_status=pending`, `architecture=layered_clean`. 기술 Profiles는 참고만 한다. 루트 `CLAUDE.md`의 MVVM·VContainer·UniTask·DOTween·XML 헤더·한글 리전·순수 로직 분리 + EditMode 테스트 관행은 사용자 확정 규칙으로 따른다.
- **상태: 계획 문서.** 이 문서 외에 코드·에셋·씬·설정·Downloads 원본을 수정하지 않았다. 임시 추출(zip·unitypackage)은 세션 scratchpad에서만 했다.
- **검증: 전부 `not_run`.** Unity 기동·컴파일·테스트·빌드·린트를 실행하지 않았다. 아래 판정은 파일을 읽고 해시를 비교한 정적 사실이다. "unknown"은 근거가 없어 추측하지 않은 항목이다.

경로 약어: `Src/` = `Assets/Asset/Game/DesignSource/Character/`, `Art/` = `Assets/_Game/Art/Characters/`, `Level/` = `Assets/_Game/Scripts/Adapters/Level/`, `Domain/` = `Assets/_Game/Scripts/Core/Domain/`, `Prefabs/` = `Assets/_Game/Prefabs/Animals/`, `Tests/` = `Assets/_Game/Tests/EditMode/`, `Builder` = `AgentScripts/BuildSemariLevel01Scene.cs`, `Patch` = `AgentScripts/PatchSemariCharacterResources.cs`.

## 0. 요약

| 자료 | 판정 | 한 줄 근거 |
|---|---|---|
| `Anim_Cha_Pack_1105.unitypackage` (모델 3·텍스처 3·재질 3·Walking anim/controller·Anim_Test 씬) | **반영 완료** | 12개 자산 전부 저장소 `Src/`·`DesignSource/Scenes/`에 SHA-256 동일. 공통 `Walking.anim`은 이미 세 동물 공용 `Semari_Animal.controller`의 Walk 상태에 연결됨 |
| `Cha_Hamster/Cat/Dog.fbx` | **반영 완료** | 패키지 안의 것과 바이트 동일. `Src/Mesh/*.fbx`(Humanoid, 자기 Avatar)와 `Src/Mesh/UnassignedImports/*.fbx`(Generic 사본)로 두 번 존재 |
| `hamster_animation/` 9종 (= `hamster_animation.zip` 내용과 9개 모두 해시 동일) | **미반영** | 저장소에 `Cha_Hamster@*.fbx`가 하나도 없음. 고양이·강아지 동일 세트는 2026-11-01에 `Art_2D/Animations/Player/Sources/{Cat,Dog}/`에 들어왔으나 Semari 프리팹은 쓰지 않음 |
| `Semari-인게임-사양서.pdf` v0.1 | **대부분 반영** | `2026-11-11-semari-ingame-spec-gap.md` 단계 1~7, `2026-11-11-semari-playable-character.md` 단계 1~4 구현 기록 있음. 잔여: 02~07번 실제 레벨, 1인칭 좌하단 실제 캐릭터, pitch 동기화, 한 PC 3창 시험, 실플레이테스트 |
| `Semari_UI_261105.pdf` | **기능 반영(임시 아트)** | 20개 요구가 임시 색상 Image·한글 TMP로 T1~T5 파일 수준 구현. 원본 스프라이트·사용권 `unknown` |
| `Semari-3D-오브젝트-및-맵-리소스.pdf` | **부분** | 캐릭터 3종 반영. 바닥·벽·문 메시는 `DesignSource/Mesh/`에 있으나 `Level01.unity`는 프리미티브 블록아웃. 열쇠 메시·잠금부·조명 기준 없음 |
| `Semari_261029.pdf` 기획서 | **반영/대체** | 저장소 `docs/references/semari/Semari_261029.pdf`와 동일 해시. 설계 요지는 코드에 반영. "패스워드로 클리어 스테이지 건너뛰기"는 11-05 UI의 로컬 별 표시로 대체됨(코드 근거 없음) |

새로 계획이 필요한 것은 **햄스터 전용 애니메이션 적용(핵심)**, 새 PDF 3종의 참조 보관, 선택 항목으로 Level01 아트 메시 드레싱과 고양이·강아지 전용 세트 확장이다. 이미 끝난 것은 다시 계획하지 않는다.

## 1. 읽은 자료와 해시

Downloads 원본은 수정하지 않았다. `shasum -a 256` 앞 16자리.

| 파일 | SHA-256(16) | 저장소 대응 | 동일 여부 |
|---|---|---|---|
| `Cha_Cat.fbx` | `79e23a998ec5c99c` | `Src/Mesh/Cha_Cat.fbx`, `Src/Mesh/UnassignedImports/Cha_Cat.fbx` | 동일 |
| `Cha_Dog.fbx` | `3d84d65fc3899cd8` | `Src/Mesh/Cha_Dog.fbx`, `…/UnassignedImports/Cha_Dog.fbx` | 동일 |
| `Cha_Hamster.fbx` | `022dfea3673e0e35` | `Src/Mesh/Cha_Hamster.fbx`, `…/UnassignedImports/Cha_Hamster.fbx` | 동일 |
| `Anim_Cha_Pack_1105.unitypackage` → `Anim/Walking.anim` | `0a5f5947e1b38abd` | `Src/Anim/Walking.anim` | 동일 |
| → `Anim/Walking.controller` | `895b1da849b3a49f` | `Src/Anim/Walking.controller` | 동일 |
| → `Material/Cha_{Cat,Dog,Hamster}_M.mat` | `660754cf…`/`acd1c111…`/`6eb59f6f…` | `Src/Material/` | 동일 |
| → `Texture/D_{Cat,Dog,Ham}.png` | `64a49f90…`/`7a66a79a…`/`6a89376e…` | `Src/Texture/` | 동일 |
| → `Scenes/Anim_Test.unity` | `9cad0c011c04f3a4` | `DesignSource/Scenes/Anim_Test.unity` | 동일 |
| `hamster_animation/Cha_Hamster@Idle.fbx` | `a569eaf71b734ef0` | 없음 | — |
| `…@Walking.fbx` | `16f553ca17b74ab6` | 없음 | — |
| `…@Running.fbx` | `d19d2efa43228039` | 없음 | — |
| `…@Jumping.fbx` | `add4c10a197d35ef` | 없음 | — |
| `…@Running Jump.fbx` | `316d30b2b186b2d1` | 없음 | — |
| `…@Crawling.fbx` | `b70bb80dac860ef1` | 없음 | — |
| `…@Punching.fbx` | `26635004944ab86e` | 없음 | — |
| `…@Kick.fbx` | `614ed5bc93a59b46` | 없음 | — |
| `…@Throw.fbx` | `8a3baa045f920899` | 없음 | — |
| `hamster_animation.zip` | 9개 fbx 해시가 폴더와 전부 동일(`__MACOSX` 부속 파일만 추가) | — | 폴더와 같은 내용 |
| `Semari_261029.pdf` (11쪽) | `26329749adc4430a` | `docs/references/semari/Semari_261029.pdf` | 동일 |
| `Semari-인게임-사양서.pdf` (8쪽) | 저장소 사본 없음 | — | `docs/references/semari/`에 미보관 |
| `Semari_UI_261105.pdf` (5쪽) | 저장소 사본 없음 | — | 미보관 |
| `Semari-3D-오브젝트-및-맵-리소스.pdf` (7쪽) | 저장소 사본 없음 | — | 미보관 |

저장소 쪽 추가 자산(패키지에 없음): `Src/Material/Cha_M.mat`, `Src/Texture/Cha_D.png`, `Src/Mesh/UnassignedImports/*`(Generic 사본 3개, 2026-11-08 정리 이동). 모두 그대로 둔다.

## 2. 자료별 대조표

### 2.1 Anim_Cha_Pack_1105 — 반영 완료

| 항목 | 현재 상태 | 근거 |
|---|---|---|
| 모델 3종 import | Humanoid(`animationType: 3`), Avatar `CreateFromThisModel`(`avatarSetup: 1`), 자동 본 매핑(`human: []`) | `Src/Mesh/Cha_Hamster.fbx.meta:87,103,105` (Cat·Dog 동일) |
| 재질·텍스처 | 모델 externalObjects가 `Cha_*_M.mat`로 remap, URP Lit | `Src/Mesh/Cha_Hamster.fbx.meta:10-11`; `docs/implementation/semari-character-resources-2026-11-08-plan.md` 3.3절 |
| `Walking.anim` | 세 동물 공용 Controller의 `Walk` 상태 Motion | `Art/Controllers/Semari_Animal.controller:101,117` (guid `f1ae10d8…`) |
| `Walking.controller` | 파라미터 없는 단일 상태(`mixamo_com`) 테스트용. 런타임 미사용 | `Src/Anim/Walking.controller:10,23,37`; 참조는 `Anim_Test.unity`만 |
| `Anim_Test.unity` | 어떤 씬·빌드 설정도 참조하지 않음. 보존 | guid 역참조 0건; `ProjectSettings/EditorBuildSettings.asset`은 Bootstrap·Lobby·Level01·LevelEntry만 |
| 프리팹 연결 | `Prefabs/Semari_{Dog,Cat,Hamster}.prefab`의 `*Visual/Model`이 정본 FBX 인스턴스. Animator = 자기 Avatar + 공용 Controller, root motion off | `Prefabs/Semari_Hamster.prefab:119,311-327`; `Patch:374-416` |
| 적용 커밋 | `2cf676d7` (2026-11-08) | `git log -- Assets/Asset/Game/DesignSource/Character` |

사용자 규칙 "패키지 애니메이션은 모든 캐릭터 공통"은 이미 충족된 상태다. 추가 작업 없음.

### 2.2 Cha_*.fbx — 반영 완료

패키지와 동일 파일이며 2.1과 같은 근거. `UnassignedImports/` 사본은 Generic(`animationType: 2`, `avatarSetup: 0`)이고 소비자 0개(`Patch`의 `DuplicateConsumers` 계약). 건드리지 않는다.

### 2.3 hamster_animation 9종 — 미반영 (이번 계획의 핵심)

**저장소 현황**

| 항목 | 상태 | 근거 |
|---|---|---|
| 햄스터 전용 클립 파일 | 없음 | `find Assets -name 'Cha_Hamster@*'` 0건 |
| 고양이·강아지 동일 세트 | 있음, 각 10종(`Idle/Walking/Running/Fast Run/Jumping/Running Jump/Crawling/Punch/Kick/Throw`). Humanoid, Avatar `CopyFromOther`, 클립 이름 `<동작>_Cat` | `Art_2D/Animations/Player/Sources/Cat/Cha_Cat@Idle.fbx.meta:35,46,493,495,497`; 커밋 `55144edf` 2026-11-01 |
| 그 세트의 소비자 | 레거시 `Player_Cat.overrideController` → `Prefabs/Players/Player_Cat.prefab`만. Semari 세 프리팹·Level01은 참조 0 | guid 역참조 |
| Semari 공용 Controller | 상태 6개 `Idle·Walk·JumpStart·Falling·Land·RidingIdle`, 파라미터 4개 `Speed(F)·VerticalSpeed(F)·Grounded(B, 기본 true)·IsRiding(B)` | `Semari_Animal.controller:41,101,161,386,602,723,341-364` |
| 상태별 현재 클립 | Idle·RidingIdle = `Art_2D/…/Clips/Tuned/Idle.anim`, Walk = `Src/Anim/Walking.anim`, JumpStart/Falling/Land = `Tuned/JumpStart·Falling·Land.anim` | guid `2dad5f71…`/`f1ae10d8…`/`59f86a74…`/`65b6b730…`/`4d52dd7a…` |
| 파라미터 공급 | `Level/AnimalAnimationPresenter.cs`가 위치 변화·접지·`AnimalMotor.IsRiding`에서 산출. 상태 이름 해시 `Base Layer.Idle`, `Base Layer.Falling`을 `Play`에 사용 | `AnimalAnimationPresenter.cs:16-21,54-99,131` |
| 네트워크 | 애니메이션 전용 패킷 없음. 호스트·클라이언트가 각자 관측해 표현 | 같은 파일 주석; `docs/architecture/semari-p2p-design.md:213` |
| 생성 도구 | `Patch.EnsureController`가 Editor API로 Controller를 만들고 `Validate`가 `runtimeAnimatorController == 공용 Controller`를 요구 | `Patch:130,237-315,345` |

**리그 호환 실측(FBX 바이너리 문자열, Unity 미기동)**

| 비교 | 결과 |
|---|---|
| `Cha_Hamster.fbx` 본 이름 | `Bip001` 계열 25개: Pelvis·Spine·Spine1·Neck·Head·Tail·L/R Clavicle·UpperArm·Forearm·Hand·Finger0·Thigh·Calf·Foot·Toe0 |
| 9개 애니 FBX 본 이름 vs 모델 | 25개 전부 동일 + Mixamo 래퍼 노드 `Bip001_skin` 1개만 추가. 9개 모두 같은 결과 |
| 저장소에서 이미 쓰이는 고양이 쌍(`Cha_Cat.fbx` vs `Sources/Cat/Cha_Cat@Idle.fbx`) | 똑같은 패턴(모델 34개 + `Bip001_skin`). 즉 햄스터 세트는 고양이 세트와 같은 방식으로 제작·리타게팅된 Mixamo 산출물 |
| 햄스터 vs 고양이 모델 | 햄스터에 `Footsteps`, `*Nub` 5개, `Tail1/Tail2` 없음(25 vs 34). Humanoid 리타게팅은 필수 본만 쓰므로 영향 없음 |
| Mixamo 마커 | 9개 FBX에 `Mixamo, Inc.`, `MotionOnlyScene; Retargeted Clip; Skeleton Bip001_skin` 문자열 존재 |
| 클립 길이·루트 이동·발 미끄러짐 | **unknown** (Editor import 전에는 측정 불가) |

결론: Humanoid Avatar를 `Cha_Hamster.fbx`에서 복사(`CopyFromOther`)하거나 각 FBX에서 자동 생성해도 리타게팅이 성립할 근거가 있다. 고양이 세트가 이미 같은 방식으로 import되어 있으므로 "본 이름 불일치" 위험은 낮다.

### 2.4 Semari-인게임-사양서.pdf v0.1 — 대부분 반영

이미 분석·구현된 문서를 반복하지 않는다. 상세 대조는 `docs/superpowers/plans/2026-11-11-semari-ingame-spec-gap.md` 1절(52항목), 구현 기록은 같은 문서 6절과 `2026-11-11-semari-playable-character.md` 6절.

| PDF 쪽 | 항목 | 현재 | 근거 |
|---|---|---|---|
| 2 | 캡슐 지름·높이 0.80/1.05, 0.49/0.735, 0.23/0.315 | 일치(반지름 0.4/0.245/0.115) | `Assets/_Game/Data/Animals/*Profile.asset`, `Prefabs/*.prefab:119-120,209-210` |
| 2 | MU 6.0/3.0/0.8, 밀기 상한 8.0/4.0/1.5 | 일치 | `Domain/AnimalCatalog.cs` |
| 3 | 속도 3.6/4.4/5.4, 가감속, 공중 가속, 턱 높이 | 일치 | `*Profile.asset` (`m_moveSpeed/m_groundAcceleration/m_airAcceleration/m_stepHeight`) |
| 3 | WASD·Space·E·V, 마우스 시야 | 일치 | playable-character 6절 |
| 4 | 점프 최고점 0.52/1.35/0.65, 중력 18, 버퍼 0.12/유예 0.10 | 일치 | `*Profile.asset:m_jumpHeight`; spec-gap 6절 `AnimalMotion` |
| 5·6 | 발판·유리·트램폴린·시소·선풍기 | 코드 있음, **시험 씬(`DeviceTest_Phase5.unity`)에만 배치** | spec-gap 6.1, 6.3 |
| 7 | 탑승(강아지·고양이, 점프 자동 탑승), 볼 수납, 야간 시야 | 일치 | spec-gap 6절 |
| 7 | 1인칭 눈높이·3인칭 거리·FOV 60/55 | 일치 | `Domain/CameraRig.cs` |
| 7 | "1인칭은 좌측 하단에 캐릭터를 표시" | **부분**: 동물 이름 텍스트 패널만 | playable-character B8/Q3 기본값, `Presentation/Level/LevelHudView.cs:33,368-370` |
| 8 | 플레이테스트 5시나리오 | **not_run** | spec-gap 6.2 |
| — | 02~07번 레벨 | **없음**(카탈로그에 비플레이어블 자리만) | `Domain/StageCatalog.cs:42-48` |

잔여 중 이 계획에서 다루는 것: 없음(별도 승인 범위). pitch 동기화·실제 캐릭터 초상·한 PC 3창 시험은 선행 문서 단계 5의 선택 항목으로 남아 있으며 6절에 결정 항목으로만 적는다.

### 2.5 Semari_UI_261105.pdf — 기능 반영, 임시 아트

상세는 `docs/implementation/semari-ui-261105-implementation.md` 9~32행(P1~P5 20항목). 이번에 PDF 원문과 다시 대조한 결과:

| PDF 항목 | 현재 | 근거 |
|---|---|---|
| 랜덤 형용사+명사 닉네임, 펜 아이콘 수정 | 반영(형용사 4 × 명사 4 시드 조합) | `Domain/LobbyRoster.cs:293-296`; `LobbyUiRules.TryNormalizeNickname` |
| 입장 순서 강아지→고양이→햄스터, READY, "나", 교환 요청/수락/거절 문구 | 반영 | implementation 15-16, 20-21행 |
| 스테이지 7개 스크롤, 동물 아이콘 우측 정렬, 로컬 클리어 별 | 반영(1개만 플레이어블) | implementation 22-26행 |
| 로딩 바(말단/중간/빈 상태) | 반영(Unity 기본 UI sprite Filled) | implementation 28, 61행 |
| 1·3인칭, 1인칭 좌하단 캐릭터, 중앙 상단 스테이지 정보·힌트, 이모지 4종 무제한 | 반영(초상은 텍스트 패널) | implementation 29-32행 |
| "필요 리소스" 전체(배경·로고·동물 아이콘·백판·버튼·슬롯·힌트 백판·이모지 4종·별·로딩 바) | **원본 아트 없음 → 임시 색상 Image·TMP**. `DesignSource/(데모버전)임시UI및시안 2/`의 PNG 22장은 2026-07 데모용이며 현재 참조 0건 | implementation 63행; guid 역참조 |

추가 계획 없음. 원본 아트 입수는 아트팀 전달 사항으로 6절에 기록만 한다.

### 2.6 Semari-3D-오브젝트-및-맵-리소스.pdf — 부분

| ID | 만들 것 | 저장소 | 판정 | 근거 |
|---|---|---|---|---|
| CHR-01~03 | 동물 모델·재질·리그·기본 모션 | 모델·재질·리그 반영. 기본 모션은 공용 5클립(대기·이동·점프·낙하·착지)으로 대체 중. 햄스터 전용 모션 미반영 | 부분 | 2.1, 2.3 |
| 아트 검수 치수 1.10/0.77/0.33 m | 프리팹 시각 스케일 0.3739/0.5240/0.4854로 캡슐 높이에 맞춤 | 반영(수치 검증은 11-08 구현 기록) | `Prefabs/*.prefab:29,119`; `Patch:26` |
| MAP-01 바닥 타일·끝 마감 | `DesignSource/Mesh/Floor_1x1.fbx` 등 존재(2026-06-23 테스트 맵 임포트). `Level01.unity`는 프리미티브 Cube 블록아웃 | 부분 | `Builder:703`; `Level01.unity`에 Floor/Wall/Door 메시 guid 0건, `Map_V1.unity`에만 255/421/28건 |
| MAP-02 벽·모서리 | `Wall.fbx`, `Wall_passage.fbx`, `DoorWall.fbx` 존재. Level01 미사용 | 부분 | 같은 근거 |
| MAP-06 출구 주변 마감 | 없음 | 미반영 | — |
| OBJ-02 열쇠 1종(폭 0.22 m 이내) | 전용 메시 없음. Level01 열쇠는 Sphere 0.1 프리미티브. `Prefabs/Items/Lab/*Key*`는 레거시 | 미반영 | `Builder:668-669` |
| OBJ-03 출구 문 세트(문틀·문짝·잠금부) | `Door.fbx`, `Door_L/R.fbx`, `Elevator_Door_*.fbx` 존재(사양 이전 제작, 잠금부 없음). Level01은 Cube `DoorBlocker` | 부분 | `Builder:671-674` |
| VIS-02 출구 상태 표시 | 색/형태 표시 없음(KeyDoor는 Collider·Renderer 토글) | 미반영 | `Level/KeyDoor.cs` |
| VIS-04 조명·접지 그림자 기준 | 기준 이미지 없음. `Map_01_Lighting.lighting`은 테스트 맵용 | 미반영 | — |

이 문서는 아트팀 제작 목록이다. Unity 쪽 할 일은 "전달받은 자산을 Level01에 연결"이며, 지금 있는 바닥·벽·문 메시가 사양 PDF의 최종본인지 **unknown**이다. 6절 D3으로 분리한다.

### 2.7 Semari_261029.pdf — 반영/대체

`docs/superpowers/specs/2026-10-30-semari-game-design.md`(G-xx)로 정리된 문서와 동일 파일. WebGL·링크 초대·역할 선착순·이모지 무제한·물리 퍼즐 흐름은 코드에 있다(2.4·2.5). "패스워드로 클리어 스테이지 건너뛰기"(9쪽)는 코드 근거가 없고 11-05 UI 사양이 로컬 별 표시로 바꿨다 → 대체로 판정, 작업 없음.

## 3. 햄스터 전용 애니메이션 적용 설계

### 3.1 선택과 대안

**권고: `AnimatorOverrideController` 1개 + 햄스터 프리팹 Animator 교체.**

- 공용 `Semari_Animal.controller`는 그대로 두어 "패키지 애니메이션 = 공통" 규칙과 강아지·고양이 표현을 바꾸지 않는다.
- Override Controller는 상태 이름·파라미터·전이를 원본에서 상속하므로 `AnimalAnimationPresenter`의 파라미터 해시와 `Base Layer.Idle`/`Base Layer.Falling` 상태 해시가 그대로 동작한다(`AnimalAnimationPresenter.cs:16-21,131`). 코드 변경 0줄.
- 네트워크: 애니메이션 패킷이 없으므로 와이어·프로토콜 변경 없음.
- 저장소에 같은 패턴의 선례가 있다(`Clips/Tuned/Player_Cat.overrideController`, 레거시).

대안과 기각 이유: ① 공용 Controller에 햄스터 전용 상태를 추가 — 강아지·고양이에도 빈 상태가 생기고 공용 자산을 한 Task가 독점해야 해 병렬성이 깨진다. ② 햄스터용 독립 Controller 복제 — 전이 계약을 두 번 유지해야 하며 11-08 계획이 이미 "공용 하나"를 택했다. ③ 코드에서 `Animator.runtimeAnimatorController`를 런타임 교체 — 직렬화로 끝나는 일을 코드로 옮길 이유가 없다.

### 3.2 클립 매핑(Override 슬롯 6개)

| 공용 상태 | 원본 클립(공통) | 햄스터 override | 비고 |
|---|---|---|---|
| Idle | `Tuned/Idle.anim` | `Cha_Hamster@Idle` | loop |
| Walk | `Src/Anim/Walking.anim` | `Cha_Hamster@Walking` | loop. `Running`은 D4 결정 전 미사용 |
| JumpStart | `Tuned/JumpStart.anim`(0.24 s) | `Cha_Hamster@Jumping` | non-loop. 전이가 조건식(`Grounded`/`VerticalSpeed`)이라 길이 차이는 상태 전환으로 흡수 |
| Falling | `Tuned/Falling.anim` | **유지(override 없음)** | 햄스터 세트에 낙하 루프 없음 |
| Land | `Tuned/Land.anim` | **유지** | 착지 클립 없음 |
| RidingIdle | `Tuned/Idle.anim` | `Cha_Hamster@Idle` | Idle과 같은 자산 |

미사용 5종 `Running`, `Running Jump`, `Crawling`, `Punching`, `Kick`, `Throw`(6종): 현재 게임 규칙에 대응 동작이 없다. 좁은 통로는 지오메트리 판정(`AnimalTraits.CanEnterNarrowGap`)만 있고 기어가기 상태가 없으며, 공격·던지기 규칙은 사양에 없다. import는 하되 Controller에 연결하지 않는다(D4).

### 3.3 import 설정 계약(ModelImporter, Editor API로 적용)

| 설정 | 값 | 근거 |
|---|---|---|
| `animationType` | Human | 모델과 공용 클립 전부 Humanoid(`Cha_Hamster.fbx.meta:103`, `Patch:189`) |
| `avatarSetup` | CopyFromOther | 고양이 세트 선례(`Cha_Cat@Idle.fbx.meta:497`) |
| `sourceAvatar` | `Src/Mesh/Cha_Hamster.fbx`의 Avatar(guid `83f9a3652cc2d2b49b0fce09288cc6fb`, fileID 9000000) | 프리팹 Animator가 쓰는 Avatar와 동일해야 `Patch` 계약(`animator.avatar == ModelAvatar`)을 유지 |
| `materialImportMode` | None; `importCameras`/`importLights` false | 애니메이션 전용 FBX |
| 클립 이름 | `Idle_Hamster`, `Walking_Hamster`, `Running_Hamster`, `Jumping_Hamster`, `RunningJump_Hamster`, `Crawling_Hamster`, `Punching_Hamster`, `Kick_Hamster`, `Throw_Hamster` | 고양이 세트 `<동작>_Cat` 관례 |
| `loopTime` | Idle·Walking·Running·Crawling = true; Jumping·RunningJump·Punching·Kick·Throw = false | 고양이 세트 값과 동일 패턴 |
| 루프 블렌드·루트 | `loopBlendOrientation=1`, `loopBlendPositionXZ=1`, `keepOriginalPositionY=1` (고양이 메타 값 복제). 실제 발 미끄러짐·루트 이동 유무는 **unknown**, import 후 Editor 미리보기로 확정 | `Cha_Cat@Idle.fbx.meta:46-52` |
| Animator `applyRootMotion` | false 유지 | `Prefabs/Semari_Hamster.prefab:320` |

### 3.4 파일 위치(권고, D1)

- FBX 9개: `Assets/Asset/Game/DesignSource/Character/Anim/Hamster/Cha_Hamster@<동작>.fbx` — 2026-11-08 계획이 `DesignSource/Character/`를 "소스 정본"으로 확정했고 `Anim/`이 이미 그 안에 있다.
- Override Controller: `Assets/_Game/Art/Characters/Controllers/Semari_Hamster.overrideController` — 런타임 산출물은 `Art/Characters/Controllers/`에 둔다는 같은 계획의 분리 원칙.
- 대안: 레거시 `Art_2D/Animations/Player/Sources/Hamster/`(고양이·강아지 옆). 레거시 `Player_*` 프리팹 트리와 섞이므로 비권고.

### 3.5 기존 도구와의 충돌

- `Patch.Validate()`는 `animator.runtimeAnimatorController == 공용 Controller`를 요구한다(`Patch:130`). 햄스터 프리팹에 Override를 연결하면 이 1회성 검사 스크립트는 햄스터에서 실패한다. `Patch`는 2026-11-08 작업의 영수증 도구라 **수정하지 않고**, 새 스크립트가 "Override의 `runtimeAnimatorController`(base)가 공용 Controller"를 검사한다. 문서에 이 사실을 남긴다.
- 프리팹 루트 계약(`Patch.CaptureRoot`: 루트 컴포넌트·KeyPouch 직렬화 값)은 바꾸지 않는다. 변경은 `HamsterVisual/Model`의 Animator `m_Controller` 한 필드다.

## 4. Task 목록

공통 규칙(모든 Task 구현자 전달 사항)

- 착수 전 실행 루트의 `.agents/AGENTS.md`·`CLAUDE.md` 직접 재독. Karpathy 최소 변경. 보고에 `진행도 N%`.
- 에셋·씬·프리팹·meta는 YAML을 손으로 고치지 않고 `AgentScripts/*.cs`의 Editor API 메서드를 `unity command --project-path <물리 절대 경로> script run --file AgentScripts/<파일>.cs --entry <Type.Method>`(Pipeline 0.9.0+ 그룹 명령)로 실행한다. 먼저 `--dry_run`.
- 모든 클래스·메서드 XML 헤더(`[기능]`/`[작성자]: 윤승종`, 수정 시 `[수정 날짜]`·`[마지막 수정 작성자]`·`[수정 내용]`), 한글 `#region`, `[ClassName]` 한글 로그, `Update` 계열 무할당, `async UniTaskVoid`.
- Editor 프로세스 예산: 머신 전체 Unity 메인 프로세스 ≤ 4. 작성 시점 실측(`unity status`)은 다른 프로젝트 Editor 3개 → **슬롯 1개**. Editor 의존 Task는 동시에 하나만 실행한다.
- Editor 기동은 `bash .agents/scripts/setup/open-unity-editor.sh --project-root <물리 절대 경로>`만 사용하고, identity는 `unity status --format json`의 `project` exact match → `unity command --project-path <root> editor status`(`projectPath` 일치, `ready`, `compiling=false`) → `unity list --project-path <root>`. `unity pipeline list`에서 `updateAvailable`이면 `unity pipeline upgrade --project-path <root>` 후 진행(2026-11-07 이후 0.10.0-exp.1 기록 있음, 재확인은 구현자).
- 컴파일 확인 방법(모든 코드 Task 필수): ① 예산 guard(`unity status --format json`으로 Unity 프로세스 수 ≤ 3 확인, `Temp/UnityLockfile` 없음) → ② 상주 Editor가 있으면 `unity command --project-path <root> script recompile` 후 `script recompile_status`에서 `failed=false`; 없으면 `unity run <root> --timeout 180 --no-tail --log-file <scratch>/compile.log --json -- -nographics` 종료 코드 0과 로그의 `error CS` 0건. 실행하지 않았으면 `not_run`으로 쓰고 통과를 주장하지 않는다.
- 사용자가 요청하지 않은 테스트·빌드·린트는 `not_run`.

### T1 — 햄스터 애니메이션 import·Override Controller·프리팹 연결 (Editor 의존)

- **목표**: 9개 FBX를 3.3 계약으로 import하고, 3.2 매핑의 `Semari_Hamster.overrideController`를 만들어 `Semari_Hamster.prefab`의 `HamsterVisual/Model` Animator에 연결한다.
- **수용 조건**
  1. `Src/Anim/Hamster/`에 9개 FBX가 Downloads 원본과 SHA-256 동일하게 존재하고, 각 meta가 Human·CopyFromOther·sourceAvatar=`Cha_Hamster.fbx`·materialImportMode None·3.3의 클립 이름·loopTime을 가진다.
  2. `Semari_Hamster.overrideController`의 `m_Controller`가 `Semari_Animal.controller`(guid `21c94cf03176e4c41b8c9d824d85ec8f`)이고 override 쌍이 Idle→Idle_Hamster, Walk→Walking_Hamster, JumpStart→Jumping_Hamster 3개뿐이다(Falling·Land는 null = 공통 유지; RidingIdle은 Idle과 같은 원본 클립이므로 자동 포함).
  3. `Semari_Hamster.prefab`에서 변경된 직렬화 값은 Model Animator의 `m_Controller` 하나다. 루트 컴포넌트·KeyPouch·`HamsterVisual` 스케일 0.48544553·Avatar·`applyRootMotion=false`는 전후 동일.
  4. `Semari_Dog.prefab`, `Semari_Cat.prefab`, `Semari_Animal.controller`, `Src/Anim/Walking.*`, `Level01.unity`는 바이트 변화 0.
  5. 새 AgentScript의 `Validate`가 1~4를 검사해 성공 JSON을 반환한다. `Patch.Validate()`가 햄스터에서 실패하게 되는 사실을 보고에 명시한다.
- **생성·수정 가능 파일**
  - 생성 `AgentScripts/ApplySemariHamsterAnimations.cs` (`Inspect`/`Apply`/`Validate` 정적 메서드, `--dry_run` 지원, 원본 해시 검사·중복 실행 방지)
  - 생성 `Assets/Asset/Game/DesignSource/Character/Anim/Hamster/` 폴더·FBX 9개와 Unity 생성 meta
  - 생성 `Assets/_Game/Art/Characters/Controllers/Semari_Hamster.overrideController` + meta
  - 수정 `Assets/_Game/Prefabs/Animals/Semari_Hamster.prefab`
- **금지**: `Semari_Animal.controller`, 다른 두 프리팹, `Patch`, `Builder`, `Level01.unity`, `Src/Mesh|Material|Texture/**`, `Art_2D/**`, `Packages/**`, `ProjectSettings/**`, 모든 `.cs` 제품 코드, Downloads 원본.
- **Editor 의존**: 의존(import·Override·프리팹 저장). 백그라운드 경로(`unity run --command`)는 2026-11-12 기준 Pipeline 연결 오류(exit 6)가 미해결이면 쓰지 않고 상주 Editor 경로를 쓴다.
- **컴파일 확인**: AgentScript는 `script run` 시 Pipeline이 컴파일하므로 그 결과(성공/diagnostics)를 증거로 남긴다.
- **권장 검증(목록만, 실행은 사용자 승인)**: Editor Animation 미리보기로 Idle·Walking·Jumping 포즈·발 미끄러짐 확인; `Level01` 플레이(호스트 1)에서 햄스터 대기·이동·점프·탑승 전이; 강아지·고양이 표현 회귀 없음; T2 EditMode 계약 테스트.
- **예상**: 2~3시간(Editor 콜드스타트 포함).

### T2 — 햄스터 애니메이션 계약 EditMode 테스트 (코드, Editor 비의존 작성)

- **목표**: T1 산출물의 계약(2.3·3.2·3.3)을 자동 검사하는 EditMode 테스트를 추가해, 이후 아트 교체·재import에서 회귀를 잡는다.
- **수용 조건**
  1. `Tests/HamsterAnimationContractTests.cs`가 `AssetDatabase`로 9개 FBX의 `ModelImporter`를 열어 Human·CopyFromOther·sourceAvatar guid·클립 이름·loopTime을 검사한다.
  2. Override Controller의 base가 공용 Controller이고 override 쌍이 정확히 3.2 표와 같다(`AnimatorOverrideController.GetOverrides`).
  3. 세 프리팹의 Animator가 모두 공용 Controller 또는 그 Override를 쓰고, 파라미터 4개 이름·타입이 `AnimalAnimationPresenter`의 해시 문자열과 일치한다.
  4. T1 전에는 "자산 없음"으로 실패하는 것이 정상이며, 그 상태를 통과로 보고하지 않는다.
- **생성·수정 가능 파일**: 생성 `Assets/_Game/Tests/EditMode/HamsterAnimationContractTests.cs`(+ Unity 생성 meta). `Semari.Tests.EditMode.asmdef`는 Editor 전용이라 `UnityEditor` 참조가 이미 가능하므로 수정하지 않는다(필요해지면 보고 후 결정).
- **금지**: 제품 `.cs`, 자산, 다른 테스트 파일.
- **Editor 의존**: 비의존(작성). 컴파일 확인은 공통 규칙의 CLI 경로. 테스트 **실행**은 `unity command --project-path <root> test run --mode EditMode --group HamsterAnimationContractTests` 형태로 사용자 승인 시.
- **예상**: 1시간.

### T3 — 새 PDF 3종 참조 보관 (문서, Editor 불필요)

- **목표**: `docs/references/semari/`에 `Semari-인게임-사양서.pdf`, `Semari_UI_261105.pdf`, `Semari-3D-오브젝트-및-맵-리소스.pdf`를 바이트 그대로 복사하고 README 표에 SHA-256·크기·페이지·정리 문서 열을 추가한다.
- **수용 조건**: 세 파일의 `shasum -a 256`이 Downloads 원본과 일치(현재 README 15행의 대조 방법); README 표에 3행 추가, 기존 2행 불변; 정리 문서 열은 각각 `2026-11-11-semari-ingame-spec-gap.md`, `2026-11-07-semari-ui-261105.md`, 이 문서(2.6절)를 가리킨다. `Semari_UI_261105.pdf`는 25.5 MB라 저장소 용량 영향을 보고에 적는다(D5).
- **생성·수정 가능 파일**: `docs/references/semari/{Semari-인게임-사양서.pdf, Semari_UI_261105.pdf, Semari-3D-오브젝트-및-맵-리소스.pdf}`, `docs/references/semari/README.md`.
- **금지**: 그 외 모든 파일. 컴파일 `N/A`.
- **예상**: 30분.

### T4 — Level01 바닥·벽·문 아트 메시 드레싱 (Editor 의존, **D3 승인 후에만**)

- **목표**: `Level01.unity`의 바닥·벽·문 블록아웃 Cube를 보이는 메시만 `DesignSource/Mesh/Floor_1x1·Wall·DoorWall·Door` 인스턴스로 바꾸고, 충돌체·`KeyItem`·`KeyDoor`·스폰·통로 치수(폭 0.40 × 높이 0.50)는 그대로 둔다.
- **수용 조건**: `Builder`에 새 메서드 `DressLevel01Art()`를 추가하고 기존 메서드는 바꾸지 않는다; 씬의 기존 GameObject fileID 삭제 0건(11-07 T5와 같은 additive 방식); `PuzzleGeometrySmoke`·`VerifyScene`의 좌표 검사 대상이 불변; 햄스터 통로·상자 상단 +0.85 m 등 사양 치수 불변; 열쇠는 메시가 없어 Sphere 유지(아트 요청 기록).
- **생성·수정 가능 파일**: `AgentScripts/BuildSemariLevel01Scene.cs`(메서드 추가만), `Assets/_Game/Scenes/Level01.unity`. 필요하면 `Assets/_Game/Art/Level01/`에 머티리얼 인스턴스가 아닌 **기존** `DesignSource/Material/*.mat` 참조만 사용.
- **금지**: 프리팹 3개, Controller, 제품 `.cs`, `ProjectSettings/**`, DesignSource 메시·재질 원본 수정.
- **Editor 의존**: 의존. T1과 같은 Editor 슬롯을 쓰므로 T1 완료 후 순차.
- **권장 검증**: `Builder.VerifyScene`, `PuzzleGeometrySmoke`(사용자 승인 시), 플레이 1회.
- **예상**: 3~4시간. D3가 "지금은 하지 않음"이면 Task 자체를 보류한다.

### T5 — (선택, D2 승인 시) 고양이·강아지 전용 세트 Override 확장

- T1과 동일 패턴을 `Art_2D/Animations/Player/Sources/{Cat,Dog}/`의 기존 FBX에 적용한다. 단 그 FBX들의 `sourceAvatar`가 각자 `Cha_Cat@Fast Run`/`Cha_Dog@Jumping`의 Avatar를 가리켜(`Cha_Cat@Idle.fbx.meta:493`) 정본 모델 Avatar와 다르다. 레거시 `Player_Cat.overrideController`가 그 FBX를 쓰므로 importer를 바꾸면 레거시 프리팹에 영향이 간다 → 재import 대신 **클립 자산 참조만** 새 Override에 연결하는 범위로 한정하고, Avatar 불일치로 리타게팅 품질이 다를 수 있음을 `unknown`으로 둔다.
- 파일: 생성 `Art/Controllers/Semari_Cat.overrideController`, `Semari_Dog.overrideController`; 수정 `Prefabs/Semari_Cat.prefab`, `Semari_Dog.prefab`; `AgentScripts/ApplySemariHamsterAnimations.cs`에 메서드 추가 또는 별도 스크립트. T1 완료 후 순차(같은 스크립트·Editor 슬롯).
- 사용자가 요청한 범위가 아니므로 기본값은 **하지 않음**.

## 5. 의존 관계와 병렬 묶음

```
묶음 A (즉시 병렬 시작 가능, write scope 서로 겹침 없음)
  T1  Editor 슬롯 1    Src/Anim/Hamster/**, Art/Controllers/Semari_Hamster.overrideController, Prefabs/Semari_Hamster.prefab, AgentScripts/ApplySemariHamsterAnimations.cs
  T2  Editor 불필요    Tests/HamsterAnimationContractTests.cs           (실행 통과는 T1 완료 뒤)
  T3  Editor 불필요    docs/references/semari/**

묶음 B (D3 승인 + T1 완료 뒤, Editor 슬롯 재사용)
  T4  Editor 슬롯 1    AgentScripts/BuildSemariLevel01Scene.cs, Scenes/Level01.unity

묶음 C (D2 승인 + T1 완료 뒤)
  T5  Editor 슬롯 1    Art/Controllers/Semari_{Cat,Dog}.overrideController, Prefabs/Semari_{Cat,Dog}.prefab
```

- 같은 씬·프리팹·Controller를 두 Task가 동시에 건드리는 조합은 없다. T1과 T5가 같은 AgentScript를 공유할 수 있어 순차로 둔다.
- Editor 의존 Task(T1·T4·T5)는 프로세스 예산상 **동시에 하나**다. 머신에 다른 프로젝트 Editor가 3개 떠 있는 동안은 더 늘릴 수 없다.
- 통합 담당(Integration Owner)이 마지막에 `git status`로 의도 외 변경(Editor가 건드리는 `ProjectSettings/*`, `.meta`)을 전수 확인한다. 공유 핫스팟(`Packages/**`, `ProjectSettings/**`)은 어느 Task도 write scope에 넣지 않았다.

## 6. 사용자 결정이 필요한 항목

답이 없으면 권장안으로 진행한다.

| # | 질문 | 권장안 | 이유 |
|---|---|---|---|
| D1 | 햄스터 FBX 9개를 어디에 둘 것인가 | `Assets/Asset/Game/DesignSource/Character/Anim/Hamster/` | 2026-11-08 계획이 DesignSource를 소스 정본, `Art/Characters/`를 런타임 산출물로 확정했다. `Art_2D/…/Sources/`는 레거시 `Player_*` 트리다 |
| D2 | 고양이·강아지도 저장소에 이미 있는 전용 세트로 Override를 만들 것인가(T5) | **지금은 아니오**. 햄스터만 적용하고, 결과를 본 뒤 결정 | 사용자 지시는 햄스터 전용 + 패키지 공통이다. 고양이·강아지 FBX의 Avatar 소스가 정본 모델과 달라 품질이 `unknown`이다 |
| D3 | Level01 블록아웃을 지금 있는 바닥·벽·문 메시로 드레싱할 것인가(T4) | **보류**. 3D 리소스 PDF의 바닥 타일·모서리·문 세트가 "지금 만들 것"이라 현재 `DesignSource/Mesh/`(2026-06-23 테스트 맵)가 최종본인지 알 수 없다 | 두 번 드레싱하는 비용과, 시험 씬 치수를 깨지 않아야 하는 제약 |
| D4 | 미사용 6종(Running·Running Jump·Crawling·Punching·Kick·Throw)을 쓰려면 공용 Controller에 상태(예: Run, Crawl)와 Presenter 파라미터를 추가해야 한다. 추가할 것인가 | **아니오**. import만 하고 연결하지 않음 | 사양에 달리기/기어가기/공격 규칙이 없다. 햄스터 최대 속도는 `Speed` 0~1 정규화로 Walking에 흡수된다. 필요해지면 공용 Controller 변경을 Integration Owner Task로 분리 |
| D5 | 25.5 MB `Semari_UI_261105.pdf`를 git에 보관할 것인가(T3) | 보관. 기존 README 정책("원본 PDF를 바이트 그대로 보관")을 따른다 | 용량이 부담이면 UI PDF만 제외하고 README에 외부 위치를 적는다 |
| D6 | 인게임 사양 잔여(1인칭 좌하단 실제 캐릭터 렌더, pitch 동기화, 한 PC 3창 시험)를 이번에 넣을 것인가 | 넣지 않음. `2026-11-11-semari-playable-character.md` 단계 5의 기본값(Q2·Q3·Q6) 유지 | 이번 요청 범위(자료 대조·애니메이션) 밖이며 Editor·씬·TagManager 변경을 동반한다 |
| D7 | 원본 UI 아트(배경·로고·아이콘·이모지·별·로딩 바)와 열쇠·출구 문·조명 기준 | 아트팀에 전달 요청만 기록. Unity 작업 없음 | 저장소에 파일이 없다. 임시 Image는 `semari-ui-261105-implementation.md` 63행 인벤토리대로 유지 |

## 7. 검증 기록과 권장 검증

| 항목 | 상태 |
|---|---|
| Unity 기동·컴파일 | `not_run` (문서만 변경, `N/A`) |
| EditMode/PlayMode 테스트 | `not_run` |
| 하네스 린트 | `not_run` |
| FBX 본 이름 비교 | 실행함(바이너리 문자열 추출, Unity 미사용). 결과는 2.3 |
| SHA-256 대조 | 실행함. 결과는 1절 |
| 클립 길이·루트 모션·발 미끄러짐 | `unknown` (Editor import 필요) |

구현 뒤 사용자가 요청하면 실행할 목록

1. T1 AgentScript `Validate` JSON과 `script run` 컴파일 결과.
2. EditMode `HamsterAnimationContractTests`(T2), 회귀로 `AnimalCatalogTests`·`CameraRigTests`는 영향 없음이라 선택.
3. Editor 미리보기: 햄스터 Idle·Walking·Jumping 포즈, Avatar 리타게팅 경고 0건.
4. 플레이(호스트 1): 햄스터 대기→이동→점프→낙하→착지→탑승 전이, 강아지·고양이 표현 변화 없음.
5. T4 승인 시 `Builder.VerifyScene`·`PuzzleGeometrySmoke`.

## 8. 하네스 준수

- `.agents/AGENTS.md`·`CLAUDE.md`·`parallel-work.md` 재독 후 작성. 이 문서 1개만 생성, 제품·설정·Downloads 변경 없음, Unity 기동·테스트·빌드·린트·Git 쓰기·서브 에이전트 없음.
- 역할 분리: 구현은 사용자 승인 뒤 구현 서브 에이전트에게 4절 Task를 전달 패킷으로 넘긴다. 각 파견 전 모델·백엔드 배정은 사용자에게 질문한다(전역 CLAUDE.md).
- 병렬 우선: 5절 묶음 A는 즉시 3개 병렬, Editor 의존 Task만 프로세스 예산 근거로 순차.
- 미실행 검증은 전부 `not_run`, 통과로 해석하지 않는다.

## 개선: 루트 XZ Bake 수정

- 원인: 9개 클립의 `lockRootPositionXZ=true`가 원본 전진을 자세에 남겨 `applyRootMotion=false`인 프리팹에서 전진 후 루프 순간 복귀를 만들었다. 설정·Validate와 importer 계약 테스트를 클립별 기대값으로 변경했다.
- 결정: 수정 전 Hips 수평 이동 최대값이 `0.02m`를 넘으며 해제 후 이동량이 감소한 6종만 XZ Bake를 해제하고, Idle·Jumping·Kick은 유지한다. Kick은 해제 시 0.020340m → 0.034117m로 악화되어 코디네이터 리뷰에 따라 `true`로 복원했다. `lockRootRotation`·`keepOriginalPositionY`는 유지했다. `UpdateRootXZBake`는 completed.json과 무관하게 기존 FBX importer만 SaveAndReimport하며 FBX 본체·프리팹·Controller는 수정하지 않는다.
- 측정: GW_Devpirot normal_checkout, Unity 6000.3.26f1, PID 67239 / port 7801. `MeasureRootXZ`가 프리팹을 격리 로드하고 Model Animator에 Manual PlayableGraph로 각 클립의 `t=length*i/8 (i=0..8)`를 평가했다. 시작 Hips 월드 위치 대비 XZ 거리의 최댓값이며 단위는 m이다.

| 클립 | 수정 전 | 수정 후 | lockRootPositionXZ |
|---|---:|---:|---|
| Idle | 0.006848 | 0.006848 | true |
| Walking | 0.083414 | 0.007500 | false |
| Running | 0.167038 | 0.002760 | false |
| Jumping | 0.009699 | 0.009699 | true |
| Running Jump | 0.259886 | 0.019406 | false |
| Crawling | 0.052725 | 0.007117 | false |
| Punching | 0.020933 | 0.017924 | false |
| Kick | 0.020340 | 0.020340 | true |
| Throw | 0.097940 | 0.016634 | false |

- 증거: `/tmp/hamster-rootxz-measure-before.json`, `/tmp/hamster-rootxz-measure-after.json`, `/tmp/hamster-rootxz-apply.json`. Walking 0.083414m → 0.007500m; 새 PlayableGraph 회귀 테스트는 같은 9점의 최대 수평 이동 `<0.02m`를 단언한다. Kick 복원 후 재측정은 0.020340m이며 모든 동작이 2cm 미만이라고 주장하지 않는다. `/tmp/hamster-kick-apply.json`·`/tmp/hamster-kick-measure.json`에 재적용·측정 증거를 보관했고 Kick.fbx.meta의 `git diff c05fb1df`는 비어 있다.
- 검증 결과: `script recompile_status` completed / failed=false / errors=[] / compilationFailed=false, Console groundTruth compilationFailed=false / consoleErrors=0. 지정 `HamsterAnimationContractTests`는 **18/18 Passed, Failed=0, Skipped=0, Inconclusive=0** (Kick 복원 후 재실행 4.39초), `/tmp/hamster-kick-tests.json`에 최종 결과를 보관했다. 테스트 전후 코드·자산 입력 4,881개 SHA-256 변경 0건이며, `git diff --check` 오류 0건이다.
- 보존: 착수 시 5,056개 tracked 파일 SHA-256 기준과 대조하여 허용 파일 9개만 변경됨을 확인했다. 모든 FBX 본체·프리팹·Controller·Packages·ProjectSettings 보호 대상 412개 변경 0건이며 Semari_Dog/Cat/Hamster.prefab, Semari_Animal.controller, Semari_Hamster.overrideController, Level01.unity도 바이트 동일하다. 기존 `.DS_Store` 2개와 recovered 문서는 보존했다.
- 실제 명령: `unity command --project-path /Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot --timeout 300 test run --mode EditMode --filter Semari.Tests.EditMode.HamsterAnimationContractTests --filter-type testName`. Editor 명령은 설치된 Pipeline 이름인 `editor status`, `editor set_auto_tick --enabled true`, `script run`, `script recompile`을 사용했다. 옛 이름 거부 후 등록된 이름으로 해결했으며 Packages 보호 때문에 Pipeline 업그레이드는 수행하지 않았다.
- 하네스 준수: `.agents/AGENTS.md` 직접 재독, 승인된 구현 worker 단독 수행, GW_Devpirot CLI·Pipeline만 사용, Rabbit_Rush·MCP 미사용, 정확 allowlist 유지. Inspector 연결·직렬화 필드·이벤트 구독 변경 없음.
- `not_run`: 전체 EditMode·PlayMode·Player Build·하네스 린트·실제 게임 시각 검증·별도 수정 전 NUnit RED 실행. 수정 전 PlayableGraph 측정으로 증상을 재현했으며 최종 지정 테스트만 실행했다. 커밋·푸시 없음.
