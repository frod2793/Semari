# 멀티플레이 E 홀드 자동화 최소 수정 계획

상태: 계획 작성 완료 / 구현·실행 미승인. 이번 변경은 이 문서뿐이다.

## 범위와 하네스

`.agents/AGENTS.md` 직접 재독. writing-plans·Karpathy·ponytail 적용. 프로젝트 `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, confirmed MVVM/VContainer/UniTask/DOTween/URP, 제품 목표 Windows, 이번 재현 macOS Development Host+Client. Editor 비의존 문서 작업, identity N/A, compile N/A, tests/Unity/build/외부연결 not_run. 기존 다른 작업 변경을 보존한다. 이전 미리보기 구현 터미널은 이번 읽기 전용 요청에 따라 종료했다.

제품 상호작용·입력 코드·씬·직렬화·DTO·프로토콜을 변경하지 않는다. 새 추상화, 테스트 전용 제품 훅, 테스트를 위한 성공값 주입, 직접 Pickup/잡기 메서드 호출을 금지한다. 승인 후 구현은 하네스 9필드 패킷을 받은 한 명이 수행하고 메인은 독립 리뷰한다.

## 확인한 실패와 입력 계약

- 기준 실행: `Temp/MultiplayerTests/Runs/20260912_095022_286/host.json`, `client.json`. 양쪽 PlayerCount=2, SpawnedPlayerCount=2, SceneIndex=1; InteractionChecksPassed=1/Total=2, 실패 단계 `bag-host-picked-with-e`.
- `interaction-01-host-observation.json`과 client observation은 Held 기대에 불일치. 실제 HeldObjectId=0, 대상은 남아 있음. 네트워크 입장/스폰 성공과 잡기 실패를 분리한다.
- `Assets/_Game/Scripts/03_Player/Logic/PlayerInteractionStateLogic.cs:109`: WindupDuration=0.25초. :154 조기 해제 취소, :165~173 연속 홀드 누적 후 AcquireNearest, :121 홀드 해제 즉시 ReleaseHeld.
- `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs:634`는 InteractInput=true를 한 번 설정하며 :640~643은 일반 입력 250ms, B 저장은1650ms 대기한다. :650~665 해제 함수는 B만 처리한다.
- 중요 추가 근거: `PlayerInputHandler.ResetOneShotInputs`는 InteractInput=false를 기록하고 `NetworkManager.OnInput`은 전송 후 이를 호출한다. 따라서 true 한 번 설정 후 500ms 대기만 추가하는 수정은 연속 E 홀드를 만들지 못한다. 물리 E를 InputSystem에 한 번 누르는 것만으로도 현재 리셋 문제를 해결했다고 간주하지 않는다. 이 제품 제약은 이번 범위에서 변경할 수 없다.

## 변경 후보 — 기존 두 파일만

| 후보 | 역할 / 변경 |
|---|---|
| `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs` | 기존 TriggerLocalActionAsync, RunClientAsync, ExecuteHostPhaseAsync, ReleaseLocalStatefulAction, RunAsync의 입력 수명 관리만 최소 수정 |
| `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs` | 기존 자동화 시나리오/관찰 계약 회귀 정의 추가; DTO 변경 없음 |

읽기 전용 재사용: `MultiplayerInteractionScenario.cs`의 기존 10단계, `PlayerInteractionStateLogic`, `PlayerInputHandler`, `NetworkManager`, `Assets/_Game/Scripts/Editor/MultiplayerTests/MultiplayerTestOrchestrator.cs`. 제품 파일과 orchestrator는 수정 대상이 아니다. 새 테스트 파일/asmdef 변경도 자동 추가하지 않는다.

## 최소 수정 순서

1. **연속 입력 공급 가능성부터 확정한다.** 기존 자동화의 reflection 입력 경로를 사용하되 Interact를 상태형 입력으로 소유한다. 실제 Runner 입력 샘플마다 true가 전달되는 기존 자동화 연결 지점이 있는지 확인한다. 프레임당 재설정만으로는 한 프레임 복수 네트워크 틱을 보장하지 못하므로 완료안으로 채택하지 않는다. 기존 두 파일 안에서 제품 훅 없이 보장할 수 없으면 이 항목을 차단 사유로 보고하고 제품 수정 없이 멈춘다. 단순 지연 연장을 해결 완료로 제출하지 않는다.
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

회귀 정의는 기존 coordinator 실제 입력 경계를 호출하도록 작성한다. DTO round-trip이나 소스 문자열 검사만으로 E 홀드 성공을 증명하지 않는다. 기존 EditMode 파일에서 실제 네트워크 틱 검증을 수행할 수 없는 항목은 아래 두 Player 재현으로 검증하며 가짜 대체 테스트를 만들지 않는다. 현재 테스트 작성·실행 모두 하지 않았다.

## macOS Host+Client 재실행 범위

수정 승인과 실행 승인 후 동일 root/Unity6000.3.19f1 컴파일을 Unity CLI로 확인한다. 자동화 C# 변경은 기존 앱에 반영되지 않으므로 수정 전 Development Build 재실행만으로 검증하지 않는다. 빌드/외부 네트워크 연결은 별도 실행 승인 범위에 포함돼야 한다.

기존 `MultiplayerTestOrchestrator.BuildAndRunTwoPlayerSmoke`의 실제 메서드명은 실행 전에 현재 파일에서 재확인한다. 확인된 메뉴 `GW_Devpirot/Tests/Multiplayer/Run Existing 2-Player Smoke`는 새 변경분을 포함한 macOS Development Build가 준비된 이후에만 재사용한다. Windows Build 및 전체 게임 검증은 제외한다.

새 run 디렉터리로 Host1+Client1을 실행하고 기존10단계를 끝까지 수행한다. PlayerCount=2/SpawnedPlayerCount=2/SceneIndex=1 유지와 양측 InteractionChecksPassed=InteractionChecksTotal=10, IsSuccess=true를 확인한다. 특히 host/client E 픽업, B 저장/초과 상태, E 해제 누수, 후속 이모지/종료 단계까지 기록한다. 기존 실패 run은 덮어쓰지 않는다. macOS 결과를 Windows 성공으로 승격하지 않는다.

## 완료와 한계

계획 문서 작성 완료. 제품·테스트 파일 수정 없음, Unity 실행·커밋 없음, 하네스 준수. 구현 승인은 별도이며, 위 연속 틱 입력 공급 게이트를 충족하지 못하면 제품 불변 조건 아래 수정 완료를 주장할 수 없다.
