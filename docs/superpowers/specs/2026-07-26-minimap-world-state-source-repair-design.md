# 미니맵 월드 상태 원본 개선 설계

## 1. 목적

현재 플레이어 중심 회전 미니맵의 좌표 투영과 씬 UI 배선은 존재하지만, `InGameHUDViewModel`이 실제 캐릭터가 아닌 `NetworkPlayerInfo` 오브젝트의 Transform을 읽는다. `NetworkPlayerInfo`는 참가자 상태와 닉네임을 동기화하기 위해 월드 원점에 생성되는 별도 네트워크 오브젝트이므로, 실제 이동 캐릭터의 위치와 방향을 나타내지 않는다.

탈출 마커도 목표 단계에 따라 활성화만 되고, `GameScene`에 저장된 고정 UI 좌표를 사용한다. 플레이어 중심으로 회전하는 미니맵에서는 실제 `EscapeZone` 월드 위치가 플레이어 위치와 방향에 따라 투영되어야 한다.

이번 작업은 기존 지도 베이크, `MinimapProjection`, HUD 레이아웃과 시각 스타일을 유지하면서 두 잘못된 월드 상태 원본만 교체한다.

## 2. 범위

### 포함

- 실제 Fusion PlayerObject의 위치와 방향을 플레이어 미니맵 마커 원본으로 사용
- 실제 `EscapeZone` Transform의 X/Z 위치를 탈출 마커 원본으로 사용
- 플레이어 및 탈출구 상태를 ViewModel에 공급하는 테스트 가능한 전용 어댑터
- 로컬 PlayerObject가 아직 준비되지 않은 구간의 안전한 숨김
- 최대 8인 고정 버퍼와 기존 0.1초 HUD 갱신 주기 유지
- 잘못된 `NetworkPlayerInfo.transform` 회귀를 차단하는 EditMode 계약 테스트
- 기존 씬 미니맵 참조와 탈출 마커 참조 유지

### 제외

- 지도 이미지 재베이크
- 미니맵 레이아웃, 색상, 아이콘 또는 진입 연출 변경
- 확대/축소 입력, 가장자리 방향 표시, 층별 지도
- 새로운 미션·아이템 마커
- Fusion 네트워크 프로토콜 또는 캐릭터 스폰 정책 변경

## 3. 선택한 접근

`IMinimapWorldStateSource`와 Fusion/씬 구현체를 추가한다.

ViewModel에서 `NetworkRunner`, `NetworkPlayerInfo`, `EscapeZone`을 직접 탐색하는 최소 수정안은 파일 수가 적지만, Fusion과 씬 오브젝트에 강하게 결합되어 잘못된 Transform 원본을 자동화 테스트에서 재현하기 어렵다. `PlayerSpawner`의 내부 캐릭터 딕셔너리를 공개하는 방식은 UI 때문에 스폰 책임의 공개 API가 확대되고, 각 클라이언트에서 딕셔너리가 완전하다는 추가 계약이 필요하다.

전용 상태 원본은 실제 PlayerObject 조회와 씬 목표 위치 조회를 한 경계에 격리한다. ViewModel은 DTO만 소비하므로 기존 표시 책임을 유지하고, 테스트에서는 가짜 원본으로 로컬·원격·미준비 상태를 결정적으로 검증할 수 있다.

## 4. 구성 요소

### 4.1 `MinimapWorldPlayerState`

한 플레이어의 미니맵 입력 상태를 보관하는 순수 값 타입이다.

- 월드 X/Z 위치
- 월드 Yaw
- 로컬 플레이어 여부
- 활성 여부

Fusion의 `NetworkObject`, `Transform` 또는 `PlayerRef`를 ViewModel 이벤트까지 전달하지 않는다.

### 4.2 `IMinimapWorldStateSource`

ViewModel이 필요한 최소 조회 계약만 제공한다.

