# Semari N5c HUD·로비 연결 표시 코드 — 2026-11-01

- 상태: code 단계 메인 독립 정적 검수 수용(2026-11-01). 전체 N3~N7·parent 통합·P2P 실동작 완료 아님.
- Task `task_0a122cdbba10`, Dispatch `ctx_1c4a16b36f06`. 구현자: 사용자 지정 Codex 현재 기본 모델·강도 유지, 메인 독립 리뷰.
- 소유 root: `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n3b` (`linked_worktree`, 물리 경로 직접확인).
- 하네스 핵심 준수: 자기 AGENTS/CLAUDE/.agents/프로필 직접읽기, pending 유지, 허용 경로만 수정, parent·다른 child 쓰기 0, 기존 dirty/index semantic 보존, Unity CLI 우선·요구 Editor 대체 0, .meta 수동생성 0, commit/push/외부 서비스 0.
- 코드 단계 Editor 비의존 판정: 디스크 C#·테스트·허용 asmdef만, 기존 scene/prefab/asset 직렬화 불변. 상주 identity/pid/port/editor_status `N/A`. 새 View 직렬화 필드 import·할당·Scoped 등록은 N6.

## 1. 원문 목표·AC와 변경 일치

| 원문 요구/AC | 정확 허용 파일 | 구현 및 실제 증거 |
|---|---|---|
| 계획 §5.6 / AC-P1-07·08·10·12: Playing/Cleared/Aborted, 동물·열쇠·문·출구·RetryCount, 공통 목표 힌트 | Presentation/Level/LevelHudViewModel.cs, LevelHudView.cs | Current/Changed·로스터·Coordinator 이벤트를 표시 이벤트로 변환. 순수 VM 회귀에서 패널·열쇠 보유 동물·문·출구 2/3·횟수 4·힌트 확인. 시각 검증 아님 |
| D-04·D-12: 누구나 재시작, 호스트만 방 복귀, 작업 중 명령 제한 | LevelHudViewModel.cs, LevelHudViewModelTests.cs, FakeLevelFlowPort.cs | UseCase.Restart/ReturnToRoom의 void 요청만 사용, ILevelFlowPort async 명령 직접 호출 0. IsInLevelIdle + Playing/Cleared/Aborted + 로컬 요청/Leave 수명 게이트. Loading/Restarting·Coordinator 전환·pending Leave 중 요청 거절 회귀 |
| AC-P1-13: 호스트 이탈 시 오프라인 로비 복귀 | LevelHudViewModel.cs, LevelHudView.cs | Root SessionStateRelay→Coordinator Offline→ReturnToLobbyRequested 1회, View는 Semari_Lobby 씬 로드만. SessionEnded fake 회귀, 실제 씬 로드 not_run |
| AC-N-10·20 / 설계 §6.6: HostPaused6·Unstable·Connected7·Direct·Relayed | LevelHudViewModel.cs, LobbyViewModel.cs, LobbyView.cs | 호스트 일시정지/연결 불안정 오버레이, 이전 경로 복원 시 오버레이 해제. 로비 슬롯별 링크 문구는 연결됨 (경로 미확인)/직접 연결/릴레이, 자기 슬롯은 나, 빈 슬롯은 링크 줄 비움. 미관측을 Direct로 가정하지 않음 |
| 로비 StageInLevel 선도착→복귀 중→StageLobby 방 패널, 기존 3슬롯/동물/준비/호스트 시작 보존 | LobbyViewModel.cs, LobbyView.cs, LobbyViewModelTests.cs | InLevel 스냅샷이면 방 패널 숨김·방으로 돌아가는 중. 기존 슬롯 텍스트에 연결 한 줄 추가(직렬화 필드 추가 없음). 기존 명령 영향 회귀. 실제 Root Relay의 StageLobby→InRoom 통합은 N6에서 재검증 |
| AC-P1-16~20: HexagonalClean+MVVM·UniTask·VContainer, 수명·네이밍·보존 | 위 제품 4파일, Tests/EditMode/Semari.Tests.EditMode.asmdef | Core/Presentation Photon/Fusion/RTC/Adapters 참조 추가 0, 새 추상화 0, async void 0. Dispose 및 OnEnable/OnDisable 구독 해제. 테스트 asmdef에 Semari.Presentation 하나만 추가(E-N3), 다른 기존 참조 보존 |

