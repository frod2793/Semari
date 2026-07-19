# Player-Centered Rotating Minimap Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `GameScene`을 베이크한 정적 평면도 위에서 로컬 플레이어를 중앙에 고정하고, 진행 방향에 따라 지도·원격 플레이어·이모지 마커가 함께 회전하는 미니맵을 구현한다.

**Architecture:** 에디터 베이커가 PNG와 `MinimapMapDefinition`을 같은 경계 정보로 생성한다. 런타임은 순수 `MinimapProjection` 정책으로 월드 XZ를 플레이어 중심 UI 좌표로 변환하고, ViewModel은 월드 상태만 제공하며 View는 지도와 마커의 UI 표현만 담당한다.

**Tech Stack:** Unity 6000.3.19f1, C#, UGUI, VContainer, Fusion, NUnit/Unity Test Framework

---

## 파일 구조

- `Assets/_Game/Scripts/Data/MinimapMapDefinition.cs`: 베이크된 Sprite, 중심, 크기, 북쪽과 확대 배율 데이터
- `Assets/_Game/Scripts/00_Systems/MinimapProjection.cs`: 할당 없는 월드→미니맵 순수 변환 정책
- `Assets/_Game/Scripts/99_Editor/MinimapMapBaker.cs`: `GameScene` 정사영 촬영, PNG 임포트, 정의 자산 갱신
- `Assets/_Game/Scripts/Data/InGameHUDDTO.cs`: 월드 위치 기반 마커 DTO 계약
- `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`: 플레이어·이모지 월드 상태 전달
- `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`: 지도 이동·회전, 마커 투영·숨김·만료
- `Assets/_Game/Scenes/GameScene.unity`: 정의 자산, 지도 이미지, 마스크와 마커 직렬화 연결
- `Assets/_Game/Tests/EditMode/MinimapProjectionTests.cs`: 좌표·회전·경계 순수 정책 테스트
- `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`: 생성 자산 및 씬 배선 계약
- `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`: 실제 플레이어 이동·회전과 UI 통합 검증

### Task 1: 맵 정의와 좌표 투영 정책

**Files:**
- Create: `Assets/_Game/Scripts/Data/MinimapMapDefinition.cs`
- Create: `Assets/_Game/Scripts/Data/MinimapMapDefinition.cs.meta`
- Create: `Assets/_Game/Scripts/00_Systems/MinimapProjection.cs`
- Create: `Assets/_Game/Scripts/00_Systems/MinimapProjection.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/MinimapProjectionTests.cs`
- Create: `Assets/_Game/Tests/EditMode/MinimapProjectionTests.cs.meta`

- [ ] **Step 1: 좌표 정책 실패 테스트 작성**

`MinimapProjectionTests`에 다음 계약을 작성한다.

```csharp
[TestCase(0.0f, 0.0f, 10.0f, 10.0f, 0.0f)]
[TestCase(90.0f, 10.0f, 0.0f, 0.0f, -10.0f)]
[TestCase(180.0f, 0.0f, -10.0f, -10.0f, 0.0f)]
[TestCase(270.0f, -10.0f, 0.0f, 0.0f, 10.0f)]
public void Project_UnityYaw_MapsForwardUpAndRightRight(
    float heading, float forwardX, float forwardZ, float rightX, float rightZ)
{
    var bounds = new MinimapWorldBounds(Vector2.zero, new Vector2(100.0f, 100.0f));
    MinimapProjectionResult forward = MinimapProjection.Project(
        new Vector2(forwardX, forwardZ), Vector2.zero, heading, 0.0f, bounds, 1.0f, new Vector2(100.0f, 100.0f));
    MinimapProjectionResult right = MinimapProjection.Project(
        new Vector2(rightX, rightZ), Vector2.zero, heading, 0.0f, bounds, 1.0f, new Vector2(100.0f, 100.0f));

    Assert.AreEqual(0.0f, forward.AnchoredPosition.x, 0.01f);
    Assert.AreEqual(10.0f, forward.AnchoredPosition.y, 0.01f);
    Assert.AreEqual(10.0f, right.AnchoredPosition.x, 0.01f);
    Assert.AreEqual(0.0f, right.AnchoredPosition.y, 0.01f);
}

[Test]
public void Project_OutsideViewport_ReturnsInvisibleWithoutClamping()
{
    var bounds = new MinimapWorldBounds(Vector2.zero, new Vector2(100.0f, 80.0f));
    MinimapProjectionResult result = MinimapProjection.Project(
        new Vector2(40.0f, 0.0f), Vector2.zero, 0.0f, bounds, 10.0f, new Vector2(100.0f, 100.0f));

    Assert.IsFalse(result.IsVisible);
    Assert.Greater(result.AnchoredPosition.x, 50.0f);
}
```

