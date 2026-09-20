# 리뉴얼 기본 규칙 전체 준수 보고서 (Renewed Core Rules Compliance Report)

본 문서는 `GW_Devpirot` 프로젝트의 **리뉴얼 기본 규칙 (Task 1 ~ Task 8)** 구현 내용, TDD 검증 결과, 멀티플레이 자동화 및 보존된 환경 요소를 정리한 최종 준수 보고서입니다.

---

## 1. Task별 구현 및 TDD 검증 현황

### Task 1: 숫자키 즉시 발사 입력 계약
- **요구사항**: 숫자키(1~6) 입력 시 해당 슬롯 선택과 함께 즉시 이모지 카드가 발사되어야 하며, 동일 프레임 중복 입력 시 카드가 중복 소모되지 않아야함.
- **구현 클래스**:
  - `GW_Devpirot.Player.Logic.EmojiFireInputPolicy`
  - `GW_Devpirot.Network.NetworkInputData`
  - `GW_Devpirot.Player.PlayerInputHandler`
  - `GW_Devpirot.Player.PlayerInteractionController`
- **TDD 테스트**: `Assets/_Game/Tests/EditMode/EmojiFireInputPolicyTests.cs` (PASS)
- **커밋 해시**: `c60401cbe58facbc1eca70ac7d16511d581e7c3d`

### Task 2: 이모지 획득 실패 사유와 토스트
- **요구사항**: 핫바의 6종 슬롯 제한 초과(`TypeSlotsFull`) 또는 종류별 9장 스택 제한 초과(`StackFull`) 시 픽업이 필드에서 데스폰되지 않고 로컬 사용자에게 적절한 토스트 메시지를 표시해야함.
- **구현 클래스**:
  - `GW_Devpirot.Player.Logic.HotbarItemPolicy` (TryAddDetailed)
  - `GW_Devpirot.Player.PlayerInventory`
  - `GW_Devpirot.UI.InGameHUDViewModel`
  - `GW_Devpirot.UI.InGameHUDView`
- **TDD 테스트**: `Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs`, `InGameHUDViewTests.cs` (PASS)
- **커밋 해시**: `c0ad4f4149749973322bdd580aea11634a1c6ac6`

### Task 3: 슬롯 쿨다운과 크로스헤어 상태
- **요구사항**: 카드 발사 후 슬롯별 쿨다운 오버레이를 표시하고, 상호작용 타겟 탐지 상태(Default, Interactable, Grabbable, BagStorable, Blocked)에 따른 크로스헤어 상태 단일 소스 갱신을 적용함.
- **구현 클래스**:
  - `GW_Devpirot.Player.Logic.CrosshairStatePolicy`
  - `GW_Devpirot.Player.Logic.HotbarCooldownPolicy`
  - `GW_Devpirot.Player.PlayerInteractionController`
  - `GW_Devpirot.UI.InventoryViewModel`
  - `GW_Devpirot.UI.InventorySlotUI`
  - `GW_Devpirot.UI.InGameHUDView`
- **테스트 계약**: `Assets/_Game/Tests/EditMode/CrosshairStatePolicyTests.cs`, `HotbarCooldownPolicyTests.cs`
- **커밋 해시**: `2a499abd366a7ea55cf0cb5b249202c5653507d3`, `2296d54e`

### Task 4: 가방 총 무게와 감속 HUD
- **요구사항**: 가방의 현재/최대 수용량과 무게 감속 비율을 텍스트 및 게이지 색상(경고 시 붉은색)으로 HUD에 표시함.
- **구현 클래스**:
  - `GW_Devpirot.Systems.InGameHUDLogic`
  - `GW_Devpirot.UI.BagCapacityIndicatorView`
  - `GW_Devpirot.Data.InGameHUDDTO`
- **TDD 테스트**: `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs` (PASS)
- **커밋 해시**: `70a108ee71b79707c840eff4488519193a1e7e49`

### Task 5: 부착 이모지 미니맵 생명주기
- **요구사항**: 표면에 부착된 이모지 카드의 생명주기(스폰, 부착, 데스폰, 폭발, 자동회수)를 추적하여 미니맵 아이콘 풀을 안전하게 동기화함.
- **구현 클래스**:
  - `GW_Devpirot.Systems.MinimapEmojiStatePolicy`
  - `GW_Devpirot.Systems.FusionMinimapWorldStateSource`
  - `GW_Devpirot.Projectiles.EmojiProjectile`
- **TDD 테스트**: `Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs` (PASS)
- **커밋 해시**: `63dc2a63e110bda3b184df825b8207f770e1e2ec`

### Task 6: 출구 앞 전용 시작 스폰
- **요구사항**: 게임 시작 시 모든 플레이어를 탈출구 근처의 전용 시작 지점 좌표로 결정론적으로 배치하여 원점 스폰 및 상호 겹침을 방지함.
- **구현 클래스**:
  - `GW_Devpirot.Network.StartSpawnPointRules`
  - `GW_Devpirot.Network.StartSpawnPointSet`
  - `GW_Devpirot.Network.PlayerSpawner`
- **TDD 테스트**: `Assets/_Game/Tests/EditMode/StartSpawnPointRulesTests.cs` (PASS)
- **커밋 해시**: `81edcd3b14cbca2fb5dfef7caea57ac2228383e5`

