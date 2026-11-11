# Semari 캐릭터 기본 플레이어블 세팅 — 차이 분석과 단계별 구현 계획

- 작성일: 2026-11-11 · 작성: 계획자(읽기 전용) · 기준 HEAD: `d0b000cd` (`fix/semari-pr30-medium`)
- 사용자 요청(원문): "캐릭터에 기본적인 플레이어블 세팅도 해주셈 1인칭 및 카메라 멀티 동기화등"
- 사양 권위: `Semari-인게임-사양서.pdf` v0.1 (3쪽 조작, 7쪽 카메라·화면 표시). 2026-10-30 이전 사양은 파기.
- 선행 문서: `docs/superpowers/plans/2026-11-11-semari-ingame-spec-gap.md` (단계 1~7 구현 요약은 6절).
- 프로필: `.agents/config/project-profile.conf`는 `confirmation_status=pending`, `architecture=layered_clean`. 기술 Profiles는 참고만 한다.
- **상태: 구현용 계획 문서.** 이 문서 작성 중 코드·에셋·씬·설정은 수정하지 않았다.
- **검증: 전부 `not_run`.** Unity 컴파일, EditMode 테스트, 플레이 확인, 하네스 린트를 실행하지 않았다. 아래 판정은 파일을 읽어 확인한 것이고, "의심 버그"는 실행으로 재현하지 않았다.

경로 약어: `Level/` = `Assets/_Game/Scripts/Adapters/Level/`, `Input/` = `Assets/_Game/Scripts/Adapters/Input/`, `Wire/` = `Assets/_Game/Scripts/Adapters/P2P/Wire/`, `Domain/` = `Assets/_Game/Scripts/Core/Domain/`, `Hud/` = `Assets/_Game/Scripts/Presentation/Level/`, `Builder` = `AgentScripts/BuildSemariLevel01Scene.cs`.

## 0. 요약

| 판정 | 건수 |
|---|---|
| 있음 (코드 독해상 동작) | 10 |
| 없음 | 8 |
| 의심 버그 | 9 |
| 합계 | 27 |

지금 상태로 사람이 앉아서 플레이하기 어려운 이유는 세 가지다.

1. **커서 잠금이 없다.** `Cursor.lockState`를 쓰는 코드가 `Assets/_Game`과 `AgentScripts`에 한 줄도 없다. 마우스가 화면 끝에 닿으면 더 돌 수 없고, HUD 버튼을 누르러 마우스를 움직이면 시점이 같이 돈다.
2. **1인칭에서 다른 사람에게 내 시선 방향이 보이지 않는다.** 호스트는 이동 중일 때만 몸을 이동 방향으로 돌린다. 서 있거나 옆걸음하면 몸이 시선과 다른 쪽을 본다.
3. **표시가 물리 스텝(50 Hz)에 묶여 있을 가능성이 높다.** 호스트는 Rigidbody 보간이 꺼져 있고, 클라이언트는 kinematic Rigidbody에 `position`만 대입한다. 카메라는 매 렌더 프레임에 Transform을 읽으므로 화면이 떨릴 수 있다.

와이어 형식 변경은 필요 없다. `InputFrame.Held`(u8)의 빈 비트 하나에 의미를 추가할 뿐이고 바이트 배치와 프로토콜 버전 2는 그대로다.

## 1. 실제 경로 추적

