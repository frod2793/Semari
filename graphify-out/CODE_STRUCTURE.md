# GW_Devpirot 코드베이스 구조 개요 (Code Structure Overview)

> **분석 기준일**: 2026-09-06  
> **분석 대상**: `Assets/_Game` 내 C# 소스 코드 전수 (253개 파일)  
> **추출 방식**: Graphify CLI 로컬 AST (Tree-sitter C#) 정적 분석 (외부 LLM 미사용, 비용 $0)

---

## 1. 아키텍처 개요 및 분석 통계

- **C# 파일 커버리지**: 253개 중 **253개 전수 포함 (100%)**
  - *참고: 감지된 261개 파일 중 Props 데이터용 `.json` 파일 8개는 AST 파싱 대상에서 정상 배제되어 source_file에 포함되지 않았습니다.*
- **그래프 노드(Nodes)**: **4,587개**
- **그래프 엣지(Links)**: **10,047개**
  - `EXTRACTED` (구문 기반 직접 추출): 9,411개 (93.7%)
  - `INFERRED` (네임스페이스/식별자 추론): 636개 (6.3%, 평균 신뢰도 0.82)
  - `AMBIGUOUS` (모호한 연결): 0개
- **커뮤니티(Communities)**: **222개** (외부 LLM 자동 라벨링을 차단하고 로컬 Louvain 알고리즘으로 분할)
- **그래프 연결성(Graph Health)**:
  - 거대 연결 컴포넌트(Largest WCC): 전체 노드의 **99.6% (4,569개 노드)**가 단일 상호작용 네트워크로 결합
  - 고립 노드: **1개** (`Scripts/AssemblyInfo.cs`, 어셈블리 레벨 메타데이터 파일 특성)
  - 순환 임포트(Import Cycles): **0건**
  - 자기 참조 루프(Self Loops): **2건** (AST 해석 결과: `RoundKeySelection`, `InGameSubViewBase` / 실제 재귀·결함 여부 미검증)

---

## 2. 주요 도메인 그룹 (커뮤니티 중심 클래스 매핑)

외부 LLM 자동 라벨링 대신, 그래프 내 연결 중심도(Degree)가 가장 높은 핵심 클래스를 기준으로 주요 커뮤니티를 체계화했습니다.

| 커뮤니티 ID | 노드 수 | 핵심 중심 클래스 / 심볼 | 주요 역할 및 도메인 기능 |
|---|---|---|---|
| **Community 0** | 84 | `PlayerInteractionController`, `NetworkInputData` | 플레이어 상호작용 레이캐스트 및 네트워크 입력 패킷 동기화 |
| **Community 1** | 61 | `PlayerInputHandler`, `LocalCameraController` | Unity New Input System 입력 처리 및 로컬 카메라 제어 |
| **Community 2** | 60 | `LabItemDestructible`, `LabItemRuntimePlayModeTests` | 연구소 파괴 가능 프롭(오브젝트) 수명주기 및 런타임 테스트 |
| **Community 3** | 59 | `GameManager` (God Node), 탈출/도어 RPC | 라운드 진행의 서버 권한 제어, 탈출구 문 마스크 및 상태 FSM |
| **Community 4** | 50 | `NetworkManager` (God Node), `NetworkRunner` | Photon Fusion 세션 생명주기 관리, 룸 연결/해제 단일 진입점 |
| **Community 5** | 48 | `ItemPickup`, `EmojiCardWorldVisuals` | 월드 스폰 아이템 획득(Pickup) 처리 및 이모지 카드 비주얼 동기화 |
| **Community 6** | 46 | `MultiplayerInteractionObservationDTO`, `Verifier` | 멀티플레이어 상호작용 관측 DTO 및 자동화 검증 로직 |
| **Community 7** | 46 | `MultiplayerInteractionTestCoordinator` | 호스트-클라이언트 멀티플레이어 통합 시나리오 테스트 코디네이터 |
| **Community 8** | 46 | `RoundObjectivePlayModeTests`, 금고/탈출 테스트 | 인게임 라운드 목표(금고 잠금해제, 탈출 영역 도달) PlayMode 테스트 |
| **Community 9** | 45 | `LobbyViewModel`, `RoomCreateOptionsDTO` | 로비 UI 비즈니스 로직(방 생성, 참가, 대기실 상태 관리) |
| **Community 10** | 44 | `RoundObjectiveLogicTests`, `RoundObjectiveState` | 라운드 규칙/타이머/트랩 패널티 순수 로직 및 EditMode 단위 테스트 |
| **Community 11** | 44 | `InGameHUDView`, 미니맵 프레임 핸들러 | 인게임 HUD UI 표현 및 회전형 미니맵 뷰어 바인딩 |
| **Community 12** | 42 | `GW_Devpirot.UI`, `Systems`, `Network` 네임스페이스 | 주요 시스템/네임스페이스 간 아키텍처 상위 참조 경계 |
| **Community 13** | 41 | `PlayerInventory` | 플레이어 가방(Bag) 수용량, 시작 로드아웃 지급 및 아이템 드롭 관리 |
| **Community 14** | 40 | `RoundResultView`, `RoundResultViewModel` | 라운드 종료 결과 패널 애니메이션 및 통계 DTO 프리젠테이션 |

---

## 3. 핵심 허브 노드 (God Nodes 분석)

코드베이스 전반에 걸쳐 가장 많은 의존성과 참조를 가지는 중심 노드입니다.

1. **`InventoryLogicPrecisionTest` (115 edges)**: 인벤토리의 스택, 슬롯, 아이템 처리 규칙을 검증하는 핵심 정밀 테스트
2. **`NetworkManager` (113 edges)**: Fusion 세션, 러너 FSM, 연결/차단을 총괄하는 네트워크 컨트롤 타워
3. **`PlayerInteractionController` (113 edges)**: 플레이어와 월드 상호작용(아이템 픽업, 도어/금고 조작)을 라우팅하는 핵심 컨트롤러
4. **`ItemPickup` (113 edges)**: 월드에 배치되거나 드롭된 모든 인터랙터블 아이템의 기본 수명주기
5. **`GameManager` (103 edges)**: 라운드 시작/종료, 탈출 타이머, 점수 정산의 서버 권한 관리자
6. **`PlayerInventory` (82 edges)**: 아이템 슬롯 및 가방 시스템의 데이터 소유자

---

## 4. 분석의 기술적 한계 및 주의사항

1. **정적 AST 구문 분석 vs 런타임 의미 분석의 차이**:
   - 본 분석은 C# 소스 코드의 Tree-sitter 구문 파싱(클래스 정의, 인터페이스 구현, 메서드 호출, 멤버 참조)에 기반합니다.
   - **Unity Inspector 직렬화 필드 바인딩**, **UnityEvent 리스너**, **Photon Fusion 동적 RPC 디스패치**, **VContainer 컨테이너 런타임 주입** 등은 코드 구문상 직접 호출로 드러나지 않으므로 정적 그래프에 나타나지 않거나 간접 추론(`INFERRED`)으로 처리됩니다.
   - 따라서 정적 엣지의 존재 유무를 런타임 실제 호출 흐름으로 과장하거나 단정할 수 없습니다.
2. **추론(INFERRED) 엣지**:
   - 전체 10,047개 연결 중 636개는 네임스페이스 및 심볼 명칭 매칭에 의한 추론(평균 신뢰도 0.82)이므로 아키텍처 검토 시 참고용으로 활용해야 합니다.
3. **방향성(무방향 그래프) 및 참조 대조**:
   - 현재 `graph.json`은 `directed: false`인 **무방향 그래프(Undirected Graph)**입니다. 노드 간 링크는 연결 관계만을 표현하므로, 호출자(Caller)와 피호출자(Callee) 간의 실제 참조 방향 및 제어 흐름은 원본 C# 코드와의 직접 대조 확인이 필요합니다.
4. **자기 참조 루프(Self-Loops)**:
   - `RoundKeySelection`, `InGameSubViewBase` 2건은 Tree-sitter AST 해석 결과상 기록된 자기 루프입니다. 이를 정상 구조로 단정하지 않으며, 실제 의도된 재귀 설계인지 단순 구문 매핑 산물인지 또는 잠재적 결함인지 여부는 별도로 검증되지 않았습니다.

---

## 5. 캐시 및 작업 격리 보고

- **격리 원칙 준수**: 모든 분석 데이터(`graph.json`, `graph.html`, `GRAPH_REPORT.md`, `CODE_STRUCTURE.md`, `manifest.json`, `cache/`)는 프로젝트 루트의 `graphify-out/` 내부에만 생성 및 유지되었습니다.
- **작업 트리 상태**: 이번 분석 작업으로 인해 추가된 추적 파일 변경은 일체 없으며, 기존 작업 트리의 dirty/untracked 파일 상태는 그대로 보존되었습니다. 초기 테스트 시 일시 생성되었던 하위 디렉터리(`Assets/_Game/.../graphify-out/`)는 즉시 전량 완전 삭제 및 정리되었습니다.
