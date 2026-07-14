# 네트워크 물리 및 멀티플레이 보간 적용 가이드

- 작성자: 윤승종
- 작성일: 2026-07-14
- Unity 버전: 6000.3.16f1
- 네트워크: Photon Fusion 2, Fusion Physics Addon
- 적용 씬: `Assets/_Game/Scenes/GameScene.unity`

---

## 1. 문서 목적

이 문서는 `GW_Devpirot`에서 사용하는 네트워크 물리 시뮬레이션, 상태 복제, 렌더 보간을 서로 구분하고 실제 적용 설정을 기록한다.

또한 지연, 지터, 패킷 손실이 있는 멀티플레이 환경에서 다음 문제를 방지하기 위한 기준을 제공한다.

- 권한이 없는 클라이언트에서 물체가 떨리거나 순간 이동하는 현상
- 화면에 보이는 위치와 상호작용 SphereCast가 판정하는 위치의 불일치
- Unity Rigidbody 보간과 Fusion 보간을 동시에 사용해 발생하는 이중 보간
- 호스트와 프록시 클라이언트가 같은 Rigidbody를 각각 시뮬레이션하는 권한 충돌
- 투척 이모지 카드의 비행 궤적이 클라이언트마다 다르게 보이는 현상

---

## 2. 핵심 개념

### 2.1 물리 시뮬레이션

물리 시뮬레이션은 힘, 중력, 충돌을 계산하여 다음 네트워크 상태를 결정하는 과정이다. 현재 프로젝트에서는 Fusion이 `FixedUpdateNetwork` 타이밍에 Unity Physics를 구동한다.

```text
입력 또는 서버 로직
    ↓
State Authority의 FixedUpdateNetwork
    ↓
Rigidbody 힘·중력·충돌 계산
    ↓
NetworkRigidbody3D 상태 스냅샷 생성
```

보간은 물리 결과를 새로 계산하지 않는다. 이미 수신한 두 상태 사이의 시각적 위치를 매끄럽게 표시할 뿐이다.

### 2.2 네트워크 상태 복제

`NetworkRigidbody3D`는 State Authority가 확정한 Rigidbody 상태를 다른 피어에 복제한다. 프록시 클라이언트는 임의로 같은 물체의 힘과 충돌 결과를 확정하지 않는다.

현재 `InteractableProp`의 힘 적용과 상태 변경은 다음 권한 검사 안에서 수행된다.

- 중력: `HasStateAuthority`
- 집기 및 놓기: `HasStateAuthority`
- 파괴 및 폭발: `HasStateAuthority`
- 제거 타이머: `HasStateAuthority`

이 구조는 동일 물체에 대한 복수 물리 계산 결과가 충돌하는 것을 방지한다.

### 2.3 렌더 보간

네트워크 Tick과 화면 Render Frame의 주기는 서로 다르다. 현재 Fusion Client Tick 설정은 64이며, 모니터 렌더링은 60Hz, 120Hz 등 별도 주기로 실행될 수 있다.

`NetworkRigidbody3D.Interpolation Target`은 물리 루트를 직접 흔들지 않고 시각 자식만 보간한다.

```text
Network Physics Root
├── NetworkObject
├── NetworkRigidbody3D
├── Rigidbody
├── Collider
└── InterpolationTarget
    ├── MeshFilter
    └── MeshRenderer
```

물리 루트는 확정된 시뮬레이션 상태를 유지하고 `InterpolationTarget`만 이전·현재 스냅샷 사이를 이동한다. 따라서 충돌 계산과 화면 표현이 서로의 Transform을 덮어쓰지 않는다.

---

## 3. 권한별 처리 기준

| 역할 | 물리 계산 | 네트워크 상태 확정 | 화면 표시 | Collider 동기화 |
|---|---:|---:|---:|---:|
| State Authority | 수행 | 수행 | 현재 상태 렌더 | 수행 |
| Input Authority 플레이어 | 플레이어 예측 경로에 한해 수행 | 서버 결과로 보정 | 예측·보정 렌더 | 플레이어 컨트롤러 기준 |
| Proxy Client 물리 사물 | 수행하지 않음 | 수행하지 않음 | 스냅샷 보간 | `SyncTransforms` 수행 |

