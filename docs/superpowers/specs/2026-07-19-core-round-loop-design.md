# 핵심 라운드 루프 설계

**작성일:** 2026-07-19  
**대상 프로젝트:** GW_Devpirot  
**범위:** 개인 단서 → 금고 판정 → 체포 마감 → 전원 탈출

## 1. 목표

현재 구현된 Fusion 기반 시계, 개인 인벤토리, 전리품 들기, 가방 저장, 개인 재화, HUD를 유지하면서 한 판을 완결하는 서버 권위 핵심 루프를 추가한다.

```text
라운드 준비
→ 개인 단서 분배
→ 열쇠 탐색 및 금고 판정
→ 금고 개방과 탈출구 활성화
→ 고가치 전리품 회수
→ 체포 마감 전 활성 플레이어 전원 동시 탈출
→ 클리어 또는 체포
```

## 2. 확정된 제품 규칙

### 2.1 가방

- 가방에는 **현재 손에 들고 있는 필드 전리품만** 넣을 수 있다.
- 조준 중인 필드 아이템은 가방에 넣을 수 없다.
- 저장은 현재처럼 단발 입력으로 즉시 처리한다.
- 홀드 진행 바와 홀드 취소는 이번 범위에서 제외한다.
- 금고 열쇠는 가방 저장 불가 아이템이다.
- 금고 내부의 고가치 전리품은 일반 가방 저장 규칙을 그대로 사용한다.

### 2.2 개인 단서

한 라운드의 공유 진실은 세 조각이다.

1. 체포 예정 시각
2. 금고를 여는 정답 열쇠 색상
3. 함정을 작동시키는 오답 열쇠 색상

분배 규칙:

- 2명: 한 명에게 2개, 다른 한 명에게 1개를 지급한다.
- 3명: 각 플레이어에게 서로 다른 단서 1개씩 지급한다.
- 4명 이상: 첫 3명에게 핵심 단서를 하나씩 지급하고, 나머지 인원에게 세 단서를 순환 중복 지급한다.
- 분배 전 플레이어 목록을 `PlayerRef.RawEncoded` 오름차순으로 정렬한다. 서버마다 순서가 달라지는 것을 방지한다.
- 단서는 `RpcTargets.InputAuthority`로 해당 플레이어에게만 전달한다.

### 2.3 시간과 체포

- 시작 시각의 시는 `0..23`에서 서버가 무작위로 선택한다.
- 시작 분은 항상 `00`이다.
- 초기 체포 마감은 라운드 시작 후 `60, 90, 120, 150, 180` 게임 분 중 하나다.
- 현실 2초는 게임 1분이다.
- 화면에는 24시간 `HH:mm` 형식으로 표시한다.
- 내부 판정은 자정 순환과 분리된 `ElapsedGameMinutes`와 `ArrestDeadlineElapsedMinutes`를 사용한다.
- 금고 개방 시 최종 체포 마감은 `min(기존 마감, 금고 개방 경과 분 + 30)`이다.
- 오답 열쇠가 접촉하면 마감을 30게임 분 앞당긴다. 변경된 마감이 현재 경과 분 이하이면 즉시 체포 처리한다.
- 클리어와 체포 조건이 같은 네트워크 틱에 성립하면 체포가 우선한다.

### 2.4 금고와 열쇠

- 라운드마다 정답 색상과 오답 색상을 서로 다르게 선택한다.
- 열쇠는 `VaultKeyData`로 식별하며 색상 ID를 가진다.
- 열쇠가 금고 판정 트리거에 접촉하면 서버가 판정한다.
- 정답 열쇠와 오답 열쇠 모두 판정 즉시 소모되어 필드에서 제거된다.
- 정답 열쇠는 금고를 한 번만 개방한다.
- 오답 열쇠는 금고를 열지 않고 체포 마감을 30게임 분 앞당긴다.
- 금고가 열린 뒤 추가 열쇠 접촉은 결과 없이 소모하지 않는다.
- 금고 내부 고가치 전리품은 라운드 시작부터 씬에 배치되어 있다. 잠긴 문과 충돌체가 접근만 차단하며, 개방 시 새 전리품을 생성하지 않는다.

### 2.5 탈출

- 출구는 금고가 열리기 전까지 비활성이다.
- 금고가 열리면 출구 판정과 HUD/월드 표시를 활성화한다.
- 서버는 `NetworkRunner.ActivePlayers` 중 유효한 플레이어 오브젝트가 있는 플레이어를 활성 플레이어로 간주한다.
- 연결 해제된 플레이어는 다음 판정부터 활성 인원에서 제외한다.
- 활성 플레이어 전원이 같은 시점에 출구 트리거 안에 있을 때만 클리어한다.
- 한 명씩 개별 탈출시키거나 게임에서 제거하지 않는다.
- 체포 마감 도달 여부를 먼저 확인한 뒤 탈출 성공을 판정한다.

## 3. 상태 모델

기존 `GameState`는 씬 수명주기(`Waiting`, `Playing`, `Ending`)로 유지한다. 목표 진행 상태를 별도 네트워크 enum으로 둔다.

