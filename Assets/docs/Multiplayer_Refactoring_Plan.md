# 멀티플레이 및 네트워크 아키텍처 전수 리팩토링 계획

## 1. 개요
프로젝트(`GW_Devpirot`)의 멀티플레이 아키텍처 분석 결과, VContainer 의존성 주입(DI)과 Photon(Fusion/PUN) 네트워크 객체 생명주기 간의 충돌로 인해 다수의 에러 경우의 수가 발생하고 있습니다. 본 문서는 이를 해결하고 견고한 멀티플레이 환경을 구축하기 위한 전수 리팩토링 계획을 정리합니다.

## 2. 분석 결과 및 주요 에러 발생 지점

### 2.1. 초기화 및 생명주기 충돌 (VContainer + Networking)
- **문제점**: `PlayerSpawner` 및 `GameLifetimeScope`에서 네트워크 객체 스폰 시 수동으로 컴포넌트를 순회하며 `Inject()`를 호출하고 있습니다. 이는 네트워크 객체의 `Spawned()` / `Render()` 콜백과 타이밍이 엇갈려, 일부 `NetworkBehaviour` 컴포넌트에 의존성 주입이 누락되거나 Race Condition을 유발합니다.
- **영향**: 간헐적인 `NullReferenceException` 발생 및 초기화 타이밍 불일치.

### 2.2. 중복된 데이터 동기화 (Redundant Synchronization)
- **문제점**: 플레이어의 닉네임과 같은 메타데이터가 세션 데이터(`NetworkPlayerInfo`)와 아바타 브릿지(`NetworkCharacterBridge`) 양쪽에서 개별적으로 동기화되고 있습니다.
- **영향**: 네트워크 대역폭 낭비 및 두 데이터 간의 불일치(State Out-of-Sync) 발생 가능성 존재.

### 2.3. 단방향 물리 동기화 누락 (One-Way Physics Sync)
- **문제점**: `GlobalPhysicsManager`에서 서버(Host)의 중력 등 물리 설정 값은 변경되지만, 변경 시점에 클라이언트로 전파되는 이벤트(`OnChanged` 콜백 등)가 누락되어 클라이언트 로컬에는 적용되지 않습니다.
- **영향**: 호스트와 클라이언트 간의 물리 연산(낙하 속도, 점프 높이 등) 불일치 발생.

### 2.4. 카메라 제어 권한 충돌 (Camera Authority)
- **문제점**: `PlayerInputHandler`(로컬 입력 처리)와 `NetworkCharacterBridge`(네트워크 아바타 동기화)가 동시에 MainCamera의 회전 및 제어 권한을 획득하려고 시도합니다.
- **영향**: 카메라 지터링(Jittering), 시점 초기화 오류 및 권한 충돌.

---

## 3. 리팩토링 실행 계획 (Action Plan)

### Step 1: VContainer + Network 객체 주입 패턴 표준화 (Factory Pattern)
- **목표**: 수동 컴포넌트 탐색 및 주입(`InjectGameObject`)을 제거하고, VContainer의 Native Factory 패턴 또는 커스텀 `NetworkObjectProvider`를 도입하여 주입이 완료된 상태로 객체가 스폰되도록 보장.
- **작업 내용**:
  - `PlayerSpawner`의 하드코딩된 DI 주입 로직 제거.
  - `NetworkObject` 생성 전용 Factory 클래스를 구성하여 `GameLifetimeScope`에 등록.

### Step 2: 플레이어 상태 및 메타데이터 단일화 (Single Source of Truth)
- **목표**: 닉네임, 아바타 ID 등 플레이어 고유 상태를 한 곳에서 관리.
- **작업 내용**:
  - `NetworkCharacterBridge`의 닉네임 및 상태 동기화 변수(Networked Properties) 제거.
  - 모든 메타데이터 참조를 `NetworkPlayerInfo` (또는 Session DTO)를 통해 읽어오도록 아키텍처 변경.

### Step 3: 상태 기반 동기화 및 콜백 적용 (Physics & Environment)
- **목표**: `GlobalPhysicsManager` 등의 글로벌 상태가 변경될 때 클라이언트 환경도 즉각 동기화되도록 이벤트 기반 설계 적용.
- **작업 내용**:
  - `GlobalPhysicsManager`의 네트워크 프로퍼티에 `OnChanged` 속성 추가.
  - 클라이언트에서 해당 콜백을 수신 시 `UpdateUnityPhysicsGravity()` 등 로컬 환경 업데이트 로직 실행 추가.

### Step 4: 카메라 제어 및 입력 로직 디커플링 (Decoupling Input from View)
- **목표**: 카메라 제어 로직의 단일 책임을 명확히 분리.
- **작업 내용**:
  - `PlayerInputHandler`는 순수하게 입력 데이터만 수집하고 네트워크 데이터(Input 구조체)에 넘기도록 축소.
  - 카메라 회전 및 추적 로직은 로컬 플레이어에 바인딩된 단일 `CameraController` (또는 `NetworkCharacterBridge`의 로컬 전용 블록)에서만 독점적으로 수행하도록 재설계.

### Step 5: 연결 끊김 및 예외 복구 로직 (Disconnect Recovery) 보강
- **목표**: 클라이언트 튕김 또는 씬 전환 실패 시 안전하게 로비로 복구.
- **작업 내용**:
  - `NetworkManager` 내 타임아웃 및 Disconnect 콜백 강화.
  - 에러 발생 시 UI 알림과 함께 `SessionContextService`를 초기화하고 `RootLifetimeScope`를 통해 로비 씬으로 폴백(Fallback)하는 절차 확립.

---

## 4. 검증 및 테스트 계획
- **자동화 검증**: 기존 구현된 `verify-player-mechanics` 및 기타 검증 스킬을 활용해 DI 주입 누락 여부 테스트.
- **통합 테스트**: 클라이언트 2개 이상을 빌드하여 물리(중력) 변경 동기화 및 닉네임 일치 여부 확인.
- **스트레스 테스트**: 잦은 씬 전환과 연결 종료/재접속 시 `NullReferenceException`이 발생하지 않는지 엣지 케이스 점검.
