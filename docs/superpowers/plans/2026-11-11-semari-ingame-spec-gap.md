# Semari 인게임 사양서 v0.1 — 구현 차이 분석과 단계별 구현 계획

- 작성일: 2026-11-11 · 작성: 계획자(읽기 전용) · 기준 HEAD: `5b27a3f8`
- 사양 원본: `Semari-인게임-사양서.pdf` (8쪽, "전시용 첫 플레이테스트 수치 · v0.1"). 저장소 밖(`~/Downloads`)에 있으며 `docs/references/semari/`에는 아직 없다.
- **상태: 구현용 계획 문서.** 사용자가 최신 사양 적용을 지시했다(2026-11-11, team-lead 전달). 이전 2026-10-30 사양 문서는 파기됐고 PDF v0.1만 권위다. 이 문서 작성 중 코드·에셋·씬·설정은 수정하지 않았다.
- 프로필: `.agents/config/project-profile.conf`는 `confirmation_status=pending`, `architecture=layered_clean`. 기술 Profiles는 참고만 한다.
- 검증: Unity 컴파일, EditMode/PlayMode 테스트, 하네스 린트, 플레이 확인 모두 **`not_run`**. 아래 "현재 값"은 파일을 읽어 확인한 정적 사실이고, "약 N m"로 적은 값은 손계산이다.

## 0. 요약

| 판정 | 건수 |
|---|---|
| 일치 | 10 |
| 차이 | 23 |
| 없음 | 19 |
| 합계 | 52 |

- 이동 수치·점프·중력·충돌체는 전부 사양과 다르다. 가속/감속, 공중 제어, 턱 오르기, 점프 버퍼·코요테 타임은 코드가 없다.
- 무게 발판, 유리 바닥, 트램폴린, 시소, 선풍기, 야간 시야는 `Assets/_Game`에 코드가 없다.
- 탑승은 "고양이만, E 근접 탑승"으로 구현되어 있어 사양("강아지·고양이, 점프 착지 자동 탑승")과 규칙이 다르다.
- **수치만 바꾸면 Level01을 깰 수 없게 된다.** 현재 상자 상단은 +1.30 m인데 사양의 햄스터 태운 고양이 점프는 1.15 m다. 수치 변경과 Level01 블록아웃 변경은 같은 단계에서 해야 한다.

## 1. 사양 항목별 대조표

경로는 작업 루트 기준이다. `Level/`은 `Assets/_Game/Scripts/Adapters/Level/`, `Domain/`은 `Assets/_Game/Scripts/Core/Domain/`, `Builder`는 `AgentScripts/BuildSemariLevel01Scene.cs`를 뜻한다. 값 순서는 강아지 / 고양이 / 햄스터다.

### 1.1 캐릭터 크기와 충돌체 (PDF 2쪽)

| # | 사양 항목 | 사양 값 | 현재 값 (파일:줄) | 판정 |
|---|---|---|---|---|
| 1 | 캡슐 지름 (m) | 0.80 / 0.49 / 0.23 | 0.70 / 0.44 / 0.24 (반지름 0.35 / 0.22 / 0.12 — `Assets/_Game/Data/Animals/*Profile.asset:19`) | 차이 |
| 2 | 캡슐 높이 (m) | 1.05 / 0.735 / 0.315 | 0.8 / 0.6 / 0.3 (`*Profile.asset:20`) | 차이 |
| 3 | 모델 W·H·D (m) | 0.82·1.10·1.05 / 0.50·0.77·0.67 / 0.25·0.33·0.28 | 빌더는 캡슐 프리미티브를 충돌체 크기로 스케일한다(`Builder:344-345`). 실제 프리팹의 모델 치수는 확인하지 않았다 | 차이 |
| 4 | 퍼즐 질량 (MU) | 6.0 / 3.0 / 0.8 | MU 값 없음. 정수 등급 `WeightTier` 3 / 2 / 1(`Domain/AnimalCatalog.cs:11-13`)과 Rigidbody 질량 3 / 1.5 / 0.5(`*Profile.asset:18`)만 있다 | 차이 |
| 5 | 햄스터 전용 통로 | 폭 0.40 × 높이 0.50 | 폭 0.50 × 높이 0.42 (`Builder:368-371`: 좌우 벽 간격 0.5, 선반 상단 2.65 ~ 지붕 하단 3.07) | 차이 |

### 1.2 지상 이동과 조작 (PDF 3쪽)

| # | 사양 항목 | 사양 값 | 현재 값 (파일:줄) | 판정 |
|---|---|---|---|---|
| 6 | 최대 지상 속도 (m/s) | 3.60 / 4.40 / 5.40 | 3.5 / 3.5 / 3.0 (`*Profile.asset:16`) | 차이 |
| 7 | 지상 가속 / 감속 (m/s²) | 15/20, 19/24, 25/30 | 가감속 없음. 매 스텝 속도를 즉시 대입한다(`Level/AnimalMotor.cs:64-66`) | 없음 |
| 8 | 공중 방향 가속 (m/s²) | 6 / 8 / 10 | 없음. 공중에서도 지상과 같은 즉시 대입(`AnimalMotor.cs:64-66`) | 없음 |
| 9 | 자동으로 오르는 턱 (m) | 0.20 / 0.23 / 0.12 | 없음 (턱 처리 코드 없음) | 없음 |
| 10 | 최대 보행 경사 | 40° 공통 | 이동 제한 없음. 접지 판정만 법선 y ≥ 0.5, 즉 60°까지 인정(`AnimalMotor.cs:80`) | 차이 |
| 11 | 입력 방향은 카메라 기준 | — | 카메라 yaw로 입력을 회전(`AnimalMotor.cs:63`) | 일치 |
| 12 | 대각선 정규화 | 최대 속도 유지 | `ClampMagnitude(…, 1)` (`AnimalMotor.cs:62`, `Adapters/Input/SemariInputCollector.cs:132`) | 일치 |
| 13 | WASD 이동, Space 점프, 마우스 시야 | — | 같은 바인딩(`SemariInputCollector.cs:100-102`) | 일치 |
| 14 | E 상호작용·내리기 | — | E 상호작용 + 하차(`SemariInputCollector.cs:103`, `Level/InteractionResolver.cs:43`). Q 하차도 추가로 있음(`:104`) | 일치 |
| 15 | V로 1인칭/3인칭 전환 | — | 키 바인딩 없음. HUD 버튼만 있다(`Presentation/Level/LevelHudView.cs:327-329`) | 차이 |

### 1.3 점프 (PDF 4쪽)

| # | 사양 항목 | 사양 값 | 현재 값 (파일:줄) | 판정 |
|---|---|---|---|---|
| 16 | 공통 중력 | 18.0 m/s² | 9.81 (`ProjectSettings/DynamicsManager.asset:7`) | 차이 |
| 17 | 기본 최고점 (m) | 0.52 / 1.35 / 0.65 | 약 0.46 / 1.60 / 0.29 (임펄스 ÷ 질량 = 3.0 / 5.6 / 2.4 m/s, g 9.81 기준 손계산) | 차이 |
| 18 | 초기 수직 속도 (m/s) | 4.33 / 6.97 / 4.84, v = √(2gh) | 3.0 / 5.6 / 2.4. 높이가 아니라 임펄스로 지정(`AnimalMotor.cs:68`, `*Profile.asset:17`) | 차이 |
| 19 | 같은 높이 착지까지 (s) | 0.48 / 0.77 / 0.54 | 약 0.61 / 1.14 / 0.49 (손계산) | 차이 |
| 20 | 햄스터 태운 고양이 최고점 | 1.15 m (6.43 m/s) | 탑승 여부가 점프에 영향을 주지 않는다 | 없음 |
| 21 | 햄스터 태운 고양이 속도 상한 | 3.10 m/s | 없음 | 없음 |
| 22 | 점프 입력 버퍼 | 0.12초 | 없음. 눌린 스텝에 접지 상태일 때만 점프(`AnimalMotor.cs:68`) | 없음 |
| 23 | 발판 이탈 후 점프 유예 | 0.10초 | 없음 | 없음 |
| 24 | 01번 상자 상단 | +0.85 m | +1.30 m (`Builder:374`, 크기 1.4 × 1.3 × 1.4) | 차이 |
| 25 | 01번 통로 바닥 | +1.65 m (상자에서 +0.80) | +2.65 m (상자에서 +1.35) (`Builder:368`) | 차이 |

### 1.4 무게·밀기·유리 (PDF 5쪽)