```csharp
public enum RoundObjectivePhase
{
    Locked = 0,
    VaultOpened = 1,
    Cleared = 2,
    Arrested = 3
}
```

`GameManager`가 다음 네트워크 상태의 단일 소유자다.

```csharp
[Networked] public RoundObjectivePhase ObjectivePhase { get; set; }
[Networked] public int StartMinuteOfDay { get; set; }
[Networked] public int ElapsedGameMinutes { get; set; }
[Networked] public int ArrestDeadlineElapsedMinutes { get; set; }
[Networked] public VaultKeyColor CorrectKeyColor { get; set; }
[Networked] public VaultKeyColor TrapKeyColor { get; set; }
```

불변 조건:

- `CorrectKeyColor != TrapKeyColor`
- `ArrestDeadlineElapsedMinutes >= 0`
- `VaultOpened`에서만 출구를 활성화할 수 있다.
- `Cleared`와 `Arrested`는 종착 결과이며 서로 전환할 수 없다.
- 종착 결과는 `Ending` 전환과 기존 가방 정리를 정확히 한 번만 호출한다.
- 개인 지갑은 기존 정책대로 스테이지 종료 시 보존한다.

## 4. 컴포넌트 경계

### 4.1 순수 도메인 로직

`RoundClockRules`

- 시작 시각과 체포 마감 후보를 검증한다.
- 금고 개방 후 30분 마감과 오답 30분 단축을 계산한다.
- 24시간 표시 시각을 계산한다.
- Unity 오브젝트와 Fusion API에 의존하지 않는다.

`RoundClueDistributor`

- 정렬된 플레이어 ID와 세 단서를 입력받아 결정적인 분배 결과를 반환한다.
- 네트워크 전송을 직접 수행하지 않는다.

`EscapeCompletionPolicy`

- 활성 플레이어 집합과 출구 내부 집합이 정확히 일치하는지 판정한다.
- 빈 활성 플레이어 집합은 성공으로 판정하지 않는다.

### 4.2 런타임 컴포넌트

`GameManager`

- 서버 권위 초기 설정과 분 단위 시계 갱신
- 금고 개방, 오답 패널티, 탈출 성공 요청의 최종 검증
- 체포 우선순위와 종착 결과 관리
- 기존 로비 복귀와 가방 정리 재사용

`VaultController`

- 금고 트리거에서 `VaultKeyPickup`을 식별
- 정답/오답 결과를 `GameManager`에 요청
- 성공 시 문 Animator와 차단 Collider를 개방 상태로 동기화
- 열쇠 소모는 서버에서만 수행

`VaultKeyPickup`

- `ItemPickup`과 같은 네트워크 오브젝트에 부착
- `VaultKeyData.Color`를 런타임에서 제공
- 일반 손 들기/내려놓기는 허용하되 가방 저장은 금지

`PlayerRoundClueHandler`

- 입력 권한 클라이언트만 자신의 `RoundClueDTO[]`를 수신
- 기존 행동 미션용 `PlayerMissionHandler`와 데이터를 섞지 않는다.

`EscapeZone`

- 서버 트리거 진입/이탈을 `PlayerRef` 집합으로 추적
- 연결 해제·despawn된 플레이어를 판정 시 제거
- 출구가 활성이고 전원이 내부에 있을 때 `GameManager.TryCompleteEscape()` 요청

## 5. 데이터 모델

```csharp
public enum VaultKeyColor : byte
{
    Red = 1,
    Blue = 2,
    Green = 3,
    Purple = 4,
    Yellow = 5
}

public enum RoundClueKind : byte
{
    ArrestTime = 1,
    CorrectKey = 2,
    TrapKey = 3
}

public struct RoundClueDTO : INetworkStruct
{
    public RoundClueKind Kind;
    public int IntegerValue;
}
```

- `ArrestTime.IntegerValue`: 표시용 체포 시각의 `minuteOfDay`.
- 열쇠 단서의 `IntegerValue`: `VaultKeyColor`의 정수값.
- 문자열은 DTO에 저장하지 않는다. 클라이언트 표현 계층이 한국어 문구를 생성한다.

`ItemData`에는 다음 속성을 추가한다.

```csharp
[SerializeField] private bool m_canStoreInBag = true;
public bool CanStoreInBag => m_canStoreInBag;
```

기존 아이템은 직렬화 기본값과 마이그레이션 검증을 통해 `true`를 유지하고, 열쇠 에셋만 `false`로 설정한다.

## 6. 데이터 흐름

### 6.1 라운드 시작

1. 서버가 시작 시, 초기 마감, 정답·오답 색상을 생성한다.
2. `GameManager`가 네트워크 상태를 기록한다.
3. `RoundClueDistributor`가 활성 플레이어 기준 단서를 분배한다.
4. 각 `PlayerRoundClueHandler`에 Target RPC로 자신의 단서만 전달한다.
5. HUD는 로컬 핸들러의 단서를 펼침 패널에 렌더링한다.

### 6.2 금고 판정

