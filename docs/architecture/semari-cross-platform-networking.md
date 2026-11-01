# Semari 크로스 플랫폼(WebGL + Standalone) 네트워크 토폴로지 — Photon 매칭 + P2P 실시간 플레이(D-X1)와 과거 비교

- 작성일: 2026-10-30 · 작성: Claude Opus 5.5 (계획자, Orca worker `task_4de126f73ce9`, 갱신 `task_dd7382b8d0ad`) · 조율·독립 정적 리뷰: Codex 메인
- **상태: 토폴로지 사용자 결정 반영(2026-10-30) — D-X1 "Photon은 매칭, 실시간 플레이는 플레이어 호스트 권위의 별도 P2P" 확정, D-X2 Photon 무료 범위 우선 확정, D-X3 직접 P2P 우선 + 연결 실패 시 무료 범위 relay 폴백 허용 확정(사용자 "무료 범위 릴레이 허용 — 연결 성공률 우선"; relay 서비스·한도·약관은 미선정·미확인). P2P 전송 기술(WebRTC 등)은 후보이며 미확정. 제품 코드·설정·패키지 변경·제품 전체 구현 승인이 아니며, 기술검증·프로토타입·Build·실접속은 전부 `not_run`.**
- 토폴로지 결정 원문(최신 사용자 지시, 2026-10-30): "서버 는 직접 구현 임 호스트 방식으로", "포톤은 일단 무료 범위에서 사용", 그리고 이를 정정한 최신 지시 "매칭은 포톤 실시간 플레이는 p2p". 별도 Dedicated 호스팅·Shared는 선택하지 않음(§3 A/B는 과거 검토로 보존). Fusion Host의 Photon 게임 relay로 P2P를 대체하지 않는다.
- 근거 원문(최신 사용자 지시, 2026-10-30): "웹 지엘과 스탠드 얼론 크로스 멀티 플레이가 가능해야함", 3명 전부 WebGL인 방 지원 여부 질문에 "ㅇㅇ", "해당 건도 고려".
- **상세 설계 갱신(2026-10-31, worker `task_8c13d0f559e6`)**: 아래 미정 항목의 **계획자 추천 상세 설계**는 [`semari-p2p-design.md`](semari-p2p-design.md), 실행 계획은 [`2026-10-31-semari-p2p-implementation.md`](../superpowers/plans/2026-10-31-semari-p2p-implementation.md), 흐름도는 [`semari-p2p-flow.mmd`](semari-p2p-flow.mmd)가 권위다. 추천 요약: 네이티브 libdatachannel `v0.24.6` + WebGL 브라우저 `.jslib`(공통 DataChannel wire), 매칭·시그널링 Photon Realtime `LoadBalancingClient`(설치본), relay Metered Open Relay Free 개발 후보·fail-closed. 이는 추천이며 사용자 기술·패키지·서비스 승인이 아니다. 이 문서의 D-X1~D-X3 결정 기록과 A~D 과거 비교는 그대로 보존한다.
- 관련: 계획 [`2026-10-30-semari-ingame-implementation.md`](../superpowers/plans/2026-10-30-semari-ingame-implementation.md)(§0, P0-X), 흐름도 [`semari-ingame-flow.mmd`](semari-ingame-flow.mmd), 상위 설계 [`semari-hexagonal.md`](semari-hexagonal.md), 원본 우선순위 [`docs/references/semari/README.md`](../references/semari/README.md)
- 하네스: `.agents/config/project-profile.conf` `confirmation_status=pending` 유지(이 문서는 프로필을 바꾸지 않음).

## 1. 확정 요구 (사용자 지시)

