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

## 2. 최종 자동 검증 결과

- **Unity 버전**: `6000.3.21f1`
- **EditMode**: Total 647, Passed 647, Failed 0, Skipped 0
- **PlayMode**: Total 147, Passed 147, Failed 0, Skipped 0
- **2인 멀티플레이 자동화**: Host 19/19, Client 19/19, 위치/회전 오차 0
- **결과 XML**: `E:\Unity_workSpace\Verification\GW_Devpirot-final-20260920\editmode-graphics.xml`, `playmode.xml`
- **2인 실행 증빙**: `E:\Unity_workSpace\Verification\MultiplayerRuns\editor-finalflow2-20260920-232147`
- **저장소 아티팩트**: `Artifacts/Automation/multiplayer_2player_verification.json`

EditMode는 렌더 텍스처와 미니맵 캡처 계약을 포함하므로 그래픽 장치가 활성화된 배치 실행 결과를 최종 근거로 사용했다. `-nographics` 실행에서 발생한 렌더링 전용 실패는 그래픽 실행에서 모두 해소됐다.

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

최종 판정은 **자동 검증 범위 전체 준수**다.

1. 출구 전용 시작 스폰 세트의 잘못된 부모 계층을 수정했고, 실제 `GameScene` 좌표를 로드하는 EditMode 계약과 2인 런타임 관찰이 모두 통과했다.
2. 숫자키 즉시 발사, 부착 이모지 2개 미니맵 마커, 협동 운반 정족수/이탈, 가방 저장·과적 거부·재화·무게, 스테이지 종료 초기화를 단계별로 판정한다.
3. 2인 자동화는 호스트와 클라이언트가 별도 Unity Editor PlayMode 인스턴스로 동일 Fusion 세션에 참가해 19개 단계의 명령·관찰·판정 JSON을 각각 생성했다.
4. Windows 권한, Smart App Control, 파일 차단 해제 설정은 변경하지 않았다. 독립 실행 빌드 경로의 애플리케이션 제어 제약을 우회하기 위해 에디터 PlayMode 진입점을 사용했으며, 게임 규칙 검증 범위는 동일하다.
5. 위 자동 검증은 로직·복제·상태 계약을 증명한다. 섹션 4의 애니메이션 및 UI 미감 항목은 자동 준수 판정과 별개의 수동 시각 QA 권고 사항이다.
