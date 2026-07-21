# 플레이어 사용 애니메이션 클립 추출 설계

## 목표

`PlayerAnimator.controller`가 실제로 참조하는 FBX 내 `AnimationClip`만 독립 `.anim` 에셋으로 추출한다. 추출본은 재사용과 전달을 위한 복사본이며 기존 플레이어 런타임 참조는 변경하지 않는다.

## 범위

- 기준 Controller: `Assets/_Game/Art_2D/Animations/Player/Controllers/PlayerAnimator.controller`
- 출력 폴더: `Assets/_Game/Art_2D/Animations/Player/Extracted/`
- 직접 연결된 Motion과 BlendTree 내부 Motion을 재귀적으로 탐색한다.
- FBX에 포함된 `AnimationClip`만 추출한다.
- 같은 원본 클립이 여러 State나 BlendTree에서 사용돼도 한 번만 생성한다.
- Controller, State, Transition, Avatar 및 플레이어 Prefab 참조는 변경하지 않는다.

## 추출 방식

Unity Editor 전용 일회성 추출기를 사용한다. 추출기는 Controller의 전체 Layer와 StateMachine을 순회하고, 발견한 Motion에서 `AnimationClip`을 수집한다. FBX 서브에셋 클립은 복제한 뒤 `AssetDatabase.CreateAsset`으로 독립 `.anim` 파일을 만든다.

추출 작업이 끝나면 일회성 추출기 소스와 메타 파일은 제거하고 생성된 `.anim` 및 `.meta` 파일만 유지한다.

## 이름과 충돌 처리

- 기본 파일명은 Unity에서 표시되는 클립 이름을 사용한다.
- 파일 시스템에서 사용할 수 없는 문자는 `_`로 치환한다.
- 서로 다른 원본에서 동일 이름이 충돌하면 `<원본FBX이름>_<클립이름>.anim`을 사용한다.
- 그래도 충돌하면 안정적인 숫자 접미사를 추가한다.
- 기존 파일을 덮어쓰지 않는다. 같은 원본을 다시 추출할 때는 중복 생성을 실패로 보고 명시적으로 알린다.

## 오류 처리

- Controller를 찾지 못하면 생성 없이 중단한다.
- 참조 Motion이 누락됐거나 읽을 수 없으면 해당 경로를 포함한 오류를 기록하고 전체 작업을 실패 처리한다.
- 출력 도중 일부 생성에 실패하면 이번 실행에서 생성한 파일만 제거해 부분 결과를 남기지 않는다.
- 프로젝트의 기존 미커밋 변경은 수정하거나 정리하지 않는다.

## 검증 기준

1. Controller에서 수집한 고유 FBX 클립 수와 생성된 `.anim` 수가 동일해야 한다.
2. 각 추출본의 길이, 프레임률, 루프 관련 설정 및 AnimationCurve 바인딩 수가 원본과 일치해야 한다.
3. 생성 후 Unity 스크립트 컴파일 오류가 없어야 한다.
4. 기존 `PlayerAnimator.controller`, 플레이어 Prefab과 Scene에는 diff가 없어야 한다.
5. 추출 폴더 외 기존 애니메이션 에셋에는 변경이 없어야 한다.

## 제외 사항

- Controller가 참조하지 않는 FBX 클립의 일괄 추출
- Controller를 추출된 `.anim` 파일로 재연결
- 리타게팅, 루트 모션, 루프 설정 또는 압축 설정 변경
- FBX 원본 수정 및 외부 DCC 도구를 통한 재내보내기
