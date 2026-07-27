# Game Clear Elevator Design

## 목표

현재 `GameScene`에서 플레이어가 실제 플레이만으로 라운드를 클리어할 수 있게 한다.

최종 흐름은 다음과 같다.

```text
라운드 시작
→ 단서로 정답 열쇠 식별
→ 맵에서 정답 열쇠 획득
→ 금고에 열쇠 접촉
→ 금고 개방
→ 탈출용 엘리베이터 양문 개방
→ 활성 플레이어 전원 엘리베이터 탑승
→ Cleared
→ Ending
→ 성공 결과 화면
```

## 현재 상태와 문제

다음 클리어 기반 기능은 이미 구현돼 있다.

- `GameManager`가 라운드마다 `CorrectLabKeyIdentity`를 선택한다.
- `VaultController`가 정답 열쇠 접촉을 서버 권위로 판정한다.
- 금고 개방 시 `ObjectivePhase`가 `VaultOpened`로 전환된다.
- `EscapeZone`은 활성 플레이어 전원이 내부에 있는지 서버에서 판정한다.
- 전원 진입 시 `ObjectivePhase`가 `Cleared`, `CurrentState`가 `Ending`으로 전환된다.
- `RoundResultViewModel`과 `RoundResultView`가 성공 결과 화면을 표시한다.

하지만 현재 `GameScene`에는 연구소 열쇠 9종이 배치되지 않았고 라운드 시작 시 생성하는 경로도 없다. 또한 금고 개방 상태와 탈출용 엘리베이터 문 연출을 연결하는 컴포넌트가 없다. 따라서 정상 플레이에서는 금고를 열 수 없고, 금고가 열리더라도 엘리베이터 문이 탈출 가능 상태로 바뀐다는 시각·물리 계약이 없다.

## 승인된 플레이 규칙

### 열쇠

- 연구소 열쇠 9종을 `GameScene`에 모두 고정 배치한다.
- 세 주요 맵 구역에 각 3개씩 분산한다.
- 열쇠 종류:
  - 빨강·파랑·노랑 카드키
  - 빨강·파랑·노랑 플로피 디스크
  - 빨강·파랑·노랑 소형 열쇠
- 매 라운드 정답은 기존 `CorrectLabKeyIdentity` 무작위 선택을 유지한다.
- 플레이어는 분배된 단서를 통해 정답 열쇠를 식별한다.
- 정답 열쇠만 금고를 열고 소비된다.
- 오답 열쇠는 소비되지 않으며 금고·엘리베이터 상태도 변경하지 않는다.

### 금고

- `VaultController`의 서버 권위 판정을 유지한다.
- 정답 열쇠 접촉 성공 시 `ObjectivePhase`를 `VaultOpened`로 전환한다.
- 동일 네트워크 열쇠의 중복 접촉은 기존 예약 집합으로 차단한다.
- 금고 문 충돌체와 보상 활성화는 기존 금고 개방 상태를 사용한다.

### 탈출용 엘리베이터

- 기존 `GameScene`의 `Elevator_Door_L (1)`과 `Elevator_Door_R (1)`을 탈출용 양문으로 사용한다.
- 별도 프레젠테이션 컴포넌트 `EscapeElevatorDoorController`가 문 상태를 담당한다.
- `GameManager.ObjectivePhase`가 `VaultOpened`일 때 문을 연다.
- `Locked`일 때 문을 닫는다.
- `Cleared` 또는 `Arrested` 이후에는 마지막 문 상태를 유지하고 추가 트윈을 만들지 않는다.
- 문 이동은 기존 `DoorTweenController`를 재사용한다.
- 네트워크 RPC를 새로 만들지 않는다. 모든 피어가 복제된 `ObjectivePhase`를 관찰해 동일한 문 상태를 표시한다.
- Late Join 및 Spawn 직후에도 현재 상태를 읽어 즉시 맞춘다.

### 클리어

- 기존 `EscapeZone`을 엘리베이터 내부 탑승 판정으로 유지한다.
- 탈출 구역은 `VaultOpened` 전에는 비활성이다.
- `VaultOpened` 이후 활성 플레이어가 한 명 이상이고 전원이 내부에 들어와야 한다.
- 일부 플레이어만 탑승하거나 활성 플레이어가 0명이면 클리어되지 않는다.
- 체포 마감과 탈출이 같은 서버 틱에 발생하면 기존 정책대로 `Arrested`가 우선한다.

## 컴포넌트 경계

### `GameManager`

- 권위 있는 라운드 상태와 정답 열쇠를 유지한다.
- 문 Transform이나 트윈을 직접 제어하지 않는다.