| # | 사양 항목 | 사양 값 | 현재 값 (파일:줄) | 판정 |
|---|---|---|---|---|
| 26 | 상자 질량 (MU) | 대 8.0 / 중 3.5 / 소 1.3 | `BoxSize` 열거형만 있다(`Domain/BoxSize.cs`). 질량 값 없음, Rigidbody 질량은 기본값(`Builder:375`) | 차이 |
| 27 | 누가 어떤 상자를 미는가 | 대형 강아지 / 중형 강아지·고양이 / 소형 전원 (밀기 상한 8.0 / 4.0 / 1.5 MU) | 판정 결과는 같다. 다만 MU 비교가 아니라 등급 비교(`Domain/LevelRules.cs:30-48`) | 일치 |
| 28 | 밀기 상한을 합산하지 않음 | — | 동물마다 개별 판정, 합산 코드 없음(`Level/PushableBox.cs:22`) | 일치 |
| 29 | 일반 무게 발판 | 2.5 MU 이상, 누른 동안 작동 | 없음 | 없음 |
| 30 | 무거운 발판 | 5.5 MU 이상 | 없음 | 없음 |
| 31 | 유리 바닥 파손 | 5.5 MU 이상이 0.15초 유지 | 없음 | 없음 |
| 32 | 하중 합산 규칙 | 안정적으로 지지된 접촉만 합산 | 없음 | 없음 |
| 33 | 유리 파손 시 팀 리트라이로 복원 | — | 리트라이 자체는 있다(`LevelNetSync.cs:129-136`, 새 씬 스코프 재로드). 유리가 없어 연결되지 않음 | 차이 |

### 1.5 트램폴린·시소·선풍기 (PDF 6쪽)

| # | 사양 항목 | 사양 값 | 현재 값 | 판정 |
|---|---|---|---|---|
| 34 | 트램폴린 3인 판정 | 첫 착지 후 최대 0.30초 보류. 3인 반동 2.45 / 3.10 / 2.35 m, 일반 반동 1.25 / 1.65 / 1.30 m | 없음. `Domain/StageCatalog.cs:43`에 "트램폴린 놀이" 제목만 있고 `IsPlayable=false` | 없음 |
| 35 | 시소 발사 | 고정핀 해제 + 햄스터 지정 위치 + 반대쪽 5.5 MU 이상. 최고점 +2.30 m | 없음 | 없음 |
| 36 | 선풍기 | 노출 햄스터에 역방향 6.20 m/s, 차폐 시 0.80 m/s 이하 | 없음 | 없음 |
| 37 | 장치 결과는 방에서 한 번 판정 | 세 클라이언트 동일 | 호스트 단독 시뮬 구조는 있다(`LevelNetSync.cs:241-269`). 장치 상태를 실을 레코드 필드는 없다(`Adapters/P2P/Wire/LevelStateRecord.cs:22-30`) | 차이 |

### 1.6 캐릭터 상호작용 (PDF 7쪽 왼쪽)

| # | 사양 항목 | 사양 값 | 현재 값 (파일:줄) | 판정 |
|---|---|---|---|---|
| 38 | 햄스터가 탈 수 있는 대상 | 강아지·고양이 | 고양이만. `LevelRules.cs:93`, `AnimalCatalog.cs:42`(강아지 `canCarryRider: false`), `Level/RiderMount.cs:16`, `Builder:349` | 차이 |
| 39 | 탑승 방법 | 점프 후 내려오며 등 쪽 탑승 영역에 닿으면 자동 탑승 | E를 누르면 1.5 m 안에서 탑승(`RiderMount.cs:22-31`, `InteractionResolver.cs:13,45`) | 차이 |
| 40 | 탑승 영역 높이 | 같은 바닥에서 0.65 m 점프로 닿는 높이 | 탑승 영역 없음. 탑승 후 고정 위치 `mountOffset`만 있다(고양이 y 0.55, `CatProfile.asset:21`) | 없음 |
| 41 | E로 안전한 위치에 내리기 | — | 4방향 후보에서 지면·빈 공간 확인 후 하차(`RiderMount.cs:43-82`) | 일치 |
| 42 | 열쇠를 세 동물이 E로 집기 | — | `Level/KeyItem.cs:24-29`, `LevelRules.cs:106-118` | 일치 |
| 43 | 열쇠를 E로 놓기 | — | 놓기 코드 없음. 문에서 소모만 된다(`KeyItem.cs:32-37`) | 없음 |
| 44 | 햄스터 볼 수납 | 최대 폭 0.22 m 물체 1개 | 햄스터가 열쇠를 들면 볼 프록시를 켜는 표시만 있다(`AnimalMotor.cs:108-111`). 폭·수납 규칙 없음 | 차이 |
| 45 | 고양이 야간 시야 | 06번 관찰대에서 12 m 내 표식 윤곽 | 없음 | 없음 |
| 46 | 고양이가 세운 안내판 | 다른 두 동물이 도형 확인 | 없음 | 없음 |

### 1.7 카메라와 화면 (PDF 7쪽 오른쪽), 동기화 (PDF 8쪽)

| # | 사양 항목 | 사양 값 | 현재 값 (파일:줄) | 판정 |
|---|---|---|---|---|
| 47 | 1인칭 눈높이 (m) | 0.84 / 0.59 / 0.25 | 0.8 공통(`Level/LocalFollowCamera.cs:13`, `Assets/_Game/Scenes/Level01.unity:6308`) | 차이 |
| 48 | 3인칭 기준 거리 (m) | 3.20 / 2.80 / 1.90 | 오프셋 (0, 3, −5), 거리 약 5.83 공통(`LocalFollowCamera.cs:11`, `Level01.unity:6307`) | 차이 |
| 49 | 수직 FOV | 1인칭 60°, 3인칭 55° | 60° 고정(`Level01.unity:6342`). 시점별 전환 코드 없음 | 차이 |
| 50 | 벽 근처에서 3인칭 거리 축소 | — | 없음 | 없음 |
| 51 | 1인칭 캐릭터 표시, 스테이지 정보, 이모지 카드 | 1인칭은 좌측 하단 | 1인칭 초상 토글(`LevelHudView.cs:339-344`), 이모지 4종(`:331-337`) 있음. 화면 위치는 확인하지 않았다 | 일치 |
| 52 | 열쇠·문·리트라이·출구 인원 동기화, 클리어 1회 | 세 화면 일치 | `LevelStateRecord.cs:22-30`, `LevelRules.IsCleared`(`LevelRules.cs:149-165`), 단계 전환 후 재판정 차단(`LevelNetSync.cs:250`) | 일치 |

## 2. 파기된 이전 사양에서 온 코드 동작 — PDF 기준 교체 대상

2026-10-30자 사양 문서(`2026-10-30-semari-game-design.md`, `2026-10-30-semari-character-abilities-devices.md`)와 그 결정표(D-xx)는 **파기됐다. 권위는 PDF 인게임 사양서 v0.1 하나다.** 아래는 파기된 사양에 따라 구현되어 코드·에셋에 남아 있는 동작이다.

| # | 코드에 남은 동작 (파일:줄) | 출처(파기) | PDF 기준 교체 내용 | 단계 |
|---|---|---|---|---|
| R-1 | 속도 3.5 / 3.5 / 3.0 — 햄스터가 가장 느리다 (`*Profile.asset:16`, `Builder:325`) | D-07, D-21 | 3.60 / 4.40 / 5.40 | 1 |
| R-2 | 임펄스 점프와 질량비 3 : 1.5 : 0.5 (`AnimalMotor.cs:68`, `*Profile.asset:17-18`) | D-07 | 최고점 높이 기반 이륙 속도, 중력 18.0 | 1 |
| R-3 | 충돌체 r0.35 h0.8 / r0.22 h0.6 / r0.12 h0.3 (`*Profile.asset:19-20`) | D-07 | 지름 0.80 / 0.49 / 0.23, 높이 1.05 / 0.735 / 0.315 | 1 |
| R-4 | 통로를 높이로 차단 — 폭 0.50 × 높이 0.42 (`Builder:368-372`) | D-09 | 폭 0.40 × 높이 0.50, 폭으로 차단 | 1 |
| R-5 | Level01 상자 상단 +1.30, 선반 +2.65 (`Builder:368,374`) | G-12~G-15 | 상자 +0.85, 통로 바닥 +1.65 | 1 |
| R-6 | 고양이만 햄스터를 태운다 (`LevelRules.cs:93`, `AnimalCatalog.cs:42`, `RiderMount.cs:16`, `LevelNetSync.cs:171`, `Builder:349`) | G-14, D-01 | 강아지·고양이 | 2 |
| R-7 | E를 누르면 1.5 m 안에서 탑승 (`InteractionResolver.cs:45,55`, `RiderMount.cs:22-31`) | D-01 | 점프 착지 자동 탑승. E 탑승 분기 삭제 | 2 |
| R-8 | Q 하차 키 (`SemariInputCollector.cs:69,104,131`, `InteractionResolver.cs:43`) | D-10 | E 하차만. Q 바인딩 삭제, 와이어의 `DismountCount`는 0으로 남겨 형식 유지 | 2 |
| R-9 | 태운 고양이에 보정 없음 (`AnimalMotor.cs:59-70`) | U-G2 미정 | 점프 1.15 m, 속도 상한 3.10 m/s | 2 |
| R-10 | 공통 카메라 — 오프셋 (0, 3, −5), 눈높이 0.8, FOV 60, HUD 버튼 전환만 (`LocalFollowCamera.cs:11-13,97-98`) | D-25 | 동물별 눈높이·거리, FOV 60 / 55, 벽 충돌, V 키 | 3 |
| R-11 | 정수 등급 `WeightTier` / `PushTier` 판정 (`AnimalCatalog.cs:11-13`, `LevelRules.cs:30-48`) | D-08, D-22 | MU 6.0 / 3.0 / 0.8, 밀기 상한 8.0 / 4.0 / 1.5, 상자 8.0 / 3.5 / 1.3 | 4 |
| R-12 | 열쇠는 집기만 되고 문에서 소모 (`KeyItem.cs:24-37`) | D-02, D-03 | E로 놓기 추가 | 4 |
| R-13 | 볼주머니는 표시 전용 (`AnimalMotor.cs:108-111`) | D-29 | 폭 0.22 m 이하 1개 수납 규칙 | 4 |
| R-14 | 주석이 파기 문서의 결정 번호를 인용 (`LevelRules.cs:25,51,65,102,121,144` "D-08" 등, `AnimalCatalog.cs:4-5` "엔진 물리 수치는 포함하지 않으며") | 결정표 | 해당 메서드를 고치는 단계에서 PDF 쪽수 기준으로 주석 갱신 | 2, 4 |

