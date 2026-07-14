# GW_Devpirot 적용 최적화 기법 현황

- 작성자: 윤승종
- 점검일: 2026-07-14
- Unity 버전: 6000.3.16f1
- 대상 플랫폼: Standalone PC, Mobile
- 점검 범위: URP, Player Settings, 카메라, 모델 임포터, 런타임 스크립트

---

## 1. 문서 목적

본 문서는 `GW_Devpirot` 프로젝트에 실제로 적용된 최적화 기법과 플랫폼별 차이를 기록한다.

설정값이 존재하는 것만으로 적용 완료로 판단하지 않으며, 기능이 작동하기 위한 전제조건까지 충족한 경우에만 `적용`으로 분류한다. 설정은 존재하지만 일부 전제조건이 누락된 경우 `부분 적용`, 설정 또는 대상 에셋이 없는 경우 `미적용`으로 분류한다.

Profiler 측정이 필요한 항목은 설정 적용 여부와 실제 성능 개선 여부를 구분하여 기록한다.

---

## 2. 적용 현황 요약

| 최적화 기법 | PC | Mobile | 판정 요약 |
|---|---|---|---|
| SRP Batcher | 적용 | 적용 | URP 에셋에서 활성화 |
| Dynamic Batching 비활성화 | 적용 | 적용 | URP 에셋에서 비활성화 |
| Static Batching 비활성화 | 적용 | 확인 필요 | Standalone 설정은 명시적으로 비활성화 |
| GPU Resident Drawer | 적용 | 미적용 | PC는 Instanced Drawing, Mobile은 Disabled |
| BRG Shader Stripping Keep | 적용 | 공통 | Graphics Settings 실행값 `KeepAll` 확인 |
| GPU Occlusion Culling | 적용 | 미적용 | PC URP 및 GameScene 카메라에서 활성화 |
| Render Scale 최적화 | 적용 | 적용 | PC 0.7, Mobile 0.8 |
| STP 업스케일링 | 부분 적용 | 미적용 | PC에서 선택됐지만 Render Graph와 TAA 조건 미충족 |
| LOD Cross Fade | 적용 | 적용 | 두 URP 에셋에서 활성화 |
| Mesh LOD | 미적용 | 미적용 | 생성된 Mesh LOD 및 LODGroup 없음 |
| 프레임 루프 Zero Allocation | 대체로 적용 | 공통 | 직접적인 LINQ, 참조형 `new`, `foreach` 없음 |
| UniTask 비동기 처리 | 부분 적용 | 공통 | UniTask는 사용 중이나 일부 경로에 CancellationToken 누락 |
| DOTween 트윈 처리 | 적용 | 공통 | UI 및 카메라 연출에 사용 |
| 코루틴 제거 | 부분 적용 | 공통 | 디버그 투사체 자동 테스트에 코루틴 잔존 |
| Fusion 네트워크 물리 보간 | 적용 | 공통 | 물리 루트와 시각 보간 타깃 분리, 클라이언트 SyncTransforms 적용 |

---

## 3. 렌더링 최적화

### 3.1 SRP Batcher

#### 적용 상태

- PC: 적용
- Mobile: 적용

SRP Batcher는 동일 셰이더 Variant를 사용하는 머티리얼의 CPU 렌더링 준비 비용을 줄인다. 프로젝트 URP 에셋에서 SRP Batcher가 활성화되어 있다.

#### 검증 파일

- `Assets/_Game/Settings/PC_RPAsset.asset`
- `Assets/_Game/Settings/Mobile_RPAsset.asset`

#### 주의사항

실제 배칭 효율은 머티리얼 수, 셰이더 Variant 구성 및 `MaterialPropertyBlock` 사용 방식에 따라 달라진다. Frame Debugger와 Rendering Profiler를 사용한 런타임 검증이 필요하다.

### 3.2 GPU Resident Drawer

#### 적용 상태

- PC: 적용
- Mobile: 미적용

PC URP 에셋의 `GPU Resident Drawer Mode`는 `Instanced Drawing`으로 설정되어 있다. 반복 렌더러 데이터를 GPU 메모리에 상주시켜 CPU의 드로우 제출 비용을 줄이는 구성이다.

관련 전제조건도 다음과 같이 충족한다.

- Batch Renderer Group Shader Stripping: `KeepAll`
- Standalone Static Batching: 비활성화
- PC Dynamic Batching: 비활성화

Mobile URP 에셋은 GPU Resident Drawer가 비활성화되어 있다. 모바일에서는 GPU 및 그래픽 API 호환성과 메모리 사용량을 실기기에서 측정한 뒤 적용 여부를 결정한다.