### `VaultController`

- 접촉한 열쇠의 유효성과 서버 권위를 검증한다.
- 정답 열쇠 성공 시 금고 개방 상태를 요청한다.
- 엘리베이터 문을 직접 참조하지 않는다.

### `EscapeElevatorDoorController`

- `GameManager`의 목표 단계 변경을 구독한다.
- `DoorTweenController`에 열림·닫힘 상태만 전달한다.
- 초기화·Spawn·Late Join에서 현재 목표 단계에 맞춰 상태를 복원한다.
- 비주얼 및 통행 가능 상태만 담당하며 클리어 판정을 수행하지 않는다.

### `EscapeZone`

- 엘리베이터 내부 플레이어 접촉을 추적한다.
- 활성 플레이어 전원 탑승 시 서버에 클리어를 요청한다.
- 문 Transform이나 열쇠를 알지 않는다.

## 씬 구성

- `RoundObjectives/Vault`: 기존 `VaultController` 유지
- `RoundObjectives/EscapeZone`: 기존 위치 `(18, 0, -19)`와 트리거 유지
- 탈출용 엘리베이터 문 부모에 `DoorTweenController`를 구성한다.
- 같은 오브젝트 또는 인접 전용 오브젝트에 `EscapeElevatorDoorController`를 구성한다.
- `GameManager`와 `DoorTweenController` 참조를 직렬화한다.
- 기존 일반문 7개의 `m_standardDoors` 배열에는 탈출용 엘리베이터 문을 추가하지 않는다.
- 열쇠 9종은 기존 고정 아이템 배치 루트 아래 세 구역에 3개씩 배치한다.
- 각 열쇠는 유효한 `ItemPickup`, `NetworkObject`, collider 및 ItemData 참조를 유지한다.

## 오류 처리

- `GameManager` 또는 `DoorTweenController` 참조가 누락되면 오류를 한 번 기록하고 문 상태 갱신을 중단한다.
- 잘못된 열쇠, 권위 없는 피어, 이미 열린 금고, 종료된 라운드 요청은 상태 변경 없이 거부한다.
- 중복 목표 단계 이벤트는 기존 트윈을 중복 생성하지 않는다.
- 문 제어 실패가 클리어 판정을 위조하지 않는다. 권위 있는 종료 조건은 계속 `GameManager`와 `EscapeZone`에만 존재한다.

## 검증 설계

### RED

- 씬 계약 테스트로 현재 열쇠 9종 배치 누락을 검출한다.
- 엘리베이터 양문과 `EscapeElevatorDoorController` 연결 누락을 검출한다.
- 금고 개방 전 닫힘, 개방 후 열림 상태 전환 테스트를 먼저 작성하고 실패를 확인한다.

### GREEN

- 열쇠 9종이 각각 정확히 한 번 배치됐는지 확인한다.
- 각 구역에 정확히 3개가 배치됐는지 확인한다.
- 오답 열쇠가 금고·문 상태를 변경하지 않는지 확인한다.
- 정답 열쇠가 `VaultOpened`로 전환하고 엘리베이터 문을 여는지 확인한다.
- Late Join 상태에서 이미 열린 문을 즉시 복원하는지 확인한다.
- 활성 플레이어 전원 탑승 시 `Cleared → Ending`으로 전환되는지 확인한다.
- 0명·일부 탑승·체포 마감 동시 발생 경계를 확인한다.

### 실행 검증

- 대상 Unity Editor·MCP가 전용 워크트리의 물리 `projectRoot`와 정확히 일치해야 한다.
- C# 컴파일 오류 0건을 확인한다.
- 관련 EditMode 및 PlayMode 테스트를 실행한다.
- 가능하면 실제 Host/Client 2인 실행으로 다음을 검증한다.
  - 동일 라운드 정답·단서 동기화
  - 정답 열쇠 획득 및 금고 개방
  - 양쪽 피어의 엘리베이터 문 개방
  - 전원 탑승 후 `Cleared`와 성공 결과 화면

실제 2인 실행이 환경 문제로 불가능하면 컴파일·자동화 테스트와 런타임 증거를 구분해 보고하며, 실행하지 않은 범위를 성공으로 표현하지 않는다.

## 범위 제외

- 엘리베이터 층 이동 또는 별도 탈출 씬
- 열쇠 인벤토리 저장 기능
- 새 단서 종류
- 금고·엘리베이터 신규 3D 모델
- 일반문 7개의 근접 개폐 정책 변경
- 라운드 결과 UI의 시각 개편