| ID | 요구 | 비고 |
|---|---|---|
| X-01 | WebGL(PC 브라우저) · Windows · macOS Standalone 플레이어가 **같은 방**에서 함께 플레이 | 이전 "Windows + macOS 네이티브 전용, WebGL 없음" 문구를 대체 |
| X-02 | **3명 전원 WebGL인 방**도 생성·참가·레벨 완주 가능. Standalone 플레이어가 반드시 호스트여야 하는 구조 금지 | WebGL 호스트 허용 필수 |
| X-03 | Photon 유지(**매칭·세션 발견** 담당). 기존 Hexagonal Clean + UI MVVM, UniTask, VContainer, asmdef 경계 유지 | 게임 전송에 Fusion을 계속 쓸지는 §4 재검토 |
| X-04 | **실시간 플레이는 별도 P2P 전송**, 방의 플레이어 1명(호스트)이 게임·서버 로직 권위를 직접 구현 | "매칭은 포톤 실시간 플레이는 p2p" |
| X-05 | Photon은 **무료 범위 우선**. 새 유료 서비스·자동 유료 전환 없음 | 플랜 실제 적용은 미확인(§3.1) |

- 원본 PDF(기획서 p.1·p.3·p.10의 "PC 웹 브라우저·Unity WebGL")는 바이트 그대로 보존한다. 이번 지시로 WebGL은 **제품 적용 대상이 됨**(원문과 방향 일치). 초대 링크(G-24)는 이번 지시 범위 밖 — 현행 방 코드 참가 유지, 별도 결정.
- 현재 로비의 `GameMode.Host/Client` + ReliableData는 **구현 사실**이다. 제품 토폴로지(X-04)는 Fusion 게임 전송이 아니므로, 로비를 Fusion에 남길지 Photon Realtime 매칭으로 옮길지는 미결정(§4).

## 2. 설치본·공식 문서 사실 (2026-10-30 확인)