구현하지 않는 것: 파기 문서에만 있던 버튼, 파괴 가능한 벽, 동시 조작 스위치, 도르래 엘리베이터, 쳇바퀴 발전기, 소형 배터리, 시소의 "상자로 강아지 상승" 응용. PDF에 없고 코드에도 없다.

코드 밖 정리 대상(이 계획 범위 아님, 별도 지시 필요): 루트 `CLAUDE.md` §4와 `docs/superpowers/plans/2026-10-30-semari-ingame-implementation.md`가 파기 문서를 권위로 가리킨다. PDF는 아직 `docs/references/semari/`에 없다.

PDF 자체에서 확인한 점:

- 점프 수치는 서로 맞는다. √(2·18·h) = 4.33 / 6.97 / 4.84 / 6.43, 체공 2v/g = 0.48 / 0.77 / 0.54.
- 01번 높이 조건도 맞는다. 상자 +0.85는 강아지(0.52)·햄스터(0.65)가 못 오르고 태운 고양이(1.15)는 오른다. 통로 +1.65는 고양이(1.35)가 바닥에서 못 닿는다.
- **탑승 영역 높이는 문장 그대로는 성립하지 않는다.** 캡슐 상단은 강아지 1.05 m, 고양이 0.735 m로 햄스터 점프 0.65 m보다 높다(기본값 Q1).
- 물리 스텝 0.02초(`ProjectSettings/TimeManager.asset:6`)에서 속도 v로 이륙하면 최고점이 v²/2g보다 약 v·dt/2 낮다. 고양이 기준 약 0.07 m(손계산, `not_run`). 기본값 Q5로 보정한다.

## 3. 단계별 구현 계획

### 3.0 공통 규칙 (모든 단계의 구현자 전달 사항)

- 작업 루트: `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-pr30-medium`. 착수 전 `.agents/AGENTS.md`를 직접 읽는다.
- 새 판정은 `Assets/_Game/Scripts/Core/Domain/`의 순수 정적 클래스에 두고 `Assets/_Game/Tests/EditMode/`에 NUnit 테스트를 붙인다. Core는 `UnityEngine`을 쓰지 않는 기존 관행을 따른다(`System.Math` 사용).
- 코드 규칙: 모든 클래스·메서드에 `[기능]` / `[작성자]: 윤승종` XML 헤더, private 필드 `m_` 접두, 한글 `#region`, 한글 로그 `[ClassName]` 접두, 고정 스텝 경로에서 할당·LINQ 금지(`NonAlloc` 버퍼 재사용).
- 물리는 호스트만 돌린다(`NetEntity.cs:22`). 새 판정도 전부 `m_entity.IsHost` / `CanAct` 뒤에 둔다.
- 완료 조건의 공통 항목: ① 해당 단계 EditMode 테스트 파일이 작성되어 있다 ② Unity 컴파일 오류가 없다(Unity CLI로 확인, 못 하면 원인과 함께 `not_run`) ③ 테스트 **실행**은 사용자가 허용한 경우에만 하고 아니면 `not_run`으로 보고한다 ④ 변경 파일이 단계 표의 목록 안에 있다.
- 직렬화 필드·에셋·씬을 바꾸는 단계(1, 2, 3, 4, 5, 6, 7 전부)는 Editor 의존 변경이다. 전용 Editor 바인딩을 확인하거나 백그라운드 경로로 진행한다.
- 4절의 질문은 답이 없어도 "적용 기본값"으로 구현한다. 기본값은 프로필·상수 한 곳에 모아 나중에 값만 바꾸게 한다.

권장 순서: **1 → 2 → 4 → 5 → 6 → 7**, 단계 3은 로컬 전용이라 아무 때나 병렬로 한다. 단계 6의 장치 3종도 서로 병렬이다.

### 단계 1 — 수치, 이동감, Level01 블록아웃

대상: 표 #1, 2, 5~10, 16~19, 22~25 · 교체 R-1~R-5.

적용 값:

| 항목 | 강아지 | 고양이 | 햄스터 |
|---|---|---|---|
| 캡슐 반지름 / 높이 | 0.40 / 1.05 | 0.245 / 0.735 | 0.115 / 0.315 |
| 최대 속도 | 3.60 | 4.40 | 5.40 |
| 지상 가속 / 감속 | 15 / 20 | 19 / 24 | 25 / 30 |
| 공중 가속 | 6 | 8 | 10 |
| 턱 높이 | 0.20 | 0.23 | 0.12 |
| 점프 최고점 | 0.52 | 1.35 | 0.65 |
| Rigidbody 질량 (기본값 Q10: 현행 유지) | 3 | 1.5 | 0.5 |
| `mountOffset` | (0, 1.05, 0) | (0, 0.735, −0.05) | (0, 0.315, 0) |

공통 상수: 중력 18.0, 최대 경사 40°, 점프 버퍼 0.12초, 코요테 0.10초.

작업:

1. 신규 `Core/Domain/AnimalMotion.cs` (순수):
   - `JumpVelocity(float gravity, float apexHeight, float fixedDeltaTime)` = √(2·g·h) + g·dt/2 (기본값 Q5의 보정 포함. dt에 0을 넘기면 사양 속도 그대로).
   - `Approach(float current, float target, float maxDelta)` — 축별 선형 접근.
   - `IsWalkable(float groundNormalY, float maxSlopeDegrees)` — normalY ≥ cos(40°) ≈ 0.766.
   - `struct JumpTimers { Tick(bool jumpPressed, bool isGrounded, float dt) → bool shouldJump }` — 눌리면 버퍼 0.12 충전, 접지 중이면 코요테 0.10 충전, 둘 다 남아 있으면 점프하고 둘 다 0으로.
   - 상수 `Gravity = 18f`, `MaxSlopeDegrees = 40f`, `JumpBufferSeconds = 0.12f`, `CoyoteSeconds = 0.10f`.
2. `Level/AnimalProfile.cs`: `m_groundAcceleration`, `m_groundDeceleration`, `m_airAcceleration`, `m_stepHeight`, `m_jumpHeight` 추가. `m_jumpImpulse`와 `JumpImpulse` 삭제. `Configure(...)` 인자와 `IsValid`를 새 필드에 맞춘다.
3. `Level/AnimalMotor.cs`의 `Apply`:
   - 접지 판정을 한 번 구해 재사용하고, 기준을 `IsWalkable`로 바꾼다(`:80`의 0.5 제거). `internal bool IsGrounded`로 노출(단계 2에서 사용).
   - 수평 속도: 목표 = 방향 × 최대 속도. 접지면 입력이 있을 때 가속, 없을 때 감속으로 `Approach`. 공중이면 공중 가속으로 `Approach`.
   - 점프: `JumpTimers.Tick`이 참이면 `velocity.y = JumpVelocity(-Physics.gravity.y, jumpHeight, Time.fixedDeltaTime)`. `AddForce` 삭제.
   - 턱: 접지 + 입력 있음일 때 발 높이 전방 레이가 막히고 `stepHeight` 높이 전방 레이가 비어 있으면 `Body.position`을 막힌 면 상단까지 올린다. 기존 `m_groundHits` 버퍼를 재사용한다.
   - 경사: 걸을 수 없는 면(40° 초과)은 접지로 보지 않는다. 그 결과 지상 가속 대신 공중 가속이 적용되고 점프가 막힌다.
   - `Respawn`과 `SetPlaying(false)`에서 `JumpTimers`를 초기화한다.
4. `Assets/_Game/Data/Animals/{Dog,Cat,Hamster}Profile.asset`: 위 표 값으로 갱신. 빌더가 기존 프로필을 보존하므로(`Builder:320-330`) 에셋 YAML을 직접 고치거나 빌더의 보존 분기를 거친다.
5. `ProjectSettings/DynamicsManager.asset:7`: `m_Gravity` y를 −18로 (기본값 Q4).
6. `AgentScripts/BuildSemariLevel01Scene.cs`:
   - `:325` 초기값 배열과 `:335` `Configure` 호출을 새 필드에 맞춘다.
   - `:374` `LargeBox`: 위치 y 0.425, 크기 (1.4, 0.85, 1.4).
   - `:368` `HighLedge`: 위치 y 0.825, 크기 y 1.65.
   - `:369-370` `TunnelLeft/Right`: 위치 x ∓1.6, y 2.65, 크기 x 2.8 (간격 0.40).
   - `:371` `TunnelRoof`: 위치 y 2.90, 크기 (0.40, 1.5, 3.8) (통로 높이 0.50).
   - `:372` `TunnelEnd`: 위치 y 1.90, 크기 (0.40, 0.50, 0.8).
   - `:377` 열쇠 y 1.80. `:661, :664, :675`의 검증 좌표와 `:523-524`의 스모크 상자도 새 높이에 맞춘다.