- [ ] **Step 2: EditMode 테스트를 실행해 RED 확인**

```bash
Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode \
  -testFilter GW_Devpirot.Tests.MinimapProjectionTests \
  -testResults /tmp/gw-minimap-projection-red.xml -logFile /tmp/gw-minimap-projection-red.log
```

Expected: `MinimapProjection`과 관련 타입이 없어 컴파일 실패 또는 테스트 실패.

- [ ] **Step 3: 정의와 순수 정책 최소 구현**

```csharp
[CreateAssetMenu(menuName = "GW Devpirot/Minimap/Map Definition")]
public sealed class MinimapMapDefinition : ScriptableObject
{
    [SerializeField] private Sprite m_mapSprite;
    [SerializeField] private Vector2 m_worldCenter;
    [SerializeField] private Vector2 m_worldSize = Vector2.one;
    [SerializeField] private float m_northRotation;
    [SerializeField, Min(0.1f)] private float m_defaultZoom = 10.0f;

    public Sprite MapSprite => m_mapSprite;
    public Vector2 WorldCenter => m_worldCenter;
    public Vector2 WorldSize => m_worldSize;
    public float NorthRotation => m_northRotation;
    public float DefaultZoom => m_defaultZoom;
    public bool IsValid => m_mapSprite != null && m_worldSize.x > 0.0f && m_worldSize.y > 0.0f;
}
```

`MinimapProjection.Project`는 `Quaternion.Euler`을 사용하지 않고 `Mathf.Sin/Cos`로 XZ 오프셋을 `+(heading + northRotation)`만큼 양의 수학 2D 회전한다. Unity yaw 0도의 `+Z` 전방과 yaw 90도의 `+X` 전방을 UI `+Y`로 옮기기 위한 축 변환이다. 사용자 시각상 지도는 플레이어 회전의 반대로 움직이지만 RectTransform/투영 수치 공식의 부호는 양수다. `world - bounds.Center`와 `local - bounds.Center`를 각각 계산한 뒤 차를 구해 베이크 중심이 translation invariance로 상쇄됨을 명시한다. `viewportHalfSize`를 넘으면 `IsVisible=false`로 반환하며 좌표를 Clamp하지 않는다.

- [ ] **Step 4: 대상 테스트 GREEN 확인**

Task 1 Step 2와 같은 명령을 실행한다.

Expected: 모든 `MinimapProjectionTests` PASS.

- [ ] **Step 5: 커밋**

```bash
git add -- Assets/_Game/Scripts/Data/MinimapMapDefinition.cs* \
  Assets/_Game/Scripts/00_Systems/MinimapProjection.cs* \
  Assets/_Game/Tests/EditMode/MinimapProjectionTests.cs*
git commit -m '미니맵 좌표 투영 정책 추가'
```

### Task 2: GameScene 탑다운 베이커

