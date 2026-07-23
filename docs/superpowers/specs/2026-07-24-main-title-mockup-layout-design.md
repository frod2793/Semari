# 메인 타이틀 시안 배치 설계

## 목표

`Assets/_Game/Scenes/TitleScene.unity`의 첫 화면에 보이는 모든 시각 요소를 제공된 1920×1080 메인 시안과 최대한 동일하게 구성한다. 기존 `PLAY / SETTING / EXIT` 흐름 중 `PLAY`와 설정 기능은 유지하고, `EXIT`는 `GUIDE`로 교체해 가이드 팝업을 연다.

## 범위

- `Background_1.png`을 타이틀 전체 화면 배경으로 사용한다.
- `Logo.png`을 시안과 같은 좌측 상단 영역에 배치한다.
- 좌측 버튼 그룹을 `PLAY / OPTION / GUIDE` 순서로 배치한다.
- 버튼의 남색 본체, 분홍색 외곽선, 흰색 텍스트와 시안의 크기·간격을 재현한다.
- 우측 하단에 `v0.1.0`과 `BEAVERROCKS DEMO` 문구를 배치한다.
- 기존 타이틀 화면에서 시안에 없는 이미지·문구·장식은 제거하거나 비활성화한다.
- `OPTION`은 기존 설정 패널을 연다.
- `GUIDE`는 `GuidePopup.png` 기반 가이드 패널을 열고 `Close.png` 버튼으로 닫는다.
- 기존 `TitlePanelView`와 MVVM 의존 방향을 유지한다.

## 레이아웃

기준 해상도는 현재 Canvas와 동일한 1920×1080으로 유지한다. 배경은 화면 전체 Stretch 앵커와 비율 보존 방식으로 표시한다. 로고와 버튼 그룹은 좌측 기준 앵커를 사용해 기준 해상도에서 시안 위치를 맞춘다. 버전 표기는 우측 하단 앵커를 사용한다. 기준 해상도에서는 시안의 픽셀 좌표를 기준으로 로고, 세 버튼, 버전 문구의 중심과 크기를 맞춘다.

다른 화면 비율에서는 주요 조작 요소와 로고가 화면 밖으로 나가지 않는 것을 우선하며, 배경은 여백보다 일부 크롭을 허용한다.

## 오브젝트 구조

- `Title_panel`
  - `Background`
  - `Logo`
  - `Btn_Group`
    - `Play_Btn`
    - `Setting_Btn`
    - `Guide_Btn`
  - `Version_Group`
  - `GuidePanel`
    - `GuidePopup`
    - `Close_Btn`

기존 버튼 오브젝트와 직렬화 참조는 가능한 한 재사용한다. `Exit_Btn`은 `Guide_Btn` 역할로 변경하고 종료 동작은 제거한다. 가이드 패널은 최초 비활성 상태로 둔다.

## 상호작용

- `PLAY`: 기존 로비 진입 흐름을 그대로 호출한다.
- `OPTION`: 기존 `SettingsPanel` 표시 흐름을 그대로 호출한다.
- `GUIDE`: 타이틀 화면 위에 가이드 패널을 표시한다.
- 가이드 닫기: 가이드 패널만 숨기고 타이틀 버튼 상태로 복귀한다.

가이드 표시 상태는 일시적인 View 상태이므로 별도 도메인 모델이나 저장 데이터는 추가하지 않는다.

## 변경 경계

사용자가 제공한 `Assets/Asset/Game/DesignSource` 원본은 수정하지 않는다. 프로젝트 소유 경로인 `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources`의 정규화된 리소스를 사용한다. 다른 로비·게임 UI와 현재 작업트리의 무관한 변경은 건드리지 않는다.

## 검증

- Unity 스크립트 컴파일과 Console 오류를 확인한다.
- `TitleScene` 직렬화 참조에서 Missing 상태가 없는지 확인한다.
- 1920×1080 Game View 캡처를 시안과 시각 비교한다.
- `PLAY`, `OPTION`, `GUIDE`, 가이드 닫기 동작을 Play Mode에서 확인한다.
- 관련 타이틀 UI 테스트가 있으면 실행하고, 가이드 전환에 필요한 최소 테스트를 보강한다.
- 프로필 기반 하네스 검사를 실행한다.

Player Build는 사용자가 요청하지 않았으므로 수행하지 않는다.