| 구간 | 동작 | 근거 |
|---|---|---|
| 로비 → 스폰 | `LevelLoad` 수신 시 로비 스냅숏을 고정하고 3슬롯이 모두 찼을 때만 동물 3마리를 스폰한다. 로컬 actor의 동물만 카메라에 `Bind`한다 | `Level/LevelNetSync.cs:154-209`, `:150` |
| 입력 수집 | WASD·Space·E·마우스 delta를 코드 생성 `InputAction`으로 읽는다. 버튼 에지는 매 프레임 누적, 패킷은 30 Hz. 호스트 자신도 같은 채널로 loopback 송신한다 | `Input/SemariInputCollector.cs:97-104`, `:121-141` |
| yaw·pitch | 둘 다 수집기 내부 필드다. `yaw += delta.x × 0.1`, `pitch -= delta.y × 0.1`, pitch는 ±80° 클램프. **yaw만** 패킷에 실린다 | `SemariInputCollector.cs:125-126`, `:138`, `Wire/InputFrame.cs:38-44` |
| 호스트 버퍼 | 중복 제거, 순서 정렬, 200 ms 무입력 시 0 입력으로 폴백 | `Level/HostInputBuffer.cs:73-77`, `Adapters/P2P/Protocol/InputSequencer.cs:349-374` |
| 모터 | yaw로 이동 방향을 돌려 카메라 기준 이동(사양 3쪽 일치). **이동 입력이 있을 때만** 몸을 이동 방향으로 회전 | `Level/AnimalMotor.cs:76`, `:96` |
| 스냅숏 | 20 Hz(0.05 s)로 위치·회전·속도를 방송. 클라이언트는 100 ms 지연 보간 | `LevelNetSync.cs:300`, `:386-393`, `Level/ClientInterpolator.cs:36-54` |
| 카메라 | `LateUpdate`에서 대상 Transform + 눈높이에 위치. 1인칭은 그 자리, 3인칭은 뒤로 물러나고 벽에 막히면 당긴다 | `Level/LocalFollowCamera.cs:118-140` |
| 애니메이션 | 호스트·클라이언트 모두 **위치 변화를 관측**해 `Speed`·`VerticalSpeed`·`Grounded`를 만들고, `IsRiding`은 모터 상태에서 읽는다 | `Level/AnimalAnimationPresenter.cs:54-99` |

## 2. 차이표

### 2.1 있음 — 코드 독해상 동작 (10)

| # | 항목 | 근거 |
|---|---|---|
| A1 | 로컬 동물에만 카메라가 붙는다. 씬에 카메라는 `Main Camera` 하나 | `LevelNetSync.cs:204-208`, `Builder:679` |
| A2 | WASD·Space·E 입력이 호스트·클라이언트 동일 경로로 호스트에 도달 | `SemariInputCollector.cs:121-141` |
| A3 | 이동 방향이 카메라 yaw 기준 | `AnimalMotor.cs:76` |
| A4 | 몸 회전(이동 방향)이 스냅숏으로 복제되고 최단 구면 보간된다. 다른 플레이어의 이동 방향은 보인다 | `Level/NetEntity.cs:63-70`, `ClientInterpolator.cs:57-84` |
| A5 | 1·3인칭 전환(V 키, HUD 버튼), 선택값 PlayerPrefs 저장, 동물별 눈높이·거리, FOV 60/55 | `Hud/LevelHudView.cs:46-51`, `Adapters/Platform/LocalUiStateAdapter.cs:22`, `Domain/CameraRig.cs:23-56` |
| A6 | 1인칭에서 자기 몸 렌더러를 끈다 | `LocalFollowCamera.cs:84-98` |
| A7 | 원격 플레이어 애니메이션 상태(Idle·Walk·JumpStart·Falling·Land·RidingIdle). 별도 상태 패킷 없이 보간된 위치에서 유도하므로 동기화 대상이 없다 | `AnimalAnimationPresenter.cs:76-98`, `AgentScripts/PatchSemariCharacterResources.cs:261-309` |
| A8 | 탑승 상태 복제. 호스트가 `LevelStateRecord`의 운반자 슬롯으로 보내고 클라이언트가 `SetRiding`을 적용해 탑승 애니메이션이 맞는다. 카메라는 햄스터를 계속 따라가고 햄스터 위치는 탑승 지점으로 복제된다 | `LevelNetSync.cs:399`, `:459-465`, `Level/RiderMount.cs:50-56`, `:111-118` |
| A9 | 리스폰·하차는 Teleport 플래그로 보간 이력을 끊고 즉시 반영. 카메라에 스무딩이 없어 바로 따라간다 | `NetEntity.cs:77-82`, `:105-112`, `ClientInterpolator.cs:21` |
| A10 | 클리어·중단·링크 정지·창 비포커스 때 입력 수집을 멈춘다 | `SemariInputCollector.cs:123`, `:170-173`, `:177-182` |

### 2.2 없음 (8)

