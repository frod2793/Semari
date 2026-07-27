# Fixed Small Red Vault Key Design

## 목표

금고를 여는 유일한 정답 아이템을 연구소 키 `LabKeyIdentity.SmallKeyRed`로 고정한다.

최종 판정은 다음 계약을 따른다.

```text
SmallKeyRed 접촉
→ 서버 권위와 라운드 상태 확인
→ 금고 개방
→ 해당 SmallKeyRed만 Despawn

나머지 8종 LabKey 접촉
→ 상태 변경 없음
→ 아이템 유지

legacy VaultKeyData 접촉
→ 정답 개방 경로 사용 금지
→ TrapKeyColor와 일치할 때만 기존 함정 페널티 적용
```

이 명세는 기존 연구소 키 설계와 게임 클리어 설계의 “9종 중 무작위 정답” 및 “legacy 색상 키 정답 개방 호환” 부분을 대체한다. 연구소 키 9종의 자산 구성, 맵 배치, 잡기·가방 정책과 금고 이후 탈출 흐름은 변경하지 않는다.

## 승인된 게임 규칙

### 정답 열쇠

- `CorrectLabKeyIdentity`는 라운드 모드와 무관하게 항상 `LabKeyIdentity.SmallKeyRed`다.
- `SmallKeyRed`만 금고를 열 수 있다.
- `CardRed`, `CardBlue`, `CardYellow`, `FloppyRed`, `FloppyBlue`, `FloppyYellow`, `SmallKeyBlue`, `SmallKeyYellow`은 금고를 열 수 없다.
- 오답 연구소 키는 금고 접촉 후에도 Despawn하지 않고 월드에 유지한다.
- 정답은 서버에서 라운드 초기화 시 한 번 설정하며 이후 라운드 동안 변경하지 않는다.

### legacy 색상 키

- `VaultKeyData`는 더 이상 금고 정답으로 처리하지 않는다.
- `CorrectKeyColor`와 `TryOpenVault(VaultKeyColor)` 정답 개방 경로는 제거한다.
- `VaultKeyData.Color == TrapKeyColor`이면 기존 `TryApplyTrapPenalty` 흐름을 유지한다.
- 함정이 아닌 legacy 색상 키는 상태, 체포 마감과 아이템 수명에 영향을 주지 않는다.
- 함정 색상은 유효한 `VaultKeyColor` 중 하나로 서버가 정한다. 더 이상 정답 색상과의 중복 배제 규칙에 의존하지 않는다.

### 단서

- 기존 `RoundClueKind.CorrectKey` 이름과 DTO 구조는 유지한다.
- `CorrectKey`의 `IntegerValue` 의미를 `VaultKeyColor`에서 `LabKeyIdentity`로 교체한다.
- 서버는 `CorrectKey` 단서에 `(int)LabKeyIdentity.SmallKeyRed`를 넣는다.
- HUD는 `CorrectKey`를 `LabKeyRules.Format((LabKeyIdentity)IntegerValue)`로 해석한다.
- 승인된 한국어 문구는 `빨간 소형 열쇠를 가져다 대면 금고가 열림`이다.
- `TrapKey`는 계속 `VaultKeyColor`로 해석하고 기존 색상 기반 함정 문구를 유지한다.
- 단서 수는 체포 시간, 정답 연구소 키, 함정 색상의 정확히 3개를 유지하므로 기존 플레이어 분배 개수와 결정적 배포 규칙은 바꾸지 않는다.

## 런타임 책임과 데이터 흐름

### `GameManager`

- 서버 권위의 `CorrectLabKeyIdentity`를 `SmallKeyRed`로 초기화하고 네트워크 상태로 복제한다.
- 테스트 모드와 일반 모드가 동일한 정답 계약을 사용하게 한다.
- `CorrectKeyColor` 네트워크 상태, 테스트용 직렬화 필드와 색상 정답 개방 진입점을 제거한다.
- `TrapKeyColor`와 함정 페널티 진입점은 유지한다.
- 라운드 단서 생성 시 `CorrectKey`에 `CorrectLabKeyIdentity` 값을 기록한다.