- 고정 크기 대상 버퍼에 현재 실제 캐릭터 상태를 기록하고 기록 수를 반환
- 현재 탈출구 월드 위치를 안전하게 조회

호출자가 소유한 버퍼를 채우는 방식으로 0.1초 갱신 구간의 반복 배열 할당을 피한다.

### 4.3 `FusionMinimapWorldStateSource`

프로덕션 어댑터다.

1. 주입받은 `NetworkManager.Runner`가 실행 중인지 확인한다.
2. `NetworkPlayerInfo.SpawnedInstances`는 참가자 식별과 `InputAuthority` 조회에만 사용한다.
3. 각 참가자의 `PlayerRef`로 `Runner.GetPlayerObject(playerRef)`를 호출한다.
4. 반환된 실제 PlayerObject가 유효할 때만 그 Transform 위치와 Yaw를 기록한다.
5. `Runner.LocalPlayer`와 PlayerObject의 `InputAuthority`를 비교해 로컬 상태를 판정한다.
6. `EscapeZone`은 `GameLifetimeScope`에서 씬 계층 컴포넌트로 등록하고 동일 어댑터에 주입한다.

`NetworkPlayerInfo.transform.position`과 `transform.eulerAngles`는 미니맵 좌표 원본으로 사용하지 않는다.

### 4.4 `InGameHUDViewModel`

`IMinimapWorldStateSource`를 생성자에서 주입받는다. 기존 `MinimapMarkerDTO` 고정 버퍼와 `OnMinimapFrameChanged` 이벤트를 유지한다.

- 상태 원본이 기록한 실제 캐릭터 상태를 기존 마커 DTO로 변환한다.
- 로컬 상태를 마커 용량 검사와 독립적으로 먼저 캡처한다.
- 실제 로컬 PlayerObject가 없으면 `HasLocalPlayer=false` 프레임을 보낸다.
- 탈출구가 유효하면 목표 단계의 표시 여부와 함께 월드 좌표를 View에 전달한다.

### 4.5 `InGameHUDView`

기존 플레이어·이모지 투영과 동일한 `MinimapProjection.Project`를 탈출 마커에도 사용한다.

- 목표 단계가 숨김이면 탈출 마커를 비활성화한다.
- 목표 단계가 표시 상태여도 유효한 로컬 프레임이나 탈출구 좌표가 없으면 숨긴다.
- 유효할 때 실제 탈출구 X/Z를 마지막 로컬 프레임 기준으로 투영한다.
- 뷰포트 밖이면 기존 마커 정책과 동일하게 숨기며 가장자리로 Clamp하지 않는다.
- 로컬 프레임이 갱신될 때 플레이어 마커와 함께 탈출 마커 위치도 갱신한다.

## 5. 데이터 흐름

```text
NetworkPlayerInfo.InputAuthority
  → NetworkRunner.GetPlayerObject(PlayerRef)
  → 실제 캐릭터 Transform
  ┐
  ├→ FusionMinimapWorldStateSource
  │   → MinimapWorldPlayerState 고정 버퍼
  │   → InGameHUDViewModel
  │   → MinimapMarkerDTO + MinimapFrameDTO
  │   → InGameHUDView
  │   → MinimapProjection
  │   → 로컬/원격 플레이어 마커
  │
EscapeZone Transform
  → 탈출구 월드 X/Z
  → InGameHUDViewModel
  → 탈출 마커 상태
  → InGameHUDView
  → MinimapProjection
  → 탈출 마커
```

## 6. 생명주기와 실패 처리