| # | 항목 | 현재 상태 | 근거 |
|---|---|---|---|
| B1 | 커서 잠금·해제 | 코드 없음. 씬을 떠날 때 커서를 되돌리는 코드도 없다 | `Cursor.`·`lockState` 검색 결과 0건 |
| B2 | 커서가 풀려 있을 때 시점 입력 차단 | 플레이 중이면 마우스 delta를 항상 yaw·pitch에 더한다 | `SemariInputCollector.cs:123-126` |
| B3 | 커서 잠금 상태에서 쓸 이모지 입력 | 이모지 4종은 화면 버튼 클릭뿐이다. 잠그면 누를 수 없다 | `LevelHudView.cs:269-287` |
| B4 | WebGL 포인터 잠금 재획득 | 브라우저는 사용자 동작(클릭) 때만 잠금을 허용하고 Esc로 스스로 푼다. 다시 잠그는 경로가 없다 | `Assets/_Game/Plugins/WebGL/*.jslib`에 pointer lock 코드 없음 |
| B5 | 마우스 감도 조정 | `0.1`이 두 줄에 하드코딩 | `SemariInputCollector.cs:125-126` |
| B6 | 1인칭일 때 몸이 시선 방향을 따름 | 호스트는 카메라 시점을 모른다. 정지·옆걸음 시 원격에서 보는 몸 방향이 시선과 다르다 | `AnimalMotor.cs:96` |
| B7 | 고개 상하(pitch) 원격 동기화 | pitch는 로컬 카메라에만 쓴다. `InputFrame`·`EntityRecord`에 필드가 없다 | `InputFrame.cs:38-44`, `Wire/EntityRecord.cs:38-49` |
| B8 | 1인칭 좌측 하단 캐릭터 표시(사양 7쪽) | 좌하단 300×120 색 패널에 동물 이름 글자만 넣었다. 캐릭터 그림이나 모델은 없다 | `Builder:1103-1115`, `LevelHudView.cs:350-357` |

### 2.3 의심 버그 (9) — 실행 재현 안 함

| # | 증상(예상) | 원인 | 근거 |
|---|---|---|---|
| C1 | 클라이언트 화면에서 모든 동물·상자가 50 Hz로 끊겨 보인다 | 클라이언트는 kinematic Rigidbody에 `m_body.position`·`rotation`을 대입한다. `AutoSyncTransforms`가 꺼져 있어 Transform은 다음 물리 스텝에야 갱신된다. 카메라는 Transform을 읽는다 | `NetEntity.cs:100-101`, `ProjectSettings/DynamicsManager.asset:23`, `LocalFollowCamera.cs:128` |
| C2 | 호스트 화면에서 자기 동물과 카메라가 떨린다 | 동물 프리팹 Rigidbody `m_Interpolate: 0`. 물리는 0.02 s 스텝, 카메라는 매 렌더 프레임 | `Assets/_Game/Prefabs/Animals/Semari_Dog.prefab:97`, `Semari_Cat.prefab:97`, `Semari_Hamster.prefab:187`, `ProjectSettings/TimeManager.asset:6` |
| C3 | 고양이·햄스터 1인칭에서 벽에 붙으면 벽 너머가 보인다 | 카메라 near clip 0.3 m가 캡슐 반지름(고양이 0.245, 햄스터 0.115)보다 크다 | `Assets/_Game/Scenes/Level01.unity:6383` |
| C4 | 햄스터 3인칭으로 전용 통로(폭 0.40)에 들어가면 카메라가 벽 밖으로 나간다 | 벽 검사 구 반지름이 0.2로 고정이라 통로에서 시작부터 벽과 겹친다. `SphereCast`는 시작 시 겹친 콜라이더를 보고하지 않는다 | `LocalFollowCamera.cs:14`, `:72` |
| C5 | 3인칭에서 다른 동물이 뒤로 지나가면 카메라가 튄다. 탑승 중 햄스터는 운반자 캡슐과 여유가 5 cm뿐 | 벽 검사가 자기 Rigidbody만 제외한다 | `LocalFollowCamera.cs:77` |
| C6 | 3인칭 카메라가 벽에 밀려 몸 안으로 들어가면 모델 내부가 보인다 | 거리를 0까지 줄이지만 몸은 계속 그린다 | `Domain/CameraRig.cs:62-66`, `LocalFollowCamera.cs:137` |
| C7 | 시작할 때 카메라가 스폰 방향과 무관하게 +Z를 본다 | yaw 초기값 0, `Bind`에서 대상 회전을 읽지 않는다 | `SemariInputCollector.cs:75`, `LocalFollowCamera.cs:34-53` |
| C8 | 한 PC에서 창 3개로 시험할 수 없다 | 호스트 창이 포커스를 잃으면 호스트 물리 전체가 멈춘다. 브라우저 탭 비활성 대응(설계 문서 263행)이 Editor·standalone에도 똑같이 걸린다 | `LevelNetSync.cs:288`, `:500-504`, `docs/architecture/semari-p2p-design.md:263` |
| C9 | 40°~60° 경사에서 애니메이션은 접지, 모터는 비접지로 엇갈린다 | 표현 쪽 접지 기준이 `normal.y >= 0.5`로 남아 있다 | `AnimalAnimationPresenter.cs:157`, `AnimalMotor.cs:125` |

