# 멀티플레이 E 홀드 자동화 최소 수정 계획

상태: 2026-09-12 후속 제품 경계안 작성 완료 / 구현·실행 미승인. 자동화만 수정하는 이전 안의 차단 근거는 유지하며, 아래 후속안이 승인 후 구현 후보를 정의한다. 이번 변경은 이 문서뿐이다.

## 범위와 하네스

`.agents/AGENTS.md` 직접 재독. writing-plans·Karpathy·ponytail 적용. 프로젝트 `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, confirmed MVVM/VContainer/UniTask/DOTween/URP, 제품 목표 Windows, 이번 재현 macOS Development Host+Client. Editor 비의존 문서 작업, identity N/A, compile N/A, tests/Unity/build/외부연결 not_run. 기존 다른 작업 변경을 보존한다. 이전 미리보기 구현 터미널은 이번 읽기 전용 요청에 따라 종료했다.

제품 상호작용·입력 코드·씬·직렬화·DTO·프로토콜을 변경하지 않는다. 새 추상화, 테스트 전용 제품 훅, 테스트를 위한 성공값 주입, 직접 Pickup/잡기 메서드 호출을 금지한다. 승인 후 구현은 하네스 9필드 패킷을 받은 한 명이 수행하고 메인은 독립 리뷰한다.

## 확인한 실패와 입력 계약

- 최신 기준 실행: `Temp/MultiplayerTests/Runs/20260912_115711_572/host.json`, 같은 디렉터리 `client.json`. 이전 `20260912_095022_286`은 과거 재현으로 보존한다. 양쪽 PlayerCount=2, SpawnedPlayerCount=2, SceneIndex=1; InteractionChecksPassed=1/Total=2, 실패 단계 `bag-host-picked-with-e`.
- `interaction-01-host-observation.json`과 client observation은 Held 기대에 불일치. 실제 HeldObjectId=0, 대상은 남아 있음. 네트워크 입장/스폰 성공과 잡기 실패를 분리한다.
- `Assets/_Game/Scripts/03_Player/Logic/PlayerInteractionStateLogic.cs:109`: WindupDuration=0.25초. :154 조기 해제 취소, :165~173 연속 홀드 누적 후 AcquireNearest, :121 홀드 해제 즉시 ReleaseHeld.
- `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs:634`는 InteractInput=true를 한 번 설정하며 :640~643은 일반 입력 250ms, B 저장은1650ms 대기한다. :650~665 해제 함수는 B만 처리한다.
- 중요 추가 근거: `PlayerInputHandler.ResetOneShotInputs`는 InteractInput=false를 기록하고 `NetworkManager.OnInput`은 전송 후 이를 호출한다. 따라서 true 한 번 설정 후 500ms 대기만 추가하는 수정은 연속 E 홀드를 만들지 못한다. 물리 E를 InputSystem에 한 번 누르는 것만으로도 현재 리셋 문제를 해결했다고 간주하지 않는다. 이 제품 제약은 이번 범위에서 변경할 수 없다.

## 연속 틱 보장 판정과 차단 근거

**결론: 현재 확인한 기존 자동화 경로만으로 제품 입력을 그대로 통과하는 연속 E 홀드를 보장할 수 없다.** 모든 Fusion 확장 API가 불가능하다는 단정이 아니라, 현재 후보 두 파일 안에서 순서까지 입증된 공급 지점이 없다는 차단이다. 새 실행의 양측 경과 시간은 약9.5초이며 대상1105가 존재해도 HeldObjectId=0이다. 로그에는 틱별 입력 비트가 없어 이 리셋이 해당 바이너리 실패의 유일 원인이라고 단정하지 않는다.

| 확인 경로 / 실제 위치 | 판정 |
|---|---|
| `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs:634`, :644 | reflection 단발 true 후 Delay. 대기 시간을 늘려도 다음 샘플을 공급하지 못하므로 금지 |
| `Assets/_Game/Scripts/02_Network/NetworkManager.cs:1040`, :1173, :1174, :1183 → `Assets/_Game/Scripts/03_Player/PlayerInputHandler.cs:539` | E 값을 읽고 input.Set 후 즉시 false. 필요한 순서는 **각 샘플 직전 true 공급 → 기존 OnInput 1회 → 기존 reset**이며 한 프레임에 여러 샘플이 와도 반복돼야 함 |
| `PlayerInputHandler.cs:273` OnInteract, :276 | 이벤트 당시 값을 저장할 뿐, 제품 OnInput은 실제 E 키 상태를 매번 조회하지 않음. 가상 키 press 한 번도 연속 틱 증거가 아님 |
| `NetworkManager.cs:693` AddCallbacks(this) | 제품 콜백 등록은 확인. 별도 자동화 콜백을 추가하는 것만으로 제품보다 먼저 호출된다는 순서 보장은 확인되지 않음 |

`Assets/_Game/Scripts/99_Automation/Multiplayer/*.cs`의 `OnInput/AddCallbacks/RemoveCallbacks/NetworkEvents` 검색에서 기존 자동화 샘플 콜백 연결은 발견되지 않았다. 기존 graph의 NetworkManager/PlayerInputHandler/Coordinator 관계를 읽고 현재 소스로 확인했으며 graph는 재생성하지 않았다.

채택하지 않는 방법: Update/UniTask.Yield/FixedUpdate에서 프레임당 reflection 재설정(동일 프레임 복수 샘플 누락), 콜백 등록 순서 추정, 별도 콜백에서 NetworkInput 비트 덮어쓰기(제품 입력 경로 우회 및 마지막 writer 경쟁), 제품 NetworkManager 콜백 제거·래퍼로 전체 콜백 대체(새 추상화·수명 변경), 직접 OnInput 중복 호출, reset 억제·패치·테스트 전용 제품 훅. 이 제한을 피하는 확정 API/호출 순서 근거가 제출되기 전에는 실행 가능한 수정안으로 승격하지 않는다.

## 변경 후보 — 차단 해소 후 기존 두 파일만

| 후보 | 역할 / 변경 |
|---|---|
| `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs` | 기존 TriggerLocalActionAsync, RunClientAsync, ExecuteHostPhaseAsync, ReleaseLocalStatefulAction, RunAsync의 입력 수명 관리만 최소 수정 |
| `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs` | 기존 자동화 시나리오/관찰 계약 회귀 정의 추가; DTO 변경 없음 |

읽기 전용 재사용: `MultiplayerInteractionScenario.cs`의 기존 10단계, `PlayerInteractionStateLogic`, `PlayerInputHandler`, `NetworkManager`, `Assets/_Game/Scripts/Editor/MultiplayerTests/MultiplayerTestOrchestrator.cs`. 제품 파일과 orchestrator는 수정 대상이 아니다. 새 테스트 파일/asmdef 변경도 자동 추가하지 않는다.

## 최소 수정 순서

1. **연속 입력 공급 게이트는 현재 차단이다.** 위 표의 순서를 기존 제품 OnInput 1회 호출 그대로 보장하는 로컬 API·호출 순서 근거가 확보될 때만 아래 입력 수명 변경을 구현한다. 현재는 공급 구현 스니펫을 제시하지 않는다. reflection 단발 true+Delay, 프레임 재설정으로 대체 구현하지 않으며 제품 입력 수정으로 범위를 넓히지 않는다.
2. **시간과 유지 구간을 분리한다.** 잡기 입력은 최소500ms 유지 후 관찰을 시작하는 자동화 기본안을 사용한다(제품 임계250ms + 여유250ms, 제품 수치 변경 아님). 그 이후도 Held 관찰·양측 판정 동기화·기존600ms 쿨다운·후속 B 단계까지 E를 유지한다. 네트워크/저프레임 상황은 기존 관찰 타임아웃으로 실패시키며 시간만 계속 늘리지 않는다.
3. **E를 저장 거래 끝에서 해제한다.** Host는 `bag-host-picked-with-e`에서 시작해 `bag-host-stored-with-b` 양측 관찰/판정 완료까지 유지한다. Client는 `bag-client-picked-with-e`부터 `bag-client-over-capacity-held`의 양측 관찰/판정 완료까지 유지한다. 후자는 저장 거부 후에도 Held 상태임을 기록한 다음 E를 해제한다. B의1650ms 유지와 기존 해제 동작은 보존한다. 픽업 단계 finally에서 E를 해제하면 다음 B가 손에 든 물체 저장을 검증하지 못하므로 금지한다.
4. **실패·취소 누수를 막는다.** 현재 TriggerLocalActionAsync 호출은 두 실행 함수의 관찰 try/finally 밖이다. 입력 활성화부터 대기/관찰을 동일 정리 범위로 감싸고 RunAsync 최상위 finally에서 자신이 소유한 E/B 입력을 모두 해제한다. 정상 픽업 성공 시에는 다음 거래까지 E 소유를 넘긴다. 원격 actor 입력은 변경하지 않고, 로컬 객체 교체 시 이전 소유 참조를 정리한 뒤 새 참가자에 입력을 누수시키지 않는다.
5. **관찰값은 그대로 검증한다.** IsPicked/HeldObjectId/hold-point pose/가방/개인재화/HUD 기대값을 완화하지 않는다. phase 이름·10단계·JSON 구조는 유지한다. 입력 공급 구현이 실제 제품 OnInput→상태머신을 통과하는지 메인이 정적 검수한다.

## 승인 후 회귀 검증 명세

| 회귀 | 기대 결과 |
|---|---|
| 제품250ms 미만 E 해제 | AcquireNearest 없음; 자동화가 임계값을 우회하지 않음 |
|500ms 이상 연속 E 및 관찰 지연|Host/Client 모두 같은 대상 IsPicked=true, HeldObjectId 일치; 관찰 중 내려놓지 않음|
|연속 샘플·저프레임|각 제품 입력 샘플에서 E가 유지됨. 단일 프레임 복수 틱에서도 false 틱 발생 시 실패|
|Host E→B / Client E→용량초과 B|성공 시 저장·재화·무게 일치; 실패 시 대상 Held 유지. 판정 저장 후 해제|
|Trigger 대기 취소·관찰 예외·타임아웃|E/B 최종false, 다음 phase/다른 actor에 입력 누수 없음|

기존 `MultiplayerInteractionObservationTests.cs:281`의 `IsBagStateMatch_WithStageCurrencyOrHeldMismatch_ReturnsFalseWithEvidence`를 재사용해 Held 불일치를 성공으로 완화하지 않았는지 확인한다. 이 테스트는 입력 홀드 증명이 아니다. 연속 입력 회귀는 동일 프레임에서 실제 제품 OnInput을 연속 샘플링해 매번 전송된 E=true와 호출 뒤 InteractInput=false를 함께 확인하고, 해제 뒤 다음 샘플 E=false를 확인해야 한다. 가짜 타이머 테스트나 수동으로 true를 매번 넣는 테스트로 공급 연결 자체를 검증했다고 주장하지 않는다.

회귀 정의는 기존 coordinator 실제 입력 경계를 호출하도록 작성한다. DTO round-trip이나 소스 문자열 검사만으로 E 홀드 성공을 증명하지 않는다. 기존 EditMode 파일에서 실제 네트워크 틱 검증을 수행할 수 없는 항목은 아래 두 Player 재현으로 검증하며 가짜 대체 테스트를 만들지 않는다. 현재 테스트 작성·실행 모두 하지 않았다.

## macOS Host+Client 재실행 범위

수정 승인과 실행 승인 후 동일 root/Unity6000.3.19f1 컴파일을 Unity CLI로 확인한다. 자동화 C# 변경은 기존 앱에 반영되지 않으므로 수정 전 Development Build 재실행만으로 검증하지 않는다. 빌드/외부 네트워크 연결은 별도 실행 승인 범위에 포함돼야 한다.

`Assets/_Game/Scripts/Editor/MultiplayerTests/MultiplayerTestOrchestrator.cs:50`의 `BuildAndRunTwoPlayerSmoke`와 :81의 `RunExistingTwoPlayerSmoke`를 확인했다. 연속 틱 게이트가 차단인 동안 반복 빌드·재실행은 진행하지 않는다. 확인된 메뉴 `GW_Devpirot/Tests/Multiplayer/Run Existing 2-Player Smoke`는 새 변경분을 포함한 macOS Development Build가 준비된 이후에만 재사용한다. Windows Build 및 전체 게임 검증은 제외한다.

새 run 디렉터리로 Host1+Client1을 실행하고 기존10단계를 끝까지 수행한다. PlayerCount=2/SpawnedPlayerCount=2/SceneIndex=1 유지와 양측 InteractionChecksPassed=InteractionChecksTotal=10, IsSuccess=true를 확인한다. 특히 host/client E 픽업, B 저장/초과 상태, E 해제 누수, 후속 이모지/종료 단계까지 기록한다. 기존 실패 run은 덮어쓰지 않는다. macOS 결과를 Windows 성공으로 승격하지 않는다.

## 완료와 한계

최신 실패 기준 계획 재검토 완료. 수정 후보·회귀·macOS 2인 재실행은 공급 경로 차단 해소 후의 조건부 명세다. 제품·테스트 파일 수정 없음, Unity 실행·커밋 없음, 하네스 준수. 구현 승인은 별도이며, 위 연속 틱 입력 공급 게이트를 충족하지 못하면 제품 불변 조건 아래 수정 완료를 주장할 수 없다.


## 후속 개선안 — 제품 E 유지 입력 경계 최소 수정 (승인 대기)

이 절은 사용자가 요청한 제품 경계 확장 계획이다. 앞 절의 제품 불변·두 파일 한정 조건은 이전 자동화 단독안의 조건으로 보존하며, **후속안 승인 후에만 아래 다섯 파일을 수정 후보로 승격한다.** 현재는 문서 작성만 허용되며 구현자 파견·제품/테스트 수정·Unity 실행·커밋을 수행하지 않는다. 기존 MVVM 입력 어댑터와 순수 상태머신 경계를 유지한다.

| 정확한 후보 파일 | 최소 변경 / 재사용 책임 |
|---|---|
| `Assets/_Game/Scripts/03_Player/PlayerInputHandler.cs` | :531 ResetOneShotInputs에서 :539 InteractInput=false만 제거하고 :521 ResetAllInputs에 명시적으로 이동. :273 OnInteract의 value.isPressed 대입·차단 guard 재사용. 실제 E 경로 :279 OnCollect도 해제 이벤트를 반영하도록 같은 value.isPressed 대입으로 변경 |
| `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs` | TriggerLocalActionAsync의 E reflection 단발 입력을 기존 InputSystem의 실제 로컬 Keyboard E press/release로 교체. 위의 거래별 E 수명·try/finally 정리 적용. DTO/성공 기준/10단계 유지 |
| `Assets/_Game/Tests/Tests/PlayerInputTabPlayModeTests.cs` | 기존 가상 Keyboard/Mouse, 실제 inputactions 로드, PlayerInput 로컬 pairing, 입력 이벤트·정리 패턴을 재사용해 E 유지/해제/차단 회귀 추가. 기존 Tab 검증 유지 |
| `Assets/_Game/Tests/EditMode/PlayerInteractionStateLogicTests.cs` | 기존 GrabPress_To_250msWindup_Produces_AcquireNearest_And_HoldingState(:13), EarlyGrabRelease_Before250ms_ReturnsToIdle_WithoutAcquire(:38) 재사용. Holding 후 E 해제→ReleaseHeld 경계 보강 |
| `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs` | 기존 HeldObjectId 불일치 검증 보존 및 코디네이터의 입력 해제/예외 정리 회귀 중 실제 호출 가능한 경계만 보강. JSON round-trip을 입력 증거로 대체하지 않음 |

### 공유 원인 수정과 입력 수명

- **실제 E는 Collect다.** `Assets/_Game/Input/DevPirot.inputactions:416`의 `<Keyboard>/e`는 :420 Collect에 연결된다. OnCollect는 현재 :282에서 눌림만 true로 기록한다. reset 제거만 하고 이 메서드를 그대로 두면 E를 떼어도 true가 남는다. 따라서 동일 제품 파일에서 OnCollect도 OnInteract처럼 `InteractInput = value.isPressed`로 맞추는 것이 필수다. inputactions 자체는 수정하지 않는다.
- 승인 후 제품 수정 순서: ResetAllInputs에 false 확보 → OnCollect 해제 처리 → ResetOneShotInputs의 false 제거. 입력 차단 이벤트(:509), 차단 중 Update(:106), OnDisable(:116)는 기존 ResetAllInputs를 통해 즉시 false가 된다. 다른 one-shot 입력과 NetworkManager.OnInput, 제품250ms 상태머신은 변경하지 않는다.
- 이 경계가 수정되면 E press가 true를 유지하고, 기존 OnInput이 여러 번 호출되어도 ResetOneShotInputs가 E를 지우지 않는다. **프레임마다 true를 재주입하거나 콜백 순서를 조작할 필요가 없다.** 실제 E release/입력 차단/전체 리셋에서만 false가 된다. 새 추상화·제품 테스트 훅·직렬화 필드·패키지를 추가하지 않는다.
- 코디네이터는 로컬 actor의 PlayerInput에 연결된 자동화 Keyboard를 통해 E를 누른다. 기존 PlayMode 테스트의 InputSystem.AddDevice, SwitchCurrentControlScheme, QueueStateEvent 패턴을 재사용하되 자동화 소유 장치/이전 pairing 수명만 관리하고 원격 플레이어 장치는 변경하지 않는다. E press 후 최소500ms는 관찰 여유일 뿐 제품 임계값이 아니다. 양측 Held 관찰,600ms settle, 후속 B 거래 판정까지 유지하고 거래 완료·취소·예외·최상위 finally에서 E release와 소유 장치 정리를 보장한다. reflection 단발 true+Delay는 계속 금지한다.
- 가상 Keyboard 전체 상태 이벤트에서 E를 유지한 채 B를 누르고, B 해제 시 E까지 지우지 않는다. NetworkManager.cs:1046 이후 B는 실제 InputAction 값을 우선 샘플링하므로 E용 가상 장치 사용 시 B reflection만으로 거래 입력이 전달된다고 가정하지 않는다. 같은 코디네이터에서 실제 B press/release와 기존1650ms 수명을 사용하며 제품 B 규칙은 변경하지 않는다.

### 승인 후 회귀와 완료 조건

| 회귀 | 실제 경로와 합격 기준 |
|---|---|
| 짧은 E 탭 | 실제 Collect E press→250ms 미만 release. InteractInput=false, GrabWindup 취소, AcquireNearest 없음. 동일 샘플 전 press/release가 모두 끝나면 false도 허용하며 탭을 강제 잡기로 바꾸지 않음 |
| 250ms 홀드·복수 샘플 | 실제 E press 후 동일 프레임에서 ResetOneShotInputs를 여러 번 호출해도 true 유지. 기존 제품 OnInput→NetworkInputData의 E 비트가 연속 샘플에서 유지됨을 별도로 검증. 상태머신 누적250ms 도달 전 Acquire 없음, 도달 시 AcquireNearest/Holding. 테스트에서 매 샘플 true를 직접 넣지 않음 |
| E 해제·전체 리셋 | 실제 E release 후 즉시 false, 다음 샘플 false, Holding→ReleaseHeld. 로컬 입력 비활성화도 false이며 재활성화 시 과거 E 상태 누수 없음 |
| 입력 차단 | E 홀드 중 기존 PauseMenuLogic 입력 차단 이벤트를 발생시켜 false 확인. 차단 중 press로 true가 되지 않고 차단 해제만으로 옛 홀드가 부활하지 않음. 기존 Tab 회귀 보존 |
| 거래 및 정리 | Host E→B 저장, Client E→B 용량 초과 후 Held 유지 관찰. 정상·Trigger 대기 취소·관찰 예외·타임아웃·로컬 객체 교체 시 E/B 및 자동화 장치 누수 없음 |

기존 테스트 파일 안에서 입력 샘플 연결을 직접 검증할 수 없는 부분은 실제 macOS Host+Client 증거로 구분한다. 상태머신 테스트만으로 InputSystem→OnInput 연결을 통과했다고 보고하지 않는다. 변경 전 짧은 탭/홀드/해제 회귀를 먼저 재현하는 RED와 변경 후 GREEN은 실행 승인 이후에만 수행한다.

### macOS 2인 재실행 및 파견 게이트

- [ ] 사용자 전체 구현 승인 후 위 다섯 파일·금지 범위·검증 권한을 담은9필드 패킷으로 구현자 한 명에게 파견한다. 새 워크트리·추가 패키지·추가 파일을 자동 가정하지 않는다.
- [ ] 동일 root/Unity6000.3.19f1 변경분 컴파일과 승인된 기존 EditMode/PlayMode 회귀를 확인하고 독립 정적 리뷰한다. 제품 수정은 .cs 로직만으로 Editor 비의존이며 실제 검증 시 CLI identity 게이트를 적용한다.
- [ ] 별도 빌드·네트워크 실행 승인 후 `MultiplayerTestOrchestrator.BuildAndRunTwoPlayerSmoke`로 수정본 macOS Development Build에 Host1+Client1을 실행한다. 이전 바이너리 재실행은 수정 증거로 인정하지 않는다.
- [ ] 새 run에서 양쪽 PlayerCount=2/SpawnedPlayerCount=2/SceneIndex=1, 실제 E 픽업 및 B 저장/초과, 후속 이모지·종료까지 기존10단계 모두 성공을 확인한다. 최신 실패 `20260912_115711_572`는 보존하며 비교한다. Windows 실행/빌드는 별도 not_run이다.

문서 갱신 완료. .agents/AGENTS.md 직접 재독, 기존 규칙·writing-plans·Karpathy·ponytail 적용, 문서 단독쓰기 준수. compile N/A, tests/Unity/runtime/build/외부조회 not_run, 커밋 없음. 다음 단계는 사용자 승인에 따른 구현자 파견이며 이번 문서 작성은 구현 완료 또는 실행 승인으로 해석하지 않는다.
