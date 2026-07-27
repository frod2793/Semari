# Confluence 정합성 통합 설계

## 목표

네 개의 독립 브랜치를 정해진 순서로 병합하고 `GameScene`을 한 번만 수정해 라운드·전등·오디오 직렬화 연결을 완성한다.

## 통합 순서

1. Confluence 문서 baseline
2. `codex/object-lab-contract-alignment`
3. `codex/player-interaction-spec-alignment`
4. `codex/ingame-audio-spec-alignment`
5. `codex/round-rules-economy-alignment`
6. `codex/confluence-spec-integration`

## 경계

- 통합 전용 브랜치: `codex/confluence-spec-integration`
- 네 기능 브랜치에서는 `Assets/_Game/Scenes/GameScene.unity`를 수정하지 않는다.
- 통합 브랜치에서만 GameScene을 한 번 저장한다.
- GameScene 변경은 테스트 모드 false, 연구소 전등 배치, 라운드/오디오 직렬화 참조에 한정한다.
- 이모지 22종 추가는 모든 단계에서 제외한다.

## 충돌 처리

공통 충돌 예상 파일은 `GameManager.cs`, `PlayerInteractionController.cs`, `PlayerInventory.cs`, `ProjectLifetimeScope.cs` 및 UI ViewModel이다. 충돌 해결은 한 브랜치 내용을 폐기하는 방식이 아니라 각 설계의 소유 책임을 유지한다. 오브젝트 데이터 계약 → 입력 상태 → 오디오 이벤트 → 라운드/재화 흐름 순으로 심볼을 재대조한다.

## 씬 배치

전용 Unity Editor/MCP 인스턴스에서 물리 `projectRoot`, `Name@hash`, `ready_for_tools=true`를 확인한 뒤 작업한다. 기존 `GameManager` 테스트 모드를 false로 설정하고 `LabDeskLight` 프리팹을 카탈로그 의도에 맞는 연구소 책상에 배치한다. 라운드 데이터/catalog/AudioSource 참조를 연결한다. 직접 YAML 편집은 하지 않는다.

## 검증과 완료 기준

- 네 기능 브랜치가 지정 순서로 병합되고 미해결 충돌이 없다.
- 기능 브랜치별 GameScene diff가 0이며 통합 커밋에만 GameScene diff가 존재한다.
- Unity 컴파일 오류가 없다.
- 승인된 EditMode/PlayMode 계약 테스트가 통과한다.
- 실제 4인 런타임, 음향 청취, 시각 배치와 Player Build는 사용자가 별도 요청하지 않으면 `not_run`으로 보고한다.