### 2.4 범위 밖으로 둔 것

- 클라이언트 예측 이동. 클라이언트 자기 동물도 100 ms 지연 보간으로만 움직여 입력 반응이 `왕복 지연 + 100 ms`만큼 늦다. 설계상 선택이고 고치려면 범위가 크다. 시점 회전은 로컬이라 지연이 없다.
- 1인 시험 진입. 3슬롯이 다 차야 스폰한다(`LevelNetSync.cs:150`).
- `Level01.unity`에 `AudioListener`가 없다(검색 0건).
- 1인칭에서 자기 그림자가 사라진다(렌더러 `enabled=false`).

## 3. 단계별 구현 계획

공통 규칙

- 새 규칙은 `Core/Domain`의 순수 클래스로 빼고 EditMode 테스트를 붙인다(저장소 관행).
- 모든 클래스·메서드에 XML 헤더, 한글 리전 이름, `[ClassName]` 한글 로그, `Update`·`LateUpdate`·`FixedUpdate` 무할당.
- 단계 1~3은 기존 `.cs` 로직만 고친다. 직렬화 필드를 추가하지 않고 씬·프리팹·설정을 건드리지 않으므로 Editor 비의존 변경이다.
- 와이어: 바이트 배치 변경 없음, `WireHeader` 프로토콜 2 유지, `SemariRtc.jslib` 변경 없음.
- 단계 1 → 2 → 3 순서로 진행한다. 단계 4는 독립이라 병렬 가능하지만 실행 확인이 필요하다.

### 단계 1 — 시점 입력과 커서 (B1~B5, C7)

**신규 `Domain/LookRules.cs`** (순수 정적 클래스)

| 멤버 | 내용 |
|---|---|
| `const float DefaultSensitivity = 0.1f` | 픽셀당 도 |
| `const float MinPitch = -80f`, `MaxPitch = 80f` | 현재 값 유지 |
| `float ApplyYaw(float yaw, float deltaX, float sensitivity)` | 0~360으로 감는다 |
| `float ApplyPitch(float pitch, float deltaY, float sensitivity)` | 클램프 |
| `bool ShouldCapture(bool isRequested, bool isPlaying, bool isSuspended, bool isFocused)` | 넷 다 만족할 때만 잠금 |

**수정 `Input/SemariInputCollector.cs`**

- 필드 `m_isCaptureRequested = true`(플레이 시작 시 자동 잠금), `m_isCaptured`, `m_hasObservedLock`.
- `public void SetLookCapture(bool isRequested)` 추가.
- `Update` 맨 앞(조기 반환 전)에 `ApplyCursor()` 호출. `LookRules.ShouldCapture` 결과가 바뀔 때만 `Cursor.lockState`·`Cursor.visible`을 대입한다. 매 프레임 대입하지 않는다.
- 브라우저가 Esc로 스스로 잠금을 푼 경우 처리: 잠금을 한 번 관측한 뒤(`m_hasObservedLock`) `Cursor.lockState != Locked`가 되면 `m_isCaptureRequested = false`로 내린다. 다음 클릭 요청이 다시 올린다.
- 시점 delta는 `Cursor.lockState == CursorLockMode.Locked`일 때만 읽는다. 이동·점프·상호작용은 잠금과 무관하게 계속 읽는다.
- `125-126`행을 `LookRules.ApplyYaw`·`ApplyPitch`로 교체.
- `public void SetInitialYaw(float degrees)` 추가. `LocalFollowCamera.Bind`가 대상의 `eulerAngles.y`로 한 번 호출한다(C7).
- `OnDisable`·`OnDestroy`에서 `Cursor.lockState = None`, `Cursor.visible = true`. 로비로 돌아갈 때 커서가 잠긴 채 남지 않게 한다.