**Files:**
- Create: `Assets/_Game/Scripts/99_Editor/MinimapMapBaker.cs`
- Create: `Assets/_Game/Scripts/99_Editor/MinimapMapBaker.cs.meta`
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`

- [ ] **Step 1: 베이커 API와 출력 계약 실패 테스트 작성**

```csharp
[Test]
public void MinimapBakeOutputs_ExistAndUseMatchingDefinition()
{
    Assert.IsTrue(File.Exists("Assets/_Game/Art_2D/Minimap/GameSceneMinimap.png"));
    MinimapMapDefinition definition = AssetDatabase.LoadAssetAtPath<MinimapMapDefinition>(
        "Assets/_Game/Data/Minimap/GameSceneMinimapDefinition.asset");
    Assert.IsNotNull(definition);
    Assert.IsNotNull(definition.MapSprite);
    Assert.Greater(definition.WorldSize.x, 0.0f);
    Assert.Greater(definition.WorldSize.y, 0.0f);
}
```

- [ ] **Step 2: 계약 테스트 RED 확인**

PlayMode 자산 계약 fixture에서 위 테스트만 실행한다.

Expected: PNG와 정의 자산이 없어 FAIL.

- [ ] **Step 3: 베이커 구현**

`MinimapMapBaker`에 메뉴와 CI 진입점을 제공한다.

```csharp
[MenuItem("GW_Devpirot/Minimap/Bake GameScene Minimap")]
public static void BakeFromMenu() => BakeGameScene();

public static void BakeGameScene()
{
    // GameScene을 Additive로 열고 Map_OBJ 하위 Renderer bounds를 결합한다.
    // 임시 정사영 카메라와 RenderTexture를 생성한다.
    // PNG를 저장하고 TextureImporter를 Sprite/Single/Clamp/무압축으로 설정한다.
    // 같은 bounds로 MinimapMapDefinition을 생성 또는 갱신한다.
    // finally에서 카메라, RenderTexture와 열린 씬을 정리한다.
}
```

촬영 경계는 `Map_OBJ` 하위의 활성 `Renderer.bounds`를 결합하고 XZ에 2m 여백을 더한다. 카메라는 경계 중심 위에서 아래를 향하고 `orthographicSize = max(size.x, size.y) * 0.5f`로 설정한다. PNG는 1024×1024 RGBA로 생성한다.

- [ ] **Step 4: 베이크 실행**

```bash
Unity -batchmode -nographics -projectPath . \
  -executeMethod GW_Devpirot.Editor.MinimapMapBaker.BakeGameScene \
  -quit -logFile /tmp/gw-minimap-bake.log
```

Expected: PNG, PNG.meta, Definition.asset, Definition.asset.meta 생성. 로그에 중심과 XZ 크기 출력.

- [ ] **Step 5: 계약 테스트 GREEN 확인**

Expected: 생성 자산과 정의 값 계약 PASS.

- [ ] **Step 6: 커밋**

```bash
git add -- Assets/_Game/Scripts/99_Editor/MinimapMapBaker.cs* \
  Assets/_Game/Art_2D/Minimap/GameSceneMinimap.png* \
  Assets/_Game/Data/Minimap/GameSceneMinimapDefinition.asset* \
  Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs
git commit -m 'GameScene 미니맵 베이커 추가'
```

### Task 3: ViewModel 월드 상태 계약

**Files:**
- Modify: `Assets/_Game/Scripts/Data/InGameHUDDTO.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- Modify: `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`

- [ ] **Step 1: ViewModel 실패 테스트 작성**

테스트 runner에 로컬·원격 `NetworkPlayerInfo`를 배치하고 이벤트를 캡처한다.

```csharp
Assert.AreEqual(localTransform.position.x, markers[localIndex].WorldX);
Assert.AreEqual(localTransform.position.z, markers[localIndex].WorldZ);
Assert.AreEqual(localTransform.eulerAngles.y, state.LocalHeadingDegrees, 0.01f);
Assert.IsTrue(markers[localIndex].IsLocalPlayer);
```

- [ ] **Step 2: 대상 테스트 RED 확인**

Expected: DTO에 월드 좌표와 로컬 방향 계약이 없어 FAIL.

- [ ] **Step 3: DTO와 ViewModel 최소 변경**