1. 열쇠 오브젝트가 `VaultController` 트리거에 진입한다.
2. 서버가 스폰 상태, 열쇠 데이터, 현재 단계 `Locked`를 재검증한다.
3. 정답이면 `TryOpenVault`, 오답이면 `TryApplyTrapPenalty`를 호출한다.
4. 처리 성공 시에만 열쇠를 despawn한다.
5. 성공 개방은 문 차단을 해제하고 출구를 활성화한다.

### 6.3 탈출과 체포

1. 매 게임 분 갱신 직후 서버가 `ElapsedGameMinutes >= ArrestDeadlineElapsedMinutes`를 검사한다.
2. 참이면 `Arrested`로 종결한다.
3. 거짓이면 `EscapeZone`이 현재 활성 플레이어 전원이 내부인지 검사한다.
4. `GameManager.TryCompleteEscape`가 마감을 다시 확인한 뒤 `Cleared`로 종결한다.
5. 종결 처리는 기존 `Ending` 연출과 로비 복귀를 사용한다.

## 7. HUD

- 단서 패널: 로컬 플레이어의 단서를 모두 표시하며 다른 플레이어 단서는 표시하지 않는다.
- 시계: `HH:mm` 유지.
- 위험 강조: 금고가 열렸거나 오답 패널티가 적용된 뒤 활성화한다.
- 체포 마감: 단서로 받은 플레이어에게만 정확한 시각을 표시한다. 다른 플레이어는 공유 전까지 알 수 없다.
- 출구 마커: 금고 개방 전 숨김, 개방 후 표시.
- 결과: `Cleared`와 `Arrested`를 서로 다른 문구로 표시한다.

## 8. 오류 처리와 권위 규칙

- 모든 상태 변경 API는 서버 권위가 없으면 `false`를 반환하고 아무 상태도 변경하지 않는다.
- 잘못된 키 색상, 스폰 전 키, 이미 열린 금고, 이미 종결된 라운드는 부작용 없이 거부한다.
- 열쇠 despawn은 상태 변경 성공 후 수행한다. 실패한 판정에서 열쇠를 잃지 않는다.
- 플레이어가 단서 분배 직전에 나가면 최신 활성 플레이어 목록으로 한 번 다시 계산한다.
- 라운드 진행 중 참가한 플레이어는 이번 라운드 핵심 단서 분배 대상에 추가하지 않는다. HUD에는 “진행 중 참가” 상태를 표시하고 탈출 활성 인원에는 포함한다.
- 활성 플레이어가 0명이면 클리어하지 않고 서버가 기존 세션 종료 정책을 따른다.
- 금고 문 Animator가 없어도 논리 상태와 차단 Collider는 정상 동작해야 한다.

## 9. 테스트 전략

### EditMode

- 체포 마감 후보와 24시간 표시 계산
- 금고 개방 후 `min` 규칙
- 오답 30분 단축과 즉시 체포 경계
- 2명, 3명, 4명 이상 단서 분배 및 결정성
- 정답/오답 색상 불일치
- 빈 활성 인원 탈출 거부
- 부분 진입 거부, 전원 진입 성공
- 열쇠 `CanStoreInBag=false` 거부와 일반 전리품 허용
- 체포와 탈출 동시 조건에서 체포 우선

### PlayMode

- 서버 권위 금고 판정과 열쇠 despawn
- 오답 열쇠가 금고를 열지 않고 마감만 단축
- 금고 개방 시 문 차단과 출구 활성화
- 연결 해제 플레이어가 탈출 요구 인원에서 제외
- 금고 내부 기존 전리품을 들고 가방 저장하여 개인 재화 획득
- 종착 결과에서 가방은 비워지고 지갑은 유지

### 외부 2프로세스 스모크

- Host와 Client가 서로 다른 단서만 수신
- Host가 정답 열쇠로 금고 개방
- 출구가 양쪽에서 활성화됨
- 한 명만 출구에 있을 때 미종결
- 두 명 모두 출구에 있을 때 `Cleared`
- 모든 결과 JSON은 현행 `ProtocolVersion = 1` 계약을 사용

## 10. 비범위

- 이모지 시작 카드 3종×5장 지급
- 이모지 최대 스택 9장 변경
- 이모지 근접 자동 획득
- 숫자키 즉시 발사
- 가방 홀드 진행 바와 취소
- 조준 중인 필드 전리품 가방 저장
- 금고 전용 신규 아트, 사운드, 애니메이션 제작
- 개별 플레이어 선탈출
- 재접속 복구

## 11. 완료 기준

- 서버 권위 라운드가 개인 단서, 금고, 체포, 전원 탈출 중 하나의 일관된 결과로 종료된다.
- 체포 우선순위와 연결 해제 처리에 경쟁 조건이 없다.
- 기존 들고 있기, 가방 즉시 저장, 개인 지갑, HUD, 이모지 기능이 회귀하지 않는다.
- 관련 EditMode/PlayMode 테스트와 2프로세스 스모크가 모두 통과한다.
- 새로운 호환용 레거시 DTO나 문자열 기반 상태 판정은 추가하지 않는다.