**수정 `Hud/LevelHudViewModel.cs`**

- `event Action<bool> LookCaptureRequested`와 `RequestLookCapture(bool)` 추가. 같은 값 반복 요청도 그대로 발행한다(브라우저 재잠금용). `258`행의 이벤트 정리에 추가.

**수정 `Hud/LevelHudView.cs`** — `Update`(`46-51`행)에 추가

- `Esc` 누름 → `RequestLookCapture(false)`.
- 마우스 왼쪽 누름이고 `EventSystem.current.IsPointerOverGameObject()`가 거짓 → `RequestLookCapture(true)`. `Semari.Presentation.asmdef`는 이미 `UnityEngine.UI`·`Unity.InputSystem`을 참조한다.
- 숫자 `1`~`4` 누름 → `UseEmoji(ThumbsUp / Cross / UpArrow / Question)`.

**수정 `Composition/SemariLevelLifetimeScope.cs`**

- `26-32`행 빌드 콜백에서 `SemariInputCollector`를 resolve해 `m_hud.LookCaptureRequested += m_input.SetLookCapture`. `OnDestroy`에서 해제. 기존 `CameraModeChanged` 연결과 같은 방식이다.

**테스트**

- 신규 `Assets/_Game/Tests/EditMode/LookRulesTests.cs`: yaw 360 감김(양·음), pitch 상·하한 클램프, 감도 배율, `ShouldCapture` 조합(요청·플레이·정지·포커스 각각 하나만 거짓일 때 거짓).
- `LevelHudViewModelTests.cs`에 추가: `RequestLookCapture(true)` 두 번 호출 시 이벤트 두 번, Dispose 뒤 발행 없음.

**미검증 가정**: WebGL에서 `Cursor.lockState = Locked` 대입 직후 getter가 무엇을 돌려주는지 확인하지 않았다. `m_hasObservedLock` 가드는 그 차이를 흡수하려는 것이다. 브라우저 빌드에서 "클릭 → 잠금, Esc → 해제, 다시 클릭 → 잠금"을 직접 확인해야 한다.

### 단계 2 — 1인칭 시선 방향 동기화 (B6)

**수정 `Wire/InputFrame.cs`**

- `InputHeldFlags`에 `FaceLook = 1 << 4` 추가. `Held`는 `TryRead`(`206-227`행)와 `InputSequencer`(`467`, `480`행)에서 검증 없이 그대로 전달되므로 다른 코드 수정이 필요 없다.

**수정 `Domain/LookRules.cs`**

- `bool TryBodyYaw(byte held, bool hasMove, float lookYaw, float moveYaw, out float bodyYaw)`: `FaceLook` 비트가 있으면 항상 `lookYaw`, 없으면 `hasMove`일 때만 `moveYaw`, 그 외 거짓. Core가 `Wire`를 참조하지 않으므로 비트 값은 `LookRules.FaceLookBit = 1 << 4` 상수로 두고 `InputHeldFlags.FaceLook`과 값이 같은지 테스트로 묶는다.

**수정 `Input/SemariInputCollector.cs`**

- `public void SetFirstPerson(bool isFirstPerson)`. 참이면 `held |= FaceLook`(`127-131`행 구간).

**수정 `Level/LevelNetSync.cs`**

- `ApplyCameraMode`(`111-117`행)에서 `m_input.SetFirstPerson(mode == CameraMode.FirstPerson)` 호출 추가.

**수정 `Level/AnimalMotor.cs`**

- `96`행을 `LookRules.TryBodyYaw` 결과로 `MoveRotation(Quaternion.Euler(0, bodyYaw, 0))`하도록 교체. 탑승 중에는 `Apply`가 `73`행에서 먼저 반환하므로 탑승자 회전은 지금처럼 운반자를 따른다.

**테스트**

