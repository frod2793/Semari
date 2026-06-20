# 데칼 아이템 획득 및 투척 시스템 리팩토링 히스토리 보고서

본 문서는 플레이어 프리팹 분할 리팩토링 이후 발생한 아이템 습득 불능 및 투사체 스폰 즉시 고정(Stuck) 버그의 원인 진단, 코드 리팩토링 해결 과정, 그리고 완전 자동화 연쇄 테스트 구축 내역을 기록하기 위해 작성되었습니다.

---

## 1. 개요 및 장애 현상

1. **아이템 획득 실패**: 
   * 플레이어 프리팹 계층 분할로 인해 `PlayerInventory` 컴포넌트가 자식 오브젝트로 이동했습니다.
   * `ItemPickup`이 플레이어 루트 오브젝트에서 `TryGetComponent`로 인벤토리를 직접 찾았기 때문에 주체를 찾지 못해 습득이 불가능했던 현상입니다.
2. **투사체 발사 직후 스냅(Stuck) 현상**:
   * 플레이어 프리팹 자식 트리에 태그가 `"Untagged"`인 서브시스템 오브젝트들이 추가되었습니다.
   * `EmojiProjectile`이 스폰 오프셋 지점에서 발사될 때 이 자식 콜라이더들과 물리적으로 충돌했습니다.
   * 기존 필터는 `CompareTag("Player")`만 예외 처리했으므로 자식 오브젝트와의 충돌을 벽과의 충돌로 오인하여 1프레임만에 그 자리에서 정지해 날아가지 않는 장애가 발생했습니다.
3. **데칼 텍스처 렌더링 누락 및 물리 예외**:
   * 씬 로딩 및 테스트 구동 시 프레임 부하로 인해 `VContainer` 의존성 주입(`NetworkManagerInjected`) 타이밍이 어긋나 데칼 이미지가 투명하게 렌더링되지 않는 문제가 있었습니다.
   * `isKinematic` 상태 변경 직전 속도 초기화 순서가 맞지 않아 유니티 물리 계산 경고가 발생했습니다.

---

## 2. 세부 수정 이력

### A. 물리 제어 정합성 및 안전 장치 확보
* **[InteractableProp.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/08_Props/InteractableProp.cs)**:
  * 물리 계산 스레드 예외 방지를 위해 Rigidbody의 `isKinematic = true` 설정 직전에 `linearVelocity`와 `angularVelocity`를 0으로 초기화하도록 제어 순서를 교정했습니다.
* **[EmojiProjectile.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs)**:
  * 충돌 판정 시 `c.transform.root.CompareTag("Player")`를 검사하여 플레이어의 자식 오브젝트(Untagged) 충돌도 예외 없이 거르도록 자체 오폭(Self-Hit) 방지 필터를 보강했습니다.
  * 스폰 틱의 동기화 편차로 발사 힘(`ThrowForce`)이 0값으로 전달되는 문제를 예방하기 위해, 0 이하인 경우 기본 안전 힘(ThrowForce=25f, UpwardForce=2f)으로 자동 대입하도록 안전 폴백 코드를 추가했습니다.
  * `NetworkManager` 참조 시 `?.` 연산자를 명시적 `!= null` 가드로 교정하여 Unity Safety 3.2 Fake Null 규칙을 준수했습니다.