| 항목 | 사실 | 출처 |
|---|---|---|
| Fusion 버전 | `2.0.12 Stable 1861` | `Assets/ThirdParty/Photon/Fusion/build_info.txt` |
| WebGL Client/Server 모드 | `AllowClientServerModesInWebGL: false` (기본 비활성) | `Assets/ThirdParty/Photon/Fusion/Resources/NetworkProjectConfig.fusion` 15행 |
| 현재 로비 | `StartAsync(GameMode.Host / GameMode.Client)`, `IsServer` 분기, `SendReliableDataToServer/ToPlayer` | `Assets/_Game/Semari/Scripts/Adapters/Network/FusionSessionAdapter.cs` 64·73·104·423행 |
| 인게임 | 미구현 | 계획 §1.2 |
| Physics Addon | 설치본 `2.0.4 1038`. 최신 문서의 2.1 전용 기능(예: Forecast Physics)을 섞지 않음 | `Assets/Photon/FusionAddons/Physics/physics_build_info.txt`, [physics-addon-2.0](https://doc.photonengine.com/fusion/v2/addons/physics-addon-2.0) |
| WebGL 권장 모드 | 공식 문서는 WebGL에 Shared Mode 권장. Client/Server 모드는 WebGL에서 기본 비활성(설정으로 허용 가능) | [fusion-choose](https://doc.photonengine.com/fusion/v2/fusion-choose), [network-project-config](https://doc.photonengine.com/fusion/v2/manual/network-project-config) |
| WebGL 연결 | WebGL은 Direct(UDP) 연결 불가 → Photon 릴레이 경유 | fusion-choose, [connection-process](https://doc.photonengine.com/fusion/v2/manual/connection-and-matchmaking/connection-process) |
| WebGL Host | **기술적으로 가능하나 권장하지 않음**: 브라우저 탭이 비활성화되면 시뮬레이션이 멈춰 방 전체가 멈출 위험 | fusion-choose |
| Unity WebRTC 패키지 | `com.unity.webrtc` 3.0 요구사항: **WebGL 미지원**, Windows 10 x64·macOS Apple Silicon 지원 | [requirements](https://docs.unity3d.com/Packages/com.unity.webrtc@3.0/manual/requirements.html) (메인 확인 2026-10-30). 설치되어 있지 않음 |
| Photon Realtime | 로컬 존재: `LoadBalancingClient.cs`, `PhotonRealtime.asmdef`. 현재 Semari 사용 여부는 별도 확인 | `Assets/Photon/PhotonRealtime/Code/` |

- 공식 문서는 최신판(2.1 기준 서술 포함)이다. **2.1 API를 설치본 2.0.12에 섞지 않는다.**
- 위 Fusion WebGL 행(Direct 불가·relay·WebGL Host 비권장)은 **Fusion 전송 기준 사실**이다. 별도 P2P 전송의 WebGL 동작은 그 전송 기술로 따로 확인한다(T-X1).
- Photon은 매칭에 계속 쓰므로 CCU 과금 대상이다. "Photon 연결 없음", "무료 무제한", "CCU 없음"으로 기술하지 않는다. 매칭 후 게임 중 Photon 연결 유지 여부는 설계 후보(T-X2)이며 미결정이다.

## 3. 토폴로지 비교 (A~D는 과거 검토 보존, E가 사용자 선택안)

| 안 | 구조 | X-01 | X-02 | 장점 | 비용·위험 |
|---|---|---|---|---|---|
| **A. Dedicated Server** | Unity headless 서버(Fusion `GameMode.Server`)가 권위. Windows·macOS·WebGL 모두 Client | 충족 | 충족(서버가 호스트, 플레이어 3명 모두 WebGL 가능) | 물리 권위 중앙화(현 계획 §3의 호스트 권위·`GetInput`·`StateAuthority` 모델을 가장 적게 바꿈). 탭 비활성이 방 전체를 멈추지 않음 | headless 빌드·호스팅(서버 임대·배포·스케일링)·운영 비용. WebGL Client에 `AllowClientServerModesInWebGL=true` 필요. 방 생성 흐름이 "서버 할당" 중심으로 바뀜 |
| **B. Shared Mode** | 각 플레이어가 자기 객체의 State Authority, Photon 클라우드가 세션 상태 중계. 공유 객체는 Master Client 또는 소유권 이전 | 충족 | 충족(별도 Unity 서버 없음) | Unity 전용 서버 운영 불필요. WebGL 권장 모드 | Photon 과금은 동일하게 존재. 권위 모델 변경: 상자·문·열쇠·탑승 같은 **공유 물리 객체의 권위**, 클라이언트 간 충돌(상자 밀기 G-13, 햄스터 탑승 G-14) 재설계 필요. Master Client 탭 비활성·이탈 시 공유 객체 권위 이전 |
| C. Standalone Host + WebGL Client | 현 로비 구조 유지, WebGL은 Client만 | 충족 | **불충족**(전원 WebGL 방에서 호스트 없음) | 현 코드 변경 최소 | X-02 위반 → **최종안 탈락**. (WebGL Host 허용 변형이 아래 D) |
| D. Fusion Host (Standalone·WebGL 모두 Host) | 플레이어 1명이 `GameMode.Host`, Photon 클라우드가 매칭·NAT 지원·**게임 relay** | 충족 | 충족 | 현 로비·계획 §3 Fusion 모델 그대로 | **사용자 정정으로 제품 선택 아님**(실시간 플레이를 Photon relay가 아닌 P2P로). WebGL Host 공식 비권장·탭 비활성 위험, `AllowClientServerModesInWebGL=true` 필요 |
| **E. Photon 매칭 + 별도 P2P 실시간 플레이 — 사용자 선택(D-X1)** | Photon이 방 생성·참가·발견(+ 시그널링 후보). 실시간 게임 데이터는 플레이어 간 P2P, 방의 호스트 1명(Standalone·WebGL 모두 가능)이 권위 | 목표(전송 기술 미선정 — 3플랫폼 공통 전송 호환 검증 대기, T-X1) | 목표(WebGL 호스트 필수 허용 — 전송 호환·탭 제약 검증 대기) | 전용 게임 서버 임대 없음. 단 Photon 매칭·시그널링, STUN·TURN(D-X3) 비용과 무료 한도는 미확인 | **브라우저↔native 공통 전송 필요**(WebRTC DataChannel 후보). `com.unity.webrtc`는 WebGL 미지원 → native SDK + WebGL `.jslib` 브라우저 WebRTC 브리지 조합 검토. Fusion netcode 재사용 불가(§4). NAT 실패 처리는 D-X3. WebGL 호스트 탭 비활성 위험 |

### 3.1 사용자 결정 (D-X1·D-X2·D-X3 확정)

- **D-X1 확정: 안 E(Photon 매칭 + 플레이어 호스트 권위 P2P).** 이전 계획자 제안(A Dedicated 우선 검토)과 중간안 D(Fusion Host + Photon relay)는 과거 검토로만 남긴다. Dedicated·Shared는 다시 묻지 않는다.
- 후보(미확정): P2P 전송 = WebRTC DataChannel(native SDK 후보 + WebGL 브라우저 WebRTC `.jslib` 브리지), 매칭·SDP/ICE 시그널링 = Photon Realtime 후보. `com.unity.webrtc` 하나로 전 플랫폼을 지원한다고 단정하지 않는다. 대상 macOS 아키텍처(Apple Silicon/Intel)와 native↔브라우저 상호운용은 T-X1에서 확인. 새 패키지·SDK 설치는 하지 않았고, 도입 시 별도 승인 예외가 필요하다.
- **D-X2 확정: Photon은 무료 범위 우선.** 공식 참조(2026-10-30 메인 확인, 가격은 변경 가능한 조건부 참조): [pricing](https://doc.photonengine.com/photon/current/pricing) — Free 100 CCU는 **Fusion/Quantum 게임 전용**(개발·상용 가능, 고객당 1앱), 기본 20 CCU와 구분; [Free 100 CCU 공지](https://blog.photonengine.com/new-free-100-ccu-for-photon-fusion-and-quantum-games/); [fusion-choose](https://doc.photonengine.com/fusion/v2/fusion-choose). **Realtime 단독 매칭으로 바꾸면 100 CCU가 자동 적용된다고 단정하지 않는다** — 20 CCU 개발·비상용 무료 조건 해당 가능성과 실제 상품·플랜·상용 사용권은 미확인(`not_run`).
- 구분: 무료 범위 사용은 **사용자 확정**, 현재 앱에 실제 적용된 플랜·한도(대시보드)는 **미확인(`not_run`)**. 한도를 넘어도 자동 유료 전환하지 않으며 유료 전환은 사용자 결정이다. SDK만으로 클라이언트 전역 CCU·traffic 하드캡이 가능하다고 단정하지 않는다 — 후속으로 대시보드 사용량 확인·실측·보수 운영(방 수·세션 길이)을 **제안**한다(지금 외부 조회 금지).
- **D-X3 확정(사용자 2026-10-30 "무료 범위 릴레이 허용 — 연결 성공률 우선")**: 직접 P2P 우선, 직접 연결 실패 시 **무료 범위 relay(TURN 등) 폴백 허용**.
  - 미선정·미확인: 실제 relay 서비스, 무료 한도, 약관, 구현. 비용 없는 공개 TURN을 임의로 골라 쓰지 않으며 선정은 별도 결정이다. Photon 게임 relay(Fusion 등)로 자동 대체하지 않는다.
  - 보장 금지: relay 폴백이 모든 망에서 연결 성공을 보장하지 않으며, 무료 무제한이 아니다. 무료 범위 초과 시 자동 유료 전환하지 않는다(사용자 결정).
  - 제안(미확정): 무료 한도 소진·relay 실패 시 참가 실패 안내, relay 사용량 모니터링.

| D-X3 후보(과거 비교) | 내용 | 영향 |
|---|---|---|
| 직접 연결만 | STUN 수준 NAT 통과만 시도, 실패 시 참가 실패 안내 | 추가 비용 없음. 일부 NAT·회사망 조합에서 방 구성 불가 — **비선택** |
| **직접 + 무료 relay 폴백 — 선택** | 실패 시 relay(TURN 등) 경유 | 연결 성공률 상승. 무료로 쓸 수 있는 relay의 존재·한도·약관 미확인 |

## 4. 결정별 기존 파일 영향과 향후 변경 예외 목록 (exact future changes — 지금 변경하지 않음)

> 선택안 E의 영향(분석, 미확정):
> - **Fusion netcode 재사용 불가**: `NetworkBehaviour`·`[Networked]`·`[Rpc]`·`NetworkRigidbody3D`·`GetInput`은 Fusion 전송·시뮬레이션에 묶여 있어, 전송만 WebRTC로 바꿔 재사용할 수 없다. 호스트 입력 수집·상태 스냅샷 복제·시뮬레이션 틱을 직접 설계해야 하며 영향이 커진다(계획 §3~§5 Fusion 전용 상세는 재검토 보류 초안).
> - 로비(`FusionSessionAdapter`의 Host/Client·ReliableData·`IsServer` 방장 판정): Fusion 로비 유지 + 게임만 P2P, 또는 Photon Realtime 매칭으로 교체 — **미결정**. 선택에 따라 무료 CCU 조건(§3.1)과 E-X1 필요 여부가 달라진다.
> - Core·Presentation: Fusion·WebRTC 미참조 유지. P2P 전송·시그널링은 Adapters에 가두고 Core 규칙(`LevelRules`·`LobbyRoster`)은 순수 로직으로 재사용한다. 방장(Start 권한)과 P2P 호스트 권위를 같은 플레이어로 둘지는 설계 후보.
> - headless 서버 빌드는 없다. 아래 A/B 표는 과거 검토로 보존한다.

| 대상 | A. Dedicated | B. Shared |
|---|---|---|
| `NetworkProjectConfig.fusion` `AllowClientServerModesInWebGL` | `true`로 변경 필요(보호 경로 예외 E-X1, Host/Server 선택 시에만) | **불필요**(false 유지) |
| `FusionSessionAdapter` 시작 모드 | 방 생성자는 `Client`로 접속, 서버 프로세스만 `Server`. 방 생성 = 서버 세션 할당 흐름. 현 `RoomState.IsHost = runner.IsServer`(394행)는 **모든 플레이어에게 false**가 되므로 방장 선정과 준비·Start 권한을 네트워크 권위와 분리 필요 | **enum 교체만으로 불가**: 로비 명령·방장 판정이 `IsServer`·`SendReliableDataToServer`(104·115·153·394·459행)에 묶여 있어 분기 전부 재설계 |
| ReliableData 로비(`SendReliableDataToServer`/`ToPlayer`) | 서버 경유 그대로 유지 가능성 높음 — 2.0.12에서 Server 모드 동작 재확인 | **Shared에서 동일 API·의미가 성립하는지 미확인** → 2.0.12 소스·문서로 확인 전 재사용 단정 금지. 대안 후보: `[Networked]` 로비 객체(Master Client 권위) |
| 로비 권위(`LobbyRoster`, "방장") | Core 로직 유지, 실행 위치만 서버 | Master Client 또는 공유 객체 권위로 이동 — 방장 이탈 시 권위 이전 규칙 필요 |
| 인게임 계획 §3 (`GetInput`, 호스트 `StateAuthority`, `OnPlayerLeft`, 호스트 물리 단독 시뮬) | 거의 그대로(호스트→서버) | **그대로 가능하다고 단정 금지**: Shared에서는 입력이 각자 자기 객체에 직접 적용되고, 공유 객체는 소유권 이전, 이탈 처리도 권위 이전 문제로 바뀜 |
| headless 서버 빌드 | 새 빌드 타깃·실행 진입점(별도 Composition 루트 후보) — 서버 전용 코드 분리 필요 | 없음 |
| Core / Presentation | **변경 없음을 보장할 수 없음**: `RoomState.IsHost = runner.IsServer` 의존을 끊고 "방장 ID / Start 권한"과 "서버 물리 권위"를 분리하면 `RoomState`·`LobbySnapshot` 등 DTO, `ISessionPort`/`ILobbyPort`, `LobbyViewModel` 수정 가능 | 같음(방장 = Master Client 여부와 Start 권한 분리, 권위 이전 시 방장 재지정 표시). 공통: Core·Presentation은 Fusion 미참조, Hexagonal 계층 경계·asmdef 의존 방향 유지. 권위 메커니즘 자체는 Adapters에 가둔다 |

- 공통 금지: Root Singleton → Scoped 의존 역전 금지, Core에 Fusion(및 P2P 전송 SDK) 참조 금지, Presentation에 Fusion 참조 금지, 불필요한 추상화(모드 추상 인터페이스 선제 도입 등)·승인 없는 새 패키지 추가 금지(Karpathy Guidelines). 전송 교체는 Adapter 내부 변경으로 끝내는 것을 목표로 한다.
- **E-X1(조건부 미래 보호 예외, 지금 쓰지 않음)**: `Assets/ThirdParty/Photon/Fusion/Resources/NetworkProjectConfig.fusion`의 `AllowClientServerModesInWebGL`을 `true`로(WebGL에서 Fusion Host/Client 허용). **WebGL 빌드에서 Fusion Host/Client(현 로비 등)를 계속 쓰는 경우에만** 필요하며, Photon Realtime 매칭으로 옮기면 불필요할 수 있다. 계획 §6의 위빙·프리팹 참조 예외 E1~E3와 별개 항목이다. appversion·region·호환성 기준은 §5를 유지한다.
- **용어 구분**: 로비 UI의 "방장(방을 만든 사람, Start 버튼 보유)"은 네트워크 권위 호스트와 다른 개념이다. A안에서 방장은 Client이고 네트워크 권위는 서버, B안에서 방장은 Master Client와 같을 수도 다를 수도 있다.

## 5. 공통 고려 사항 (어느 안이든)

- 물리 권위 단일화: 상자·탑승·문·열쇠 상태는 한 권위(P2P 호스트)만 바꾼다(Core `LevelRules` 재검증 패턴 유지).
- 브라우저 탭 비활성: WebGL 플레이어의 탭이 백그라운드로 가면 해당 시뮬레이션이 멈추거나 느려짐 → **WebGL 호스트면 방 전체가 멈출 수 있다**(E안 핵심 위험). 이 위험을 요구 삭제나 "Standalone 호스트 필수"로 해결하지 않는다. 확정: 호스트 종료·이탈은 기존 전원 복귀 정책(계획 §3.5)을 따르며 Host Migration은 새로 추가하지 않는다. **제안(미확정)**: 일시 탭 비활성 감지·안내, resume 후 재동기화, 비활성 timeout 한도. `Application.runInBackground`만으로 브라우저 제한이 해결된다고 보장하지 않는다.
- NAT 통과 실패: 직접 P2P 실패 시 무료 범위 relay 폴백(D-X3 확정). relay도 실패하거나 한도 소진이면 처리 방식(안내 등)은 제안·미확정.
- 재접속·실패·방 수명: 호스트·세션이 플레이어 0명일 때 유지 시간, 레벨 중 재접속 허용 여부(현 계획은 Late join 불가).
- 호환성 거절: 플랫폼별 바이너리는 서로 다르므로 **target별 산출물 해시는 달라도 된다.** 판정은 공통 호환 ID(네트워크 protocol 버전 + content 버전 + 소스 revision, 현 `LobbyWireCodec` 버전 거절 패턴 확장)로 하고, 불일치 시 참가 거절. P2P 핸드셰이크에도 같은 ID를 적용.
- Region: 같은 방에 들어가려면 같은 Photon Region(고정 또는 방 코드에 포함 등)을 써야 한다 — 이는 **매칭 지역 선택 문제**이며 호환성 거절과 별개다(다른 Region이면 방이 "없음"으로 보임).
- WebGL 빌드 크기·로딩, 메모리, 입력(키보드 포커스) — P6 출시 빌드 항목에 추가.

## 6. P0-X 계획 (모드 선택이 아닌 Photon 매칭 + P2P 기술검증 — 실행은 사용자 요청 시에만)

| ID | 내용 | 산출 |
|---|---|---|
| D-X1 | **확정: 안 E(Photon 매칭 + 플레이어 호스트 권위 P2P, Standalone·WebGL 모두 호스트 가능)** | 사용자 결정 기록 완료(2026-10-30) |
| D-X2 | **확정: Photon 무료 범위 우선**(현재 앱 실제 플랜·한도, Realtime 단독 시 적용 플랜 확인은 `not_run`) | 사용자 결정 기록 완료 |
| D-X3 | **확정: 직접 P2P 우선 + 실패 시 무료 범위 relay 폴백 허용**(relay 서비스·한도·약관 미선정·미확인) | 사용자 결정 기록 완료(2026-10-30) |
| T-X1 | P2P 전송 호환성 조사: native WebRTC SDK 후보(Windows x64·macOS 대상 아키텍처), WebGL 브라우저 WebRTC `.jslib` 브리지, 브라우저↔native DataChannel 상호운용 | 문서 기록(설치 없음) |
| T-X2 | 매칭·시그널링 경로: Fusion 로비 유지 vs Photon Realtime(`LoadBalancingClient`) 매칭, SDP/ICE 교환 방식, 게임 중 Photon 연결 유지 여부, 무료 CCU 조건 영향 | 비교표 |
| T-X3 | 호스트 권위 복제 설계: 입력 수집·상태 스냅샷·틱·Core `LevelRules` 재검증(Fusion netcode 대체) | 설계 문서 |
| T-X4 | 최소 프로토타입(패키지 승인 후): WebGL 호스트 포함 3인 접속 + 상자 밀기 + 고양이가 햄스터 태우기 | 측정값·영상 |
| T-X5 | WebGL 호스트 탭 제약·무료 예산 실측: 탭 비활성 시 방 정지 범위, resume·timeout 후보, Photon CCU·traffic(및 relay 폴백 사용량, relay 서비스 후보·무료 한도·약관 비교) | 측정값·정책 제안 |
| E-X1 | (조건부) `AllowClientServerModesInWebGL=true` — WebGL에서 Fusion Host/Client를 계속 쓸 때만 | 승인 기록 |

### 6.1 수용 기준 (모두 `not_run`)

조합: **WebGL×3**, **WebGL×2 + Windows×1**, **WebGL×2 + macOS×1**, **WebGL×1 + Windows×1 + macOS×1**. WebGL×3은 호스트·클라이언트 모두 WebGL, 혼합 조합은 WebGL 호스트와 Standalone 호스트를 각각 포함한다(사전 검증은 미래 실행, 현재 `not_run`). 각 조합에서 확인:

| # | 항목 |
|---|---|
| X-AC1 | 같은 방 생성·참가(방 코드), 동물 유일 선택, 준비, 방장 Start |
| X-AC2 | 권위 물리 일관성: 3명 화면에서 상자 위치·탑승 상태 일치 |
| X-AC3 | 첫 퍼즐: 강아지 상자 밀기 → **고양이가 햄스터를 태우고** 점프 → 열쇠·문·출구 |
| X-AC4 | 리트라이, 클라이언트 이탈, 방장 이탈 처리 |
| X-AC5 | WebGL 탭 비활성 30초 후 복귀 시 방 상태(P0-X에서 고른 정책대로 유지/안내). **WebGL 호스트 탭 비활성 시 방 전체 정지 가능** — Host Migration 없음, 정책 선택 후 테스트 |
| X-AC6 | 공통 호환 ID(protocol·content·revision) 불일치 클라이언트 참가 거절. target별 바이너리 해시 차이는 거절 사유 아님. 다른 Region은 별도 항목(방 미발견) |
| X-AC7 | WebGL 새로고침·재접속·브라우저 닫기 이탈 시 처리(재참가 허용 여부·이탈 처리)는 P0-X 정책 선택 후 테스트 |
| X-AC8 | P2P 직접 연결 실패 시 무료 범위 relay 폴백 연결, relay 실패·한도 소진 시 처리(relay 선정 후 테스트) |

- X-AC5·X-AC7·X-AC8 정책은 미결정이며 현재 테스트 미실행(`not_run`).

- 성능 목표(제안값, **측정 대기**): 입력→화면 반영 지연 체감 허용, WebGL 프레임 30fps 이상, 초기 로딩 시간. 실제 수치는 T-X4 측정 후 확정.

```mermaid
flowchart TB
  REQ["X-01 혼합 플랫폼 · X-02 전원 WebGL 방 · X-04 실시간 P2P"] --> G{"D-X1 토폴로지 (사용자 확정)"}
  G == "확정" ==> E["E. Photon 매칭 + 별도 P2P<br/>호스트 1명 권위 · Standalone·WebGL 모두 호스트 가능<br/>전송 기술(WebRTC 등)은 후보"]
  G -. "과거 검토" .-> A["A. Dedicated Server"]
  G -. "과거 검토" .-> B["B. Shared Mode"]
  G -. "탈락 (X-02 불충족)" .-> C["C. Standalone Host 한정"]
  G -. "정정으로 비선택" .-> D["D. Fusion Host + Photon relay"]
  E --> X3["D-X3 확정: 직접 P2P 우선 → 실패 시 무료 범위 relay 폴백 (relay 서비스 미선정)"]
  X3 --> T["T-X1~T-X5 전송 호환·시그널링·복제 설계·탭 제약·무료 예산 (not_run)"]
  T --> P1["P1 첫 3인 수직 기능 (계획 §3~5 재검토 후, 전체 구현 승인 대기)"]
```

## 7. 남은 결정·위험

> 2026-10-31 갱신: 아래 "미결정" 중 P2P 전송 SDK·로비 매칭 경로·브라우저 호스트 정책·relay 후보는 [`semari-p2p-design.md`](semari-p2p-design.md)에 **추천안**이 생겼다(구분: 추천 ≠ 사용자 확정). 사용자 답변이 남은 항목은 [실행 계획 §2 게이트](../superpowers/plans/2026-10-31-semari-p2p-implementation.md) G-SDK·G-MAC·G-ACC·G-RELAY·G-REGION·G-LAUNCH로 옮겼다. 런타임 측정·계정 플랜 확인은 여전히 `not_run`.

- 확정: D-X1 안 E(Photon 매칭 + 플레이어 호스트 권위 P2P), D-X2 Photon 무료 범위 우선.
- 확정 추가: D-X3 직접 P2P 우선 + 무료 범위 relay 폴백.
- 미결정: relay 서비스·무료 한도·약관 선정, P2P 전송 기술·SDK, 로비 매칭 경로(Fusion 유지 vs Realtime), 브라우저 호스트 안정성 정책(탭 비활성 감지·resume·timeout), 무료 한도 측정과 보수 운영 기준, 현재 앱 실제 플랜 확인, 초대 링크(G-24) 도입 여부.
- 위험: `com.unity.webrtc` WebGL 미지원으로 플랫폼별 전송 구현 이원화, Fusion netcode 재사용 불가로 인게임 설계 범위 증가, WebGL 호스트 탭 비활성 시 방 전체 정지, NAT 실패, Realtime 단독 시 무료 100 CCU 미적용 가능, 2.0.12와 최신 문서 차이, WebGL 성능 미측정, 혼합 플랫폼 실접속 전부 `not_run`.