물리 사물에 Input Authority 예측을 무조건 적용하지 않는다. 상자, 배럴, 월드 카드처럼 충돌 상호작용이 많은 동적 사물은 State Authority가 결과를 확정하고 프록시는 보간하는 구성이 안정적이다.

---

## 4. 실제 적용 설정

### 4.1 RunnerSimulatePhysics3D

실제 설정 위치: `Assets/_Game/Scripts/02_Network/NetworkManager.cs`의 `InitializeRunnerAsync()`

`NetworkManager`는 세션을 시작할 때 `NetworkRunner` GameObject를 동적으로 생성한다. 따라서 `[NetworkSystem].prefab`에 `RunnerSimulatePhysics3D`를 배치해도 실제 Runner 설정으로 사용되지 않는다. 미사용 컴포넌트는 프리팹에서 제거하고, 실제 Runner 생성 직후 `RunnerSimulatePhysics3D`를 추가하여 아래 값을 명시적으로 설정한다.

| 설정 | 적용값 | 이유 |
|---|---|---|
| Physics Authority | `Fusion` | Fusion Tick과 물리 시뮬레이션을 일치시킴 |
| Physics Timing | `FixedUpdateNetwork` | 네트워크 Tick마다 결정론적 순서로 물리 실행 |
| Client Physics Simulation | `SyncTransforms` | 프록시 Collider 위치를 갱신하여 SphereCast와 화면 위치를 일치시킴 |
| Delta Time Multiplier | `1` | Fusion DeltaTime을 그대로 사용 |
| Set Unity Fixed Timestep | `Off` | Fusion이 FixedUpdateNetwork에서 물리를 구동하므로 Unity FixedUpdate 주기를 강제로 변경하지 않음 |

기존 `Disabled` 설정은 가장 저렴하지만 프록시 Rigidbody가 클라이언트 PhysicsScene에서 갱신되지 않는다. 이 프로젝트의 `PlayerInteractionController`는 로컬 PhysicsScene에 SphereCast를 수행하므로 `SyncTransforms`가 필요하다.

`SimulateForward`와 `SimulateAlways`는 클라이언트에서도 Physics.Simulate를 실행한다. 현재 게임에서는 CPU 비용과 서버 결과 불일치 위험이 더 크므로 적용하지 않는다.

### 4.2 NetworkRigidbody3D

| 설정 | 적용값 | 이유 |
|---|---|---|
| Interpolation Target | 시각 자식 Transform | 물리 루트와 화면 표현 분리 |
| Sync Scale | `Off` | 게임 중 물리 사물의 Scale을 변경하지 않음 |
| Sync Parent | `On` | 집기·부착 등 부모 관계 변경 대응 |
| Use Precise Rotation | `Off` | 일반 프롭과 카드에 고정밀 회전 대역폭 불필요 |
| Render Sleep Thresholds | `On` | 정지한 물체의 불필요한 시각 갱신 감소 |
| Position Threshold | `0.01` | 1cm 미만 변화에 대한 렌더 갱신 억제 |
| Rotation Threshold | `0.01` | 미세 회전 노이즈 억제 |
| Scale Threshold | `0.01` | 미세 Scale 노이즈 억제 |

### 4.3 Unity Rigidbody

모든 적용 대상의 `Rigidbody.interpolation`은 `None`이다.

Fusion이 `InterpolationTarget`을 보간하는 상황에서 Unity Rigidbody의 `Interpolate` 또는 `Extrapolate`를 함께 사용하면 서로 다른 시간 기준으로 Transform을 두 번 보정할 수 있다. 이중 보간은 지터, 지연 증가, 충돌 위치와 렌더 위치의 추가 오차를 만든다.

---

## 5. 적용 대상

### 5.1 네트워크 물리 프리팹