설계 권위는 parent 읽기 전용 `docs/architecture/semari-p2p-design.md` §6.5~6.7 및 `docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md` §5.6, `2026-10-30-semari-ingame-implementation.md` §5.6/AC-P1-01..20. 설계 문서 변경 0. WebGL/Windows/macOS 혼합 3인·브라우저 호스트·Photon 무료 매칭+WebRTC P2P 요구를 그대로 보존하며 이 Task에서 실접속을 주장하지 않는다.

## 2. coordinator 확정 지시와 계약 복사

- 계약 ask 응답: SessionCoordinator/LevelSessionUseCase는 수정 중 parent working tree가 아닌 커밋 `5b1dc698a4454651601c272ae255b4d8f47d9549`의 안정 blob 복사. SessionCoordinator는 기존 child SHA와 같아 내용 변경 0. 부재 LobbyViewModelTests 신규 생성 승인.
- 명령 ask 응답: 승인 설계대로 UseCase void 요청 + snapshot 실패 표시. ILevelFlowPort는 링크 표시 전용, Leave만 UseCase.LeaveAsync 결과 await. 새 결과 이벤트/포트 0. Root 공유 scene flag가 최종 중복 작업 거절을 소유.
- LinkStatus는 N3 수용 parent 현재 bytes 동일복사만 수행(기존 0~5 불변, HostPaused=6/Connected=7). LevelSnapshot/ILevelStatePort는 parent SHA 동일하여 변경 0.

| child 계약 파일(통합 복사 제외) | SHA-256 |
|---|---|
| `Assets/_Game/Semari/Scripts/Core/UseCases/SessionCoordinator.cs` | `531ebc98f9a328b57297352886226b0f716c5e4dbfe47e35f92373045da67068` |
| `Assets/_Game/Semari/Scripts/Core/UseCases/LevelSessionUseCase.cs` | `872aedccc6774831b62f7362fe795add839d15f7e5045d08a933d53129b1710a` |
| `Assets/_Game/Semari/Scripts/Core/Domain/LinkStatus.cs` | `6251c1e6390e7c31f3767b2c156ce56082f17b5844c78835f69b7c4dc5f4d59e` |

## 3. 실제 명령·로그·결과

증거 scratch root: `/tmp/semari-n5c-20261101` (제품 경로 밖, 패키지 설치 없이 로컬 .NET 8.0.424·실제 NUnit/UniTask/Unity/TMP/VContainer DLL 참조).

| 단계 | 명령 / 로그 | 실제 결과 |
|---|---|---|
| 요구 Editor 확인 | `cat ProjectSettings/ProjectVersion.txt`, `unity editors --installed` | child 요구 6000.3.19f1; 설치 목록 6000.3.26f1 하나. .19 자동설치·버전변경·Editor 기동 없음 |
| 동일 child CLI 컴파일 진입 | `unity command recompile --project-path /Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n3b --format json` | success=false, COMMAND_FAILED: 해당 프로젝트 Pipeline 인스턴스를 찾을 수 없음. 같은 실패 재시도 0. Unity compile `not_run(required_editor_unavailable)` |
| 로비 현상 RED | `dotnet run --project /tmp/semari-n5c-20261101/Tests.csproj` → lobby-red.log | 실제 NUnit assertion: StageInLevel인데 방 패널 true. 0 passed/1 failed |
| HUD RED | 동일 명령 → hud-api-red.log / hud-behavior-red.log | 먼저 타입 부재 compile RED, 최소 API 골격 후 실제 동작 RED: 12 passed/17 failed. 골격은 최종 코드로 대체 |
| 보조 실행기 진단 | vm-green.log → vm-green2.log | 28/1에서 PendingLeave 완료 시 UnityEngine.CoreModule 참조 누락 확인. scratch csproj에 실제 로컬 DLL 참조 추가 후 29/0; 제품 로직을 약화하지 않음. 기존 로비 회귀 fixture의 준비된 동물 선택 시도는 올바른 미준비 입력으로 수정 |
| 보조 Presentation 컴파일 | `dotnet build /tmp/semari-n5c-20261101/PresentationCompile.csproj` → presentation-compile.log | exit 0, 오류 0, 경고 14(CS0649: 기존 Lobby/LevelEntry 직렬화 참조를 보조 컴파일러가 미할당으로 보고). 새 HUD 참조는 Initialize에서 명시 할당 |
| 최종 순수 VM 회귀 | `dotnet run --no-build --project /tmp/semari-n5c-20261101/PresentationCompile.csproj` → final-vm.log | exit 0, 29 passed/0 failed. HUD·로비 VM 테스트만 직접 실행, Unity Test Runner/NUnit XML/Editor 실행 증거 아님 |

