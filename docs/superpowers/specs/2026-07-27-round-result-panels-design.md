# 인게임 라운드 결과 연출 및 결과 패널 설계

## 목표와 기준 자료

`GameScene`에서 탈출 성공 또는 체포가 확정되면 제공된 영상과 동일한 흐름으로 인게임 화면 위 결과 문구를 연출하고, 연출 종료 후 성공 또는 실패 결과 패널로 전환한다.

- 성공 연출: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/탈출 성공 시 연출.mp4`
- 실패 연출: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/게임 오버 시 연출.mp4`
- 성공 패널: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Mockup_Success.png`
- 실패 패널: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Mockup_Arrest.png`
- 실제 패널 리소스: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources`

MP4와 목업 PNG는 런타임에 사용하지 않고 화면 구성과 타이밍의 기준으로만 사용한다. 실제 결과 패널은 `Resources` 내부의 배경, 카드, 금액 및 버튼 스프라이트를 각각 독립된 Unity UI 요소로 조립한다.

## 사용자 흐름

1. `RoundObjectivePhase.Cleared` 또는 `RoundObjectivePhase.Arrested`가 확정된다.
2. 플레이 입력과 기존 UI 입력을 차단한다.
3. 현재 카메라 화면과 HUD를 유지한 채 검은 오버레이를 페이드 인한다.
4. 결과 문구를 영상에 맞는 색상, 확대 및 페이드로 표시한다.
5. 결과별 유지 시간이 끝나면 해당 결과 패널을 전체 화면으로 표시한다.
6. 결과 패널의 허용된 버튼으로 다음 화면으로 이동한다.

## 영상 기준 연출

### 탈출 성공

- 전체 길이: 약 `2.03초`
- 인게임 화면과 HUD는 암전 아래 계속 보인다.
- 검은 오버레이가 빠르게 페이드 인한다.
- 노란색 `탈출 성공!` 문구가 낮은 투명도와 작은 스케일에서 중앙 크기로 확대되며 등장한다.
- 문구를 중앙에 짧게 유지한 뒤 성공 패널로 전환한다.

### 게임 오버

- 전체 길이: 약 `4.03초`
- 인게임 화면과 HUD는 암전 아래 계속 보인다.
- 검은 오버레이가 빠르게 페이드 인한다.
- 흰색 `GAME OVER...` 문구가 낮은 투명도와 작은 스케일에서 중앙 크기로 확대되며 등장한다.
- 성공보다 긴 정지 시간을 유지한 뒤 실패 패널로 전환한다.

성공과 실패는 공통 지속 시간을 사용하지 않는다. 오버레이 페이드, 문구 등장, 유지 시간을 결과별 직렬화 설정으로 둔다. 기본 전체 길이는 성공 `2.03초`, 실패 `4.03초`로 맞추고 Inspector 값으로 최종 조정할 수 있게 한다.

## 결과 패널

목업 합성 PNG를 실제 패널에 직접 배치하는 것은 금지한다. 실제 패널은 `Resources` 내부의 분리된 리소스를 사용해 Unity `Image`와 `Button`으로 조립한다.

### 성공

- 배경은 `Resources/Background_2.png`를 사용한다.
- 플레이어 카드와 금액 표시는 `Resources/Nickname 1 Container.png`, `Nickname 2 Container.png`, `Nickname 3 Container.png`, `Resources/ingame/$620.png`를 개별 UI 요소로 배치한다.
- 네 번째 전용 카드 리소스가 없으므로 네 번째 슬롯은 `Nickname 3 Container.png`를 임시 재사용한다. 슬롯은 독립된 `Image`로 유지해 전용 리소스가 추가되면 참조만 교체할 수 있게 한다.
- 로비 버튼은 `Resources/Back Container.png`를 사용한다.
- 우측 진행 버튼은 `Resources/Go Container.png`를 사용한다.
- 현재 단계에서는 로비 버튼과 진행 버튼 모두 동일한 기존 로비 복귀 경로를 호출한다.

### 실패

- 배경은 `Resources/Background_3.png`를 사용한다.
- 플레이어 카드와 금액 표시는 성공 패널과 동일한 개별 리소스 조립 방식을 사용한다.
- `Resources/Back Container.png` 로비 버튼만 활성화한다.
- 성공 전용 `Resources/Go Container.png` 버튼은 숨긴다.

### 버튼 동작

- 두 성공 버튼은 모두 `RoundResultView`의 단일 로비 요청 이벤트를 발생시킨다.
- 최초 클릭 즉시 로비 버튼과 진행 버튼을 모두 비활성화해 중복 요청을 막는다.
- `RoundResultViewModel`은 기존 `GameManager.RequestReturnToLobby()` 경로를 사용한다.
- 씬에 영구 `OnClick` 이벤트를 중복 등록하지 않고 런타임 리스너만 사용한다.

### 해상도

- 기준은 `1920x1080`, `16:9`다.
- 배경 이미지를 비균일하게 늘리거나 자르지 않고 전체가 보이도록 비율을 유지한다.
- 남는 영역은 검은색으로 채운다.
- 카드, 금액 및 버튼은 동일한 `ResultAspectFrame` 기준 RectTransform 아래에 배치한다.

## 씬 배치

기존 `GameScene` UI Canvas의 최상위 표시 순서에 다음 계층을 둔다.

```text
Canvas
└── RoundResultLayer
    ├── InputBlocker
    ├── OutcomeIntroPanel
    │   ├── DimmedBackground
    │   └── OutcomeText
    └── ResultPanel
        ├── LetterboxBackground
        └── ResultAspectFrame
            ├── ResultBackground
            ├── PlayerCards
            │   ├── PlayerCard1
            │   ├── PlayerCard2
            │   ├── PlayerCard3
            │   └── PlayerCard4
            ├── RewardAmounts
            ├── LobbyButton
            └── GoButton
