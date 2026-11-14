# Semari 공통 액션 애니메이션 구현 계획

**Goal:** F 발차기·잠금 중 좌클릭 펀치·C 홀드 기어가기를 세 동물에 추가하고 입력→호스트 승인→스냅숏→원격 Animator로 표현한다.
**Architecture:** 기존 Host 권위·동물 Motor·NetEntity와 공용 Animator를 재사용한다. 순수 AnimalActionRules가 겹침/에지/중복을 결정하고 어댑터는 비트와 클립 길이만 연결한다. 물리 효과·속도/캡슐 변화 없음.
**승인:** 계획→구현→컴파일/전체 EditMode/PlayMode/Editor 이미지까지 현재 worker 단독 수행. 사용자 조작·추가 worker·커밋·푸시·Rabbit 변경·빌드·녹화·3인 실검증 없음. 전체 계획 재질문은 현재 명시 실행 지시로 생략한다.
**기준:** dev 1e72286b, Unity6000.6.9f1, GW_Devpirot normal checkout. 하네스 직접 재독, conf pending(프로필 재확정 아님), exact root/PID188/port7802/ready/compiling=false 확인. 새 자산은 Unity API/AgentScripts 경유, YAML 수작업 금지.

## 키·겹침 규칙

| 상황 | 동작 |
|---|---|
| F / 좌클릭 | 누름 에지 1회, Kick 우선(Punch 동시 입력 시), 현재 액션 중 재입력은 큐잉하지 않음 |
| C 홀드 | 접지·미탑승 때 Crawl 반복, 놓으면 locomotion. 이동 속도 불변 |
| Jump·E·공중·탑승 | 액션 취소/시작 금지. 점프·E·탑승이 항상 우선 |
| WebGL 커서 미잠금 클릭 | 기존 클릭 잠금만, 해당 누름에서 Punch 비트 금지. 이미 잠긴 상태에서 시작한 클릭만 Punch |
| 이동·V | 기존 경로 그대로, 액션은 표현만 |

## wire 대조표

| 위치 | 이전 | 이후 |
|---|---|---|
| InputFrame.held u8 | bits0–4 Jump/Interact/Dismount/Push/FaceLook, 5–7 미사용 | bit5 Kick, bit6 Punch, bit7 Crawl |
| InputFrame counters | jump/interact/dismount 각u8 | 그대로, Dismount 재해석 없음 |
| Input 패킷 | Header10 + Seq4 + 3×8 =38B | 그대로38B, 짧은 F/클릭은 다음 30Hz 샘플까지 래치 |
| EntityRecord.flags u8 | bits0–2 Teleport/Grounded/Kinematic | bits3–4 action(0 None,1 Kick,2 Punch,3 Crawl), bits5–7 action sequence(mod8) |
| EntityRecord/Snapshot | 29B / 15+count×29 (최대711) | 길이 그대로; 클라이언트는 최신 승인 액션 비트를 보관, 새 sequence만 원샷 시작 |
| C# ValidateShape / SemariRtc.jslib | Input38, Snapshot15+29n | 길이 검사 불변, 같은 비트 대조 주석·JS bridge 회귀로 확인 |

바이트 길이/기존 의미를 바꾸지 않는 additive 비트 사용으로 protocol2 유지. 예전 클라이언트는 새 표현만 생략한다. event sequence는 8회 회전하는 제한된 표현 식별자이며 장기 전달 보장을 주장하지 않는다(링크 watchdog 유지).

## Task