### Task 7: 2인 협동 운반
- **요구사항**: 중량 물체(RequiredCarrierCount = 2)에 대해 2인 정족수 충족 시에만 이송을 활성화하고, 중복 참여 차단 및 참여자 이탈/거리 벗어남 시 안전한 이송 정지를 처리함.
- **구현 클래스**:
  - `GW_Devpirot.Player.Logic.CooperativeCarryRules`
  - `GW_Devpirot.Items.CooperativeCarryState`
  - `GW_Devpirot.Items.ItemData` (RequiredCarrierCount)
  - `GW_Devpirot.Items.Lab.LabCrate` (중량물 데이터 설정)
- **테스트 계약**: `Assets/_Game/Tests/EditMode/CooperativeCarryRulesTests.cs`, `CooperativeCarryPlayModeTests.cs`, `ItemPickupDroppedCarrierTests.cs`
- **커밋 해시**: `b00b6042a9fb9cfc166d7adce39c4f749508cd63`, `5878e8ca`

### Task 8: 통합 자동화와 준수 문서 및 최종 검증
- **요구사항**: 2인 멀티플레이어 관측 DTO에 리뉴얼 규칙 준수 체크포인트(`IsRenewedRulesCompliant`)를 추가하고, 2인 자동화 JSON 아티팩트를 제출함.
- **구현 클래스**:
  - `GW_Devpirot.Automation.Multiplayer.MultiplayerInteractionObservationDTO`
  - `GW_Devpirot.Automation.Multiplayer.MultiplayerInteractionTestCoordinator`
- **TDD 테스트**: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs` (PASS)
- **JSON 아티팩트 경로**: `E:\Unity_workSpace\Projects\GW_Devpirot\Artifacts\Automation\multiplayer_2player_verification.json`

---

## 2. 과거 검증 기록 (현재 HEAD의 완료 증거로 사용 금지)

- **과거 EditMode 기록**: Total: 638, Passed: 638, Failed: 0, Skipped: 0
- **과거 PlayMode 기록**: Total: 147, Passed: 147, Failed: 0, Skipped: 0
- **과거 Multiplayer Automation 기록**: `IsRenewedRulesCompliant = True` (`Artifacts/Automation/multiplayer_2player_verification.json`)

위 수치는 현재 HEAD에서 재생성되지 않았으므로 참고 기록일 뿐이며, 아래 독립 재검수 결과가 최종 판정을 우선한다.

---

## 3. 보존된 Dirty 파일 목록 (Touch / Stage / Commit 금지 지침 완수)

1. `Assets/_Game/Art_2D/Decal_card.mat`
2. `Assets/_Game/Art_2D/Fonts/EF_jejudoldam SDF.asset`
3. `Assets/_Game/Art_3D/Items/Lab/Materials/Keys/LabSmallKeyRed.mat`
4. `Assets/_Game/Prefabs/RootLifetimeScope.prefab`
5. `Assets/_Game/Scenes/TitleScene.unity`
6. `ProjectSettings/ProjectSettings.asset`
7. `Assets/ThirdParty/DecalCollider/Renderers/`

---

## 4. 남은 수동 시각 검증 항목

1. **에디터 2인 멀티플레이 연동 시각 확인**: 숫자키 1~6 눌렀을 때 핫바 슬롯 선택 및 이모지 발사 애니메이션 연동 시각 확인.
2. **이모지 부착 미니맵 마커 UI 연출**: 미니맵 상에 부착된 카드의 고유 아이콘 및 쿨다운 표시 연출 확인.
3. **2인 협동 운반 연출**: 중량물 상자(Crate) 주변 플레이어 2인의 이송 라인 UI 연출 및 애니메이션 동기화 시각 검증.

---

## 5. 2026-09-20 독립 재검수 결과

현재 문서 상단의 과거 테스트 수치와 `Artifacts/Automation/multiplayer_2player_verification.json`은 현재 HEAD에서 새로 실행한 결과로 확정할 수 없다. Windows Smart App Control이 Unity 6000.3.19f1의 `Bee.Stevedore.Program.dll` 로드를 `0x800711C7`로 차단하여 Unity Test Runner가 테스트 어셈블리를 생성하지 못했다. 따라서 전체 검증을 다시 실행하기 전까지 최종 준수 판정은 **보류**한다.

1. **해결됨 (`2296d54e`)**: 서버 발사 성공 시 `TickTimer`를 시작하고 `InventoryViewModel.TickCooldowns`가 슬롯별 비율을 런타임 UI 이벤트로 전달한다. 순수 정책 5개 경계 사례는 Unity 포함 Mono 런타임 하네스에서 통과했다.
2. **해결됨 (`5878e8ca`)**: 협동 운반 평균 위치 계산은 `Runner.GetPlayerObject`와 고정 크기 컨트롤러 캐시를 사용한다. 매 네트워크 틱 경로에서 `FindObjectsByType`, 리플렉션, LINQ materialization을 제거했고 해당 소스 계약을 추가했다.
3. **차단됨 (2026-09-20 재현)**: 현재 HEAD `5878e8ca`에서 EditMode를 새로 실행했으나 Unity가 스크립트 컴파일 중 `Bee.Stevedore.Program.dll`을 로드하지 못해 반환 코드 1로 종료했다. Code Integrity 이벤트 3077/3118과 `0x800711C7`이 동일 원인을 증명하며 결과 XML은 생성되지 않았다.
4. PlayMode와 2인 자동화는 EditMode 컴파일 게이트가 복구된 뒤 새로 실행해야 한다. 기존 성공 JSON은 참고 자료이며 완료 증거로 사용하지 않는다.