| 프리팹 | 보간 대상 | 적용 방식 |
|---|---|---|
| `NetworkCrate.prefab` | `InterpolationTarget` | 루트 메시를 시각 자식으로 이동 |
| `NetworkBarrel.prefab` | `InterpolationTarget` | 루트 메시를 시각 자식으로 이동 |
| `world_card.prefab` | `InterpolationTarget` | 루트 메시를 이동하고 `EmojiCardWorldVisuals.m_targetRenderer` 참조도 갱신 |
| `Throw_Card.prefab` | `FlyingMeshObject` | 기존 비행 메시 자식을 직접 보간 대상으로 사용 |

`Throw_Card`는 비행 중 표시되는 `FlyingMeshObject`만 보간한다. 부착 후 표시되는 `Decal_card`는 정지 상태의 확정 위치를 사용하므로 별도의 연속 보간 대상에 포함하지 않는다.

### 5.2 GameScene 직접 배치 사물

다음 9개 씬 오브젝트는 프리팹 인스턴스가 아니라 GameScene에 직접 배치된 네트워크 물리 사물이다. 각 오브젝트의 루트 메시를 `InterpolationTarget`으로 이동하고 보간 대상을 할당했다.

- `crate_01_destructible`
- `crate_02_destructible`
- `crate_03_destructible`
- `crate_04_destructible`
- `crate_05_destructible`
- `crate_06_destructible`
- `barrel_01_destructible`
- `barrel_02_destructible`
- `bucket_01_destructible`

---

## 6. 멀티플레이 보간 방식 선택 기준

### 6.1 Snapshot Interpolation

적용 대상:

- 상자, 배럴, 양동이
- 월드에 드롭된 카드
- 이모지 투사체 비행 메시
- 다른 플레이어가 권한을 가진 동적 물체

장점:

- 지터와 순간 이동 완화
- 프록시 클라이언트의 낮은 CPU 비용
- 서버 권위 결과와의 충돌 없음

단점:

- 최소 한 개 이상의 스냅샷 지연이 화면에 포함될 수 있음
- 매우 빠른 투사체에는 Continuous Collision Detection 또는 별도 히트 판정 전략이 추가로 필요할 수 있음

### 6.2 Client Prediction과 Reconciliation

적용 대상:

- 로컬 플레이어 이동
- 입력 즉시성이 중요한 플레이어 전용 동작

물리 프롭 전체에 적용하지 않는 이유:

- 다수 Rigidbody 충돌을 재시뮬레이션하면 CPU 비용이 크게 증가함
- 프록시 물체의 원격 시간과 로컬 플레이어 예측 시간이 다름
- 서버 보정 시 물체가 튀거나 에너지가 추가되는 것처럼 보일 수 있음

물리 사물에 예측이 반드시 필요해질 경우 `SimulateForward`부터 제한적으로 비교하고, 바로 `SimulateAlways`로 올리지 않는다.

### 6.3 Lag Compensation

현재 `NetworkProjectConfig`의 Lag Compensation은 비활성화되어 있다.

Lag Compensation이 적합한 경우:

- 총기 Hitscan
- 과거 Tick의 플레이어 Hitbox 판정
- 지연된 입력 시점의 공격 판정 복원

현재 물리 프롭 SphereCast와 이모지 카드 궤적 보간을 해결하기 위해 Lag Compensation을 켜는 것은 적절하지 않다. 이는 렌더 지터를 줄이는 기능이 아니며, Hitbox 히스토리 메모리와 판정 비용을 추가한다.

### 6.4 보외(Extrapolation)

보외는 다음 스냅샷을 받기 전에 속도로 미래 위치를 추정한다. 지연 체감은 줄지만 충돌이나 급회전 시 오차가 커진다.

본 프로젝트의 프롭과 카드는 벽·바닥 충돌이 잦으므로 기본 전략으로 사용하지 않는다. 패킷 손실 구간에서 짧은 시간만 제한적으로 사용하는 경우에도 최대 보외 시간을 두고 새 스냅샷 수신 즉시 보간 상태로 복귀해야 한다.

---

## 7. 네트워크 상태별 예상 동작

