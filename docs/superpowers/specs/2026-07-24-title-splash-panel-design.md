# 타이틀 스플래시 패널 설계

## 목표

`Assets/_Game/Scenes/TitleScene.unity`에서 메인 타이틀 패널이 보이기 전에 약 2.03초 동안 스플래시 연출을 표시한다. 연출은 제공된 `Splash.mp4`를 시각 기준으로 삼되, 런타임에서는 `Splash.png`와 `Splash_Title.png`를 사용해 DOTween으로 재현한다.

스플래시는 게임 프로세스가 시작된 뒤 최초 1회만 재생한다. 같은 실행 세션에서 게임이나 로비를 거쳐 `TitleScene`에 다시 진입하면 스플래시를 생략하고 타이틀 화면을 즉시 표시한다.

## 승인된 동작

- 앱 실행 세션당 최초 1회만 재생한다.
- 입력으로 건너뛰는 기능은 제공하지 않는다.
- 원본 영상과 동일하게 약 2.03초 동안 재생한다.
- 스플래시가 끝나면 기존 타이틀 패널이 표시된다.
- MP4를 직접 재생하지 않고 이미지 기반 DOTween 연출을 사용한다.

## 리소스

- 시각 기준 영상:
  - `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Splash.mp4`
- 런타임 배경:
  - `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash.png`
- 런타임 타이틀:
  - `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash_Title.png`

두 PNG는 UI Sprite로 가져오며 Mipmap을 비활성화하고 알파 투명도를 적용한다. `Splash.mp4`는 연출 비교 자료로만 유지하고 `VideoPlayer`나 런타임 영상 디코딩 의존성은 추가하지 않는다.

## 화면 구조

`SplashPanel`은 `[GameUI]` Canvas의 가장 마지막 자식으로 두어 기존 타이틀과 모든 팝업 위에 렌더링한다.

- `[GameUI]`
  - 기존 UI
  - `Title_panel`
  - `SplashPanel`
    - `Background`
    - `SplashTitle`

`SplashPanel`은 전체 화면 Stretch 앵커를 사용한다. `Background`는 화면 전체를 채우며 기준 해상도 1920×1080에서 원본 구도를 유지한다. 다른 비율에서는 빈 영역이 생기지 않도록 비율 보존 크롭을 허용한다.

`SplashTitle`은 화면 중앙 부근에 배치한다. 기준 크기는 원본 377×73 비율을 유지하고, Canvas Scaler를 통해 화면 크기에 대응한다.

패널 루트에는 `CanvasGroup`을 두고 재생 중 `blocksRaycasts=true`, `interactable=false`로 설정한다. 기존 타이틀 패널은 아래에서 정상적으로 초기화되지만 스플래시가 화면과 입력을 완전히 가린다.

## 연출 타이밍

총 길이는 2.03초를 목표로 한다.

1. `0.00~0.15초`: 파란 배경만 표시하고 타이틀은 투명 상태로 대기한다.
2. `0.15~0.60초`: 타이틀이 최종 위치보다 약 80px 아래에서 올라오며 알파와 크기가 함께 복원된다.
   - 위치: 아래쪽 오프셋에서 기준 위치로 이동
   - 알파: `0 → 1`
   - 크기: `0.9 → 1.0`
   - Ease: `Ease.OutBack`
3. `0.60~1.75초`: 타이틀을 최종 위치에 유지한다.
4. `1.75~2.03초`: `SplashPanel` 전체 알파를 `1 → 0`으로 줄인다.
5. 완료 즉시 패널을 비활성화하고 입력 차단을 해제한다.

씬 전환이나 오브젝트 파괴로 연출이 중단되면 해당 View가 소유한 Sequence만 종료한다. 전역 DOTween 상태나 다른 UI 트윈은 종료하지 않는다.

## 아키텍처

### `SplashSessionState`

순수 C# 세션 상태 서비스로 스플래시 재생 완료 여부를 보관한다. `RootLifetimeScope`에 `Lifetime.Singleton`으로 등록해 씬 전환 뒤에도 같은 프로세스에서 유지한다.

이 서비스는 재생 가능 여부를 확인하고 최초 재생을 소비하는 작은 API만 제공한다. PlayerPrefs나 파일에는 저장하지 않으므로 애플리케이션을 완전히 종료하고 다시 실행하면 다시 재생된다.

### `SplashPanelView`

`MonoBehaviour` 기반 표시 계층으로 다음 책임만 가진다.

- 직렬화된 패널 루트, `CanvasGroup`, 배경 Image, 타이틀 Image 참조 검증
- `SplashSessionState` 조회
- 최초 실행이면 DOTween Sequence 생성 및 재생
- 이미 재생한 세션이면 첫 렌더 전에 패널 비활성화
- 완료 또는 복구 경로에서 입력 차단 해제와 패널 비활성화
- 파괴 시 자신이 생성한 Sequence 정리

도메인 상태나 로비 패널 전환은 변경하지 않는다. `LobbyUIView`는 기존처럼 `Title_panel`을 활성화하고, `SplashPanelView`가 최상단 오버레이로 초기 타이틀 노출만 가린다.

## 실패 처리

- 필수 직렬화 참조가 누락되면 오류를 한 번 기록하고 스플래시를 즉시 닫아 타이틀 진입을 보장한다.
- `SplashSessionState` 주입이 누락되면 경고 후 현재 씬에서 한 번 재생하되, 이후 씬 재진입 생략은 보장하지 못했음을 로그로 남긴다.
- DOTween Sequence가 정상 완료되거나 강제 종료되더라도 패널이 입력을 계속 가로채지 않도록 종료 처리를 한 경로로 모은다.
- `Time.timeScale`의 영향을 받지 않도록 독립 업데이트를 사용한다.

## 변경 경계

- `TitleScene`의 기존 타이틀 버튼, 설정, 가이드와 로비 전환 동작은 수정하지 않는다.
- `Splash.mp4`는 런타임 재생 자산으로 연결하지 않는다.
- 다른 씬과 현재 작업트리의 무관한 변경은 건드리지 않는다.
- 사용자 제공 Splash 리소스의 내용은 수정하지 않고 Import 설정과 씬 참조만 구성한다.

## 테스트 및 검증

- `SplashSessionState`가 최초 호출만 허용하고 이후 호출을 거부하는 EditMode 테스트를 작성한다.
- `TitleScene`에 `SplashPanel`, `CanvasGroup`, 두 Image와 `SplashPanelView`가 올바르게 연결됐는지 계약 테스트로 검증한다.
- 두 Image가 승인된 Sprite 자산을 참조하는지 검증한다.
- 스플래시가 타이틀보다 위에서 시작하고 입력을 차단하는지 검증한다.
- DOTween 완료 후 패널이 비활성화되는지 대상 테스트로 검증한다.
- Play Mode에서 최초 진입 시 약 2.03초 연출 후 타이틀이 보이는지 화면으로 확인한다.
- 같은 실행 세션의 재진입 조건에서 스플래시가 생략되는지 확인한다.
- Unity 컴파일, Console 오류, 관련 테스트와 프로필 기반 하네스 검사를 실행한다.

사용자가 Player Build를 별도로 요청하지 않았으므로 전체 Player Build는 수행하지 않는다.