#### 검증 파일

- `Assets/_Game/Settings/PC_RPAsset.asset`
- `Assets/_Game/Settings/Mobile_RPAsset.asset`
- `ProjectSettings/GraphicsSettings.asset`
- `ProjectSettings/ProjectSettings.asset`

### 3.3 GPU Occlusion Culling

#### 적용 상태

- PC: 적용
- Mobile: 미적용

PC URP 에셋에서 GPU Resident Drawer 카메라 오클루전 컬링이 활성화되어 있고, GameScene 카메라의 Occlusion Culling도 활성화되어 있다.

이 프로젝트의 실내 구조처럼 벽과 방으로 시야가 자주 차단되는 환경에서는 적용 가치가 높다. 단, 설정 활성화가 곧 성능 향상을 보장하지는 않으므로 Rendering Debugger와 GPU Profiler로 컬링 이득을 확인해야 한다.

#### 검증 파일

- `Assets/_Game/Settings/PC_RPAsset.asset`
- `Assets/_Game/Scenes/GameScene.unity`

### 3.4 Render Scale

#### 적용 상태

- PC: 0.7
- Mobile: 0.8

두 플랫폼 모두 내부 렌더링 해상도를 출력 해상도보다 낮춰 GPU 픽셀 처리 부하를 줄인다.

PC는 더 낮은 0.7을 사용하므로 업스케일러의 정상 작동 여부와 화면 품질 검증이 중요하다. Mobile은 0.8과 Automatic Upscaling Filter를 사용한다.

#### 검증 파일

- `Assets/_Game/Settings/PC_RPAsset.asset`
- `Assets/_Game/Settings/Mobile_RPAsset.asset`

### 3.5 STP 업스케일링

#### 적용 상태

- PC: 부분 적용
- Mobile: 미적용

PC URP 에셋에는 `Spatial-Temporal Post-Processing`이 선택되어 있다. 그러나 현재 다음 전제조건이 충족되지 않았다.

- Universal Render Pipeline Global Settings의 Render Graph 비활성화
- GameScene 카메라 Anti-Aliasing이 `None`
- GameScene 카메라 Post Processing 비활성화

현재 URP 구현에서는 Render Graph가 비활성화되어 있으면 STP를 지원하지 않는 것으로 판단하여 Automatic 필터로 폴백한다. 따라서 PC의 STP는 선택값만 존재하며 실제 적용 완료 상태가 아니다.

#### 검증 파일

- `Assets/_Game/Settings/PC_RPAsset.asset`
- `Assets/_Game/Settings/UniversalRenderPipelineGlobalSettings.asset`
- `Assets/_Game/Scenes/GameScene.unity`

#### 적용 전 검증 항목

1. Render Graph 활성화 후 커스텀 렌더 패스 호환성 확인
2. GameScene 카메라 TAA 적용
3. 움직이는 렌더러의 Motion Vector 생성 확인
4. 커스텀 셰이더의 MotionVectors 패스 확인
5. 고스팅, 번짐, 깜빡임 확인
6. STP Upscale 및 History Copy GPU 시간 측정

### 3.6 LOD Cross Fade

#### 적용 상태

- PC: 적용
- Mobile: 적용

PC와 Mobile URP 에셋 모두 LOD Cross Fade를 활성화하고 있다. 다만 현재 실제 LODGroup이나 Mesh LOD가 존재하지 않으므로, LOD 에셋이 추가되기 전까지 체감 효과는 제한적이다.

### 3.7 Mesh LOD

#### 적용 상태

- PC: 미적용
- Mobile: 미적용

점검 결과는 다음과 같다.

- `generateMeshLods: 1` 모델: 0개
- `LODGroup`이 직렬화된 씬 또는 프리팹: 0개
- 확인된 Mesh LOD 지원 모델 메타: 모두 `generateMeshLods: 0`

PC의 GPU Resident Drawer가 활성화되어 있으므로 Mesh LOD의 전제조건은 일부 마련되어 있다. 바위, 수목, 둥근 환경 프롭처럼 형태 단순화에 적합한 모델부터 선별 적용한다.

길쭉하거나 실루엣 변화가 큰 구조물과 플레이어가 가까이서 관찰하는 중요 에셋은 수동 LODGroup을 우선 검토한다.

---

## 4. C# 런타임 최적화

### 4.1 프레임 루프 할당 방지

#### 적용 상태

- 대체로 적용

`Update`, `LateUpdate`, `FixedUpdate` 및 주요 `FixedUpdateNetwork`를 정적 검사한 결과, 프레임 루프 본문에 직접적인 LINQ, 참조형 객체 생성 또는 `foreach` 사용은 확인되지 않았다.