검증은 실제 NUnit assertion을 사용하는 scratch reflection runner로 해당 두 테스트 클래스만 실행했다. 테스트 어댑터·Unity runtime을 모사하거나 성공한 것으로 보고하지 않는다. 로컬 실제 DLL은 참조 자료이며 다른 checkout의 Unity 실행 결과를 차용하지 않았다. NuGet source를 비워 설치·네트워크 패키지 취득 없이 실행했다.

트러블슈팅 색인 `.agents/docs/troubleshooting/README.md`는 child에 부재여서 보호 경로에 새 파일을 만들지 않고 이 보고서에 위치·원인·복구·결과를 기록했다. Unity는 요구 버전 부재로 종료, .NET 실행기 참조 누락은 실제 로컬 DLL 추가로 복구했다.

## 4. 바인딩·수명·N6 인계

- LevelHudView: `Initialize`에 TMP_Text 9개(objective/myAnimal/keyStatus/doorStatus/exitCount/retryCount/status/connectionOverlay/abortedReason), 결과 패널 2개(cleared/aborted), 버튼 3개(restart/returnToRoom/leave)를 N6 빌더가 할당한다. 참조 누락 시 `[LevelHudView]` 한글 오류 후 바인딩 거절. Scoped VM 등록과 Canvas 생성은 이 Task 미수행.
- Inspector 진입점은 public `func_OnRestartClicked`, `func_OnReturnToRoomClicked`, `func_OnLeaveClicked`; Bind에서 버튼 리스너 등록, Unbind에서 해제하므로 N6는 Inspector persistent listener를 중복 등록하지 않는다. View의 비동기는 VM UniTask 호출/Forget 경계뿐이며 예외는 VM이 관찰한다.
- ViewModel은 ILevelStatePort.Changed, ILobbyPort.LobbyChanged, Coordinator.PhaseChanged, ILevelFlowPort.LinkStatusChanged를 생성자에서 구독하고 Dispose에서 같은 핸들러로 해제한다. View는 VM 이벤트 14개와 버튼 3개를 Bind/Unbind 쌍으로 해제한다. Dispose 후 포트 갱신·pending Leave 완료·PublishCurrent가 UI를 발행하지 않는 회귀 포함.
- Lobby는 기존 필드/func_/슬롯을 유지하고 SlotLinkTextChanged 한 쌍만 추가했다. 텍스트 두 줄의 실제 높이·TMP 폰트·오버레이 레이아웃은 N6 시각 확인 대상이다.

## 5. 남은 위험·not_run·최종 수용 조건

`not_run`: Unity 컴파일/Unity EditMode 실행(required_editor_unavailable), PlayMode/씬·Inspector·시각·브라우저/네이티브 혼합 실접속·WebRTC/relay·Player Build·전체 suite·원격 CI. 이 단계로 parent 구현·전체 goal·P2P 성공·최종 기능 수용을 주장하지 않는다.