- `LookRulesTests.cs`에 추가: 비트 있음·정지 → 시선 yaw, 비트 없음·정지 → 거짓, 비트 없음·이동 → 이동 yaw, `FaceLookBit == (byte)InputHeldFlags.FaceLook`(이 한 건은 `P2P/` 테스트 폴더에 둔다).
- `P2P/InputSequencerTests.cs`에 추가: `Held = 0x10`이 `ProcessedInputStep.HeldFlags`까지 보존된다.

**와이어 영향**: 바이트 배치 동일, 패킷 38 B 동일. 프로토콜 2 유지. 200 ms 폴백의 0 입력은 `Held = 0`이라 회전하지 않는다.

### 단계 3 — 카메라 보정 (C3~C6)

**수정 `Domain/CameraRig.cs`**

| 멤버 | 내용 |
|---|---|
| `const float NearClip = 0.05f` | 햄스터 반지름 0.115보다 작게 |
| `float CollisionRadius(Animal animal)` | `min(0.2, 캡슐 반지름 × 0.9)`. 강아지 0.2 / 고양이 0.2 / 햄스터 약 0.10. 반지름은 `AnimalCatalog`에 값이 있으면 거기서, 없으면 사양 2쪽 지름의 절반을 상수로 둔다 |
| `bool ShouldHideBody(float distance, float capsuleRadius)` | `distance < capsuleRadius + 0.1` |

**수정 `Level/LocalFollowCamera.cs`**

- `Awake`에서 `m_camera.nearClipPlane = CameraRig.NearClip`. 씬 파일은 고치지 않는다.
- `FindWallDistance`: 반지름을 `CameraRig.CollisionRadius(m_animal)`로. 맞은 콜라이더의 `attachedRigidbody`에 `AnimalMotor`가 있으면 건너뛴다(`TryGetComponent`, 무할당). 상자는 계속 막는다.
- `ApplyVisibility`를 "1인칭이거나 `ShouldHideBody`가 참이면 숨김"으로 바꾸고, 3인칭 분기에서 숨김 여부가 바뀔 때만 호출한다.
- `Bind` 끝에서 `m_input.SetInitialYaw(target.eulerAngles.y)`(단계 1의 C7).

**테스트**: `CameraRigTests.cs`에 추가 — 동물별 `CollisionRadius`가 통로 반폭 0.20 미만(햄스터), `ShouldHideBody` 경계값, `NearClip`이 햄스터 반지름보다 작다.

### 단계 4 — 표시 부드러움 (C1, C2, C9) · 실행 확인 필요

독해로 찾은 문제라 고치기 전후를 Editor에서 눈으로 비교해야 한다. 세 항목은 따로 되돌릴 수 있게 나눠 커밋한다.

1. **C1 클라이언트**: `NetEntity.ApplyPose`(`94-102`행)에서 `m_body.position`·`rotation` 대입 뒤 `m_body.transform.SetPositionAndRotation(...)`도 호출한다. `m_body.position` 대입은 남겨 `AnimalAnimationPresenter`(`61`행)가 읽는 값을 유지한다.
2. **C2 호스트**: `NetEntity.Initialize`(`34-42`행)에서 `m_body.interpolation = isHost ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None`. 프리팹은 고치지 않는다.
3. **C2의 부작용 대비**: 보간을 켜면 kinematic인 탑승자는 보간되지 않아 호스트 화면에서 운반자 위에서 떨릴 수 있다. 재현되면 `RiderMount`에 `SnapVisual()`(탑승자 Transform을 운반자 Transform × `MountOffset`에 맞춤)을 추가하고 `LevelNetSync.Update` 끝에서 호출한다. `LateUpdate`가 아니라 `Update`에 두어 카메라·애니메이션보다 먼저 실행되게 한다. 재현되지 않으면 추가하지 않는다.
4. **C9**: `AnimalAnimationPresenter.cs:157`의 `hit.normal.y >= 0.5f`를 `AnimalMotion.IsWalkable(hit.normal.y, AnimalMotion.MaxSlopeDegrees)`로 교체.

**테스트**: 순수 로직이 없어 EditMode 추가분 없음. 기존 `P2P/ClientInterpolatorTests.cs`는 영향받지 않는다. 확인은 플레이(호스트 1 + 클라이언트 2)로 한다 — 사용자 요청 시에만 실행.

