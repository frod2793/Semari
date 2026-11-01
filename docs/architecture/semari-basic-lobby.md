# Semari 기본 로비 설계 — 3인 슬롯 · 동물 선택 · 준비 · 호스트 시작

- 작성일: 2026-10-29 · 계획자: Claude Opus 5.5 (Orca worker `task_53ef1bcf2130`) · 구현 배정: Antigravity(현재 기본 모델·추론 설정, 코디네이터 전달) · 정적 리뷰: Codex 메인
- **상태: 설계 확정 — 사용자 전체 승인 완료 (D1–D4 전체 승인). 현재 상태: 기본 로비 구현 · 컴파일 확인 완료 / 런타임 `not_run` (사용자 지시 무시(2026-10-29)에 따라 `EF_jejudoldam SDF.asset` 원본 복구를 생략하고 해당 차이는 승인 예외로 수용하여 복구 대기 종료, 구현 보고: [`docs/implementation/semari-basic-lobby-implementation.md`](../implementation/semari-basic-lobby-implementation.md) 참조).**
- 상위 권위: [`semari-hexagonal.md`](semari-hexagonal.md)(Hexagonal Clean + UI MVVM, asmdef 경계, Host Mode). 이 문서는 그 §9 "2단계"에서 **로비 부분만** 떼어 낸 것이며, 충돌하면 상위 문서가 우선한다.
- 흐름 원본: [`semari-basic-lobby-flow.mmd`](semari-basic-lobby-flow.mmd) · 구현 계획: [`2026-10-29-semari-basic-lobby.md`](../superpowers/plans/2026-10-29-semari-basic-lobby.md)
- 기획 근거: `Semari - 기획서_1028.pdf` p.4 "강아지·고양이·햄스터 역할 선택 … 세 명이 준비되면 레벨 시작", p.5 캐릭터 3종, 표지 "온라인 3인". (기획서의 WebGL·링크 초대는 사용자 확정 Windows + macOS·방 코드로 대체 — 상위 문서 §0.)

## 1. 현행과 부족분

| 있음 (1단계, `e95fe3ad`) | 재사용 방식 |
|---|---|
| `SessionCoordinator`(Phase 4상태 + 전환 게이트, `InLevel` 이미 정의) | 게이트 3개 추가 |
| `ISessionPort`/`FusionSessionAdapter`(Host/Client, `PlayerCount=3`, Runner identity·지연 정리) | 같은 Adapter가 `ILobbyPort`도 구현 (Runner 소유자 1곳 유지) |
| `SemariRunnerCallbacks`(인원 변화·종료 신호, `OnReliableDataReceived` 빈 구현) | 인원 변화 → 호스트 슬롯 재동기화, ReliableData 수신 전달 1개 추가 |
| `LobbyViewModel/View`(코드 입력 + 3버튼 + 상태 텍스트) | 방 패널(슬롯·동물·준비·시작) 추가 |
| `BuildSemariLobbyScene`(file-backed 빌더, GUID 유지 덮어쓰기) | 확장해 재생성 |

**부족분**: 슬롯·동물·준비의 공유 상태 없음, 역할 중복 방지·시작 조건 규칙 없음, Start·씬 전환 없음, `SessionEnded → ForceOffline`이 Lobby 스코프 VM에만 있어 로비 밖에서 외부 종료를 놓침(1단계 보고 §9-2).

## 2. 최소 목표 (이번 범위)

1. 방 안에 **3개 슬롯**: 접속 순서대로 빈 자리에 배정, 이탈 시 그 자리를 비우고 동물·준비를 해제.
2. **동물 선택**: 강아지·고양이·햄스터 중 1개, **다른 플레이어가 고른 동물은 선택 불가**(중복 방지), 준비 중에는 변경 불가.
3. **준비 토글**: 동물을 고른 뒤에만 준비 가능.
4. **호스트 시작**: 호스트에게만 보이는 Start. `3명 접속 ∧ 서로 다른 동물 3종 ∧ 전원 준비 ∧ 호스트`일 때만 활성. 누르면 호스트가 권위 상태로 재검증 → 방 닫기 → Fusion 씬 로드로 **신규 `Semari_LevelEntry` 씬**에 전원 이동.
5. `Semari_LevelEntry`는 **레벨 진입 핸드오프 씬**: 슬롯→동물 배정 표시 + 나가기만. **게임플레이(동물 스폰·물리·퍼즐)는 미구현이며 화면에 그렇게 표시한다.**