7. `Assets/_Game/Scenes/Level01.unity`와 동물 프리팹: 빌더 재실행 또는 같은 값으로 직접 반영.

EditMode 테스트 — 신규 `AnimalMotionTests.cs`:

- `JumpVelocity(18, h, 0)`이 0.52 → 4.33, 1.35 → 6.97, 0.65 → 4.84, 1.15 → 6.43 (±0.01).
- `JumpVelocity(18, 1.35, 0.02)`로 0.02초 반암시적 적분을 돌린 최고점이 1.35 ± 0.02.
- `Approach`: 0에서 3.6까지 가속 15로 0.24초(12스텝) 만에 도달, 목표를 넘지 않음.
- `IsWalkable`: 39° 참, 41° 거짓.
- `JumpTimers`: 접지 0.11초 전에 누름 → 점프, 0.13초 전 → 점프 없음. 이탈 0.09초 후 누름 → 점프, 0.11초 후 → 점프 없음. 한 번 누름에 점프 한 번.

완료 조건:

- 프로필 에셋 3개와 빌더 초기값이 위 표와 같다.
- `AnimalMotor`에 `AddForce`와 `JumpImpulse` 참조가 남아 있지 않다(`grep`으로 확인).
- Level01의 상자 상단이 0.85, 통로 바닥이 1.65, 통로 단면이 0.40 × 0.50이다(YAML 또는 빌더 값으로 확인).
- 공통 완료 조건 ①~④.

P2P 위험: 낮음. 와이어 변경 없음. 버퍼·코요테는 호스트 도착 시각 기준이라 클라이언트는 지연만큼 여유가 줄어든다. 햄스터 5.4 m/s는 20 Hz 스냅숏에서 틱당 0.27 m라 보간 튐을 플레이로 확인해야 한다(`not_run`). 중력 전역 변경은 상자 낙하에도 적용된다.

#### 단계 1 결정과 구현 기록 (2026-11-11)

사용자 지시("최신 사양 적용")와 승인된 기본값으로 구현했다.