```

- 초기에는 보이지 않고 레이캐스트를 차단하지 않는다.
- 종료 판정 직후 `InputBlocker`를 먼저 활성화한다.
- 기존 HUD, 미션, 인벤토리, 상호작용 및 일시정지 UI보다 위에 표시한다.
- 결과 패널 표시 후에도 허용된 결과 버튼 외 인게임 입력은 계속 차단한다.

## 코드 책임

### `RoundResultView`

- 직렬화된 UI 참조와 성공·실패별 연출 설정을 보유한다.
- DOTween 시퀀스로 오버레이, 문구, 결과 패널 전환을 수행한다.
- 성공·실패 문구와 조립형 패널 배경을 선택한다.
- 비활성화 또는 파괴 시 실행 중인 시퀀스를 정리한다.
- 두 로비 복귀 버튼 입력을 하나의 ViewModel 이벤트로 전달한다.

### `RoundResultViewModel`

- `GameManager.OnObjectivePhaseChanged`를 구독하고 해제한다.
- `Cleared`와 `Arrested`만 결과 연출로 변환한다.
- 동일 결과가 중복 전달되어도 최초 한 번만 연출한다.
- 로비 버튼 입력을 기존 네트워크 권한 기반 복귀 경로로 전달한다.

### `GameManager`

- 기존 `GameState.Ending`의 고정 시간 경과 후 자동 로비 복귀를 제거한다.
- 결과 패널 표시 상태를 유지하고 명시적인 로비 요청에서만 복귀한다.
- 서버 권한 없는 클라이언트가 개별적으로 씬을 변경하지 않게 한다.

### `GameLifetimeScope`

- `RoundResultView`와 `RoundResultViewModel`을 기존 인게임 UI 등록 방식에 맞춰 등록한다.

## 데이터 흐름

```text
서버 권한 결과 확정
  → ObjectivePhase 복제
  → RoundResultViewModel이 terminal phase 감지
  → 입력 차단
  → 결과별 Intro 연출
  → Resources 기반 조립형 결과 패널 표시
  → Back 또는 Go 버튼의 Lobby 요청
  → 서버 권한 네트워크 종료 및 로비 전환
```

플레이어 카드와 획득 금액은 이번 범위에서 제공된 개별 리소스를 배치해 표시한다. 실제 플레이어별 닉네임, 캐릭터 및 획득 금액 데이터 바인딩은 별도 범위로 둔다.

## 예외 처리

- 중복 결과 이벤트에서는 새 시퀀스를 시작하지 않는다.
- View 수명 종료 시 DOTween 시퀀스를 Kill하고 이벤트를 해제한다.
- 필수 UI 참조 또는 결과 자산이 누락되면 오류를 기록하고 입력 차단을 안전하게 해제한다.
- 로비 또는 진행 버튼은 첫 클릭 즉시 두 버튼 모두 비활성화하여 중복 요청을 막는다.
- 세션 종료 또는 네트워크 연결 해제 중 추가 씬 전환을 요청하지 않는다.

## 범위

포함:

- 영상 기준 성공·실패 인게임 오버레이 연출
- `Resources` 기반 성공·실패 조립형 결과 패널
- 결과 UI 씬 배치와 입력 차단
- 성공 화면의 두 버튼과 실패 화면의 로비 버튼을 기존 네트워크 복귀 흐름에 연결
- 성공·실패별 Inspector 타이밍 설정

제외:

- MP4의 런타임 `VideoPlayer` 재생
- 플레이어 카드와 획득 금액의 동적 표시
- 다음 스테이지 선택 및 진행 시스템
- 신규 아트 제작, 목업 PNG 직접 사용, 사운드, 진동 및 파티클
- 관련 없는 HUD 또는 게임 규칙 리팩터링

## 검증 경계

구현 시 C# 변경은 대상 Unity Editor에서 컴파일 오류가 없는지 확인한다. 하네스 린트, EditMode·PlayMode 테스트, 런타임·시각 검증, Player Build 및 외부 CI는 사용자가 별도로 요청하지 않으면 `not_run`이다.

시각 검증을 요청받으면 성공 `2.03초`, 실패 `4.03초`, 암전 아래 인게임 화면 유지, 문구 색상·배치·확대·페이드, `Resources` 기반 결과 패널 조립 상태, 화면 비율과 버튼 영역, 모든 활성 버튼의 네트워크 로비 복귀를 확인한다.