### `VaultController`

- `LabItemData.LabKeyIdentity`가 `SmallKeyRed`와 일치할 때만 연구소 키 개방 진입점을 호출한다.
- 실제 최종 비교는 계속 서버 권위의 `GameManager.TryOpenVault(LabKeyIdentity)`가 담당한다.
- `VaultKeyData` 분기에서는 정답 개방을 시도하지 않는다.
- legacy 키가 `TrapKeyColor`와 일치할 때만 함정 페널티를 요청한다.
- 성공한 정답 또는 함정 처리에서만 해당 네트워크 아이템을 Despawn한다.

### `RoundClueFormatter`

- `CorrectKey`만 `LabKeyIdentity`로 변환한다.
- `TrapKey`는 계속 `VaultKeyColor`로 변환한다.
- 알 수 없거나 `None`인 연구소 키 값은 정상 정답 문구로 위장하지 않고 빈 문자열을 반환한다. 유효하지 않은 단서는 HUD 우선 문구에서 제외한다.

### 순수 규칙

- `LabKeyRules.All`, `Draw`와 9종 포맷 기능은 자산·도구·기존 계약을 위해 유지한다. `Draw`가 존재한다는 사실은 런타임 정답을 무작위로 선택한다는 의미가 아니다.
- 기존 `RoundKeyRules.DrawDistinct`는 색상 정답과 함정을 함께 고르는 책임을 제거한다.
- 함정 색상 선택이 별도 순수 규칙으로 필요하면 유효한 5색 중 하나만 반환하며, 범위 공급자 null과 범위 밖 인덱스를 명시적으로 거부한다.

## 씬 직렬화 정리

`Assets/_Game/Scenes/GameScene.unity`의 `GameManager` 직렬화 상태를 새 런타임 계약과 일치시킨다.

- `m_testCorrectKeyColor` 직렬화 값을 제거한다.
- `m_testCorrectLabKeyIdentity`를 제거한다. 테스트 모드도 고정 정답을 사용하므로 Inspector 선택값을 남기지 않는다.
- 제거되는 `CorrectKeyColor` 네트워크 프로퍼티의 `_CorrectKeyColor` 직렬화 값을 Unity 재직렬화 결과에서 제거한다.
- `CorrectLabKeyIdentity`의 초기 직렬화 네트워크 값은 런타임 서버 초기화 이전의 기본값일 뿐 정답 설정으로 사용하지 않는다.
- `m_testTrapKeyColor`, `_TrapKeyColor`, `TrapKeyColor` 계약은 유지한다.
- 씬의 `LabSmallKeyRed`를 포함한 연구소 키 9종 배치와 `VaultController` 참조는 변경하지 않는다.

씬 YAML을 수동 문자열 치환으로 완료 처리하지 않는다. 대상 linked worktree 전용 Unity Editor와 MCP가 준비된 뒤 직렬화 필드 제거를 반영하고, Unity가 재직렬화한 결과를 검토한다.

## 오류와 중복 접촉 처리

- 서버 권위가 없거나 `GameState.Playing`이 아니거나 `ObjectivePhase.Locked`가 아니면 모든 금고 접촉을 상태 변경 없이 거부한다.
- `LabKeyIdentity.None`, 정의되지 않은 enum 값과 `SmallKeyRed`가 아닌 연구소 키는 금고를 열지 않는다.
- `VaultKeyData`가 함정 색상과 다르면 상태 변경과 Despawn을 하지 않는다.
- 이미 열린 금고 또는 종료 단계의 접촉은 상태 변경과 Despawn을 하지 않는다.
- 동일 `NetworkId`의 동시·중복 접촉은 기존 예약 집합으로 한 번만 처리한다.
- 처리에 실패하면 예약한 `NetworkId`를 집합에서 제거해 이후 유효한 재접촉을 허용한다.
- 정답 개방 또는 함정 페널티가 성공한 뒤에만 예약을 유지하고 아이템을 한 번 Despawn한다.
- 새 라운드가 `Locked`로 시작하면 이전 라운드의 처리 ID 집합을 비운다.
- 유효하지 않은 `CorrectKey` 단서 값은 잘못된 정답 문구를 만들지 않는다. 서버 초기화와 테스트가 해당 상태의 생성을 차단한다.