void ILevelStatePort 요청은 응답 포트가 아니므로 HUD는 재시작/방 복귀 요청이 성공했다고 주장하지 않는다. Loading/Restarting 스냅샷 전 즉시 중복 요청의 최종 거절은 Root 공유 scene flag 책임이다. 실패가 Phase를 보존하고 별도 이벤트를 발행하지 않는 ReturnToRoom 실패는 현재 계약상 HUD에 결과가 전달되지 않는다(확정 지시대로 문서화, 새 계약을 만들지 않음). AbortReason.LoadFailed는 일반 실패 문구로 표시하고 Leave 취소/예외도 일반 문구로 표시한다.

최종 수용은 Integration Owner가 parent에 아래 정확 파일만 통합하고 정식 import(.meta 생성), N6 Scoped/Canvas/필드 할당, 해당 parent의 실제 Unity CLI 컴파일·관련 HUD/로비 회귀를 수행한 뒤 판정한다. WebGL/Win/Mac 실접속은 별도의 N7 증거가 필요하다.

## 6. parent에 복사할 정확 파일

```
Assets/_Game/Semari/Scripts/Presentation/Level/LevelHudViewModel.cs
Assets/_Game/Semari/Scripts/Presentation/Level/LevelHudView.cs
Assets/_Game/Semari/Scripts/Presentation/Lobby/LobbyViewModel.cs
Assets/_Game/Semari/Scripts/Presentation/Lobby/LobbyView.cs
Assets/_Game/Semari/Tests/EditMode/LevelHudViewModelTests.cs
Assets/_Game/Semari/Tests/EditMode/FakeLevelFlowPort.cs
Assets/_Game/Semari/Tests/EditMode/LobbyViewModelTests.cs
docs/implementation/semari-p2p-n5c-code-2026-11-01.md
```

계약 복사 3파일(SessionCoordinator/LevelSessionUseCase/LinkStatus)과 child asmdef는 parent 복사 대상에서 제외한다. Integration Owner는 E-N3에 따라 parent 테스트 asmdef의 references에 Semari.Presentation만 필요한 경우 순차 병합한다. 기존 baseline에서 허용 파일 밖 내용 변경/삭제 0, index semantic 동일. 기존 변경은 `baseline.json`, `baseline-status.z`, `baseline-index`로 고정했으며 허용 기존 파일 baseline이 커밋 5b1dc698 blob과 SHA 동일함을 확인해 `owned-diff.patch`로 N5c delta를 분리했다.

## 7. 코드·테스트 입력 SHA-256

| 경로 | SHA-256 |
|---|---|
| `Assets/_Game/Semari/Scripts/Presentation/Level/LevelHudViewModel.cs` | `f9b4036d66e26599623e8143782d9bdab395d71d51d50223305b1e6afe8868a7` |
| `Assets/_Game/Semari/Scripts/Presentation/Level/LevelHudView.cs` | `ec511a36022049acace3693ff557b02fd640437ebbdea60926819eb87f02d3b3` |
| `Assets/_Game/Semari/Scripts/Presentation/Lobby/LobbyViewModel.cs` | `f64e1edfd0bc1cfb31c022b0bfdb901866ac595a05fc8e8a81633492073a0b1c` |
| `Assets/_Game/Semari/Scripts/Presentation/Lobby/LobbyView.cs` | `3cf3301ea3f575b0828c7e0241f4c5a4e1f26c72d31e9249963dfe2f7ab80b3c` |
| `Assets/_Game/Semari/Tests/EditMode/LevelHudViewModelTests.cs` | `c46e0f8cd3532eddaa1666f87a233c15719bdce69c004f39e033d3a57c8d4b77` |
| `Assets/_Game/Semari/Tests/EditMode/FakeLevelFlowPort.cs` | `904e65de82b556ba194a0a6f765ade7a475c56f37ba470728890fbe796bee03e` |
| `Assets/_Game/Semari/Tests/EditMode/LobbyViewModelTests.cs` | `6053326ffa5d7b216adca6b4ffba0a1ae887661bf70875e9bae1a10b7bbcc7f4` |
| `Assets/_Game/Semari/Tests/EditMode/Semari.Tests.EditMode.asmdef` | `7a7d9f44842feabb8ebdc24e16e0d3278a33e77078faf94fe0d35cdd2f802002` |