```csharp
public struct MinimapMarkerDTO
{
    public float WorldX;
    public float WorldZ;
    public bool IsLocalPlayer;
    public bool IsActive;
}

public struct MinimapFrameDTO
{
    public float LocalWorldX;
    public float LocalWorldZ;
    public float LocalHeadingDegrees;
}
```

`k_MinimapHalfExtent`, `NormalizedX/Y`와 ViewModel의 Clamp를 제거한다. `UpdateMinimap`은 월드 좌표를 고정 버퍼에 기록하고 로컬 플레이어의 위치·회전을 `MinimapFrameDTO`로 이벤트에 함께 전달한다. 이모지 이벤트도 정규화 좌표가 아니라 월드 XZ를 전달한다.

- [ ] **Step 4: 대상 테스트 GREEN 확인**

Expected: 월드 상태와 로컬 방향 계약 PASS.

- [ ] **Step 5: 커밋**

```bash
git add -- Assets/_Game/Scripts/Data/InGameHUDDTO.cs \
  Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs \
  Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs
git commit -m '미니맵 월드 상태 전달 계약 적용'
```

### Task 4: 플레이어 중심 회전 UI

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`
- Modify: `Assets/_Game/Scenes/GameScene.unity`
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

- [ ] **Step 1: UI 배선과 동작 실패 테스트 작성**

자산 계약 테스트에서 `InGameHUDView`의 다음 직렬화 필드가 유효한지 검사한다.

```text
m_minimapDefinition
m_minimapMapImage
m_minimapViewport
m_minimapContent
m_localPlayerMarker
m_playerMarkers[8]
m_emojiMapMarker
```

PlayMode 테스트는 로컬 플레이어를 이동·회전하고 다음을 확인한다.

```csharp
Assert.AreEqual(Vector2.zero, localMarker.anchoredPosition, 0.01f);
Assert.AreEqual(90.0f, mapContent.localEulerAngles.z, 0.5f);
Assert.AreEqual(expectedRemotePosition, remoteMarker.anchoredPosition, 1.0f);
```

- [ ] **Step 2: 대상 테스트 RED 확인**

Expected: 정의·지도·마스크 필드와 회전 동작이 없어 FAIL.

- [ ] **Step 3: View 구현**

`InGameHUDView`는 `MinimapProjection.Project`만 사용해 마커를 배치한다. 로컬 마커는 `(0,0)`에 고정한다. 지도 이미지는 월드 전체 크기와 확대 배율에 맞는 `sizeDelta`를 사용하고, 로컬 위치 오프셋을 적용한 뒤 Unity XZ yaw를 UI XY로 변환하는 수치 계약에 따라 콘텐츠 루트에 `+(heading + northRotation)`을 적용한다. 사용자 시각상 지도 이동은 플레이어 회전의 반대이며, 원격 마커와 이모지 마커는 콘텐츠와 중복 회전하지 않도록 하나의 좌표계만 선택한다.

누락 정의·Sprite·무효 크기는 상태 전환 시 한 번만 경고하고 단색 배경으로 폴백한다. 이모지 마커는 `Time.unscaledTime + 5.0f`에 만료되며 Tick 또는 View 갱신에서 비활성화한다.

- [ ] **Step 4: GameScene 배선**

- `MinimapPanel` 아래 `RectMask2D`가 있는 viewport를 둔다.
- `MinimapContent` 아래 첫 자식으로 평면도 `Image`를 둔다.
- 로컬 방향 화살표는 viewport 중앙의 콘텐츠 밖에 둔다.
- 기존 원격 8인 마커와 이모지 마커를 유지한다.
- `GameSceneMinimapDefinition.asset`을 `InGameHUDView`에 연결한다.

- [ ] **Step 5: 대상 테스트 GREEN 확인**

Expected: 배선 계약과 실제 이동·90도 회전 테스트 PASS.

- [ ] **Step 6: 커밋**

```bash
git add -- Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs \
  Assets/_Game/Scenes/GameScene.unity \
  Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs \
  Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
