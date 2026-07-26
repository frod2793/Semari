# 방·인게임·이모지 멀티플레이 테스트 설계

## 목표

실제 Standalone Development Build 두 개를 Host와 Client로 실행하여 다음
멀티플레이 핵심 경로를 검증한다.

1. Host 방 생성과 Client 방 접속
2. Ready 상태 동기화와 GameScene 전환
3. 양쪽 플레이어 캐릭터 스폰
4. Host 및 Client 이모지의 충돌·부착·pose 동기화
5. 양쪽 결과 기록과 Fusion 세션 정상 종료

## 접근 방식

현재 프로젝트의 `MultiplayerTestOrchestrator`와 `MultiplayerTestAgent`를 그대로
사용한다. 새 시나리오 분기나 UI 좌표 기반 자동화는 추가하지 않는다.

오케스트레이터는 현재 Editor 플랫폼용 Standalone Development Build를 새로
생성하고, 고유한 Fusion 세션 이름으로 Host와 Client 프로세스를 실행한다.
각 프로세스는 프로덕션 `NetworkManager` API와 실제 Fusion 복제 상태를
관측한다.

기존 스모크가 수행하는 인벤토리 관련 phase도 회귀 검증으로 유지한다. 최종
보고에서는 방 접속, 인게임 접속과 두 이모지 phase를 핵심 결과로 분리한다.

## 테스트 단계

### 사전 조건

- Unity C# 컴파일 오류가 없어야 한다.
- TitleScene과 GameScene이 Build Settings에 등록되고 활성화되어야 한다.
- Fusion 설정과 외부 네트워크 접속이 유효해야 한다.
- 이전 멀티플레이 테스트 프로세스와 세션이 남아 있지 않아야 한다.

### 자동화 계약 검사

빌드 전 다음 EditMode 계약을 확인한다.

- Host/Client 명령행 인자와 기대 인원 `2` 파싱
- 결과 및 관측 JSON `ProtocolVersion == 1`
- JSON 원자적 게시와 손상 파일 거부
- 위치 허용 오차 `0.10m`
- 회전 허용 오차 `2.0°`
- Host/Client 역할별 관측 매핑

### 실제 2인 스모크

1. Host가 고유 세션을 생성한다.
2. Client가 같은 세션에 참가한다.
3. 양쪽에서 `NetworkPlayerInfo`가 정확히 두 개임을 확인한다.
4. 각 프로세스가 로컬 Ready를 설정하고 Host가 전체 Ready를 확인한다.
5. Host가 `LoadGameScene()`을 호출한다.
6. 양쪽에서 GameScene의 실제 로드 상태를 확인한다.
7. 양쪽 Runner에서 플레이어 오브젝트가 정확히 두 개임을 확인한다.
8. 기존 인벤토리 관련 회귀 phase를 수행한다.
9. Host 이모지를 실제 물리 충돌로 부착하고 양쪽의 부착 상태와 pose를 비교한다.
10. Client 이모지도 같은 방식으로 양쪽에서 비교한다.
11. 기존 스테이지 종료 회귀 phase를 수행한다.
12. 양쪽 완료 마커를 확인한 후 결과를 저장하고 세션을 종료한다.

## 합격 기준

다음 조건을 모두 만족해야 통과로 판정한다.

- `host.json`, `client.json`이 현재 DTO로 정상 파싱된다.
- 양쪽 `ProtocolVersion == 1`, `IsSuccess == true`다.
- 양쪽 `PlayerCount == 2`, `SpawnedPlayerCount == 2`다.
- 양쪽 `SceneIndex`가 GameScene 빌드 인덱스다.
- 양쪽 `InteractionChecksPassed == 10` 및 `InteractionChecksTotal == 10`이다.
- Host와 Client 이모지 verdict 모두 부착 상태가 일치한다.
- 이모지 위치 오차가 `0.10m` 이하이고 회전 오차가 `2.0°` 이하다.
- 모든 phase의 command, Host/Client observation과 verdict JSON이 파싱된다.
- 실행 폴더에 `.tmp-*` 파일이 남지 않는다.
- Host와 Client 프로세스가 종료되고 Fusion 세션 정리가 완료된다.
- `host.log`와 `client.log`에 처리되지 않은 예외가 없다.

## 증거 보존

실행별 `Temp/MultiplayerTests/Runs/<run-id>/` 폴더에서 다음을 보존한다.

- `host.json`, `client.json`
- `host.log`, `client.log`
- `host.ready`, `client.ready`
- `interaction-00`부터 `interaction-09`까지의 command, observation, verdict JSON
- 빌드 결과와 실행 ID

최종 보고에는 빌드 결과, 실행 폴더, Host/Client 핵심 필드, 이모지 phase별
오차와 실패 시 최초 실패 단계를 기록한다.

## 검증 경계

현재 자동화는 프로덕션 네트워크 API와 복제 상태를 검증하지만 실제 로비 UI
버튼 클릭, 화면 배치, 버튼 호버와 시각적 표시를 검증하지 않는다. 해당 항목은
필요하면 별도의 수동 UI 체크로 수행하며 멀티프로세스 스모크 통과와 구분한다.

3명 이상 접속, 이동·점프, 강제 이탈·재접속, 네트워크 지연·패킷 손실은 이번
범위에 포함하지 않는다.