| # | 결정 |
|---|---|
| Q4 | 중력 18.0을 `ProjectSettings/DynamicsManager.asset` 전역에 적용(`AnimalMotion.Gravity`와 같은 값). Editor 직렬화로 기록해 Unity 6 형식 필드가 함께 재직렬화되었다 |
| Q5 | 사양 최고점은 실제 도달 높이다. 이륙 속도 = √(2gh) + g·dt/2 (0.02초 스텝 최고점 오차 0.001 m 이내) |
| 블록아웃 | Level01: 상자 상단 +0.85, 턱(통로 바닥) +1.65, 햄스터 통로 폭 0.40 × 높이 0.50, 열쇠 y 1.80. 빌더 `PatchLevel01Phase1Geometry`가 기존 씬의 해당 Transform만 고치고 Level01만 저장 |
| 수치 반영 | 빌더 `ApplyPhase1Numbers`가 프로필 3개, 프리팹 3개의 충돌 캡슐, 중력을 Editor에서 갱신. 프리팹 표시 모델 스케일(표 #3)은 바꾸지 않았다 |
| 점프 판정 | 버퍼 0.12초·유예 0.10초는 경계 포함. 점프 직후 상승 중에는 접지로 보지 않아 같은 착지 중 재점프를 막는다 |
| 턱 | 진행 방향 중심선 레이로만 검사한다(모서리 끼임은 플레이 확인 대상) |

검증: Unity 컴파일은 전용 Editor(`unity command script recompile`, `failed=false`)로 확인했다. EditMode·PlayMode 테스트, 스모크(`PhysicsSmoke`, `PuzzleGeometrySmoke`), 플레이 확인, 하네스 린트는 `not_run`.

### 단계 2 — 탑승 규칙

대상: 표 #20, 21, 38~41 · 교체 R-6~R-9, R-14.

작업:

1. `Core/Domain/AnimalCatalog.cs`: 강아지 `canCarryRider: true`. 요약 주석 갱신.
2. `Core/Domain/LevelRules.cs`:
   - `CanBoard`(`:93`): 운반자 조건을 `carrier.CanCarryRider && !carrier.CanRide`로 일반화(동물 하드코딩 제거). 나머지 거절 조건 유지.
   - 신규 `CanAutoMount(in AnimalTraits carrier, in AnimalTraits rider, bool carrierHasRider, bool isCarrierGrounded, float riderVerticalVelocity, float riderFootAboveCarrierFoot, float horizontalDistance, float reach)`: `CanBoard` 통과 + 운반자 접지 + 탑승자 하강 중(vy < 0) + 발 높이 차 ≥ `MountMinHeight`(0.30) + 수평 거리 ≤ reach.
   - 신규 상수 `MountMinHeight = 0.30f`, `LoadedCatJumpHeight = 1.15f`, `LoadedCatMaxSpeed = 3.10f`와 `LoadedJumpHeight(Animal, float baseHeight)`, `LoadedMaxSpeed(Animal, float baseSpeed)` — 고양이만 보정, 강아지는 그대로(기본값 Q3).
3. `Level/RiderMount.cs`:
   - `IsConfigured`(`:16`)를 `m_carrier.Traits.CanCarryRider`로.
   - `TryBoard`의 거리 검사(`:26`)를 빼고 신규 `TryAutoBoard(AnimalMotor rider)`에서 `CanAutoMount`를 호출. reach = 운반자 반지름 + 탑승자 반지름 + 0.05.
   - `HasRider`를 `AnimalMotor`가 읽을 수 있게 운반자에 알린다(`m_carrier.SetCarrying(bool)`).
4. `Level/AnimalMotor.cs`: `m_isCarrying`일 때 최대 속도와 점프 높이에 `LevelRules.Loaded*`를 적용.
5. `Level/LevelNetSync.cs`:
   - `:171` 검사를 "운반 가능한 동물(강아지·고양이)에 `RiderMount`가 없으면 실패"로.
   - `FixedUpdate`의 입력 적용 루프 뒤, `Follow()` 앞에서 각 `m_mounts[i]`에 대해 탑승 중이 아닌 햄스터 모터로 `TryAutoBoard` 호출.
6. `Level/InteractionResolver.cs`: `Board` 분기와 `LevelInteraction.Board`, `Choose`의 `canBoard` 인자 삭제. 하차 조건에서 `DismountPressed` 제거(`:43`).
7. `Adapters/Input/SemariInputCollector.cs`: `m_dismount` 액션(`:69, 104, 117-118, 131, 213`) 삭제. `InputFrame`과 `InputHeldFlags.Dismount`는 건드리지 않는다.
8. `Builder:349`: 강아지(i == 0)에도 `RiderMount` 추가. 동물 프리팹에 반영.

EditMode 테스트:

- `AnimalCatalogTests.cs`: 강아지 `CanCarryRider` 참으로 갱신.
- `LevelRulesTests.cs`: 강아지 ← 햄스터 `CanBoard` 참, 고양이 ← 강아지 거짓, 햄스터 ← 햄스터 거짓, 이미 탑승자 있음 거짓.
- `LevelRulesTests.cs` `CanAutoMount`: 상승 중 거짓, 운반자 공중 거짓, 높이 차 0.29 거짓 / 0.30 참, 거리 초과 거짓.
- `Loaded*`: 고양이 1.15 / 3.10, 강아지 원값 그대로.
- `InteractionResolver.Choose` 기존 테스트가 있으면 인자 변경에 맞춘다.

완료 조건:

- `grep -n "Animal.Cat" Level/RiderMount.cs Core/Domain/LevelRules.cs`에 탑승 판정용 하드코딩이 없다(보정 함수 안의 고양이 분기만 남는다).
- `InteractionResolver`에 `Board`가 없고 `SemariInputCollector`에 `<Keyboard>/q`가 없다.
- 강아지·고양이 프리팹에 `RiderMount`가 있다.
- 공통 완료 조건 ①~④.

P2P 위험: 중간. 와이어 변경 없음 — `RiderOfSlot0~2`(`LevelStateRecord.cs:28-30`)가 이미 운반자 슬롯을 싣고 클라이언트 적용(`LevelNetSync.cs:374-380`)은 운반자 종류와 무관하다. 클라이언트 화면은 보간만큼 늦어 "닿았는데 안 탔다"로 보일 수 있다. reach와 `MountMinHeight`를 상수로 두어 조정한다.

#### 단계 2 결정과 구현 기록 (2026-11-11)

| # | 결정 |
|---|---|
| Q1 | 별도 트리거 없이 판정한다. 운반자 접지 + 탑승자 하강(vy < 0) + 발 높이 차 ≥ 0.30 m + 수평 거리 ≤ 운반자 반지름 + 탑승자 반지름 + 0.05(`RiderMount.MountReachMargin`)이면 탑승. 호스트 `FixedUpdate`에서 입력 적용 뒤·`Follow()` 앞에 검사 |
| Q2 | `LevelInteraction.Board`와 E 근접 탑승 삭제, Q 바인딩 삭제. 하차는 E(운반자·탑승자 모두). E 우선순위는 하차 → 집기 → 문(놓기·Q6 순서는 단계 4) |
| Q3 | `LevelRules.LoadedJumpHeight/LoadedMaxSpeed`는 고양이만 1.15 m / 3.10 m/s, 강아지는 원값 |
| 운반 상태 | `RiderMount`가 탑승·하차·리스폰·복제 적용 때 `AnimalMotor.SetCarrying`으로 알린다 |
| 프리팹 | 빌더 `ApplyPhase2CarrierMounts`로 `Semari_Dog`에 `RiderMount` 추가(고양이는 유지). `TryBoard`는 거리 검사 없는 내부 탑승으로 남겨 스모크가 사용 |

검증: Unity 컴파일은 전용 Editor로 확인(`failed=false`). EditMode·PlayMode 테스트, 스모크, 플레이 확인, 린트는 `not_run`.

### 단계 3 — 카메라와 V 키 (로컬 전용, 병렬 가능)

대상: 표 #15, 47~50 · 교체 R-10.

작업:

1. 신규 `Core/Domain/CameraRig.cs` (순수): `EyeHeight(Animal)` 0.84 / 0.59 / 0.25, `ThirdPersonDistance(Animal)` 3.20 / 2.80 / 1.90, `VerticalFov(bool isFirstPerson)` 60 / 55, `ClampDistance(float desired, float hitDistance, float margin)`.
2. `Level/LocalFollowCamera.cs`:
   - `Bind(Transform target, SemariInputCollector input, Animal animal)`로 바꾸고 `m_offset`, `m_eyeHeight` 직렬화 필드 삭제.
   - 3인칭: 기준점 = 대상 + 위쪽 × 눈높이, 위치 = 기준점 − (yaw, pitch 방향) × 거리. 기준점에서 카메라 방향으로 `Physics.SphereCastNonAlloc`(반지름 0.2, 대상 Rigidbody 제외)해 맞으면 `ClampDistance`.
   - `SetMode`와 `Bind`에서 `Camera.fieldOfView`를 `VerticalFov`로 설정. `Camera`는 `Awake`에서 한 번 캐시.
3. `Level/LevelNetSync.cs:172`: `m_camera.Bind(motor.transform, m_input, animal)`.
4. V 키: `Presentation/Level/LevelHudView.cs`의 `Update`에서 `Keyboard.current.vKey.wasPressedThisFrame`이면 현재 모드의 반대로 `m_viewModel.SelectCameraMode(...)` 호출. `Semari.Presentation` asmdef에 `Unity.InputSystem` 참조가 없으면 추가한다.
5. `Level01.unity`: 카메라 컴포넌트의 삭제된 필드 정리(재직렬화).

EditMode 테스트 — 신규 `CameraRigTests.cs`: 동물 3종 × 값 2종, FOV 2종, `ClampDistance`(막힘 없음 → 원거리, 1.0에서 막힘 → 1.0 − margin, 0 미만 방지).

완료 조건: `LocalFollowCamera`에 하드코딩된 (0, 3, −5)와 0.8이 없다. V 키 처리 한 곳이 있다. 공통 완료 조건 ①~④.

P2P 위험: 없음.

#### 단계 3 구현 기록 (2026-11-11)

- `CameraRig`(눈높이·거리·FOV·`ClampDistance`)를 추가했다. `LocalFollowCamera`는 `Bind(target, input, animal)`로 바뀌었고 고정 오프셋 (0, 3, −5)와 눈높이 0.8을 삭제했다.
- 3인칭은 기준점(대상 + 눈높이)에서 입력 pitch·yaw 반대 방향으로 거리만큼 떨어진다. 반지름 0.2 구 충돌(대상 Rigidbody 제외)로 벽에 막히면 충돌 거리 − 0.05로 줄인다.
- V 키는 `LevelHudView.Update` 한 곳에서 처리하고 HUD 버튼도 유지한다(Q11). `Semari.Presentation.asmdef`에 `Unity.InputSystem` 참조를 추가했다. Level01은 재직렬화로 삭제된 카메라 필드만 빠졌다.
- 검증: 컴파일 `failed=false`. 테스트 실행·플레이 확인은 `not_run`.

### 단계 4 — MU 하중 체계, 열쇠 놓기, 볼 수납

대상: 표 #4, 26, 32, 43, 44 · 교체 R-11~R-14.

작업:

1. `Core/Domain/AnimalTraits.cs`: `float PuzzleMass`, `float PushLimit` 추가(기존 등급 필드는 다른 검증이 쓰므로 남긴다).
2. `Core/Domain/AnimalCatalog.cs`: MU 6.0 / 3.0 / 0.8, 밀기 상한 8.0 / 4.0 / 1.5.
3. 신규 `Core/Domain/LoadRules.cs` (순수): `BoxMass(BoxSize)` 1.3 / 3.5 / 8.0, `CanPush(float pushLimit, float boxMass)` = 상한 ≥ 질량(기본값 Q9: 얹힌 하중 미포함), `CarriedLoad(in AnimalTraits self, bool hasRider, in AnimalTraits rider)` = 자기 MU + 탑승자 MU(기본값 Q8), 상수 `PouchMaxWidth = 0.22f`, `FitsPouch(float width)`.
4. `Core/Domain/LevelRules.cs`: `CanPush`를 `LoadRules.CanPush(pusher.PushLimit, LoadRules.BoxMass(size))`로. 신규 `CanDropKey(in LevelSnapshot s, int requesterPlayerId)` = Playing + 요청자가 보유자.
5. `Level/KeyItem.cs`: `[SerializeField] float m_width = 0.10f`. `TryDrop(AnimalMotor motor)` — 보유자만, 동물 전방(반지름 + 0.2) 지점으로 열쇠 엔티티를 `Teleport`하고 `SetHolder(0, null)`. 볼 프록시는 `FitsPouch(m_width)`일 때만 켠다.
6. `Level/InteractionResolver.cs`: `LevelInteraction.DropKey` 추가. 우선순위는 문 열기 → 하차 → 집기 → 놓기(기본값 Q6).
7. `Builder:377-379`: 열쇠에 kinematic `Rigidbody` + `NetEntity`(id 2)를 달고 `:390`의 씬 엔티티 배열에 추가. `LevelNetSync.cs:156`이 열쇠 엔티티를 이미 물리 잠금 처리한다. `Level01.unity` 반영.
8. `Level/PushableBox.cs`: 판정은 `LevelRules.CanPush` 그대로 호출(시그니처 유지).

EditMode 테스트:

- 신규 `LoadRulesTests.cs`: 밀기 3 × 3 조합이 강아지 = 전부, 고양이 = 중·소, 햄스터 = 소. 경계 8.0 ≥ 8.0 참, 4.0 ≥ 3.5 참, 1.5 ≥ 3.5 거짓. `CarriedLoad` 고양이 + 햄스터 = 3.8, 강아지 단독 = 6.0. `FitsPouch` 0.22 참 / 0.23 거짓.
- `LevelRulesTests.cs`: 기존 `CanPush` 기대값이 그대로 통과. `CanDropKey` 보유자 참 / 비보유자 거짓 / Playing 아님 거짓.
- `AnimalCatalogTests.cs`: MU·밀기 상한 값.

완료 조건: `LevelRules.CanPush`가 등급 상수를 비교하지 않는다. 열쇠를 놓으면 `KeyHolderPlayerId`가 0으로 돌아가고 열쇠 위치가 엔티티 스냅숏에 실린다(코드 경로 확인). 공통 완료 조건 ①~④.

P2P 위험: 중간. 와이어 형식 변경 없음(열쇠 위치는 기존 `EntityRecord`, 보유자는 기존 `KeyHolderPlayerId`). 씬 엔티티 한도는 21개다(`LevelNetSync.cs:188`). 열쇠 엔티티의 클라이언트 표시는 보유 중일 때 숨겨지므로(`KeyItem.cs:50`) 보간 잔상은 보이지 않는다.

#### 단계 4 구현 기록 (2026-11-11)

- `AnimalTraits`에 `PuzzleMass`·`PushLimit`(선택 인자, 기존 호출 유지)을 추가하고 카탈로그에 6.0/3.0/0.8, 8.0/4.0/1.5를 넣었다. `LoadRules`(`BoxMass`, `CanPush`, `CarriedLoad`, `FitsPouch`, `PouchMaxWidth` 0.22)를 추가했다.
- `LevelRules.CanPush`는 등급 대신 MU를 비교한다(Q9: 상자 MU만). `CanDropKey`를 추가했다.
- 열쇠: `KeyItem.TryDrop`은 전방(반지름 + 0.2) 바닥 + 0.15 위치로 열쇠 엔티티를 순간이동하고 보유자를 0으로 되돌린다. 볼 표시는 `m_width`(0.10)가 0.22 이하일 때만 켠다(Q7).
- E 우선순위는 문 → 하차 → 집기 → 놓기다(Q6). Level01 열쇠에 kinematic `Rigidbody`와 `NetEntity`(id 2)를 달고 씬 엔티티를 2개로 늘렸다(빌더 `PatchLevel01Phase4KeyEntity`, `VerifyScene`의 기대 개수도 2로 수정). 와이어 형식은 바꾸지 않았다.
- `CarriedLoad`는 단계 5의 발판·유리 판정에서 호출한다(Q8). 이 단계에서는 호출하는 곳이 없다.
- 검증: 컴파일 `failed=false`. 테스트 실행·플레이 확인은 `not_run`.

### 단계 5 — 무게 발판과 유리 바닥

대상: 표 #29~33, 37.

작업:

1. 신규 `Core/Domain/PressureRules.cs` (순수): 상수 `NormalPlateThreshold = 2.5f`, `HeavyPlateThreshold = 5.5f`, `GlassBreakThreshold = 5.5f`, `GlassBreakSeconds = 0.15f`. `IsPlateActive(float load, float threshold)`. `struct GlassTimer { Tick(float load, float dt) → bool isBroken }` — 임계 이상이면 누적, 미만이면 0으로, 0.15 이상이면 파손 고정.
2. 신규 `Level/LoadSensor.cs`: 상판 위 `Physics.OverlapBoxNonAlloc`로 접지 중인 `AnimalMotor`(→ `LoadRules.CarriedLoad`)와 `PushableBox`(→ `LoadRules.BoxMass`)를 합산. 접지 중이 아닌 동물(공중 통과)은 제외 — "안정적으로 지지된 접촉".
3. 신규 `Level/PressurePlate.cs`(임계값 직렬화, `IsActive`, 출력 대상 `Collider[]`/`GameObject` 토글), `Level/GlassFloor.cs`(`GlassTimer`, 파손 시 충돌체·표시 끔). 둘 다 `SetAuthority`, `ApplyReplicated` 패턴은 `KeyDoor.cs`를 따른다.
4. `Adapters/P2P/Wire/LevelStateRecord.cs`: `ushort DeviceMask` 추가(레벨당 장치 16개, 비트 = 활성/파손). `BodyByteSize` 13 → 15, `TryWrite`/`TryRead`/`Equals`/`GetHashCode`/생성자 갱신. `Core/Domain/LevelSnapshot.cs`에 같은 필드.
5. `Level/LevelNetSync.cs`: 장치 배열 직렬화 필드, 호스트 틱에서 센서 갱신 → `PublishState`에 마스크 포함, `OnStateChanged`에서 클라이언트 적용. 장치가 없는 레벨(Level01)은 마스크 0.
6. 장치 시험용 블록아웃 씬과 빌더(기본값 Q12): 일반 발판, 무거운 발판, 유리 바닥 각 1개.

EditMode 테스트:

- 신규 `PressureRulesTests.cs`: 2.49 거짓 / 2.5 참, 5.49 / 5.5, 고양이 3.0은 일반만, 강아지 6.0은 둘 다, 고양이 + 햄스터 3.8은 무거운 발판·유리 미달. `GlassTimer` 0.14초 미파손, 0.15초 파손, 0.10초 후 이탈하고 재진입하면 다시 0부터, 파손 후 하중이 빠져도 파손 유지.
- `Tests/EditMode/P2P`의 `LevelStateRecord` 왕복 테스트: 새 필드 포함 왕복, 패킷 길이 상수.

완료 조건: `LevelStateRecord.PacketByteSize`를 쓰는 모든 곳(`SemariInputCollector.cs:172` 포함)이 상수 참조라 길이 변경에 맞는다. 유리 파손 뒤 리트라이(씬 스코프 재로드)로 초기 상태가 된다(코드 경로 확인). 공통 완료 조건 ①~④.

P2P 위험: 높음. 상태 레코드 길이가 바뀌어 구버전 빌드와 섞이면 상태를 못 읽는다. 세 플랫폼 빌드를 함께 올려야 한다. `WireHeader.CurrentProtocolVersion`(`Adapters/P2P/Wire/WireHeader.cs:15`, 현재 1)을 2로 올린다.

#### 단계 5 구현 기록 (2026-11-11)

- 단계 4 보완: `KeyItem.TryDrop`이 놓을 위치를 검사한다. 보유자에서 후보 지점까지 벽 레이, 걸을 수 있는 바닥, 열쇠 크기 구 겹침(동물 제외)을 확인하고, 전방이 막히면 발밑으로, 그것도 막히면 놓지 않는다.
- `PressureRules`(임계 2.5 / 5.5 / 5.5 MU, `GlassTimer` 0.15초)와 `LoadSensor`(OverlapBox, 접지 동물 = `CarriedLoad`, 상자 = `BoxMass`, 공중·탑승 중 동물 제외), `PressurePlate`, `GlassFloor`(KeyDoor 패턴)를 추가했다.
- 와이어: `LevelStateRecord`에 `DeviceMask`(u16)를 넣어 본문 13 → 15B, 패킷 23 → 25B. `WireHeader.CurrentProtocolVersion`을 1 → 2로 올렸다. `P2PLinkHub`의 길이 표와 WebGL `SemariRtc.jslib`의 프로토콜·길이 검사도 함께 고쳤다(jslib는 문서 목록에 없었지만 고치지 않으면 WebGL이 상태를 버린다). `LevelSnapshot`에도 `DeviceMask`를 넣었다.
- `LevelNetSync`: `ConfigureDevices`로 장치 배열을 받는다(Level01은 비어 있어 마스크 0). 호스트는 물리 결과 집계 단계에서 발판 → 유리 순 비트를 만들어 발행하고, 클라이언트는 `OnStateChanged`에서 적용한다. 유리 복원은 리트라이의 씬 재로드가 맡는다.
- 시험 씬 `Assets/_Game/Scenes/DeviceTest_Phase5.unity`: 일반 발판·무거운 발판(각각 게이트 연결)과 구덩이 위 유리 바닥만 있는 블록아웃이다. 네트워크 리그는 없고, 빌더 `DeviceSmoke`(요청 시 실행)로 확인한다. Level01과 BuildSettings는 바꾸지 않았다.
- 검증: 컴파일 `failed=false`. 테스트 실행, `DeviceSmoke`, 플레이, 린트는 `not_run`.

### 단계 6 — 트램폴린, 시소, 선풍기 (3종 병렬 가능)

대상: 표 #34~36. 선행: 단계 1(속도 주입), 단계 4(MU), 단계 5(`DeviceMask`, `LoadSensor`).

작업:

1. `Level/AnimalMotor.cs`: `internal void Launch(float apexHeight)`(수직 속도 = `JumpVelocity`)와 `internal void SetExternalVelocity(Vector3 v)`(수평 가감속 뒤에 더하는 외부 성분, 매 틱 초기화) 추가.
2. 신규 `Core/Domain/TrampolineRules.cs`: 상수 `HoldSeconds = 0.30f`, `TeamBounce(Animal)` 2.45 / 3.10 / 2.35, `NormalBounce(Animal)` 1.25 / 1.65 / 1.30. `struct TrampolineState { Tick(int landedMask, float dt) → (bool fire, bool isTeam) }` — 첫 착지에서 창을 열고, 창 안에 3슬롯이 모두 착지하면 즉시 팀 반동, 0.30초가 지나면 일반 반동.
3. 신규 `Level/Trampoline.cs`: 패드 위 착지 감지 → `TrampolineState` → 패드 위 동물에 `Launch`.
4. 신규 `Core/Domain/SeesawRules.cs`: `CanLaunch(bool isPinReleased, bool isHamsterOnSeat, float oppositeLoad)` = 핀 해제 + 햄스터 착석 + 하중 ≥ 5.5. 상수 `LaunchApex = 2.30f`.
5. 신규 `Level/Seesaw.cs`: 핀 해제는 `PressurePlate` 출력으로 받고, 좌석 트리거와 반대쪽 `LoadSensor`로 판정, 한 번 발사 후 하중이 빠질 때까지 재발사 금지.
6. 신규 `Core/Domain/WindRules.cs`: 상수 `ExposedSpeed = 6.20f`, `ShieldedSpeed = 0.80f`. `PushSpeed(Animal, bool isShielded)` — 햄스터만 적용, 차폐면 0.80.
7. 신규 `Level/WindTunnel.cs`(UnityEngine의 `WindZone`과 이름 충돌을 피한다): 구역 안 햄스터에 대해 선풍기 → 햄스터 레이캐스트로 강아지·고양이·상자 차폐를 판정하고 `SetExternalVelocity`.
8. 장치 시험 씬에 3종 배치. `StageCatalog.cs`는 실제 레벨이 생길 때까지 건드리지 않는다.

EditMode 테스트:

- `TrampolineRulesTests.cs`: 3명이 0.29초 안에 착지 → 팀 반동, 세 번째가 0.31초 → 일반 반동, 1~2명만 → 0.30초에 일반 반동, 한 창에 발사 한 번, 높이 값 6개.
- `SeesawRulesTests.cs`: 세 조건 각각 하나씩 빠지면 거짓, 5.49 거짓 / 5.5 참.
- `WindRulesTests.cs`: 햄스터 노출 6.20 / 차폐 0.80, 강아지·고양이 0.

완료 조건: 장치 3종이 각자의 `*Rules` 순수 판정만 호출한다(판정식이 MonoBehaviour에 중복되지 않는다). 발사·반동은 호스트에서만 일어난다. 공통 완료 조건 ①~④.

P2P 위험: 높음. 트램폴린 0.30초 창은 호스트 틱으로 잰다. 클라이언트의 입력 지연이 창을 사실상 줄이므로 실측 후 `HoldSeconds`를 조정해야 한다(`not_run`). 발사는 속도 대입 한 번이라 기존 `EntityRecord`로 전달되고 형식 변경은 없다.

#### 단계 6 구현 기록 (2026-11-11)

- 단계 5 보완: `SemariRtc.jslib`에 `protocolVersion: 2` 상수를 두고 수신 검사와 JS 하트비트 작성(`buildJsHeartbeatPacketInto`)이 둘 다 이 상수를 쓰게 했다. 이전에는 하트비트가 proto 1로 나가 C#이 버렸다. `AgentScripts/VerifySemariRtcBridge.cjs`의 proto 1 패킷 3곳도 2로 바꿨다.
- 하드코딩 점검: 저장소에 C/C++/Obj-C/Java/Kotlin/Swift 브리지 소스는 없다(네이티브는 빌드된 libdatachannel 바이너리뿐). C# 쪽 남은 고정 길이는 `P2PLinkHub` 길이표의 바뀌지 않은 메시지들과 phase 오프셋 `bytes[10]`(본문 첫 바이트, 그대로 유효)이다.
- 신규 순수 로직: `TrampolineRules`(0.30초 창, `TrampolineState.Tick`, 팀 2.45/3.10/2.35·일반 1.25/1.65/1.30), `SeesawRules`(핀 + 좌석 + 5.5 MU, 최고점 2.30), `WindRules`(햄스터만 6.20, 차폐 0.80). 각각 테스트를 붙였다.
- 장치: `Trampoline`(착지 비트 → 반동), `Seesaw`(`PressurePlate` 핀, 좌석 영역, 반대쪽 `LoadSensor`, 하중이 빠지면 재장전), `WindTunnel`(선풍기에서 햄스터까지 레이에 다른 충돌체가 있으면 차폐). 판정은 모두 `*Rules`만 호출한다.
- `AnimalMotor`: `Launch(apex)`는 보정 이륙 속도를 대입한다. `SetExternalVelocity`는 한 틱짜리 수평 외부 속도이고, 지난 틱 외부 성분을 빼고 가감속한 뒤 더한다.
- `LevelNetSync.ConfigureMotionDevices`: 호스트 물리 집계 단계에서 발판 판정 뒤에 틱한다. 결과는 동물 엔티티 속도로 복제되어 와이어 변경이 없다.
- 시험 씬 `DeviceTest_Phase5.unity`에 3종을 추가했다(빌더 `AddPhase6DevicesToTestScene`). Level01·`StageCatalog`는 바꾸지 않았다.
- 검증: 컴파일 `failed=false`, jslib·cjs는 `node --check`로 구문만 확인. 테스트, 플레이, `HoldSeconds` 실측은 `not_run`.

### 단계 7 — 고양이 야간 시야와 안내판

대상: 표 #45, 46. 선행: 단계 5(`DeviceMask`).

작업:

1. 신규 `Core/Domain/NightVisionRules.cs`: 상수 `ReadDistance = 12f`. `CanReadMark(Animal animal, bool isOnLookout, float distance)` = 고양이 + 관찰대 위 + 12 m 이내.
2. 신규 `Level/NightMark.cs`: 로컬 동물이 조건을 만족할 때만 윤곽 렌더러를 켠다(로컬 표시, 복제 없음).
3. 신규 `Level/SignBoard.cs`: 고양이가 E로 도형을 정하면(호스트 판정) 안내판에 표시. 상태는 `DeviceMask` 비트로 복제(도형 수가 2개를 넘으면 비트 2개 사용).
4. `Level/InteractionResolver.cs`: `SetSign` 동작 추가(우선순위 맨 뒤).
5. 장치 시험 씬에 관찰대, 표식, 안내판 배치. 렌더링 변경이므로 하네스의 Optimization Base 문서를 먼저 읽는다.

EditMode 테스트 — `NightVisionRulesTests.cs`: 12.0 참 / 12.1 거짓, 관찰대 밖 거짓, 강아지·햄스터 거짓.

완료 조건: 윤곽 표시가 네트워크 상태에 의존하지 않는다. 안내판 도형이 `DeviceMask`로만 전달된다. 공통 완료 조건 ①~④.

P2P 위험: 중간. 안내판 상태만 복제한다.

#### 단계 7 구현 기록 (2026-11-11)

- `NightVisionRules`(12 m, 고양이 + 관찰대, 안내판은 고양이만, 도형 3개 순환, 2비트)와 테스트를 추가했다.
- `NightLookout`(관찰대 영역)과 `NightMark`(로컬 동물로만 판정해 윤곽 렌더러 `enabled`를 켜고 끔)를 추가했다. 윤곽 표시는 네트워크 상태를 쓰지 않는다. `LevelNetSync`가 로컬 동물을 카메라와 같은 곳에서 `Bind`한다.
- `SignBoard`: 근처 고양이가 E를 누르면 호스트가 다음 도형으로 바꾼다. 도형 번호는 `DeviceMask`에 안내판당 2비트(발판 → 유리 → 안내판 순)로만 복제한다. `InteractionResolver`에 `SetSign`을 맨 뒤 우선순위로 추가했다. 와이어 형식은 바꾸지 않았다(프로토콜 2 유지).
- 렌더링: Optimization Base(`rendering-techniques.md`)의 4개 기법은 모두 프로젝트 설정 변경이라 이번 작업에는 `not_applicable`이다. 기본 머티리얼 렌더러의 `enabled`만 토글하고 셰이더·파이프라인 설정은 바꾸지 않았다.
- 시험 씬 `DeviceTest_Phase5.unity`에 관찰대, 표식 2개(10 m 판독 가능 / 14 m 불가), 안내판(도형 3개)을 추가했다(빌더 `AddPhase7DevicesToTestScene`). Level01은 바꾸지 않았다.
- 검증: 컴파일 `failed=false`. 테스트·플레이는 `not_run`.

### 플레이테스트 기준(PDF 8쪽)과 단계 대응

| 시나리오 | 필요한 단계 | 실제 검증 |
|---|---|---|
| 01 높이와 통로 | 1, 2 | 3인 플레이, `not_run` |
| 02 반동 높이 | 1, 6 | `not_run` |
| 03·07 바람 | 1, 6 | `not_run` |
| 04·05 하중 | 4, 5, 6(시소) | `not_run` |
| 클리어·동기화 | 현행 유지 + 5~7의 레코드 확장 | `not_run` |

02~07번은 실제 레벨 배치가 PDF에 없다(각주가 "레벨 설계서"를 가리킨다). 단계 5~7은 장치와 시험 씬까지만 만든다(기본값 Q12).

## 4. 열린 질문과 적용 기본값

**답을 기다리지 않는다.** 구현자는 아래 "적용 기본값"으로 진행하고, 사용자가 다른 답을 주면 해당 상수·필드만 바꾼다.

| # | 질문 | 적용 기본값 | 바꿀 곳 |
|---|---|---|---|
| Q1 | 탑승 영역 위치 — 캡슐 상단(강아지 1.05, 고양이 0.735)이 햄스터 점프 0.65보다 높다 | 캡슐 상단에 올라서는 방식이 아니라 "하강 중 운반자 캡슐에 닿고 발 높이 차가 0.30 m 이상"이면 탑승 | `LevelRules.MountMinHeight`, `RiderMount` reach |
| Q2 | 기존 E 근접 탑승과 Q 하차 | 둘 다 삭제. 탑승은 점프, 하차는 E | `InteractionResolver`, `SemariInputCollector` |
| Q3 | 강아지가 햄스터를 태웠을 때 보정 | 없음 | `LevelRules.Loaded*` |
| Q4 | 중력 18.0 적용 범위 | 프로젝트 전역(`DynamicsManager.asset`) | `m_Gravity` |
| Q5 | 최고점이 실제 높이인가 이륙 속도인가 | 실제 높이. 이륙 속도에 g·dt/2 보정 | `AnimalMotion.JumpVelocity`의 dt 인자 |
| Q6 | E 우선순위 | 문 열기 → 하차 → 집기 → 놓기 | `InteractionResolver.Choose` |
| Q7 | 볼 수납의 의미 | 햄스터의 운반 한 칸 = 볼 수납. 폭 0.22 m 이하만 볼 표시 | `LoadRules.PouchMaxWidth` |
| Q8 | 하중 합산에 탑승 햄스터 포함 여부 | 포함. 고양이 + 햄스터 = 3.8 MU | `LoadRules.CarriedLoad` |
| Q9 | 밀기 상한에 상자 위 하중 포함 여부 | 미포함. 상자 MU만 비교 | `LoadRules.CanPush` |
| Q10 | MU를 Rigidbody 질량에 넣는가 | 넣지 않음. 판정 전용 | `AnimalProfile.m_mass` |
| Q11 | V 키와 HUD 버튼 | 둘 다 유지 | `LevelHudView` |
| Q12 | 02~07번 레벨 배치(레벨 설계서 미제공) | 장치와 장치 시험 씬만 구현. 실제 레벨은 설계서 수령 후 | 단계 5~7 씬 |
| Q13 | 강아지 3인칭 거리 등 표에 없는 조정값(탑승 reach, 카메라 충돌 반지름 0.2, 턱 판정 레이 길이) | 본문 값으로 시작 | 각 상수 |

사용자 확인 우선순위: Q1(탑승 판정 방식), Q4(전역 중력), Q12(레벨 설계서). 셋 다 기본값으로 구현은 가능하다.

## 5. 검증 기록

| 항목 | 상태 |
|---|---|
| Unity 컴파일 | `N/A` (문서만 추가) |
| EditMode / PlayMode 테스트 | `not_run` |
| 하네스 린트(`check-harness.sh`) | `not_run` |
| Unity Editor에서 씬·프리팹·Inspector 값 확인 | `not_run` (YAML과 빌더 스크립트만 읽음) |
| 점프 높이·체공 시간 실측 | `not_run` (손계산) |
| 실제 프리팹의 모델 치수, HUD 초상 위치 | `not_run` |

하네스 준수: `.agents/AGENTS.md`와 프로필을 먼저 읽었다. 구현 파일은 수정하지 않았고, 요청받지 않은 검증은 실행하지 않았으며, 생성한 파일은 이 문서 하나다.

## 6. 구현 요약 (단계 1~7, 2026-11-11)

구현은 작업 루트 `semari-pr30-medium`에서 했고 커밋하지 않았다. Unity 작업은 전용 Editor(동일 물리 경로, 6000.3.26f1)에 Unity CLI로만 했다. 에셋·씬·설정은 YAML을 직접 고치지 않고 `AgentScripts/BuildSemariLevel01Scene.cs`의 빌더 메서드(`ApplyPhase1Numbers`, `PatchLevel01Phase1Geometry`, `ApplyPhase2CarrierMounts`, `PatchLevel01Phase4KeyEntity`, `BuildDeviceTestScene`, `AddPhase6DevicesToTestScene`, `AddPhase7DevicesToTestScene`)를 `unity command script run`으로 실행해 반영했다.

### 6.1 변경 파일

| 구분 | 파일 | 단계 |
|---|---|---|
| Core 신규 | `Core/Domain/AnimalMotion.cs` | 1 |
| | `Core/Domain/CameraRig.cs` | 3 |
| | `Core/Domain/LoadRules.cs` | 4 |
| | `Core/Domain/PressureRules.cs` | 5 |
| | `Core/Domain/TrampolineRules.cs`, `SeesawRules.cs`, `WindRules.cs` | 6 |
| | `Core/Domain/NightVisionRules.cs` | 7 |
| Core 수정 | `Core/Domain/AnimalCatalog.cs` | 2, 4 |
| | `Core/Domain/AnimalTraits.cs` | 4 |
| | `Core/Domain/LevelRules.cs` | 2, 4 |
| | `Core/Domain/LevelSnapshot.cs` | 5 |
| Adapters 신규 | `Level/LoadSensor.cs`, `PressurePlate.cs`, `GlassFloor.cs` | 5 |
| | `Level/Trampoline.cs`, `Seesaw.cs`, `WindTunnel.cs` | 6 |
| | `Level/NightLookout.cs`, `NightMark.cs`, `SignBoard.cs` | 7 |
| Adapters 수정 | `Level/AnimalProfile.cs` | 1 |
| | `Level/AnimalMotor.cs` | 1, 2, 6 |
| | `Level/RiderMount.cs` | 2 |
| | `Level/InteractionResolver.cs` | 2, 4, 7 |
| | `Level/LevelNetSync.cs` | 2, 3, 5, 6, 7 |
| | `Level/LocalFollowCamera.cs` | 3 |
| | `Level/KeyItem.cs` | 4, 5(놓기 위치 검사) |
| | `Level/PushableBox.cs` | 5 |
| | `Input/SemariInputCollector.cs` | 2 |
| | `P2P/Wire/LevelStateRecord.cs`, `P2P/Wire/WireHeader.cs`(프로토콜 2), `P2P/Link/P2PLinkHub.cs` | 5 |
| Presentation | `Presentation/Level/LevelHudView.cs`, `Presentation/Semari.Presentation.asmdef` | 3 |
| WebGL | `Assets/_Game/Plugins/WebGL/SemariRtc.jslib` | 5, 6 |
| 테스트 신규 | `AnimalMotionTests`, `CameraRigTests`, `LoadRulesTests`, `PressureRulesTests`, `TrampolineRulesTests`, `SeesawRulesTests`, `WindRulesTests`, `NightVisionRulesTests` | 1, 3~7 |
| 테스트 수정 | `AnimalCatalogTests`, `LevelRulesTests`, `P2P/LevelInteractionTests`, `P2P/WireRoundTripTests`, `P2P/LevelStateBridgeTests`, `P2P/P2PLinkHubTests` | 2, 4, 5, 7 |
| 데이터·프리팹 | `Data/Animals/{Dog,Cat,Hamster}Profile.asset`, `Prefabs/Animals/Semari_{Dog,Cat,Hamster}.prefab` | 1, 2 |
| 씬 | `Scenes/Level01.unity`(블록아웃, 카메라 필드 정리, 열쇠 엔티티) | 1, 3, 4 |
| | 신규 `Scenes/DeviceTest_Phase5.unity` (BuildSettings 미등록) | 5, 6, 7 |
| 설정 | `ProjectSettings/DynamicsManager.asset`(중력 18, Unity 6 형식 재직렬화) | 1 |
| 도구 | `AgentScripts/BuildSemariLevel01Scene.cs`(기존 미커밋 변경 보존 + 단계별 메서드), `AgentScripts/VerifySemariRtcBridge.cjs`(proto 2) | 1~7 |
| 문서 | 이 문서 | 1~7 |

이 작업과 무관하게 이미 수정되어 있던 파일(`ProjectSettings/ProjectSettings.asset`, 각종 `.meta`, `.DS_Store`, `graphify-out/` 등)은 건드리지 않았다.

### 6.2 검증 상태

| 항목 | 상태 |
|---|---|
| Unity 컴파일(단계마다, 전용 Editor `script recompile_status`) | 통과 `failed=false`. 새 타입 로드는 리플렉션으로 확인 |
| `SemariRtc.jslib`, `VerifySemariRtcBridge.cjs` 구문 | `node --check` 통과(구문만) |
| EditMode 테스트 `Semari.Tests.EditMode` 전체(사용자 승인 후 실행, 전용 Editor `unity command test run --mode EditMode`) | 1차: 325개 중 통과 324 / 실패 1 / 스킵 0. 실패 `AnimalMotionTests.JumpTimers_OnePressOneJump`는 테스트 오류였다(3번째 스텝이 점프를 새로 눌러 유예 안 두 번째 점프가 정상 발생). 누름을 한 번만 하도록 테스트를 고쳤고 사양 기대값은 바꾸지 않았다. 2차(해당 픽스처만): 21/21 통과. 결과는 Pipeline JSON으로만 남았고 NUnit XML은 생성되지 않았다 |
| PlayMode 테스트 | `not_run` |
| 빌더 스모크 `PhysicsSmoke`, `PuzzleGeometrySmoke`, `DeviceSmoke`, `VerifyScene` | `not_run` (새 수치·좌표로 갱신만 함) |
| `VerifySemariRtcBridge.cjs` 실행 | `not_run` |
| 3인 실접속 플레이테스트(PDF 8쪽 시나리오 전부) | `not_run` |
| 점프 높이·트램폴린 0.30초 창·햄스터 5.4 m/s 보간 실측 | `not_run` |
| WebGL·Windows·macOS 빌드(프로토콜 2 동시 배포) | `not_run` |
| 하네스 린트 `check-harness.sh` | `not_run` |

### 6.3 남은 위험

- 프로토콜 2는 이전 빌드와 호환되지 않는다. 세 플랫폼을 함께 배포해야 한다.
- 02~07번 실제 레벨 배치가 없다(Q12). 장치는 시험 씬에만 있고 네트워크 리그가 없어 실접속으로 시험할 수 없다.
- 트램폴린 창, 자동 탑승, 장치 판정은 호스트 틱 기준이다. 클라이언트는 입력 지연만큼 여유가 줄어든다.
- 턱 오르기는 중심선 레이 1줄만 검사하고, 접지는 40° 기준이라 상자 모서리에서 접지를 놓칠 수 있다. 시소 판은 기울지 않는다. 선풍기는 벽도 차폐로 본다.

