# 코드 로직 리뷰 개선 설계

## 목표

현재 기능 동작과 UI 배치를 유지하면서 멀티플레이 자동화의 결과 파일 게시 안정성과 시나리오 검증 신뢰성을 높인다. 가방 용량 정책, 즉시 현금 지급, held-only 저장 규칙은 변경하지 않는다.

## 범위

### 포함

- 멀티플레이 관찰 JSON을 독자가 완성된 이전 버전 또는 완성된 새 버전으로만 관찰할 수 있도록 게시한다.
- 외부 Host/Client 상호작용 시나리오의 단계, 실행 주체, 입력 행동을 명시적인 데이터로 정의한다.
- 테스트가 소스 문자열이 아니라 시나리오 정의와 파일 게시 결과를 검증하도록 개선한다.
- 에디터 핫바 미리보기의 지속적인 전체 객체 탐색 비용을 이벤트 중심으로 줄인다.
- 선택/비선택 슬롯 sprite 크기 차이로 인한 레이아웃 변동을 방지한다.

### 제외

- `GameScene.unity`의 핫바 위치를 포함한 UI 배치 변경
- TMP 폰트, PNG, Photon 및 DecalCollider meta 등 에셋 정리
- 가방 용량, 가격, 이동속도, HUD 경고 임계값 등 게임 규칙 변경
- `MultiplayerInteractionTestCoordinator` 전체 구조의 전면 리팩터링

## 결과 파일 게시

관찰 DTO는 대상 파일과 같은 디렉터리에 고유한 임시 파일을 생성하고 JSON을 완전히 기록한 뒤 게시한다.

- 대상 파일이 없으면 `File.Move(tempPath, destinationPath)`를 사용한다.
- 대상 파일이 있으면 `File.Replace(tempPath, destinationPath, null)`을 우선 사용한다.
- 플랫폼에서 `File.Replace`를 지원하지 않는 경우에만 동일 디렉터리 backup 기반 대체 경로를 사용한다. 대체 경로도 기존 완성본을 복구할 수 있어야 한다.
- 직렬화, 쓰기, 교체 중 실패하면 기존 대상 파일을 보존하고 임시 파일을 정리한 뒤 원래 예외를 전달한다.
- 성공 후 임시 파일과 backup 파일이 남지 않아야 한다.

파일 게시 코드는 DTO에서 분리된 내부 helper가 담당한다. DTO는 직렬화할 값과 목적 경로만 전달한다.

## 시나리오 정의

외부 멀티플레이 시나리오의 실행 계약을 불변 데이터로 표현한다.

각 phase는 다음 정보를 가진다.

- 고유하고 사람이 읽을 수 있는 단계 이름
- 실행 주체: Host 또는 Client
- 입력 행동: 이동, 상호작용, 가방 저장, 투척 등 기존 자동화 입력 계약의 값
- 검증 대상 상태의 종류

production coordinator는 중앙 phase 목록의 순서대로만 실행한다. 테스트는 다음을 직접 검증한다.

- phase 수가 설계된 수와 정확히 일치한다.
- 단계 이름이 중복되지 않는다.
- Host/Client 실행 주체와 입력 행동의 순서가 기대 계약과 일치한다.
- coordinator가 별도의 문자열 복사본이 아니라 중앙 phase 정의를 소비한다.

phase는 실행 로직이나 Unity 객체 참조를 소유하지 않는다. 이를 통해 EditMode에서 순수하게 검증할 수 있게 한다.

## 에디터 핫바 로직

`InventoryUI`의 미리보기 생성과 정리는 `OnEnable`, `OnValidate`, script reload, play mode 전환, hierarchy 변경과 같은 명시적 이벤트에 반응한다. 매초 `Resources.FindObjectsOfTypeAll<InventoryUI>()`를 호출하는 상시 polling은 제거한다.

미리보기 객체의 `DontSaveInEditor | DontSaveInBuild` 정책과 Play Mode 진입 전 정리는 유지한다. 열린 scene 또는 prefab stage에 속한 활성 `InventoryUI`만 갱신한다.

슬롯의 선택 상태 변경은 슬롯 `RectTransform`의 크기를 변경하지 않는다. native sprite 크기는 초기 구성 시 한 번 적용하거나, 기본/선택 sprite가 같은 크기임을 검증한 뒤 고정 슬롯 크기를 유지한다.

## 오류 처리

- 결과 게시 실패는 성공으로 숨기지 않고 호출자에게 예외로 전달한다.
- 게시 실패 후 기존 결과 파일의 내용은 바뀌지 않아야 한다.
- 잘못된 phase 정의는 테스트에서 병합 전에 실패해야 하며 런타임 자동 수정은 하지 않는다.
- 에디터 미리보기 참조가 누락된 경우 기존처럼 조용히 미리보기를 생략하고 scene을 수정하지 않는다.

## 테스트 전략

### EditMode

- 대상 파일이 없을 때 완전한 JSON이 생성된다.
- 대상 파일이 있을 때 새 JSON으로 교체되고 임시/backup 파일이 남지 않는다.
- 게시 실패를 주입했을 때 기존 파일이 보존된다.
- 모든 phase의 수, 이름 유일성, 순서, actor, input action을 검증한다.
- editor preview 갱신 경로에 1초 polling callback이 존재하지 않음을 검증한다.
- 선택 상태 전환 전후 슬롯 `RectTransform.sizeDelta`가 동일함을 검증한다.

### 기존 통합 검증

- 가방 저장의 용량·지갑·기록 원자성 테스트를 유지한다.
- 권위 없는 저장 거부와 중복 지급 방지 테스트를 유지한다.
- Host/Client 외부 실행에서 실제 입력, held 상태, 가방 동기화, 이동속도, HUD 경고 관찰을 유지한다.

## 완료 조건

- 솔루션 빌드에 오류가 없다.
- 관련 EditMode 및 PlayMode 테스트가 통과한다.
- 외부 Host/Client 자동화가 성공 결과를 생성한다.
- 실패한 결과 게시에서 기존 JSON이 보존된다.
- `GameScene.unity`와 제외 대상 에셋에는 새 변경이 발생하지 않는다.
