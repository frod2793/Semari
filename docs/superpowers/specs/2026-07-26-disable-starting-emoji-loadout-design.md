# 게임 시작 이모지 미지급 설계

## 목표

인게임 라운드가 시작될 때 플레이어 핫바에 이모지 카드가 자동 지급되지 않도록 한다. 이모지는 월드에 배치된 카드를 가까이에서 자동 획득한 뒤 사용하는 흐름으로만 진입한다.

## 확인된 원인

`GameManager.FixedUpdateNetwork()`가 서버 틱마다 `TryGrantStartingEmojiLoadout()`를 호출한다. 이 메서드는 게임 상태가 `Playing`이고 초기 참가자 인벤토리가 모두 준비되면 `EmojiStartingLoadoutData`에 설정된 카드 3종을 각 5장씩 지급한다. `m_hasGrantedStartingLoadout`은 중복 지급만 막으므로 첫 지급 자체는 항상 발생한다.

## 변경 범위

### `GameManager`

- `FixedUpdateNetwork()`에서 `TryGrantStartingEmojiLoadout()` 호출을 제거한다.
- 더 이상 호출되지 않는 `TryGrantStartingEmojiLoadout()` 메서드를 제거한다.
- 지급 완료 여부만 관리하던 `m_hasGrantedStartingLoadout` 상태를 다른 경로에서 사용하지 않는지 확인한 뒤 제거한다.
- 라운드 참가자 캡처, 단서 지급, 게임 상태와 타이머 갱신은 그대로 유지한다.

### 시작 로드아웃 데이터와 검증

- `m_startingEmojiLoadout` 직렬화 필드는 유지한다.
- `EmojiStartingLoadoutData` 에셋과 타입은 유지한다.
- `ValidateItemAcquisitionConfiguration()`의 스테이지 이모지 수용량 검증은 유지한다.
- `PlayerInventory.Internal_CanGrantStartingLoadout()`은 이번 범위에서 제거하지 않는다. 시작 로드아웃 데이터 계약과 기존 검증 도구가 참조하므로 별도 정리 작업으로 분리한다.
- GameScene의 `m_startingEmojiLoadout` 직렬화 참조를 변경하지 않는다.

이로써 런타임 지급만 제거하고, 기존 스테이지 수용량·에디터 검증 계약에는 영향을 주지 않는다.

## 런타임 흐름

1. 서버가 GameScene에서 `GameManager.StartGame()`을 실행한다.
2. 게임 상태가 `Playing`으로 전환된다.
3. 서버 틱은 플레이어 스포너 동기화, 라운드 단서 배포, 상태·시계 갱신을 수행한다.
4. 시작 이모지 지급 경로는 호출되지 않는다.
5. 플레이어 핫바는 다른 시스템이 아이템을 넣지 않는 한 빈 상태로 유지된다.
6. 월드 이모지에 접근하면 기존 자동 획득 경로를 통해 핫바에 들어온다.

## 유지되는 기능

- 월드 이모지 정적 배치
- 근접 자동 획득
- 인벤토리 수용 실패 시 월드 이모지 보존
- 투척 성공 후 핫바 소비
- 부착 횟수 보존
- 벽·지면 부착 횟수 증가
- 최대 부착 횟수 도달 시 폭발·삭제
- 데칼 최대 개수와 네트워크 권한 정책
- HUD 및 첫 등장 연출

## 테스트 계약 변경

`GameManagerRoundIntegrationPlayModeTests`에서 다음 계약을 변경한다.

- `ProductionRound_UsesActualGameManagerBoundaries`
  - 기존: 시작 이모지 3종·총 15장
  - 변경: 게임 시작 후 핫바의 이모지 카드 종류와 총 수량 모두 0

- `TryGrantStartingEmojiLoadout_IsIdempotent`
  - 시작 지급 메서드가 제거되므로 테스트를 삭제한다.
  - 게임 시작 후 여러 틱이 지나도 이모지가 새로 지급되지 않는 계약은 `ProductionRound_UsesActualGameManagerBoundaries` 또는 별도의 미지급 유지 테스트로 검증한다.

- `TryGrantStartingEmojiLoadout_WithFullInventory_FailsCleanly`
  - `PlayerInventory.Internal_CanGrantStartingLoadout()` 데이터 계약을 검증하므로 이번 범위에서는 유지한다.
  - 테스트 이름이 GameManager 지급 경로를 의미한다면 인벤토리 사전 검증 계약을 드러내는 이름으로 변경한다.

## 오류와 호환성

- 지급 호출만 제거하므로 시작 로드아웃 에셋이 설정되어 있어도 인벤토리에는 아무것도 지급되지 않는다.
- 시작 로드아웃 에셋은 기존 스테이지 수용량 검증에 계속 사용된다.
- 월드 이모지 획득 경로에는 변경이 없으므로 빈 핫바에서 정상적으로 첫 카드를 획득할 수 있다.
- 기존 저장된 인벤토리 또는 테스트가 명시적으로 넣은 아이템까지 강제로 삭제하지 않는다.

## 검증 기준

### 정적 검증

- `FixedUpdateNetwork()`에 `TryGrantStartingEmojiLoadout()` 호출이 없다.
- `GameManager`에 시작 지급 메서드와 지급 완료 상태가 남아 있지 않다.
- `TryDistributeRoundClues()`, `UpdateGameState()`, `UpdateGameClock()` 호출은 유지된다.
- 월드 획득·투척·부착 관련 소스에는 변경이 없다.
- GameScene과 `m_startingEmojiLoadout` 직렬화 참조에는 변경이 없다.

### 자동·수동 검증

- 게임 시작 후 핫바 이모지 종류 수가 0이다.
- 게임 시작 후 핫바 이모지 총 수량이 0이다.
- 여러 네트워크 틱이 지나도 이모지가 자동 지급되지 않는다.
- 월드 이모지에 접근하면 정상적으로 획득된다.
- 호스트와 클라이언트 모두 시작 핫바가 비어 있다.

사용자 지침에 따라 실제 테스트, Unity 컴파일과 PlayMode 검증은 별도로 요청받았을 때 수행한다.

## 제외 범위

- 시작 로드아웃 ScriptableObject와 에셋 삭제
- 스테이지 이모지 수용량 규칙 재설계
- 월드 이모지 배치 수량 조정
- 기존 저장 데이터의 강제 초기화
- HUD와 인게임 첫 등장 연출 변경
