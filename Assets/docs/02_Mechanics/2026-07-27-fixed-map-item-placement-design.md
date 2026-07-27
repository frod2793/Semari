# GameScene 고정 아이템 배치 설계

## 목표

사용자가 제공한 구역 이미지에 맞춰 `GameScene`에 연구소 아이템 43개를 고정 배치한다. 매 라운드 위치와 수량은 동일하며, 런타임 랜덤 스포너나 신규 배치 시스템은 추가하지 않는다.

## 배치 방식

`Assets/_Game/Prefabs/Items/Lab`의 기존 프리팹을 `Assets/_Game/Scenes/GameScene.unity`에 직접 배치한다. 아이템은 구역 안의 책상, 선반, 상자 위 또는 바닥에 자연스럽게 분산한다.

다음 영역은 비워 둔다.

- 출입구와 문 회전 범위
- 플레이어 주요 이동 통로
- 벽과 고정 구조물의 충돌 영역
- 금고 외부에서 금고 보상을 획득할 수 있는 위치

## 구역별 수량

| 구역 | 아이템 | 수량 |
|---|---|---:|
| 좌측 보라색 | `LabLaptopBlack` | 2 |
| 좌측 보라색 | `LabLaptopBlue` | 2 |
| 좌측 보라색 | `LabCrate` | 2 |
| 좌측 보라색 | `LabSuspiciousCrate` | 2 |
| 좌측 보라색 | `LabRobotHead` | 2 |
| 좌측 보라색 | `LabFryingPan` | 3 |
| 상단 붉은색 | `LabLaptopBlack` | 2 |
| 상단 붉은색 | `LabLaptopBlue` | 2 |
| 상단 붉은색 | `LabSuspiciousCrate` | 2 |
| 상단 붉은색 | `LabCrate` | 2 |
| 상단 붉은색 | `LabRadio` | 4 |
| 금고 내부 | `LabGraphicsCard` | 2 |
| 금고 내부 | `LabDDR5Ram` | 2 |
| 중앙 녹색 | `LabLaptopBlack` | 2 |
| 중앙 녹색 | `LabLaptopBlue` | 2 |
| 중앙 녹색 | `LabSuspiciousCrate` | 2 |
| 중앙 녹색 | `LabCrate` | 2 |
| 중앙 녹색 | `LabRadar` | 3 |
| 중앙 녹색 | `LabPistol` | 2 |
| 하단 소형 구역 | `LabRobotHead` | 1 |
| 합계 |  | 43 |

각 구역의 노트북 4개는 검정 2개와 파랑 2개로 구성한다.

## 구조와 데이터 흐름

기존 프리팹의 `NetworkObject`, `ItemPickup`, `LabItemData` 연결을 그대로 사용한다. 이번 변경은 배치만 담당하며 아이템 획득, 가방 저장, 환전, 금액 UI 갱신 로직은 수정하지 않는다.

씬 내 배치 객체는 구역을 식별할 수 있는 부모 아래 정리한다. 기존에 아이템 배치용 부모가 있으면 재사용하고, 없으면 `FixedItemPlacements` 부모와 구역별 자식 부모를 추가한다.

## 금고 내부 제약

그래픽카드 2개와 DDR5 RAM 2개는 금고 문이 닫힌 상태에서 외부 상호작용 범위에 닿지 않는 내부 위치에 둔다. 기존 금고 개방 상태와 보상 아이템 활성화 정책이 있으면 이를 보존하며, 배치 때문에 금고 로직을 변경하지 않는다.

## 변경 범위

구현 시 수정 가능한 파일은 원칙적으로 다음 하나다.

- `Assets/_Game/Scenes/GameScene.unity`

프리팹, 아이템 데이터, 획득·인벤토리·환전·UI 코드, 테스트, 서드파티 파일은 수정하지 않는다. 씬 직렬화상 필수 보조 파일이 발생하면 구현을 중단하고 메인 에이전트에게 범위 승인을 요청한다.

## 구현 환경

- 작업 루트: `.worktrees/fixed-map-item-placement`
- 브랜치: `codex/fixed-map-item-placement`
- Unity: `6000.3.19f1`
- 구현 주체: Antigravity의 Gemini 3.6 Flash
- 구현 전 해당 물리 루트 전용 Unity Editor를 실행한다.
- MCP의 정확한 `Name@hash`, 물리 `projectRoot` 일치, `ready_for_tools=true`를 확인한 뒤 씬을 수정한다.

## 검수 기준

- 전체 배치 수량이 정확히 43개다.
- 구역별 프리팹 종류와 수량이 표와 일치한다.
- 노트북은 각 주요 구역마다 검정 2개와 파랑 2개다.
- 금고 보상 4개는 금고 내부에 있다.
- 문, 통로, 벽, 고정 구조물과 명백히 겹치지 않는다.
- 기존 획득·인벤토리·환전·UI 코드는 변경되지 않는다.
- 관련 없는 기존 변경을 포함하지 않는다.

## 검증 경계

현재 승인 범위는 설계와 씬 배치 구현이다. 코드 테스트, EditMode, PlayMode, 멀티플레이, Player Build, 런타임·시각 검증은 요청되지 않았으므로 `not_run`으로 남긴다. 씬 변경 후 전용 Editor에서 직렬화와 Console 컴파일 오류 여부만 확인한다.
