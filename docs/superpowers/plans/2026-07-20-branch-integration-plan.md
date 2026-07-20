# 기능 브랜치 병합 계획

> 기준 시점: 2026-07-20, 로컬 `main` 및 `origin/main` = `6e3d9e1`

## 1. 현재 판정

| 브랜치 | `main` 대비 | 처리 |
| --- | ---: | --- |
| `fix/emoji-hotbar-throw` | 미병합 8커밋 | 1순위 PR 및 병합 |
| `feature/item-auto-registration` | 미병합 2커밋, `main` 변경 73커밋 미반영 | 2순위 최신화 후 PR 및 병합 |
| `Player_MoveMent` | 고유 커밋 0 | 이미 `main` 포함, 추가 병합 없음 |
| `SoundManager` | 고유 커밋 0 | 이미 `main` 포함, 추가 병합 없음 |
| `ui` / `origin/ui` | 고유 커밋 0 | 이미 `main` 포함, 추가 병합 없음 |
| `origin/Imozi` | 고유 커밋 0 | 이미 `main` 포함, 추가 병합 없음 |
| `origin/StageRule` | 고유 커밋 0 | 이미 `main` 포함, 추가 병합 없음 |
| `origin/feature/external-multiplayer-interaction-sync-tests` | 고유 커밋 0 | 이미 `main` 포함, 추가 병합 없음 |

## 2. 권장 병합 순서

### 1단계: 이모지 핫바·투척 수정

1. 깨끗한 통합 워크트리에서 `main`을 최신 원격 상태로 확인한다.
2. `fix/emoji-hotbar-throw`를 대상으로 EditMode, 관련 PlayMode, Unity 컴파일, 하네스 검사를 다시 실행한다.
3. PR을 생성하고 `main`에 먼저 병합한다.
4. 병합 후 GameScene에서 다음 항목을 수동 확인한다.
   - 핫바 인덱스 변경 시 손 모델 교체
   - 이모지 카드가 가방에 들어가지 않음
   - 이모지 투척 및 데칼 1개 부착
   - 데칼 위 검은 그림자나 공중 복제 오브젝트 없음

### 2단계: 아이템 자동 등록·장착 검증

1. `feature/item-auto-registration`을 1단계 병합 완료 `main` 기준으로 최신화한다.
2. 예상 충돌 2개를 기능 보존 방식으로 해결한다.
   - `Assets/_Game/Data/Items/ItemDatabase.asset`: 이모지/기존 아이템 항목과 Cube 자동 등록 항목을 모두 유지하고 ID·경로 정렬을 재적용한다.
   - `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`: 이모지 복구 계약과 아이템 썸네일·손 장착 계약을 모두 유지한다.
3. 자동 동기화 메뉴를 한 번 실행해 DB 직렬화 결과를 확정한다.
4. EditMode 전체, FeatureAssetContract PlayMode, Unity 컴파일, 하네스 검사를 실행한다.
5. GameScene에서 집을 수 있는 모든 `ItemPickup`의 썸네일과 핫바 선택 시 손 모델 교체를 수동 확인한다.
6. 별도 PR로 `main`에 병합한다.

## 3. 충돌 및 작업 안전 기준

- `git merge-tree` 기준으로 `main` → `fix/emoji-hotbar-throw`는 자동 병합 가능하다.
- `feature/item-auto-registration`은 현재 `main` 또는 이모지 수정 브랜치에 병합할 때 위 2개 파일에서 내용 충돌이 발생한다.
- 현재 기본 작업 트리에는 사용자 미커밋 변경이 있으므로 실제 병합과 충돌 해결은 새 통합 워크트리에서 수행한다.
- 기존 미커밋 GameScene, 이모지 프리팹, 데칼 머티리얼 등의 변경은 자동 스태시·리셋·커밋하지 않는다.

## 4. 단계별 완료 조건

- PR 대상 커밋과 변경 파일 목록을 검토했다.
- `git diff --check`가 통과했다.
- 관련 EditMode/PlayMode 테스트와 Unity 컴파일이 통과했다.
- `.agents/scripts/lint/check-harness.sh`가 종료 코드 0을 반환했다.
- GameScene 수동 검수 결과를 PR에 기록했다.
- 병합 후 원격 브랜치 및 연결된 워크트리는 사용자 승인 범위에서만 정리한다.