현재 확인된 주요 프레임 루프는 다음 역할만 수행한다.

- 입력 상태 읽기
- 카메라 Transform 계산
- UI ESC 입력 확인
- Fusion 네트워크 상태 갱신
- Rigidbody 중력 및 투척 물리 적용

#### 엄격한 규칙 기준 예외

`NetworkObjectGravity.FixedUpdateNetwork()`에서 `new Vector3(...)`가 사용된다. `Vector3`는 값 타입이므로 관리 힙 GC 할당은 발생하지 않지만, 프레임 루프 내 `new` 키워드를 문자 그대로 금지하는 내부 규칙에는 부합하지 않는다.

#### 잔여 검증

정적 검사는 호출된 내부 메서드의 런타임 할당까지 완전히 증명하지 못한다. Unity Profiler의 `GC Alloc` 컬럼과 Deep Profile을 사용해 실제 프레임 할당을 확인해야 한다.

### 4.2 반복문 최적화

#### 적용 상태

- 빈번한 프레임 루프: 적용
- 이벤트 및 초기화 경로: `foreach` 사용 중

프레임마다 실행되는 주요 루프에서는 `foreach`를 사용하지 않는다. 프로젝트에 존재하는 `foreach`는 주로 초기화, 플레이어 목록 변경, 드롭 처리, 부착물 관리 등 이벤트 기반 경로에 위치한다.

이벤트 기반 경로의 `foreach`는 호출 빈도와 컬렉션 타입을 기준으로 개별 판단한다. 모든 `foreach`를 기계적으로 `for`로 변경하지 않는다.

### 4.3 UniTask와 CancellationToken

#### 적용 상태

- UniTask: 적용
- CancellationToken: 부분 적용

네트워크 초기화, 플레이어 스폰, UI ViewModel 초기화 및 로딩 애니메이션에 UniTask를 사용한다. 다수의 View 생명주기 비동기 작업은 CancellationToken을 사용한다.

다음 경로에는 취소 토큰 보강이 필요하다.

- `NetworkCharacterBridge.InitializeBridgeAsync()`
- `NetworkManager.JoinRandomSession()`
- `NetworkManager.InitializeRunnerAsync()`의 지연 처리

오브젝트 파괴 또는 씬 전환 중 비동기 작업이 계속되지 않도록 `GetCancellationTokenOnDestroy()` 또는 주입된 Lifetime Token을 사용한다.

### 4.4 잔존 코루틴

#### 적용 상태

- 부분 적용

`DecalAutoTester`에는 다음 코루틴 경로가 남아 있다.

- `StartCoroutine(TestRoutine())`
- `IEnumerator TestRoutine()`
- 반복문 내부 `new WaitForSeconds(...)`

디버그 자동 테스트 기능이지만 런타임 어셈블리에 포함되므로 UniTask와 CancellationToken 기반으로 전환하거나 Editor 전용 코드로 격리하는 것이 적절하다.

### 4.5 DOTween

#### 적용 상태

- 적용

DOTween은 다음 연출에서 사용한다.

- 로비 패널 열기 및 버튼 피드백
- 인게임 상호작용 UI 페이드 및 스케일
- 인게임 이모지 피드 연출
- 시계 경고 연출
- 로컬 카메라 높이 전환

View 파괴 시 Tween Kill 처리가 포함된 경로가 확인된다. 신규 Tween은 대상 오브젝트 생명주기와 독립적으로 잔존하지 않도록 `DOKill` 또는 Tween 참조 해제를 유지한다.

### 4.6 Fusion 네트워크 물리 보간

#### 적용 상태

- 적용

`NetworkRigidbody3D`가 있는 프롭과 카드에서 물리 루트와 시각 렌더러를 분리하고, 렌더러가 포함된 자식 Transform을 `Interpolation Target`으로 지정했다.

적용 대상은 다음과 같다.

- `NetworkCrate.prefab`
- `NetworkBarrel.prefab`
- `Throw_Card.prefab`
- `world_card.prefab`
- GameScene 직접 배치 네트워크 물리 사물 9개

Unity Rigidbody 보간은 `None`으로 유지하여 Fusion 렌더 보간과의 이중 보간을 방지한다.

`NetworkManager.InitializeRunnerAsync()`가 실제 `NetworkRunner`와 함께 생성하는 `RunnerSimulatePhysics3D.ClientPhysicsSimulation`은 `SyncTransforms`로 설정했다. 프록시 클라이언트에서 전체 물리를 재시뮬레이션하지 않으면서 Collider Transform을 갱신하므로, 로컬 SphereCast 상호작용 위치와 보간된 화면 위치의 차이를 줄인다. 실제 Runner와 분리되어 사용되지 않던 `[NetworkSystem].prefab`의 물리 컴포넌트는 제거했다.