하지 않음: 동물 스폰·조작·물리·역할 게이트·이모지·패스워드·Host Migration·재접속·로비 복귀 투표·옛 `GameScene` 수정/이동.

## 3. 동기화 방식 선택 — Weaver 미등록 근거

**사실 (설치본 확인)**: `Assets/ThirdParty/Photon/Fusion/Resources/NetworkProjectConfig.fusion`의 `AssembliesToWeave`는 `Fusion.Unity, Assembly-CSharp(-firstpass), Fusion.Addons.Physics/FSM, GW_Devpirot.Main, PhotonVoice.Fusion`뿐이고 **`Semari.Adapters`가 없다.** 따라서 `Semari.Adapters`의 `NetworkBehaviour`·`[Networked]`·`[Rpc]`는 위빙되지 않는다.

| 안 | 내용 | 필요한 변경 | 판단 |
|---|---|---|---|
| ① 위빙 등록 + 복제 NetworkObject | `AssembliesToWeave`에 `Semari.Adapters` 추가 → Roster `NetworkBehaviour`(`[Networked] NetworkArray`, RPC) 프리팹 스폰 | 프로젝트 config 자산 1줄(서드파티 **SDK 소스 아님**, 그러나 `ThirdParty` 경로·`exclude_root`), 프리팹·`FusionPrefab` 라벨 등록, Root 프리팹 직렬화 필드 | 다음 단계(동물 `NetworkBehaviour`)에서 어차피 필요. **이번엔 채택하지 않음** — 별도 결정 D4 |
| **② ReliableData (권장)** | 기존 콜백 `OnReliableDataReceived` + `NetworkRunner.SendReliableDataToServer(ReliableKey, byte[])` / `SendReliableDataToPlayer(PlayerRef, ReliableKey, byte[])` (둘 다 `Fusion.Runtime.xml`에 존재) | **config·프리팹·위빙 변경 없음** | 3명·수십 바이트 상태에 충분. 권위 로직을 Core 순수 클래스로 둬 EditMode 테스트 가능 |

**권장 ②의 구조**:

- **권위 상태 = 호스트의 Core `LobbyRoster`(순수 C#)**. 슬롯 3개 `{int PlayerId(=PlayerRef.RawEncoded, 0=빈 자리), Animal, bool IsReady}` + `LobbyStage` + `HostPlayerId` + `Revision`. 호스트 Adapter만 이 객체를 변경한다.
- **클라이언트 → 호스트**: `SendReliableDataToServer`로 요청만(`Select(animal)` / `Ready(bool)`). 호스트는 송신자가 현재 활성 멤버이고 슬롯을 점유한 경우만 처리하며, 수신 콜백의 `PlayerRef`(송신자)로 `LobbyRoster.TryApplySelect/TryApplyReady`를 호출하고, Roster가 **Core `LobbyRules`로 재검증**한 뒤에만 바꾼다. 호스트 자신의 요청은 전송 없이 같은 메서드를 직접 호출.
- **호스트 → 전원**: 상태가 바뀔 때마다 **전체 스냅샷**(고정 28바이트, `Revision` 포함)을 `ActivePlayers` 중 호스트 외 각자에게 `SendReliableDataToPlayer`. 클라이언트는 **서버가 보낸 상태만** 받고 `Revision`이 이전 이하면 버린다(순서 보장 여부와 무관하게 안전). Revision은 세션마다 초기화(새 Runner 시작 시 `Empty`, 호스트 1부터). 동시 전송 키 충돌을 막기 위해 `ReliableKey`에 송신자별 시퀀스를 넣는다. 크기: kind 1 + Revision·Stage·HostPlayerId 9 + 슬롯 3×6 = 28바이트. 새 참가자는 호스트가 인원 변화 시 재전송하므로 늦게 들어와도 현재 상태를 받는다.
- **슬롯 배정**: 호스트가 세션 시작 성공 직후와 인원 변화 콜백마다 `LobbyRoster.SyncPlayers(activeIds, count)` — 없는 플레이어 슬롯 비우기 → 새 플레이어를 첫 빈 슬롯에. 멱등. 4번째 참가는 기존 `PlayerCount=3`이 거절.
- **씬 전환**: 호스트 `await runner.LoadScene(SceneRef.FromIndex(i))`(`NetworkSceneAsyncOp.GetAwaiter` 존재). 씬에 NetworkObject가 없어 위빙 불필요. 클라이언트는 `NetworkSceneManagerDefault`가 따라 로드. 시작 직전 `runner.SessionInfo.IsOpen=false`(setter 존재 여부는 구현 시 설치본 확인).
- **핸드오프 계약**: Adapter는 Root Singleton이라 씬을 넘어 살아 있다. 진입 씬은 `ILobbyPort.Current`(Stage=InLevel 스냅샷: 슬롯→PlayerId→Animal)를 읽는다. DDOL·NetworkObject 불필요.
- **경계 유지**: 바이트 직렬화는 Adapters `LobbyWireCodec`(static) 한 곳. Core·Presentation은 Fusion을 모른다(asmdef 무변경). 수신 처리는 콜백 시점에만 실행되어 Update 할당 없음.

## 4. Core 계약 (핵심만)

```csharp
public enum Animal : byte { None, Dog, Cat, Hamster }
public enum LobbyStage : byte { None, Lobby, Starting, InLevel }
// LobbySlot { const int EmptyPlayerId = 0; int PlayerId; Animal Animal; bool IsReady; bool IsOccupied => PlayerId > EmptyPlayerId; }
// Core PlayerId = Fusion PlayerRef.RawEncoded (설치본 Fusion.Runtime.xml: RawEncoded 0 = None, >0 = 실제 플레이어; 역변환 PlayerRef.FromEncoded).
// PlayerRef.PlayerId/AsIndex(첫 플레이어 0)는 쓰지 않는다 → default(LobbySlot)·LobbySnapshot.Empty가 자연히 '빈 자리'.
// LobbySnapshot { int Revision; LobbyStage Stage; int HostPlayerId; LobbySlot Slot0, Slot1, Slot2; LobbySlot GetSlot(int); int FindSlot(int playerId); static Empty; }

public static class LobbyRules   // 호스트 권위 검증과 클라이언트 버튼 판정이 같은 함수를 쓴다
{
    public const int SlotCount = 3;
    public static bool CanSelect(in LobbySnapshot s, int slot, Animal a);    // Stage==Lobby ∧ 점유 ∧ !준비 ∧ a≠None ∧ 타 슬롯 미사용
    public static bool CanSetReady(in LobbySnapshot s, int slot, bool ready); // Stage==Lobby ∧ 점유 ∧ (!ready ∨ 동물≠None)
    public static bool CanStart(in LobbySnapshot s);                         // Stage==Lobby ∧ 3점유 ∧ 3준비 ∧ 동물 3종 상이
}

public sealed class LobbyRoster  // 호스트 권위 상태 (순수 C#). 모든 변경은 LobbyRules 통과 시에만, 성공 시 Revision++
{
    public LobbySnapshot Snapshot { get; }
    public void Reset(int hostPlayerId);                          // Stage=Lobby
    public bool SyncPlayers(int[] activeIds, int count);          // 변경 여부 반환
    public bool TryApplySelect(int playerId, Animal a);
    public bool TryApplyReady(int playerId, bool ready);
    public bool TryBeginStart(); public void CompleteStart(); public void AbortStart();  // Starting / InLevel / Lobby
}

public interface ILobbyPort
{
    LobbySnapshot Current { get; }
    int LocalPlayerId { get; }
    event Action<LobbySnapshot> LobbyChanged;
    void RequestSelectAnimal(Animal animal);   // fire-and-forget, 확정은 LobbyChanged
    void RequestSetReady(bool isReady);
    UniTask<SessionResult> StartLevelAsync();  // 호스트 전용, 씬 로드는 중단하지 않으므로 토큰 없음 (Leave와 동일)
}
```

`SessionCoordinator` 추가: `TryBeginStartLevel()`(InRoom ∧ !전환 중), `CompleteStartLevel(bool)`(성공 → InLevel, 실패 → InRoom 유지), `EnterLevel()`(InRoom ∧ !전환 중 → InLevel, 클라이언트용·멱등).

## 5. 공통 지점 개선 — 세션 상태 Root 처리

`SessionEnded → ForceOffline`을 `LobbyViewModel`에서 빼서 Core `SessionStateRelay`(Root Singleton, 생성자 구독·`Dispose` 해제)로 옮긴다. 같은 클래스가 `LobbyChanged(Stage==InLevel) → EnterLevel()`도 처리해 클라이언트 Phase를 맞춘다. 어느 씬에 있든 외부 종료가 Coordinator에 반영된다. 생성은 Root `RegisterBuildCallback`에서 1회 Resolve.

## 6. 실패·복구

| 상황 | 처리 |
|---|---|
| 동물 중복/준비 중 변경/동물 없이 준비 | 클라이언트 버튼 비활성 + 호스트 `LobbyRoster` 재검증 거절(상태·Revision 불변, 경고 로그) |
| 스냅샷 미수신(접속 직후) | `Current.Stage==None` → UseCase `Rejected`, 버튼 비활성 |
| 잘못된 길이·키·오래된 Revision 수신 | `LobbyWireCodec` 파싱 실패 또는 Revision 비교로 무시(경고 로그) |
| 시작 중 조건 붕괴·씬 인덱스 없음·`LoadScene` 예외 | `AbortStart()`(Stage=Lobby), `IsOpen=true` 복구, 스냅샷 재전송, `Failed`, Coordinator InRoom 유지 |
| `LoadScene` 호출 전 이탈 | 호출 직전 3명 재확인 실패 → `AbortStart()`, 로비 유지 |
| `LoadScene` 호출 후·진입 씬에서 클라이언트 이탈 | 로드는 중단하지 않고 `InLevel` 진행. 슬롯이 비고 진입 씬에 "빈 자리" + "인원 부족 — 레벨 진행 불가(다음 단계)" 표시 |
| 서버가 아닌 송신자의 요청·클라이언트 비정상 GameMode·페이로드 무결성 실패(미점유 호스트 등)·이전 호스트 불일치 패킷 | 무시(경고 로그) |
| 호스트 이탈·연결 끊김 | 기존 `SessionEnded` → Relay `ForceOffline` → 진입 씬 VM이 로비 씬으로 복귀 요청 |
| 진입 씬에서 나가기 | `LeaveSessionUseCase` → Offline → 로비 씬 로컬 로드 |
| 세션 종료·Leave | Adapter가 `Current=Empty` 발행, 호스트 Roster 폐기 |

## 7. 사전 조건·사용자 결정

- **D1 (승인 필요)**: Fusion 씬 로드는 빌드 인덱스가 필요하다 → `ProjectSettings/EditorBuildSettings.asset`에 `Semari_Lobby`·`Semari_LevelEntry`를 **끝에 추가만**(기존 3개 항목·순서·활성 불변). 상위 문서의 "ProjectSettings 불변"은 1단계 한정이었고, 이번에 이 1개 파일만 예외로 요청한다. 거부 시 씬 전환 불가 → Start·진입 씬은 범위에서 빠진다.
- **D2 (확정)**: 시작 방식 = 호스트 Start 버튼. 기획서 "세 명이 준비되면 레벨 시작"의 자동 시작은 채택하지 않음.
- **D3 (권장)**: 준비 중 동물 변경 불가(준비 취소 후 변경).
- **D4 (권장 ②)**: 동기화 = ReliableData. `AssembliesToWeave`에 `Semari.Adapters` 추가(①)는 동물 `NetworkBehaviour`가 필요한 다음 단계 계획에서 별도 승인으로 다룬다. 이번 구현은 `NetworkProjectConfig.fusion`을 수정하지 않는다.