- Runner가 없거나 실행 전이면 플레이어 수 0과 로컬 프레임 없음으로 처리한다.
- PlayerInfo는 있지만 대응 PlayerObject가 아직 없으면 해당 참가자를 이번 프레임에서 제외한다.
- 파괴되었거나 유효하지 않은 PlayerObject는 Unity 명시적 null 및 Fusion 유효성 검사 후 제외한다.
- 로컬 PlayerObject가 첫 유효 프레임 전에 없으면 모든 동적 마커를 숨긴다.
- 유효 프레임을 받은 뒤 일시적으로 로컬 PlayerObject가 누락되면 현재 View의 마지막 유효 프레임 보존 정책을 유지한다.
- `EscapeZone` 누락은 DI/씬 계약 테스트에서 실패시키며, 런타임 View에서는 예외 대신 탈출 마커를 숨긴다.
- 참가자가 8명을 넘는 비정상 입력에서는 기존 고정 버퍼 한도를 유지하되, 로컬 프레임 탐색은 버퍼 포화 뒤에도 계속한다.

## 7. 테스트 전략

### EditMode

- 가짜 `IMinimapWorldStateSource`의 실제 캐릭터 좌표가 `MinimapMarkerDTO`와 로컬 프레임에 그대로 전달된다.
- PlayerInfo용 원점 좌표와 실제 캐릭터 좌표가 다를 때 실제 캐릭터 좌표가 선택된다.
- 대응 PlayerObject가 없는 참가자는 마커에서 제외된다.
- 버퍼가 포화된 뒤 로컬 플레이어가 나타나도 로컬 프레임은 갱신된다.
- 탈출구 위치와 표시 상태가 View 이벤트에 전달된다.
- 탈출 마커가 로컬 위치·Yaw 0/90도에서 기존 `MinimapProjection` 계약과 동일하게 배치된다.
- 로컬 프레임 또는 탈출구가 없으면 탈출 마커가 숨겨진다.

### 씬·DI 계약

- `GameScene`에 `EscapeZone`이 정확히 하나 존재한다.
- `GameLifetimeScope`가 `EscapeZone`과 `IMinimapWorldStateSource` 구현을 등록한다.
- `InGameHUDView`의 기존 미니맵 정의, 지도, Viewport, 플레이어 마커와 탈출 마커 참조가 유지된다.

### 승인 후 실행할 검증

구현 코드의 Unity 컴파일 오류 확인은 필수다. EditMode, PlayMode, 하네스 검사, 실제 멀티플레이 런타임 및 시각 검증은 상세 구현 계획에서 각각 명시하며, 사용자가 실행을 승인한 항목만 수행한다.

## 8. 완료 조건

- 미니맵 플레이어 마커가 `NetworkPlayerInfo` 오브젝트가 아니라 실제 Fusion PlayerObject를 따라간다.
- 로컬 실제 캐릭터의 Yaw가 지도 회전 기준으로 사용된다.
- 탈출 마커가 고정 UI 좌표가 아니라 실제 `EscapeZone` 월드 위치를 나타낸다.
- 탈출 마커가 목표 단계, 로컬 프레임 유효성 및 뷰포트 가시성에 따라 안전하게 표시된다.
- 기존 지도 베이크, 이모지 마커, 최대 8인 버퍼, 레이아웃 및 진입 연출 동작은 변경하지 않는다.
- 상태 원본과 ViewModel/View 좌표 전달에 회귀 테스트가 존재한다.

## 9. 변경 예상 파일

- 생성: `Assets/_Game/Scripts/00_Systems/IMinimapWorldStateSource.cs`
- 생성: `Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs`
- 수정: `Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs`
- 수정: `Assets/_Game/Scripts/Data/InGameHUDDTO.cs`
- 수정: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- 수정: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`
- 수정: `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`
- 수정: `Assets/_Game/Tests/EditMode/InGameHUDViewTests.cs`
- 수정: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`

현재 설계에서는 `GameScene.unity` 직렬화 변경이 필요하지 않다. 기존 `EscapeZone`과 HUD 탈출 마커 참조를 재사용하며, 구현 중 실제 DI 등록에 씬 참조 추가가 필요하다는 증거가 확인될 때만 별도 계획 변경과 승인을 거친다.