상세한 권한 구조, 설정값, 네트워크 에뮬레이션 매트릭스는 `Network_Physics_And_Multiplayer_Interpolation.md`를 참조한다.

---

## 5. 플랫폼별 정리

### 5.1 PC

PC는 GPU Resident Drawer, BRG KeepAll, GPU Occlusion Culling, Static Batching 비활성화 및 Render Scale 0.7을 사용한다. 프로젝트에서 가장 적극적인 GPU 최적화 구성을 사용하고 있다.

현재 가장 큰 설정 불일치는 STP이다. STP가 선택되어 있지만 Render Graph와 TAA 조건이 충족되지 않아 실제로는 Automatic Upscaling Filter로 폴백한다.

### 5.2 Mobile

Mobile은 Render Scale 0.8과 SRP Batcher를 사용하지만 GPU Resident Drawer와 GPU Occlusion Culling은 비활성화되어 있다.

모바일 GPU 최적화 기능은 다음 순서로 검토한다.

1. 타깃 기기별 GPU 및 그래픽 API 호환성 확인
2. 현재 CPU Render Thread와 GPU 병목 측정
3. GPU Resident Drawer 활성화 전후 비교
4. GPU 메모리 증가량 확인
5. 발열과 지속 성능 확인

---

## 6. 적용 우선순위

### Priority 1: STP 설정 정합성

- Render Graph 호환성 검증
- TAA 및 Motion Vector 적용
- STP 폴백 여부 확인
- 화질 및 GPU 시간 비교

### Priority 2: Mesh LOD 선별 적용

- 반복 배치되는 환경 프롭 후보 선정
- 자동 Mesh LOD 품질 비교
- 중요 에셋은 수동 LODGroup 검토

### Priority 3: 비동기 생명주기 안정화

- 토큰 없는 UniTask 경로 보강
- `DecalAutoTester` 코루틴 제거 또는 Editor 전용 격리

### Priority 4: 모바일 실기기 프로파일링

- GPU Resident Drawer 적용 가능성 검토
- GPU Occlusion Culling 손익 측정
- Render Scale과 화질 균형 조정

---

## 7. 검증 기준

설정 변경 전후에 동일한 카메라 위치와 동일한 플레이 상황으로 다음 항목을 비교한다.

| 지표 | 목표 또는 확인 내용 |
|---|---|
| CPU Main Thread | 프레임 시간 감소 여부 |
| CPU Render Thread | 드로우 제출 비용 감소 여부 |
| GPU Frame Time | STP 및 Occlusion 패스 비용 포함 |
| GC Alloc | 일반 플레이 중 프레임당 0 B 지향 |
| Draw Calls | 동일 장면 기준 감소 여부 |
| Batches | SRP Batcher 및 GPU Resident Drawer 효과 |
| GPU Memory | Resident 데이터와 History Buffer 증가량 |
| 화질 | 고스팅, 번짐, 깜빡임, LOD 팝핑 여부 |

단일 에디터 측정만으로 최종 결론을 내리지 않는다. Development Build와 타깃 기기에서 반복 측정한 결과를 기준으로 설정을 확정한다.

---

## 8. 관련 파일

- `Assets/_Game/Settings/PC_RPAsset.asset`
- `Assets/_Game/Settings/Mobile_RPAsset.asset`
- `Assets/_Game/Settings/UniversalRenderPipelineGlobalSettings.asset`
- `Assets/_Game/Scenes/GameScene.unity`
- `ProjectSettings/GraphicsSettings.asset`
- `ProjectSettings/ProjectSettings.asset`
- `ProjectSettings/QualitySettings.asset`
- `Assets/_Game/Scripts/00_Systems/NetworkObjectGravity.cs`
- `Assets/_Game/Scripts/02_Network/NetworkManager.cs`
- `Assets/_Game/Scripts/03_Player/NetworkCharacterBridge.cs`
- `Assets/_Game/Scripts/05_Projectiles/DecalAutoTester.cs`
- `Assets/docs/05_Optimization/Network_Physics_And_Multiplayer_Interpolation.md`

---

## 9. 변경 이력

| 날짜 | 작성자 | 내용 |
|---|---|---|
| 2026-07-14 | 윤승종 | 최초 작성. PC/Mobile 렌더링 설정 및 런타임 코드 최적화 적용 현황 기록 |
| 2026-07-14 | 윤승종 | Fusion 물리 루트·시각 보간 분리 및 Client Physics SyncTransforms 적용 현황 추가 |