git commit -m '플레이어 중심 회전 미니맵 연결'
```

### Task 5: 전체 회귀와 시각 검수

**Files:**
- Modify only if a verified defect is found in Tasks 1-4 files.

- [ ] **Step 1: EditMode 대상 테스트 실행**

```bash
Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode \
  -testFilter 'GW_Devpirot.Tests.MinimapProjectionTests;GW_Devpirot.Tests.InGameHUDLogicTests' \
  -testResults /tmp/gw-minimap-editmode.xml -logFile /tmp/gw-minimap-editmode.log
```

Expected: 모두 PASS.

- [ ] **Step 2: PlayMode 대상 테스트 실행**

```bash
Unity -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode \
  -testFilter 'GW_Devpirot.Tests.FeatureAssetContractPlayModeTests;GW_Devpirot.Tests.InventoryLogicPrecisionTest' \
  -testResults /tmp/gw-minimap-playmode.xml -logFile /tmp/gw-minimap-playmode.log
```

Expected: 모두 PASS.

- [ ] **Step 3: Unity 스크립트 컴파일과 하네스 검사**

```bash
bash .agents/scripts/lint/check-harness.sh --project-root .
git diff --check
```

Expected: 하네스 오류 0, whitespace 오류 0. 기존 경고 증가는 변경 파일의 실제 위반인지 확인한다.

- [ ] **Step 4: 시각 검수**

Unity에서 Single 모드로 GameScene을 실행하고 다음 기준점을 확인한다.

```text
맵 중심: 로컬 마커 중앙
동쪽 이동: 회전 0도에서 원격/이모지 마커 오른쪽
북쪽 이동: 회전 0도에서 위쪽
로컬 90도 회전: 지도와 원격 마커가 반대 방향 90도 회전
외곽 이동: 지도 구조와 마커가 같은 위치이며 화면 밖 마커는 숨김
```

Expected: 평면도 벽·통로와 플레이어/이모지 마커 위치가 일치한다.

- [ ] **Step 5: 변경 범위 확인**

```bash
git status --short
git diff --name-only 890d837..HEAD
```

Expected: 설계·계획 및 미니맵 관련 스크립트, 테스트, 생성 자산, `GameScene.unity`만 포함. 폰트와 서드파티 자산은 0건.

- [ ] **Step 6: 검증 수정 커밋**

검증 중 코드 수정이 있을 때만 관련 파일을 좁게 스테이징한다.

```bash
git add -- Assets/_Game/Scripts/Data/MinimapMapDefinition.cs \
  Assets/_Game/Scripts/00_Systems/MinimapProjection.cs \
  Assets/_Game/Scripts/99_Editor/MinimapMapBaker.cs \
  Assets/_Game/Scripts/Data/InGameHUDDTO.cs \
  Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs \
  Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs \
  Assets/_Game/Tests/EditMode/MinimapProjectionTests.cs \
  Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs \
  Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs \
  Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs \
  Assets/_Game/Scenes/GameScene.unity
git commit -m '회전 미니맵 통합 검증 보완'
```

---

## Final Review Gate

- 평면도 PNG와 `MinimapMapDefinition`이 같은 베이크 실행의 경계를 사용한다.
- ViewModel에 맵 크기나 UI 픽셀 좌표 책임이 남아 있지 않다.
- 지도·원격 플레이어·이모지 마커가 하나의 투영 공식을 사용한다.
- 로컬 플레이어는 중앙에 고정되고 진행 방향은 위쪽이다.
- 화면 밖 마커를 Clamp하지 않고 숨긴다.
- 정의 누락·무효 크기·로컬 플레이어 미준비가 예외나 로그 스팸을 만들지 않는다.
- EditMode, PlayMode, Unity 컴파일, 하네스와 `git diff --check` 결과를 현재 HEAD에서 확인한다.
- 원본 작업 트리의 폰트·서드파티·기존 `GameScene` 미커밋 변경을 포함하지 않는다.
