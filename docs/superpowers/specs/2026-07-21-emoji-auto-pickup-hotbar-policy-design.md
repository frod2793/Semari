# 이모지 자동 획득 및 핫바 정책 설계

## 목표

- 핫바에는 `EmojiCardData` 아이템만 저장한다.
- 서버 권한 플레이어가 반경 1.5m 안의 이모지를 자동으로 획득한다.
- 일반 월드 아이템의 잡기, 놓기, 가방 저장과 현재 키 입력은 유지한다.

## 선택한 구조

플레이어의 `PlayerInteractionController`가 서버의 `FixedUpdateNetwork`에서 일정 주기로 반경 1.5m를 검사한다. 검출된 `ItemPickup` 중 `EmojiCardData`만 기존 서버 수집 경로로 전달한다. 월드 아이템마다 트리거를 추가하지 않아 프리팹 변경을 피하고, 수집 주체인 `PlayerRef`를 명확하게 유지한다.

`PlayerInventory.Internal_TryAddItem`은 `ItemDatabase`에서 아이템 데이터를 조회하여 `EmojiCardData`가 아닌 아이템을 거부한다. 따라서 근접 수집 외 다른 호출 경로에서도 일반 아이템이 핫바에 들어오지 않는다.

## 동작 규칙

1. 자동 획득 거리는 플레이어 위치 기준 1.5m다.
2. 서버만 획득 판정을 수행한다.
3. 이모지의 기존 회수 횟수와 핫바 용량 규칙을 유지한다.
4. 핫바가 가득 차면 이모지는 월드에 남는다.
5. 일반 아이템은 자동 획득하지 않고 핫바에도 저장하지 않는다.
6. E, F, B 및 마우스 입력 바인딩과 손으로 잡은 물건의 상태는 변경하지 않는다.
7. 두 플레이어가 동시에 접근하면 서버에서 먼저 성공한 수집만 적용된다.

## 변경 파일

- `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`: 핫바 이모지 전용 정책
- `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`: 1.5m 서버 근접 탐지
- `Assets/_Game/Tests/EditMode/EmojiHotbarPolicyTests.cs`: 순수 타입 정책 테스트
- `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`: 근접 수집 및 네트워크 회귀 테스트

## 검증 경계

사용자 요청에 따라 구현을 먼저 완료한다. 이후 관련 EditMode/PlayMode 테스트, Unity 컴파일, 콘솔 오류를 별도 검증 단계에서 실행한다.
