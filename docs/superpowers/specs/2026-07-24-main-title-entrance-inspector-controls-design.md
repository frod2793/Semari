# 메인 타이틀 진입 연출 Inspector 제어 설계

## 목표

메인 타이틀 진입 시 완성된 UI가 먼저 보였다가 시작 위치로 이동하는 첫 프레임
노출을 제거한다. 연출 속도는 `TitlePanelView` Inspector에서 조절하고, Play
Mode에서 Inspector 버튼으로 연출을 처음부터 다시 확인할 수 있게 한다.

## 범위

- `TitlePanelView`에 진입 시작 상태 준비 API와 직렬화 속도 배율을 추가한다.
- `LobbyUIView`가 타이틀 패널을 활성화하기 전에 시작 상태를 준비한다.
- `TitlePanelView` 전용 Custom Editor에 Play Mode 전용 테스트 버튼을 추가한다.
- 기존 스플래시 완료 대기, 타이틀 재진입 재생, 버튼 입력 잠금과 최종 상태 복구는
  유지한다.
- 자동 테스트, Console 검사, PlayMode 시각 검증은 사용자가 별도로 요청할 때까지
  실행하지 않는다.

## 런타임 흐름

1. `LobbyUIView`가 타이틀 패널 진입 요청을 받는다.
2. 패널이 비활성 상태인 동안 `TitlePanelView.PrepareEntranceState()`를 호출한다.
3. 준비 메서드는 최종 좌표를 최초 한 번 캐시한 뒤 버튼을 왼쪽 시작 위치로 옮기고,
   로고를 투명한 시작 위치와 크기로 설정하며 입력과 호버를 잠근다.
4. 타이틀 패널을 활성화한다.
5. 스플래시가 끝났으면 즉시, 끝나지 않았으면 완료 이벤트를 받은 뒤
   `PlayEntrance()`를 호출한다.
6. Sequence 완료 시 기존과 같이 최종 위치·크기·투명도와 입력을 복구한다.

`PlayEntrance()`도 Inspector 수동 재생과 직접 호출을 안전하게 지원하도록 시작할
때 준비 메서드를 호출한다. 이미 준비된 상태에서 다시 호출해도 최초 최종 좌표
캐시는 변경하지 않는다.

## 속도 제어

`TitlePanelView`에 `[SerializeField, Range(0.1f, 3f)]` 형태의 `m_entranceSpeed`
필드를 추가하고 기본값은 `1f`로 둔다.

- `1.0x`: 현재 승인된 2.03초 연출
- `2.0x`: 두 배 빠르게 재생
- `0.5x`: 두 배 느리게 재생

Sequence에 `timeScale`을 적용해 버튼 간격, 로고 진입, 입력 잠금 해제가 동일한
비율로 변한다. 런타임의 잘못된 직렬화 값은 최소 `0.1f`로 보정한다.

## Inspector 수동 재생

Editor 전용 `TitlePanelViewEditor`를 추가한다.

- 기본 Inspector 아래에 `연출 테스트` 버튼을 표시한다.
- `Application.isPlaying`이며 대상 `TitlePanelView`가 활성화된 경우에만 버튼을
  누를 수 있다.
- 버튼 클릭 시 `PlayEntrance()`를 호출해 진행 중인 Sequence를 종료하고 처음부터
  다시 재생한다.
- Edit Mode에서는 버튼을 비활성화하고 Play Mode 전용이라는 안내를 표시한다.

Editor 코드는 `Assets/_Game/Scripts/Editor/UI/` 아래에 두어 Player 빌드에
포함되지 않게 한다.

## 오류 및 수명 처리

- 필수 UI 참조가 없으면 기존 오류 로그와 최종 사용 가능 상태 복구를 유지한다.
- 비활성화·파괴 시 기존 Sequence 정리를 유지한다.
- 타이틀 외 패널로 전환하면 기존 스플래시 대기 요청은 취소한다.
- 사용자 소유의 기존 더티 파일과 무관한 UI 코드는 수정하지 않는다.

## 완료 조건

- 타이틀 패널이 활성화되는 첫 프레임부터 버튼과 로고가 시작 상태다.
- 스플래시 완료 직후 또는 타이틀 재진입 시 연출이 시작된다.
- Inspector 속도 배율이 전체 Sequence와 입력 잠금 시간에 적용된다.
- Play Mode Inspector에서 활성 타이틀 패널의 연출을 반복 재생할 수 있다.
- 자동 테스트와 런타임 검증 상태는 사용자 요청 전까지 `not_run`으로 명시한다.