### 단계 5 — 선택 항목 (질문 답에 따라)

- **B8 1인칭 초상**: 기본값은 작업 없음(4절 Q3). 실제 모델 표시를 고르면 전용 레이어 + 보조 카메라 + RenderTexture + `RawImage`가 필요하고 `TagManager`·씬·빌더 변경이 따른다. Editor 의존 작업이다.
- **C8 한 PC 3창 시험**: `LevelNetSync.OnApplicationFocus`(`500-504`행)와 `Awake`(`120`행)의 포커스 정지를 `#if UNITY_WEBGL && !UNITY_EDITOR`로 한정한다. 입력 수집기의 `Application.isFocused` 검사는 유지한다.
- **B7 pitch 동기화**: 기본값은 하지 않음. 하려면 `InputFrame.DismountCount`(현재 항상 0) 자리를 pitch로 재사용하고 `EntityRecord`에 1 B를 더해야 해 스냅숏 크기와 `SemariRtc.jslib` 상수가 바뀐다.

### 변경 파일 요약

| 단계 | 신규 | 수정 |
|---|---|---|
| 1 | `Domain/LookRules.cs`, `Tests/EditMode/LookRulesTests.cs` | `SemariInputCollector.cs`, `LevelHudViewModel.cs`, `LevelHudView.cs`, `SemariLevelLifetimeScope.cs`, `LevelHudViewModelTests.cs` |
| 2 | — | `InputFrame.cs`, `LookRules.cs`, `SemariInputCollector.cs`, `LevelNetSync.cs`, `AnimalMotor.cs`, `LookRulesTests.cs`, `P2P/InputSequencerTests.cs` |
| 3 | — | `CameraRig.cs`, `LocalFollowCamera.cs`, `CameraRigTests.cs` |
| 4 | — | `NetEntity.cs`, `AnimalAnimationPresenter.cs`, (조건부) `RiderMount.cs`, `LevelNetSync.cs` |

Inspector 연결, 새 직렬화 필드, 새 `func_` 버튼은 단계 1~4에 없다.

## 4. 열린 질문과 권장 기본값

답이 없으면 기본값으로 진행한다.

| # | 질문 | 권장 기본값 | 이유 |
|---|---|---|---|
| Q1 | 커서를 어떻게 잠그고 푸는가 | 플레이 시작 시 자동 잠금, `Esc`로 해제, 화면(UI 아닌 곳) 클릭으로 재잠금 | 브라우저가 Esc 해제와 클릭 잠금을 강제하므로 세 플랫폼에서 같은 조작이 된다 |
| Q2 | 1인칭에서 몸이 시선을 따라야 하는가. 고개 상하도 보여야 하는가 | 1인칭일 때만 몸이 시선 yaw를 따른다. 3인칭은 이동 방향 유지. pitch는 동기화하지 않는다 | yaw는 `Held` 빈 비트로 와이어 변경 없이 된다. pitch는 스냅숏 크기가 바뀌고 머리 본 회전 작업이 따로 든다 |
| Q3 | 1인칭 좌하단 "캐릭터 표시"를 무엇으로 하는가 | 지금의 동물 이름 패널 유지 | 실제 모델 표시는 레이어·씬·설정 변경이 필요해 별도 단계가 맞다 |
| Q4 | 이모지 카드 단축키 | `1`~`4` (따봉 / X / 위쪽 / 물음표), 화면 버튼도 유지 | 커서를 잠그면 버튼을 누를 수 없다. 사양 3쪽은 키 배치를 제안 수준으로 둔다 |
| Q5 | 마우스 감도 설정 화면이 필요한가 | 필요 없음. 상수 0.1 유지 | 설정 UI는 요청에 없다. 상수를 `LookRules` 한 곳에 모아 두면 나중에 붙이기 쉽다 |
| Q6 | 한 PC에서 창 3개로 시험할 수 있어야 하는가 | 예. 포커스 정지를 WebGL 빌드로 한정(단계 5) | 지금은 호스트 창이 포커스를 잃으면 전원이 멈춰 한 PC 시험이 불가능하다. 설계 문서의 근거는 브라우저 탭 비활성뿐이다 |
| Q7 | 3인칭 pitch 범위를 좁힐 것인가 | 현재 ±80° 유지 | 바닥 쪽은 벽 클램프와 단계 3의 몸 숨김으로 처리된다 |