## 정확한 구현 변경 파일

### 런타임

- `Assets/_Game/Scripts/01_Managers/GameManager.cs`
  - `SmallKeyRed` 고정 초기화
  - 색상 정답 상태·직렬화 필드·개방 오버로드 제거
  - 함정 색상 초기화 유지
  - `CorrectKey` 단서 payload를 `CorrectLabKeyIdentity`로 교체
- `Assets/_Game/Scripts/08_Props/VaultController.cs`
  - legacy 정답 개방 분기 제거
  - legacy 함정 분기 유지
  - 연구소 정답·오답 및 중복 접촉 처리 유지
- `Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs`
  - 색상 정답 전이와 `DrawDistinct` 제거 또는 함정 전용 순수 규칙으로 축소
- `Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs`
  - `RoundClueKind.CorrectKey`의 값 계약 문서화
  - `VaultKeyColor`와 DTO 구조 자체는 함정 경로를 위해 유지
- `Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs`
  - `CorrectKey`의 `LabKeyIdentity` 포맷
  - 유효하지 않은 연구소 키 값 거부

### 씬

- `Assets/_Game/Scenes/GameScene.unity`
  - 제거된 테스트 정답 필드와 색상 정답 네트워크 직렬화 잔여값 정리
  - 기존 함정 설정과 9종 연구소 키 배치 보존

### 테스트

- `Assets/_Game/Tests/EditMode/Items/LabKeyRulesTests.cs`
  - `SmallKeyRed` 포맷과 유효성 계약
  - 런타임 고정 정책과 범용 9종 도메인 목록을 구분
- `Assets/_Game/Tests/EditMode/RoundClueDistributorTests.cs`
  - 정확히 3개 단서와 `CorrectKey`의 `LabKeyIdentity` payload 보존
- `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`
  - `SmallKeyRed` 정답 문구
  - `None`·정의되지 않은 연구소 키 값 비표시
  - 함정 색상 문구 회귀 방지
- `Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs`
  - `SmallKeyRed`만 개방·Despawn
  - 다른 8종 각각 개방·Despawn 불가
  - 라운드 동안 고정 정답 불변
  - legacy 색상 키 개방 차단과 함정 처리 유지
- `Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs`
  - legacy `VaultKeyData` 정답 개방 테스트 제거
  - legacy 비함정 키 무효와 함정 단일 페널티·단일 Despawn 검증
  - 중복 접촉, 이미 열린 금고와 새 라운드 예약 집합 초기화 회귀 검증
- `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`
  - 실제 `GameManager` 경계에서 `CorrectLabKeyIdentity == SmallKeyRed`
  - 배포된 `CorrectKey` payload와 HUD 의미 일치
  - 제거된 색상 개방 API를 사용하지 않는 통합 흐름

새 구현 파일이나 새 단서 종류는 만들지 않는다. 테스트 파일은 기존 책임에 맞춰 수정하며 별도 대형 fixture를 추가하지 않는다.

## 테스트 설계

### EditMode

- `LabKeyRules.Format(SmallKeyRed)`가 `빨간 소형 열쇠`를 반환한다.
- `CorrectKey` DTO의 `SmallKeyRed` 값이 승인 문구로 포맷된다.
- `CorrectKey`의 `None`과 정의되지 않은 값은 빈 문자열이다.
- `TrapKey`의 다섯 색상 포맷은 기존 결과를 유지한다.
- 2·3·4인 분배에서 핵심 단서는 계속 정확히 3개이며 누락·중복 규칙이 기존 계약과 같다.
- 함정 색상 선택 순수 규칙이 있다면 공급자 경계와 다섯 유효 색상을 검증한다.

