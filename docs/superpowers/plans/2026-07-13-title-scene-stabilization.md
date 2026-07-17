# 타이틀 씬 안정화 구현 계획

> **작업 방식:** 현재 세션에서 테스트 우선으로 단계별 구현하고 각 단계마다 Unity 컴파일과 회귀 테스트를 확인한다.

**목표:** 타이틀 씬의 네트워크 권한 중복, 무동작 설정 UI, 테스트 모드 불일치, 연결 실패 및 비동기 생명주기 문제를 제거한다.

**아키텍처:** `RootLifetimeScope`의 `NetworkManager`를 유일한 네트워크 권한으로 유지한다. 타이틀과 인게임은 공용 `SettingsView` 프리팹을 사용하고, 네트워크 비동기 결과는 명시적인 성공/실패 상태와 취소 토큰으로 ViewModel에 전달한다.

**기술 스택:** Unity 6000.3.16f1, VContainer, Photon Fusion 2, UniTask, uGUI, NUnit/Unity Test Framework

## 전역 제약

- 싱글톤을 추가하지 않는다.
- View는 Model을 직접 참조하지 않는다.
- UnityEngine.Object에는 널 조건부 연산자를 사용하지 않는다.
- 비동기 작업은 CancellationToken과 생명주기를 연결한다.
- 서드파티 원본 코드는 수정하지 않는다.

## 작업 1: 회귀 테스트

- [ ] 타이틀 초기 상태와 테스트 모드 기본값 검증 테스트를 추가한다.
- [ ] 네트워크 시작 실패가 로딩 상태를 해제하는지 검증한다.
- [ ] 세션 준비 타임아웃이 대기실 성공으로 처리되지 않는지 검증한다.
- [ ] 구현 전 테스트 실패를 확인한다.

## 작업 2: 네트워크 권한과 씬 구성

- [ ] `TitleScene`과 `GameScene`의 중복 `[NetworkSystem]` 인스턴스를 제거한다.
- [ ] `RootLifetimeScope`의 `NetworkManager`만 DI 권한으로 사용한다.
- [ ] 타이틀의 테스트 모드 기본값을 비활성화하고 Manager 상태와 동기화한다.

## 작업 3: 실패 및 취소 흐름

- [ ] `StartGameAsync`가 성공 여부를 반환하도록 변경한다.
- [ ] 실패와 예외를 ViewModel 복구 경로로 전달한다.
- [ ] 세션 준비 결과를 성공과 타임아웃으로 구분한다.
- [ ] ViewModel 폐기 시 진행 중 작업을 취소한다.

## 작업 4: 공용 설정 UI

- [ ] `GameScene`의 정상 `SettingsView`를 공용 프리팹으로 추출한다.
- [ ] `TitleScene`의 빈 `SettingsView`를 공용 프리팹 인스턴스로 교체한다.
- [ ] 타이틀과 메인 설정 버튼 참조를 새 인스턴스로 연결한다.

## 작업 5: 그래픽 설정과 검증

- [ ] Batch Renderer Group 셰이더 Variant를 Keep All로 설정한다.
- [ ] Unity 컴파일 오류가 없는지 확인한다.
- [ ] 관련 EditMode/PlayMode 테스트를 실행한다.
- [ ] 타이틀 Play Mode에서 콘솔과 버튼 동작을 재확인한다.
- [ ] 프로젝트 verify 스킬로 영향 범위를 점검한다.