## 5. 검증 기록

| 항목 | 상태 |
|---|---|
| Unity 컴파일 | `not_run` (문서만 변경, `N/A`) |
| EditMode 테스트 | `not_run` |
| 플레이 확인(호스트 1 + 클라이언트 2, 세 동물 × 두 시점) | `not_run` |
| WebGL 포인터 잠금 확인 | `not_run` |
| 하네스 린트 | `not_run` |

구현 뒤 사용자가 요청하면 실행할 확인 목록

1. Editor 컴파일(`unity command recompile`, 작업 루트 물리 경로 지정).
2. EditMode: `LookRulesTests`, `CameraRigTests`, `LevelHudViewModelTests`, `InputSequencerTests`.
3. 플레이: 동물 3종 × 1·3인칭에서 이동·점프·시점 회전, 햄스터 탑승·하차, 낙하 리스폰, 클리어 패널에서 커서 해제, 로비 복귀 후 커서 표시.
4. 원격 화면: 1인칭 플레이어가 제자리에서 돌 때 몸이 같이 도는지.
5. 햄스터 3인칭으로 전용 통로 통과 시 카메라가 벽 안에 머무는지.

## 6. 구현 기록 (단계 1~4, 2026-11-11)

적용 기본값: Q1(시작 시 자동 잠금, Esc 해제, UI 밖 클릭 재잠금, 클리어·중단으로 Playing이 아니면 해제), Q2(1인칭만 몸이 시선 yaw 추종, pitch 비동기화), Q3(좌하단 동물 이름 패널 유지), Q4(숫자 1~4 이모지, 버튼 유지), Q5(감도 0.1 상수), Q7(±80°). 단계 5는 하지 않았다.

| 단계 | 변경 |
|---|---|
| 1 | 신규 `Domain/LookRules.cs`·`LookRulesTests.cs`. `SemariInputCollector`(커서 잠금 상태 기계, 잠금 중에만 시점 delta, `SetLookCapture`·`SetInitialYaw`·`SetFirstPerson`, 비활성·파괴 시 커서 원복), `LevelHudViewModel`(`LookCaptureRequested`·`RequestLookCapture`), `LevelHudView`(Esc·클릭·1~4), `SemariLevelLifetimeScope`(연결·해제), `LocalFollowCamera.Bind`(스폰 방향 yaw), `LevelHudViewModelTests` |
| 2 | `InputHeldFlags.FaceLook = 1 << 4`(바이트 배치·프로토콜 2 불변), 수집기 held 비트, `LevelNetSync.ApplyCameraMode` → `SetFirstPerson`, `AnimalMotor` 몸 회전을 `LookRules.TryBodyYaw`로. `P2P/InputSequencerTests`에 비트 보존·상수 일치 |
| 3 | `CameraRig`(NearClip 0.05, `CapsuleRadius`, `CollisionRadius`, `ShouldHideBody`), `LocalFollowCamera`(near clip, 동물별 검사 반지름, 동물 콜라이더 제외, 몸 숨김), `CameraRigTests` |
| 4 | `NetEntity.ApplyPose`가 Transform도 즉시 대입(C1), `NetEntity.Initialize` 호스트 Rigidbody 보간(C2), `RiderMount.SnapVisual` + `LevelNetSync.Update` 호스트 호출(보간으로 생기는 탑승자 뒤처짐 대비 — 코드상 확실해 조건 없이 추가), `AnimalAnimationPresenter` 접지 40°(C9) |

검증: 단계마다 전용 Editor 컴파일 `failed=false`. EditMode `Semari.Tests.EditMode` 전체 339개 통과(실패 0, 스킵 0). WebGL 포인터 잠금, 호스트 1 + 클라이언트 2 플레이, 표시 부드러움 체감, 통로 안 카메라, PlayMode, 하네스 린트는 `not_run`.

남은 위험: 호스트 보간을 켠 동적 Rigidbody는 리스폰·하차 Teleport가 한 프레임 동안 이전 위치에서 미끄러져 보일 수 있다. WebGL에서 `Cursor.lockState` getter 동작은 확인하지 않았다.