| 네트워크 상태 | 예상 현상 | 대응 기준 |
|---|---|---|
| RTT 0~50ms | 보간 지연 체감이 거의 없음 | 현재 설정 유지 |
| RTT 50~100ms | 원격 물체 반응이 약간 늦게 보임 | Snapshot Interpolation 유지 |
| RTT 100~150ms | 투척 반응 지연이 눈에 띌 수 있음 | 로컬 연출과 서버 확정 결과 분리 검토 |
| Jitter 25~50ms | 스냅샷 도착 간격 불균일 | 보간 버퍼와 Fusion 통계 확인 |
| Packet Loss 1~5% | 간헐적 멈춤·보정 발생 가능 | Fusion Stats에서 Resimulation과 Snapshot 손실 확인 |

물리 정확도를 이유로 클라이언트 전체 Physics를 즉시 활성화하지 않는다. 먼저 입력 지연, 스냅샷 손실, 권한 전환, 렌더 타깃 누락을 분리해 측정한다.

---

## 8. 성능 고려사항

### 8.1 SyncTransforms 비용

`SyncTransforms`는 클라이언트 매 Tick마다 물리 Transform을 동기화한다. `Disabled`보다 비용이 높지만 Physics.Simulate 전체 실행보다 저렴하다.

프로파일링 항목:

- `Physics.SyncTransforms` CPU 시간
- 활성 NetworkRigidbody3D 수
- 로컬 SphereCast·Raycast 호출 수
- Fusion Tick 당 Physics 시간

동적 물체가 크게 증가할 경우 다음 순서로 최적화한다.

1. 멀리 있는 물체의 Interest Management 적용
2. 정지 사물 Sleep 유지
3. 불필요한 Collider와 NetworkRigidbody 제거
4. 상호작용이 없는 클라이언트 전용 장식물은 네트워크 물리 대상에서 제외
5. 프로파일 결과를 근거로 Client Physics 모드 재평가

### 8.2 Render Sleep Threshold

현재 0.01 임계값은 작은 진동으로 인한 렌더 갱신을 줄인다. 다음 현상이 나타날 때만 조정한다.

- 정지 직전에 떨림: Position 또는 Rotation 임계값을 소폭 상향
- 천천히 미끄러지는 물체가 계단식 이동: Position 임계값을 하향
- 회전 카드가 끊겨 보임: Rotation 임계값을 하향하거나 `UsePreciseRotation` 비교

설정값은 모든 프리팹에 일괄 적용하지 않고 크기와 이동 특성에 따라 구분한다.

---

## 9. 검증 절차

### 9.1 자동 검증

테스트 파일:

- `Assets/_Game/Tests/EditMode/NetworkPhysicsInterpolationTests.cs`

검증 항목:

1. 핵심 프리팹 4개의 보간 대상이 유효한 자식 Transform인지 확인
2. 보간 대상 아래에 Renderer가 존재하는지 확인
3. 물리 루트에 Renderer가 남아 있지 않은지 확인
4. Unity Rigidbody 보간이 `None`인지 확인
5. GameScene의 모든 NetworkRigidbody3D가 보간 대상을 가지는지 확인
6. `[NetworkSystem].prefab`에 실제 Runner와 분리된 미사용 `RunnerSimulatePhysics3D`가 없는지 확인

런타임의 `RunnerSimulatePhysics3D` 존재 여부와 `ClientPhysicsSimulation=SyncTransforms`는 PlayMode 검증에서 확인한다.

### 9.2 PlayMode 검증

단일 에디터 검증:

1. GameScene을 Fusion Single 모드로 실행
2. Runner가 정상 시작되는지 확인
3. 동적 생성된 `NetworkRunner`에 `RunnerSimulatePhysics3D`가 정확히 1개 존재하는지 확인
4. 런타임 `ClientPhysicsSimulation` 값이 `SyncTransforms`인지 확인
5. NetworkRigidbody3D 관련 오류가 없는지 확인
6. 이모지 카드를 투척하여 비행 메시가 정상 표시되는지 확인
7. 씬 배치 물리 사물이 바닥과 정상 충돌하는지 확인

멀티 인스턴스 검증:

1. 호스트 1개와 클라이언트 1개를 같은 방에 연결
2. 호스트가 물체를 밀거나 투척하고 클라이언트에서 궤적 확인
3. 클라이언트가 움직이는 프롭을 조준했을 때 상호작용 UI가 화면 위치와 일치하는지 확인
4. 카드 투척 후 비행, 충돌, 부착 상태가 두 피어에서 같은 순서로 전환되는지 확인
5. Fusion Stats에서 Snapshot, RTT, Resimulation, Packet Loss 기록

### 9.3 네트워크 에뮬레이션 매트릭스

| RTT | Jitter | Packet Loss | 필수 확인 |
|---:|---:|---:|---|
| 0ms | 0ms | 0% | 기준 동작 |
| 50ms | 10ms | 0% | 일반 환경 부드러움 |
| 100ms | 25ms | 1% | 지터와 보정 횟수 |
| 150ms | 50ms | 5% | 상호작용 위치 오차와 순간 이동 |

`NetworkProjectConfig.NetworkConditions`는 현재 비활성화되어 있다. 에뮬레이션은 QA 시점에만 켜고 기본 프로젝트 설정으로 저장하지 않는다.

---

## 10. 문제별 진단표

| 증상 | 우선 확인 | 대응 |
|---|---|---|
| 물체가 매 프레임 떨림 | Rigidbody Interpolation 중복 | Unity Rigidbody를 `None`으로 변경 |
| 화면과 Raycast 위치 불일치 | Client Physics가 Disabled인지 확인 | `SyncTransforms` 적용 |
| 프록시 물체가 순간 이동 | Interpolation Target 누락 | 렌더러를 시각 자식으로 분리 후 할당 |
| 물체가 클라이언트마다 다른 방향으로 튐 | 권한 없는 AddForce 실행 여부 | `HasStateAuthority` 내부로 제한 |
| 집기 직후 튐 | 부모 변경과 속도 초기화 순서 | State Authority에서 속도 0 처리 후 Kinematic 전환 |
| 카드 비행 중 회전 끊김 | Rotation Threshold, Tick/RTT | 임계값과 네트워크 상태를 함께 측정 |
| CPU Physics 시간 급증 | ClientPhysicsSimulation 모드 | `SimulateAlways` 사용 여부와 활성 물체 수 확인 |

---

## 11. 수동 할당 및 이벤트 연결

이번 적용은 프리팹과 GameScene에 저장되어 추가 Inspector 할당이 필요하지 않다.

- `Button.OnClick()` 연결: 없음
- 신규 `[SerializeField]` 수동 할당: 없음
- 이벤트 구독·해제: 없음
- `NetworkRigidbody3D.Interpolation Target`: 모두 에셋과 씬에 저장 완료
- 동적 `NetworkRunner` 생성 시 `RunnerSimulatePhysics3D.ClientPhysicsSimulation=SyncTransforms` 구성 완료

---

## 12. 관련 파일

- `Assets/_Game/Prefabs/[NetworkSystem].prefab`
- `Assets/_Game/Prefabs/Props/NetworkCrate.prefab`
- `Assets/_Game/Prefabs/Props/NetworkBarrel.prefab`
- `Assets/_Game/Prefabs/Throw_Card.prefab`
- `Assets/_Game/Prefabs/world_card.prefab`
- `Assets/_Game/Scenes/GameScene.unity`
- `Assets/_Game/Scripts/08_Props/InteractableProp.cs`
- `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- `Assets/_Game/Tests/EditMode/NetworkPhysicsInterpolationTests.cs`
- `Assets/ThirdParty/Photon/Fusion/Resources/NetworkProjectConfig.fusion`

---

## 13. 변경 이력

| 날짜 | 작성자 | 내용 |
|---|---|---|
| 2026-07-14 | 윤승종 | 프롭, 월드 카드, 이모지 투사체 및 GameScene 직접 배치 사물에 시각 보간 적용 |
| 2026-07-14 | 윤승종 | 클라이언트 상호작용 PhysicsScene 정합성을 위해 Client Physics를 SyncTransforms로 변경 |
| 2026-07-14 | 윤승종 | 자동 회귀 테스트와 네트워크 상태별 튜닝·검증 기준 기록 |