### PlayMode

- `SmallKeyRed` 접촉은 `Locked → VaultOpened` 전이, 마감 조정과 해당 키의 단일 Despawn을 발생시킨다.
- 나머지 8종을 각각 접촉해도 `Locked`, 마감과 키 생존 상태가 유지된다.
- 다섯 색상의 legacy `VaultKeyData`는 정답 개방을 발생시키지 않는다.
- 현재 `TrapKeyColor`와 일치하는 legacy 키만 기존 단일 페널티와 단일 Despawn을 발생시킨다.
- 동일 키 collider의 중복 호출은 상태 전이·페널티·Despawn을 한 번만 발생시킨다.
- 권위 없음, Waiting, 이미 열린 금고와 종료 단계에서는 상태와 아이템이 보존된다.
- 일반 모드와 테스트 모드 모두 `CorrectLabKeyIdentity == SmallKeyRed`이며 여러 틱 이후에도 바뀌지 않는다.
- 실제 초기 참가자에게 전달된 단서에서 `CorrectKey.IntegerValue == (int)SmallKeyRed`이고 정확히 한 번만 수신된다.

### 씬 계약

- `GameScene`의 `GameManager`에 제거된 `m_testCorrectKeyColor`, `m_testCorrectLabKeyIdentity`, `_CorrectKeyColor` 직렬화 항목이 남지 않는다.
- `m_testTrapKeyColor`와 `VaultController.m_gameManager` 참조는 유효하다.
- `LabSmallKeyRed`를 포함한 연구소 키 9종의 기존 배치 수와 각 `LabItemData` 식별자가 유지된다.

## 검증 경계

구현 단계에서 프로젝트 하네스의 현재 권한 정책을 적용한다.

- 구현은 승인된 별도 구현 계획 이후 서브 에이전트가 수행하고 메인 에이전트가 정적 리뷰한다.
- 적용 가능한 C# 변경은 대상 linked worktree 전용 Unity Editor·MCP에서 컴파일 오류와 Console error를 확인한다.
- 관련 EditMode·PlayMode·씬 계약 테스트는 사용자가 해당 실행을 현재 요청한 경우에만 수행한다.
- 실행하지 않은 테스트, 런타임·Inspector·시각 검증과 외부 CI는 `not_run`으로 보고한다.
- 테스트 실행 결과가 없으면 정답 고정이나 네트워크 동작이 검증 완료됐다고 주장하지 않는다.

## 완료 조건

- 서버 라운드의 `CorrectLabKeyIdentity`가 항상 `SmallKeyRed`다.
- `SmallKeyRed`만 금고를 열고 소비된다.
- 다른 8종 연구소 키는 금고를 열거나 소비되지 않는다.
- legacy `VaultKeyData`는 금고를 열지 못한다.
- legacy 함정 키의 기존 페널티와 성공 시 소비는 유지된다.
- `CorrectKey` 단서가 `SmallKeyRed`를 한국어로 정확히 안내한다.
- 중복·무효 접촉이 상태, 마감 또는 아이템 수명을 잘못 변경하지 않는다.
- 씬에서 제거된 직렬화 필드의 잔여값이 없고 기존 키 배치와 함정 설정이 보존된다.

## 범위 제외

- Player Build
- 실제 Host/Client 별도 프로세스 멀티플레이 검증
- 새 단서 종류 또는 단서 개수 변경
- 연구소 키 9종의 자산·프리팹·맵 배치 변경
- 함정 페널티 수치나 체포 마감 계산 변경
- 금고 개방 이후 엘리베이터·탈출·결과 화면 흐름 변경
- 금고, 열쇠 또는 HUD의 신규 시각 자산
- 구현 계획 작성과 구현 코드·씬·테스트 수정