1. `Core/Domain/AnimalActionRules.cs`와 EditMode 테스트: 에지, Kick 우선, Crawl 홀드, Jump/E/공중/탑승 취소, 원샷 수명·재입력 무시·순번wrap. 실제 클립 길이를 호스트에 전달하며 실패 테스트→최소 구현.
2. InputCollector/InputFrame, AnimalMotor, NetEntity, Presenter 연결: 새 held3비트·짧은 누름 래치, 호스트 순수 판정, snapshot flags로 상태/sequence 송신, 원격에서 각 원샷 한 번 재생. 기존 byte layout·물리 코드 보존. 네트워크 직렬화→Receive→Animator 테스트.
3. `AgentScripts/ApplySemariActionAnimations.cs`: 9개 FBX의 Humanoid/sourceAvatar·loop·root설정 확인, Playable 9점 Hips 수평 drift 측정(2cm). XZ Bake 상태에서 2cm 초과 클립만 해제 측정 후 수평 이동이 줄어드는 설정 선택(기존 Kick 예외 판단과 동일); 원본 FBX 바이트 보존. 공용 Kick/Punch/Crawl 상태와 Crawl bool·종료 전이(원샷은 승인 snapshot 변경 때 Animator.Play로 정확히 한 번 진입), Dog/Cat override 신규 및 Hamster override 확장. 기존 orderedInterruption 전부 보존, 신규 전이는 false. 원샷 exitTime·공중/탑승 중단·Crawl 종료 정의.
4. HUD/도움말의 F·좌클릭·C 안내를 갱신. 기존 햄스터 계약의 슬롯 수/파라미터 기대값을 액션 추가분만 확장. asset 계약·3동물 원격 표현 PlayMode 추가.
5. 동일 Editor 컴파일0·전체 EditMode·PlayMode·JS bridge 관련 검사 및 Editor 액션 포즈 PNG. 초기/최종 diff/hash, 자동 import 변경은 목록만 보고. 첫 실패와 최종 결과를 분리 기록한다.

## 예정 파일 경계

Core AnimalActionRules(new), Input/SemariInputCollector, Wire/InputFrame·EntityRecord(enum 주석), Level/AnimalMotor·NetEntity·AnimalAnimationPresenter, LevelHudViewModel, SemariRtc.jslib(길이 불변 설명); 기존 테스트/신규 ActionRules·ActionAnimation 테스트; AgentScripts/ApplySemariActionAnimations(new); 공용 controller·Hamster override·Dog/Cat override(new)·동물 prefab Animator 참조 및 승인9개 FBX.meta. 변경별 실제 목록은 완료 시 부록으로 고정한다.

## 위험·검증 경계

표현 동기화의 소스/왕복/원격 Animator 검증을 수행하되 실제 3인 접속은 not_run이다. root drift는 실제 측정으로 결정하며 threshold를 완화하지 않는다. 모션이 물리 이동을 만들지 않도록 applyRootMotion=false 유지. 렌더 설정 최적화 변경은 not_applicable. 이전 컨트롤러 전이·직렬화 식별자는 보존한다.

## 적용 결과와 측정

- 구현: 공용 Kick/Punch/Crawl 세 상태, Crawl bool 하나, Dog/Cat override 신설 및 기존 Hamster override에 액션 세 슬롯 추가. 원샷은 snapshot의 kind/sequence 변경 때만 Animator.Play 진입하고 클립 길이로 host 수명을 정한다. 기존 전이 18개 블록의 직렬화 바이트가 같으며 orderedInterruption을 보존했다. 새 전이만 false다.
- HUD: 기존 E 대상 안내 아래 F/좌클릭/C 줄을 추가하고 Level01 prompt 높이를80→112로 Unity API builder에서 변경했다. Dog/Cat prefab은 Animator controller 참조 한 줄씩만 변경, Hamster prefab·collider·물리·속도 설정은 불변이다.
- Root 측정: 현재6000.6.9f1, 현재 prefab scale에서 9시점 Manual PlayableGraph Hips XZ 최대값(m). Bake=true 기준 2cm 초과분만 false를 비교하고 작은 쪽을 선택했다. 원본 FBX9개 SHA-256은 전후 동일하다.

| 동물/액션 | Bake true | Bake false | 채택 | 최종(m) |
|---|---:|---:|---|---:|
| Dog/Kick | 0.073027 | 0.132616 | true | 0.073027 |
| Dog/Punch | 0.031969 | 0.029548 | false | 0.029548 |
| Dog/Crawl | 0.046757 | 0.019007 | false | 0.019007 |
| Cat/Kick | 0.095453 | 0.196045 | true | 0.095453 |
| Cat/Punch | 0.042003 | 0.041404 | false | 0.041404 |
| Cat/Crawl | 0.060697 | 0.027783 | false | 0.027783 |
| Hamster/Kick | 0.022449 | 0.037656 | true | 0.022449 |
| Hamster/Punch | 0.023105 | 0.019783 | false | 0.019783 |
| Hamster/Crawl | 0.058193 | 0.007855 | false | 0.007855 |