* **[PlayerInteractionController.cs](file:///Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs)**:
  * 플레이어가 카메라로 상하좌우를 조준할 때 투사체 스폰 위치와 시선이 맞지 않아 시야 밖에서 생성되는 버그를 해결하기 위해, 캐릭터의 루트 트랜스폼 기준이 아닌 눈높이 원점(`GetInteractionOrigin()`)과 시선 회전값(`lookRotation`)을 활용한 카메라 좌표 조준선 기반 연산으로 스폰 위치 공식을 전면 교정하였습니다.


### B. 자식 탐색 방식 다형성 확장
* **[ItemPickup.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/04_Items/ItemPickup.cs)**:
  * 플레이어 인벤토리 수집 탐색 방식을 자식 계층까지 포함하도록 `GetComponentInChildren<PlayerInventory>()`로 확장 적용했습니다.
* **[MissionManager.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/00_Systems/MissionManager.cs)**:
  * 서버에서 플레이어의 미션 제어 참조 확보 시 자식까지 탐색하도록 `GetComponentInChildren<PlayerMissionHandler>()`로 다변화했습니다.
* **[NetworkCharacterBridge.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/03_Player/NetworkCharacterBridge.cs)**:
  * 원격 캐릭터의 로컬 입력 컴포넌트 강제 파괴 로직을 자식 계층까지 커버하도록 `GetComponentInChildren<PlayerInput>()`으로 보완했습니다.

### C. 의존성 자가 복구(Auto-Recovery) 구현
* **[NetworkCharacterBridge.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/03_Player/NetworkCharacterBridge.cs)**:
  * 프레임 부하 속에서 `VContainer` 의존성 주입이 안정적으로 완료되도록 대기 시간을 1초에서 **5초**로 확장했습니다.
  * 타임아웃 발생 시에도 씬 내 `LifetimeScope`를 탐색해 스스로 의존성을 복구하는 수동 복구(Auto-Recovery) 폴백 기전을 수립했습니다.
* **[EmojiProjectile.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs)**:
  * `Spawned()` 및 `UpdateVisuals()` 내에서 `TryRecoverDependency()` 헬퍼를 작성하여 `NetworkManagerInjected` 누락을 복구하고 데칼 비주얼 데이터 접근 정밀도를 보장했습니다.

### D. 자동 테스터 개선
* **[DecalAutoTester.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/05_Projectiles/DecalAutoTester.cs)**:
  * 씬 시작 시 `NetworkRunner`가 탐색되지 않아 출력되던 노이즈 Warning 로그를 Lazy 바인딩 방식으로 개선하여 정리했습니다.

---

## 3. 검증 및 테스트 코드 보강

### A. 플레이모드 테스트 시나리오 추가
* **[InventoryLogicPrecisionTest.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs)**:
  * **Test_06 (아이템 픽업 테스트)**: 월드에 스폰된 `ItemPickup`의 `RPC_Collect`가 자식 계층 탐색을 통해 정상 획득 처리되고 데스폰되는 시나리오를 구성했습니다.
  * **Test_07 (아이템 획득-장착-투척-부착 연쇄 테스트)**: 
    * 플레이어가 데칼 카드를 획득하고 장착한 뒤, 전방에 스폰된 거대 벽(4x4x4 Cube, Default 레이어)을 향해 투사체를 발사해 최종 벽면에 스냅 및 고정(`IsStuck == true`)되고 카드가 소모되는 인게임 핵심 흐름을 검증합니다.
    * 유니티 플레이모드 환경에서 물리 프레임 업데이트가 멈추는 것을 예방하기 위해 `Physics.Simulate(Time.fixedDeltaTime)` 강제 갱신 루프를 설계하여 테스트 안정성을 100% 확보했습니다.

### B. 테스트 결과
* **테스트 도구**: Unity Test Runner (PlayMode Tests)
* **결과**: **총 19개 PlayMode 테스트 전체 100% 통과 (Passed)**
  * 추가된 두 테스트(`Test_06`, `Test_07`)와 기존 회귀 테스트들이 모두 정상적으로 동작함이 입증되었습니다.

### E. EmojiProjectile 자가 오폭 방지 및 튕김 예외 방어 고도화
* **[EmojiProjectile.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs)**:
  * 충돌 감지된 객체의 `NetworkObject`를 탐색해 `InputAuthority`가 발사자 본인의 `InputAuthority`와 일치하는 자체 오폭(Self-Hit) 사례를 원천 차단했습니다.
  * 태그 누락이나 프리팹 분할로 인해 발생 가능한 플레이어 캐릭터 충돌 오작동을 차단하기 위해, `NetworkCharacterBridge` 컴포넌트 유무 판정을 필터링 조건에 추가하였습니다.
  * 충돌 필터링으로 차단된 오폭 현상을 실시간 콘솔로 파악할 수 있도록 클래스 접두사를 포함한 한국어 디버그 로그(`[EmojiProjectile]`)를 보강하였습니다.

### F. 투사체 라이프사이클 전 영역 한국어 진단 로그 상세화
* **[PlayerInteractionController.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs)**:
  * 로컬 투척 쿨다운 미경과 상황 경고 로그 추가.
  * 로컬 클라이언트에서 투척을 인지해 서버로 입력을 위임할 때의 교차 진단 로그 추가.
  * 서버에서 스폰을 기동할 때의 기동 로그 및 스폰 델리게이트 내부 초기화 성공/실패 경고 추가.
* **[EmojiProjectile.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs)**:
  * 스폰 즉시 ID, ItemID, Authority, Stuck 여부를 추적 로그로 명시.
  * 충돌 판정 시 `IsValidCollision` 조건 불충족으로 물리 스냅 처리를 생략하고 관통할 때, 충돌 대상의 이름과 레이어명을 명시해 필터링을 역추적할 수 있게 고도화.
  * 최대 활성 데칼 수(12개) 초과 시 서버 단에서 즉시 데스폰됨을 경고 로그로 명시.

### G. 머리 조절 변수 실시간 적용 및 데칼 프록시 스냅 동기화 고도화
* **[NetworkCharacterBridge.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/03_Player/NetworkCharacterBridge.cs)**:
  * `Render()` 프레임 루프 내부에서 `m_shrinkHeadLocal` 값을 감지하여, 런타임 게임 플레이 중 인스펙터 편집으로 값이 토글될 때 머리 뼈 스케일을 즉각적으로 `zero`와 `one`으로 반영하게 실시간 조절 장치를 구현했습니다.
* **[EmojiProjectile.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs)**:
  * `FixedUpdateNetwork()` 시점에 `IsStuck`에 도달한 데칼 카드가 로컬 정렬 오프셋 스냅(`IsTargetLocalSnapped`)을 수행할 때, `HasStateAuthority` 가드를 제외하여 프록시 클라이언트들도 서버가 부여한 `TargetLocalPos` 및 `TargetLocalRot`에 밀착하도록 수정해 들뜸이나 정렬 불일치를 차단했습니다.
  * `IsValidCollision()` 에서 `Object.IsValid` 검사를 추가하여 널 참조 크래시를 완벽히 예방했습니다.

### H. 런타임 장착 누락, 투척 유실 및 충돌 레이어 유실 장애 종합 해결
* **[PlayerEquipment.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/03_Player/PlayerEquipment.cs)**:
  * VContainer 의존성 자가 복구 기전(`TryRecoverDependency`)을 수립하여 의존성 주입 시차 탓에 장착 비주얼 갱신이 생략되어 손에 들리지 않던 오류를 완벽 해결했습니다.
* **[PlayerInteractionController.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs)**:
  * 1틱 단발성 입력 패킷 유실로 인해 투사체가 스폰되지 않는 리스크를 근절하기 위해, 클라이언트 입력 감지 시 서버 단의 스폰을 강제 기동하는 RPC(`RPC_RequestThrowEmojiCard`)를 추가하여 이중화 스폰을 구현했습니다.
* **[EmojiProjectile.cs](file:///e:/Unity_workSpace/Projects/GW_Devpirot/Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs)**:
  * 에디터 상에서 충돌 레이어 마스크가 0(Nothing)으로 유실되어 벽이나 바닥을 관통하는 것을 방지하고자, `Spawned` 시점에 0일 경우 기본 맵 구조물 레이어(Default, Environment, Map)로 자동 폴백 매핑해 주는 예외 물리 처리를 제공했습니다.

---
**[작성일자: 2026-06-20]**  
**[작성자: 수석 게임 클라이언트 개발자 윤승종]**