2cm는 설정 비교를 시작하는 기준이며 전부 2cm 미만을 보장하는 수용 기준으로 바꾸지 않는다. Kick의 기울기·허리 동작 등 원본 자세가 남긴 XZ 이동은 Dog7.3cm/Cat9.5cm이며 Root Motion으로 물리를 움직이지 않는다.

## 검증 기록

- 순수 정책: 최초 stub에서 `Kick priority missing` 실패 후 우선순위·에지·수명·취소·커서 가드 실행 통과. EditMode에 동일 정책과 sequence wrap/금지 중 홀드 검사 포함.
- 컴파일: 같은 root의 Unity6000.6.9f1 CLI recompile 완료, errors=[]/failed=false. 관련 AgentScripts 두 개의 실제 run_script 컴파일 diagnostics 오류0.
- 전체 EditMode: 388/388, 실패0, skip0. 액션 asset/override·30Hz 래치·29B 직렬화 회귀 포함.
- JS bridge: 실제 SemariRtc.jslib 테스트 통과. 기존 fixture의 RequestRestart proto1이 현재proto2와 달라 첫 실패했으며 fixture를proto2로 갱신했다. Input action비트224를 기존38B 골든 패킷에 실었다.
- PlayMode: 최초9개 중 기존6통과/신규3 Crawl 진입 대기 실패. 원샷 Kick/Punch 수신은 그 전까지 통과; 8프레임 대기는0.06초 전이보다 짧아질 수 있어 실제 상태 진입을0.5초 제한으로 기다리는 방식으로 변경했다. 최종 결과는 아래 완료 보고로 고정한다.
- Editor preview: 실제 세 동물/세 action 클립의40% 시점 PNG3장(녹화 아님). 경로 `~/Downloads/Semari_영상_20261114_unity66/action_animations/`.
- not_run: 실제3인 접속·영상 녹화·WebGL/Standalone Player build·Unity Play 재배포·실제 브라우저 커서 잠금 클릭. 사용자 지시대로 생략했으며 입력 게이트 순수 로직/스냅숏 왕복/실제 Animator 자동화와 구분한다.
- 자동 변경: Unity 재시작/refresh에서 PNG.meta150개 발생, 목록만 외부 evidence의 automatic-png-meta.txt에 기록하며 되돌리지 않았다. 기존 .DS_Store2개와 recovered.md 보존, 커밋/푸시/Rabbit 변경 없음.
- 복구: 시작 시 PID188 Pipeline30/60초 timeout·managed update sample·접근성 timeout 확인; 코디네이터 승인 후 정확 PID188에 SIGTERM으로 정상 종료, 소유자 없는 UnityLockfile만 정리. helper CLI launch가 유지되지 않아 helper --skip-cli 정식 app fallback으로 복구했고 새 PID5625 exact root/버전/ready 확인했다. 사용자 씬/물리 입력/포커스 변경 없음.

### 최종 완료 확인

- PlayMode 최종9/9, 실패0·skip0(22.274초): 세 동물 Kick/Punch/Crawl 실제 host Apply→EntityRecord29B 쓰기/읽기→원격Receive→Animator 상태 진입, 같은snapshot 반복 수신 시 normalizedTime 증가, E취소 및 기존 idle/walk/jump/비포커스 원격 회귀.
- 최초 Crawl 실패는 고정8프레임 대기와 전이시간 차이였고, 제품 상태/조건 변경 없이 실제 상태 진입을0.5초 내 관측하는 수정으로 해결했다.
- C#/CJS/jslib/md diff whitespace 검사0. Unity가 직렬화한 controller/meta의 빈 필드 공백은 수작업 YAML 수정 금지 원칙에 따라 보존했다.
- 최종 증거: 외부 `EditMode.xml`, `PlayMode-first.xml`, `PlayMode.xml`, `imports.json`, `source-fbx-hashes-before.json`, 액션 PNG3장, `automatic-png-meta.txt`, `changed-files.txt`, `report.md`.
- 수동 Inspector 할당 없음: Dog/Cat override 참조 및 상태/import는 builder API로 연결 완료. 새 이벤트 구독 없음. 하네스 직접 재독·명시 root CLI·무포커스·사용자 변경 보존 준수; 서브 에이전트 없음(파견된 구현자 본인 수행), commit/push/build/3인녹화 없음.
