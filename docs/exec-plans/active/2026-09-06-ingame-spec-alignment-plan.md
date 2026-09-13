# 인게임 기획 일치 수정 계획

작성일: 2026-09-06 · 상태: **M1~M5 5묶음·17항목 구현 완료 / 독립 정적리뷰·최종 컴파일 확인 / 실행 품질 검증 not_run**

## 1. 목표와 현재 권한

기존 조사 17항목을 아래 5개 수정 묶음으로 정리한다. 기획과 다른 동작을 복구하되 카드 정책 변경, 유효공격3회 상자, 단일 라운드, 한국어 전용이라는 최신 사용자 결정을 우선한다. 미제공 수치·리소스를 임의로 채우지 않으며 사용자의 후속 「시작」으로 전체 계획 구현도 승인되었다. 계획자의 권한은 지정 문서 수정과 로컬 읽기에 한정된다.

| 항목 | 고정 값 |
|---|---|
| 실행 루트 | `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, `normal_checkout` |
| 기준 변경분 | 관리자가 승인 전 `git rev-parse`로 HEAD `2d85a085` 검증. 계획자는 이번 M2 조사에서 로컬 Git의 ls-tree/show/grep/cat-file 읽기만 수행; Git 변경 없음 |
| 현재 쓰기 권한 | `docs/exec-plans/active/2026-09-06-ingame-spec-alignment-plan.md` 한 파일 |
| 제품 변경 | 계획자 직접 변경은 코드·씬·에셋·테스트·설정 모두 `none`; 승인된 제품 구현은 관리자가 기존 구현자에게 파견 |
| 현재 검증 권한 | 테스트 실행 `none`; Unity·컴파일·테스트·Console·빌드·외부서비스 실행/조회 없음 |
| Editor / MCP identity | 계획자 문서 작업은 Editor 비의존, `N/A`; 직접 MCP 조회·port 변경 없음. 관리자 관측: `GW_Devpirot@57a6c328`, 위 실행 루트와 동일, Unity6000.3.19f1, ready=true, port6403 환경변경 관측. 관리자도 port를 직접 변경하지 않음 |
| 구현 담당 | 사용자 「이어서 진행」으로 Codex 대체 승인. 제품 단독 작성자: Codex `term_2d8dfb0f-185d-4be5-bdf6-06564e84b747` (M1~M5 승인 구현 완료). 기존 Gemini `term_7ffa576d-ad2a-412b-a264-8ab5691fc576`는 대기, 제품 동시 쓰기 없음. 계획자는 문서 역할·제품 쓰기 금지 유지 |
| 계획·검토 담당 | 지정 계획자 문서 작성, 관리자 독립 검토; 새 에이전트·워크트리 생성 및 자동 파견 없음 |
| 현재 결과 | 문서 컴파일 `N/A`; M1~M5 구현·관리자 독립 정적리뷰 완료, M3/M5 보조 읽기 리뷰 완료. 최종 컴파일 ready_for_tools=true/is_compiling=false/Console error0은 관리자 직접 확인·전달 결과. 계획자 직접 실행 없음. tests/runtime/씬·visual/Windows/build/lint/CI 모두 `not_run`; CI/Approve/Merge/Done 전환 금지 |

하네스 `.agents/AGENTS.md` 직접 재독 및 Core/Optimization/Profile 적용. 계획 위치는 `.agents/docs/exec-plans/README.md`를 따른다. graphify 기존 `graphify-out/graph.json`의 관련 노드·연결을 먼저 조회했으며 재생성하지 않았다. graph 기준 커밋은 `2d85a0853a9dfb59f89528c33d49333d9034c17f`이고, 변경 후보 근거는 실제 로컬 코드·직렬화 읽기 및 관리자 제공 조사 결과다. Karpathy·ponytail·writing-plans를 적용하되, 스킬의 기본 구현·테스트·커밋·위임 절차는 이번 권한에 포함하지 않는다.

## 2. 확정 프로필과 역할 경계

| 설정 | 값 / 적용 방식 |
|---|---|
| confirmation_status | `confirmed` |
| Unity / 플랫폼 | `6000.3.19f1` / Windows |
| architecture | MVVM: View는 입력·표시, ViewModel은 표시 상태와 이벤트 조정, 기존 게임/인벤토리 모델이 권위 상태 소유 |
| dependency_injection | VContainer: 기존 주입 경로 재사용, 단일 구현용 인터페이스·새 서비스 계층 추가 금지 |
| async / animation / rendering | UniTask / DOTween / URP 유지; 새로운 비동기·애니메이션·렌더링 체계 추가 없음 |
| `${source_root}` | `Assets/_Game` |
| `${test_root}` | `Assets/_Game/Tests`, 기존 Editor 검증 코드는 `Assets/_Game/Scripts/Editor` |

이하 `S/`는 `${source_root}/Scripts/`, `D/`는 `${source_root}/Data/`, `P/`는 `${source_root}/Prefabs/`, `T/`는 `${source_root}/Tests/`를 뜻한다. 표의 경로는 이 접두사를 치환한 정확한 후보 경로다. 제품 구현은 사용자 승인 상태다. 후보 파일은 관리자 인계 범위에 따라 기존 구현자가 수정하며, 계획자의 이번 쓰기 권한은 계획 문서 한 개뿐이다.

| 클래스 | 선택 프로필의 역할과 책임 |
|---|---|
| PlayerInteractionController / PlayerInteractionStateLogic | 네트워크 입력 소비·상호작용 조정 / 순수 상태 전이. 신구 입력 모두 공유 성공 지점으로 수렴 |
| SimpleNetworkPlayerController / PlayerKickLogic / NetworkCharacterBridge | 권위 이동·충격 수용 / 킥 대상 판정 / 로컬 카메라 표시 |
| PlayerInventory / HotbarItemPolicy / EmojiStartingLoadoutData | 네트워크 소유 상태 / 슬롯 정책 / 검증 가능한 시작 구성 |
| RoundClueDistributor / GameManager / LabItemDestructible | 단서 배정 / 라운드 권위 조정 / 유효 파괴 사건 처리 |
| InGameHUDViewModel / RoundResultViewModel / 각 View | 모델 상태를 UI에 전달 / 표시·입력 바인딩. View에서 추첨·재화 계산·장면 전이 직접 수행 금지 |

기존 공개 시그니처와 호출자를 보존하는 최소 변경을 우선한다. 새 직렬화가 필요한 카드 수명 보존은 명시적인 예외다. private `m_`, UI 콜백 `func_`, 프로젝트 한국어/XML 주석 및 작성자 규칙을 따른다. 가변 public static 상태와 불필요한 DI 등록을 추가하지 않는다.

## 3. 확정 정책과 관리자 기술설계

사용자 정책 답변은 확정되었다. D1/D3/D4/D5의 기본 정책은 확정이다. 추가 원문에서 빠진 방향3종·색상3종은 관리자 결정으로 기존 Weight 유지 기본안을 적용한다. 이를 사용자 확정 답변으로 기록하지 않으며 전체 카드 변경 승인을 다시 묻지 않는다. **정책 확정에 이어 사용자가 「시작」으로 전체 계획 구현을 승인했다. 현재 M1~M5 5묶음·17항목 구현과 관리자 독립 정적리뷰, M3/M5 보조 읽기 리뷰 및 동일 Editor 최종 컴파일이 확인되었다. 실행 품질 검증은 별도이며 모두 not_run이다. 계획자는 구현하지 않는다.** D2 수명 보존 저장, 캐릭터 식별 연결, 한국어 키 테이블의 기술 선택은 관리자가 설계·검토하며 같은 정책을 사용자에게 반복 질문하지 않는다. 추가 파일은 기존 승인 목록 확정 원칙을 따른다.

| 구분 | 확정 정책 / 관리자 기술설계 | 적용 항목 |
|---|---|---|
| D1 카드 제품 계약 — 정책 확정 | 초기 !217/Right214/Check202 각5장·종류당 최대9장·Bad200 보존. 드롭 풀은 현행17종+!217의 **18종 전체**다. 기획 명시 비중은 적용하고 미기재 방향3종/색상3종은 기존 Weight 유지 기본안(방향 각7/색상 각10)으로 진행한다. 18종 풀과 생성기의 각 card.Weight 소비는 관리자 기술 결정이며, 미기재 비중 유지는 사용자 답변 확정으로 기록하지 않는다. 19종 전체 복원·테스트 삭제 없음. | 05, 06, 15; 관리자 기본안 적용 |
| D2 카드별 부착 수명 — 관리자 기술설계 | 종류당 슬롯 내부에 최대9개 카드의 RecoveryCount를 고정 용량으로 저장하고 획득순으로 소비하는 기본 설계를 사용한다. 새 네트워크 직렬화 필드·복제 용량·초기화·투척/회수 호출자를 함께 검토한다. ItemID만 합치거나 min/max로 수명을 덮어쓰지 않는다. 반복 사용자 정책 결정 대상이 아니며 구현은 승인된 범위와 관리자 인계에 따른다. | 06, 05 지급 |
| D3 상자·물리 — 파괴 정책 확정 | 사용자 답변은 상자를 약3번 공격해 파괴하는 방식이다. 계획 목표는 **피해량 HP 대신 유효공격3회**다. 최종 기술정책은 LabItemData.HitsToDestroy에서 상자 ID1141/1142에 고정3을 반환하며 별도 직렬화 횟수 필드·불변값 검증을 두지 않는다. 일반/강공격을 각각1회로 세는 것은 관리자 기본안으로 표시한다. 단순 충돌·중복 전달은 공격 횟수로 추가하지 않는다. 웅크리기 전방량·외력 감쇠 등 미제공 수치는 기존 규칙을 우선해 관리자가 별도 기술 검토하며 임의 숫자를 채우지 않는다. | 08; 03/04/14 기술 검토 |
| D4 단일 라운드·결과 — 정책 확정 | 일단 한 라운드만 운영하고 결과 후 기존 로비로 돌아간다. NEXT STAGE 노출과 로비 오연결을 제거하며 남는 컨트롤은 비활성화한다. 다음 맵·다음 라운드 전이·재화 이월 설계는 제외한다. 개인재화는 기존 결과 데이터 의미를 보존하고 실제 스폰 선택→결과 캐릭터 식별 연결은 관리자 기술설계로 확정한다. PlayerId를 캐릭터 index로 추정하지 않는다. | 10, 11 |
| D5 한국어 키 해석 — 정책 확정 | 한국어만 지원하며 이름 키 해석은 유지한다. 한국어 해석이 없는 키는 **한국어 이름 fallback**을 관리자 기본설계로 사용한다. Lab21개는 기존 이름, 카드18종(!217 포함)은 관리자 번역 기본안을 사용한다. 키/한국어 값/기존 이름 보존 방식과 최소 테이블 저장 방식은 관리자 기술 선택이다. 새 범용 로컬라이징 체계, 다국어·언어전환, 신규 패키지 자동 설치는 제외한다. | 16 |

현행 HEAD `2d85a085` 제목은 관리자 제공으로 `feat: 이모지 카드 단일 수량(MaxStack=1) 스택 규칙 및 투척·회수 생명주기 계약 적용`, 이전 `103c67be`는 이모지카드17종 리소스 교체다. 05·06은 **최신 코드 계약에서 문서 계약으로의 제품 정책 변경**이며 이 방향은 사용자 확정이다. 실제 복원·제품 수정은 승인된 범위에서 지정 구현자가 수행하며 계획자는 읽기 전용으로 조사한다.

## 4. 17항목 대응표

`확정 차이`는 정적 코드/직렬화 또는 관리자 조사로 확인한 차이라는 뜻이다. 런타임 재현 완료를 뜻하지 않는다. 17개 기존 차이 기록을 유지하되08은 사용자 변경3회 목표,10은 단일 라운드 범위 변경을 적용한다. 기획 출처는 사용자 전달 발췌와 관리자 확정 내용이며 외부 원문 추가 조회는 하지 않았다.

| ID | 목표와 현재 근거 | 분류 / 중요도 | 묶음 / 게이트 | 완료 판정 핵심 |
|---|---|---|---|---|
| 01 | 리뉴얼: 손에 든 대상·조준 대상 모두 홀드 저장/조기 해제 취소. `S/03_Player/PlayerInteractionController.cs:403`~410은 소지 대상을 즉시 HandleStoreInBag로 저장 | 확정 차이 / 높음 | M1 | 양쪽 대상 동일 홀드·취소, 한 번만 저장 |
| 02 | 잡기는 키 홀드. 같은 파일 `:427`~435 즉시 HandleInteract와 `S/03_Player/Logic/PlayerInteractionStateLogic.cs:152`의 250ms windup 해제 처리가 불일치 | 확정 차이 / 높음 | M1 | 250ms 전후 놓기 모두 잔류 획득/잠금 없음 |
| 03 | pages/9207809: 웅크린 채 점프·시선 가능, 카메라 약간 앞으로. `S/03_Player/SimpleNetworkPlayerController.cs:336` 점프 차단, `S/03_Player/NetworkCharacterBridge.cs:535` 높이만 변경 | 확정 차이 / 중간 | M1 / 물리 기술검토 | 웅크린 점프·전방 카메라, 천장검사·낮은 콜라이더 유지 |
| 04 | 발차기로 플레이어도 날림. `S/03_Player/Logic/PlayerKickLogic.cs:128`~147 Rigidbody 경로이며 플레이어는 CharacterController, prefab 킥 마스크 64 | 확정 차이 / 높음 | M1 / 물리 기술검토 | 다른 플레이어에 권위 외력 전달, 자기 타격·중복 타격 없음 |
| 05 | 시작 `! → ✓` 각 5장. `D/Items/EmojiStartingLoadout.asset`은 Bad/Right/Check 각1, `S/04_Items/EmojiStartingLoadoutData.cs` 검증도 각1 계약 | 기존 제품 계약 충돌·변경 정책 확정 / 높음 | M2 / D1 확정·D2 기술설계 | !217/Right214/Check202 각5, 지급/재진입 중복 없음 |
| 06 | 종류당 한 슬롯·최대9. `S/03_Player/PlayerInventory.cs:361` 이하 같은 ID+RecoveryCount별 병합 후 빈 슬롯 사용, 현재 카드 maxStack1 | 기존 제품 계약 충돌·변경 정책 확정 / 높음 | M2 / D1 확정·D2 기술설계 | 9장 상한·중복 종류 슬롯 없음·개별 수명 보존 |
| 07 | 무작위 단서. `S/00_Systems/RoundClueDistributor.cs`는 정렬된 플레이어 순서에 고정 배정 | 확정 차이 / 중간 | M3 | 서버가 라운드당 한 번 무작위 배정, 내용·배정수 보존 |
| 08 | 원기획 pages/14319620은 별도 HP/내구도 없음. 현재 `S/04_Items/Lab/LabItemDestructible.cs:64` 누적 차감, LabCrate HP100. **사용자 변경 목표: 피해량 HP 대신 유효공격3회로 파괴** | 기존 차이 기록 유지·사용자 목표 변경 / 높음 | M4 / D3 확정 | 1·2회 생존,3회 파괴; 일반/강공격 각각1회는 관리자 기본안; 중복 드롭 없음 |
| 09 | pages/15269890 일반상자 중력1. `D/Items/Lab/LabCrate.asset:24`는 .7, 적용 prefab도 .7 | 확정 차이 / 중간 | M4 | 데이터·적용 prefab 중력1, 재생성 후 유지 |
| 10 | 원기획 NEXT STAGE와 달리 `S/06_UI/InGame/RoundResultView.cs:382`는 로비 콜백 바인딩. **사용자 범위 변경: 단일 라운드, 결과 후 로비** | 기존 차이 기록 유지·단일 라운드로 범위 변경 / 높음 | M5 / D4 확정 | NEXT STAGE 노출·로비 오연결 제거/비활성, 명시적 로비 복귀1회; 다음 맵·재화 이월 제외 |
| 11 | 결과 개인재화·캐릭터 및 실패화면 RESULT 버튼으로 상세결과 진입. `S/06_UI/InGame/RoundResultViewModel.cs:93`~124 DTO 생성, View는 항목 미표시. 관리자 정정에 따라 제목 변경이 아닌 RESULT 버튼 전이 구현을 요구 | 확정 차이·매핑은 관리자 기술설계 / 높음 | M5 / D4 기술설계 | 실제 참가자별 승인 재화·캐릭터 표시, RESULT 버튼→VM 이벤트→상세결과패널 전이·복귀·중복클릭 처리 |
| 12 | 피드 집계 2초. `S/06_UI/InGame/InGameHUDViewModel.cs:42` 집계 간격1초, `:447` FlushEmojiFeed | 확정 차이 / 낮음 | M3 | 집계 간격2초, 즉시 지도 이벤트·표시 수명과 구별 |
| 13 | 단서 펼치기. `S/06_UI/InGame/InGameHUDViewModel.cs:222`에서 전체 단서를 포함한 기존 formatter 문자열을 전달하지만 CluePanel 펼침 상태·잠긴 커서용 입력 없음 | 조사 확인 차이 / 중간 | M3 | 자신의 보유 단서 전체 펼침/접기, 타인 정보 미노출 |
| 14 | pages/1179649: 대상이 받는 중력이 작을수록 강하게 밀림. `S/03_Player/SimpleNetworkPlayerController.cs:509`는 미는 플레이어 GravityScale 사용 | 확정 차이 / 높음 | M1 / 물리 기술검토 | 대상 실제 중력 기준, 고정중력 예외 반영·월드 불이동 |
| 15 | 카드별 가중치. `D/Items/Lab/LabEmojiDropTable.asset` 14개 entry 전부1, `S/Editor/Items/Lab/LabItemAssetBuilder.cs:693`도1로 재생성 | 확정 차이·기획 가중치 정책 확정 / 중간 | M2 / D1 확정 | 18종 전체·각 card.Weight가 생성기·에셋 일치, 미기재6종 기존 Weight 유지, 경계 추첨 정확 |
| 16 | pages/14319620: 이름 로컬라이징 키. `S/04_Items/ItemData.cs:36` ItemName을 `S/04_Items/ItemPickup.cs:308` GetInteractText가 직접 표시 | 확정 차이·한국어 키 기술설계 / 중간 | M4 / D5 확정 | 한국어 키 해석·기존 한국어 이름 fallback 일관 |
| 17 | pages/40173570: 잡기·가방 넣기 성공 SFX. `S/03_Player/PlayerInteractionController.cs:1644` 획득 경로와 `:1175` 저장 경로는 성공 SFX 누락 | 확정 차이 / 중간 | M1 | 각 성공에 기존 SFX 1회, 실패·취소·중복호출 0회 |

## 5. 수정 묶음과 실행 순서

전체 제품 구현은 사용자 승인으로 시작되었으며 현재 M1~M5 5묶음·17항목 구현과 관리자 독립 정적리뷰, M3/M5 보조 읽기 리뷰 및 동일 Editor 최종 컴파일이 확인되었다. 실행 품질 검증은 별도이며 모두 not_run이다. 테스트는 not_run이며 CI/Done으로 표시하지 않는다. 정책 답변은 확정이며 기본 순서는 **M1 → M2 → M3 → M4 → M5**다. 관리자는 각 묶음 인계에서 기술설계와 정확한 추가 파일 목록을 확정한다. 현재 제품 쓰기는 대체 Codex 한 명이 수행하고, 관리자 검토만 완료된 변경 묶음을 기준으로 병행한다.

### 실행 체크리스트 — 사용자 승인 반영

사용자 「시작」으로 전체 계획 승인. 아래 진행 상태는 관리자 전달 사실 기준이며 완료 증거를 대신하지 않는다. 검수와 컴파일은 별도 기록하고 테스트는 실행 권한 `none`으로 `not_run`을 유지한다.

| 묶음 | 구현 상태 / 완료 체크 | 관리자 검수 | 제품 컴파일 | 테스트 |
|---|---|---|---|---|
| M1 | [x] 수정본 완료보고 | [x] 수정본 독립 정적검수 완료 (관리자 제공) | [x] 동일 Editor 재컴파일 ready=true/error0 확인 (관리자 제공) | not_run — CI/Done 아님 |
| M2 | [x] 코드·에셋·회귀 정의 구현 완료보고 | [x] 관리자 독립 정적리뷰 완료 | [x] LogType 충돌2줄 수정 후 동일 Editor refresh compile+domainreload, ready=true/Console error0 (관리자 직접 확인·전달) | not_run — CI/Done 아님 |
| M3 | [x] 13파일 구현 완료보고 | [x] 관리자 독립리뷰·보조리뷰 완료 | [x] 동일 Editor compile/domainreload, ready=true/Console error0 확인 (관리자 제공) | not_run — CI/Done 아님 |
| M4 | [x] 구현 완료보고 — 상자 ID별 고정3회·한국어39개 연결 | [x] 관리자 독립리뷰 완료 | [x] 초기 import OnValidate 오류1건 수정 후 최종 compile/domainreload ready=true/Console error0 (관리자 제공) | not_run — CI/Done 아님 |
| M5 | [x] 결과 데이터·한국어 표시·버튼·설정 닫기 입력 보호 구현/저장 완료 | [x] 관리자 독립 정적리뷰·보조 읽기 리뷰 완료 | [x] 최종 refresh compile/domainreload ready_for_tools=true/is_compiling=false/Console error0 (관리자 직접 확인, 2026-09-06 KST) | not_run — CI/Approve/Merge/Done 아님 |

### 최종 기록 — 2026-09-06 KST

**구현 체크:** M1~M5 5묶음·17항목 구현 완료. 관리자 독립 정적리뷰 및 M3/M5 보조 읽기 리뷰 완료. M5 최종 refresh compile/domainreload는 관리자가 exact `GW_Devpirot@57a6c328`, root `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, Unity `6000.3.19f1`에서 직접 확인했다. 결과는 `ready_for_tools=true`, `is_compiling=false`, `Console error0`. 계획자는 전달받은 결과를 기록했으며 Editor/Console을 직접 실행·조회하지 않았다.

**실행 품질 체크(구현 체크와 별도):** 테스트·런타임·씬 검증·시각·Windows·build·lint·CI는 모두 `not_run`. 직렬화 저장/정적 연결 확인과 컴파일은 실제 화면 또는 Windows 검증 완료를 뜻하지 않는다. **CI/Approve/Merge/Done 상태 전환 및 완료 폴더 이동 금지**. 아래 세부 실행 명세의 미체크 항목은 실행 완료로 일괄 처리하지 않는다.

최종 저장 내용: M4는 `LabItemData.HitsToDestroy`에서 ID1141/1142에 고정3을 사용하며 새 직렬화 횟수 필드가 없다. 한국어39개(Lab21+카드18) 연결 완료. M5는 한국어 `탈출 실패`, 실제 캐릭터 이름·IsEscaped·개인재화 표시 및 결과 보기/뒤로/로비 버튼 연결 저장 완료. 추가 M5 승인 파일 `S/06_UI/SettingsUI/SettingsView.cs`는 기존 resolver로 `PauseMenuLogic.IsInputBlocked`를 확인하는 guard를 넣어 설정창 닫기의 커서 재잠금 회귀를 수정했다.

남은 범위 한계: 비중 미기재 방향3종 Weight7·색상3종 Weight10 유지와 카드 개별 한국어 명칭은 관리자 기본안이다. 일반 Prop의 원문 미확인·기존 이름 fallback 한계를 유지하며 일반 Prop 전체 번역 완료로 표현하지 않는다. 실제 화면/Windows 검증 완료도 주장하지 않는다. 인게임 규칙 범위 밖 dirty는 보존했고 커밋·외부 쓰기 없음(관리자 최종 전달). 계획자는 이번 지정 문서만 수정했다. 문서 compile=N/A, 하네스 직접 재독·역할/쓰기 범위 준수.

M1 검수 기록(관리자 전달): invalid NetworkBehaviour 접근, 접지 킥 수직힘, 빈껍데기 테스트3건의 수정본 정적검수가 완료되었다. 동일 대상 Editor에서 재컴파일 후 ready=true/error0도 확인되었다. 계획자는 Editor/Console을 조회하거나 결과를 독립 재검증하지 않았다. 테스트 실행은 not_run이며 정적검수·컴파일 확인을 완료 CI/Done으로 승격하지 않는다. M2 초기 파견은 패킷 읽기 후 제품 수정 전에 quota로 차단되었으며, 아래 최종 대체 구현자가 이후 구현을 완료했다.

M2 구현자 교체 기록(관리자 전달): 기존 Gemini는 quota 오류 `8f288fb7-a63a-41c1-8e2f-a3fe7a6c239a-626`로 제품 수정 전에 중단되었다. 사용자 「이어서 진행」 승인 후 첫 대체 터미널 `term_b7b6bfe5-7fe1-4a39-9381-47071f236210`도 기본 프로필 quota로 제품 미수정이었다. **현재 최종 제품 단독 작성자는 Codex `term_2d8dfb0f-185d-4be5-bdf6-06564e84b747`**이며 관리자와 같은 `CODEX_HOME=/Users/woodenshield/.codex2` 실행 프로필과 `gpt-6-astra`를 계승했다. 같은 구현자가 M2~M5를 이어서 구현 완료했다. 앞선 두 구현 터미널은 대기하며 동시 제품 쓰기 없음. 이 실행 설정은 관리자 제공 사실이며 계획자가 설정/인증/터미널을 변경한 것이 아니다. 계획자는 문서 역할·제품 쓰기 금지를 유지하고 M1 정적검수/compile 완료·tests not_run을 보존한다.

M2 완료·M3 파견 기록(관리자 전달): M2 코드/에셋/회귀 정의 구현과 관리자 독립 정적리뷰 완료. 새 테스트의 LogType 충돌2줄 수정 후 exact `GW_Devpirot@57a6c328`, 물리 root `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, Unity `6000.3.19f1`에서 refresh compile+domainreload 후 ready=true 및 Console error0을 관리자가 직접 확인했다. 계획자는 이 증거를 전달받아 기록했으며 Unity/Console을 직접 조회하지 않았다. 테스트 정의의 컴파일은 테스트 실행을 뜻하지 않는다. 테스트·런타임·시각·Windows·build는 모두 not_run이다. 이어서 관리자는 동일 `term_2d8dfb0f-185d-4be5-bdf6-06564e84b747` 구현자에게 M3 9필드 패킷을 파견했다. 당시 M3 구현 완료/검수/컴파일은 미확인이었으며 후속 완료 기록은 아래와 같다.

M3 완료·M4 파견 기록(관리자 전달): M3 13파일 구현과 관리자 독립리뷰·보조리뷰 완료. exact `GW_Devpirot@57a6c328`, 물리 root `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, Unity `6000.3.19f1`의 동일 Editor에서 compile/domainreload 후 ready=true 및 Console error0을 확인했다. 컴파일 증거는 관리자 제공이며 계획자가 Editor/Console을 조회한 결과가 아니다. 보조 정적리뷰에서는 지정 제품 diff의 확정 기능 결함이 없었으며 테스트 정의는 검토 범위에서 제외했다. 추가 승인 파일 `Assets/_Game/Tests/EditMode/GW_Devpirot.EditMode.Tests.asmdef`의 변경 범위는 **이미 설치된 InputSystem 참조1개 추가만**이며 신규 패키지 설치나 다른 설정 변경을 승인한 것이 아니다. 테스트·런타임·시각·Windows·build는 모두 not_run이고 CI/Done으로 승격하지 않는다.

M4는 동일 제품 단독 작성자 `term_2d8dfb0f-185d-4be5-bdf6-06564e84b747`에게9필드 패킷을 파견했다. 관리자 전달에 따르면 Orca 종료 후 재실행으로 draft 패킷 제출을 복구했다. 계획자는 Orca/터미널을 조작하지 않았고 제품 파일도 수정하지 않았다. 당시 M4 구현 완료/리뷰/컴파일은 대기였으며 최종 확인은 아래 후속 기록을 따른다.

M4 완료·M5 파견 기록(관리자 전달): M4 독립리뷰 및 한국어39개 연결 완료. 초기 import에서 OnValidate 오류1건이 발생했고, 불변 설정의 중복을 제거한 뒤 same `GW_Devpirot@57a6c328`, 동일 물리 root `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, Unity `6000.3.19f1`에서 최종 compile/domainreload 후 ready=true 및 Console error0을 확인했다. 이는 관리자 제공 증거이며 계획자는 제품·Editor·Console을 추가 조회하지 않았다.

최종 상자 정책은 **LabItemData.HitsToDestroy가 ID1141/1142에 고정3을 반환**하는 방식이다. 별도 직렬화 횟수 필드/그 불변값 검증은 제거했고 상자 직렬화 m_hitsToDestroy를 사용하는 구현이 아니다. 공격 누적 런타임 상태까지 제거했다는 의미는 아니다. 한국어 연결은 Lab21개 기존 국문+카드18개 관리자 번역 기본안이며 카드 개별 명칭을 사용자 지정으로 승격하지 않는다. `T/EditMode/Items/EmojiStartingLoadoutTests.cs`의 영문 기대값3개를 한국어로 바꾸는 수정도 추가 승인되어 반영되었다. 테스트 정의 수정·컴파일 확인은 테스트 실행이 아니며 tests/runtime/visual/Windows/build는 모두 not_run이다.

이어서 관리자는 동일 제품 단독 작성자 `term_2d8dfb0f-185d-4be5-bdf6-06564e84b747`에게 M5 9필드 패킷을 파견했다. 당시 M5 구현 완료/독립리뷰/컴파일은 대기였으며 아래 최종 기록으로 갱신한다.

계획 문서 변경 compile=N/A. 계획자는 제품 컴파일·테스트·Unity를 실행하지 않는다. 기존1라운드·한국어 전용·상자 유효공격3회 정책과 공유 PlayerInteractionController/GameScene 순차 수정 원칙을 유지한다.

### M1. 입력·플레이어 물리·성공 SFX — 01, 02, 03, 04, 14, 17

| 구분 | 정확한 후보 파일 |
|---|---|
| 입력 | `S/03_Player/PlayerInteractionController.cs`, `S/03_Player/Logic/PlayerInteractionStateLogic.cs` |
| 이동·킥·카메라 | `S/03_Player/SimpleNetworkPlayerController.cs`, `S/03_Player/Logic/PlayerMovementLogic.cs`, `S/03_Player/Logic/PlayerKickLogic.cs`, `S/03_Player/NetworkCharacterBridge.cs` |
| 적용 prefab | `P/Player.prefab`, `P/Players/Player_Cat.prefab`, `P/Players/Player_Dog.prefab` |
| 기존 focused 테스트 | `T/EditMode/PlayerInteractionStateLogicTests.cs`, `T/EditMode/PlayerMovementLogicTests.cs`, `T/EditMode/PlayerKickLogicTests.cs` |

- [ ] **공유 입력 경로 수정:** `ProcessPressedInput`의 즉시 획득/저장과 상태 머신 명령 경로를 동일한 권위 작업으로 수렴한다. 기존 `ProcessBagStoreHoldServer`의 타겟 식별·타이머·release latch와 `CompleteSuccessfulBagStore(NetworkId storedTargetId, bool targetWasHeld)`를 재사용한다. 소지품 여부로 홀드 완료를 우회하지 않고, 타겟 변경/해제/실패는 진행을 취소한다. `HandleInteract`와 `AcquireNearestTarget` 중 한 경로만 별도로 고치는 패치는 허용하지 않는다.
- [ ] **성공 부수효과 단일화:** 잡기 성공과 저장 commit 성공 지점에서 기존 `RPC_PlayPickupSFX`·`RPC_PlayBagStoreSFX`를 각각 한 번 호출한다. 상태 머신 호출/구 입력 호출이 중복 재생하지 않도록 기존 호출을 정리한다. 입력 입력값만 보고 소리를 재생하지 않는다.
- [ ] **웅크리기 수정:** 점프의 `!IsCrouching` 차단을 제거하되 grounded·movement lock과 `CanStandUp`을 유지한다. 기존 DOTween 카메라 이동에 승인된 전방량을 반영하고 취소/복귀 시 누적되지 않게 한다. 잡기·킥 시 웅크림 해제, 피격 시 웅크림 유지 규칙을 상태 머신과 같이 확인한다.
- [ ] **밀기·킥 수정:** `OnControllerColliderHit`에서 대상의 실제 중력(전역/계수/고정 예외)을 읽어 기존 역비례 정책에 전달한다. CharacterController 플레이어에는 기존 컨트롤러가 소비하는 서버 권위 외력을 최소 추가한다. Rigidbody로 캐릭터를 전환하지 않는다. 킥은 기존 중복 대상 제거·자기 제외·힘을 재사용하고 플레이어 수신 경로와 prefab 마스크를 함께 맞춘다. 월드/kinematic 제외를 유지한다.
- [ ] **승인 후 확인:** 순수 상태 테스트만으로 02·17을 통과 처리하지 않는다. 실제 `ProcessPressedInput`→획득/저장 성공 소비 경로를 Windows 재현으로 확인한다. 기존 PlayerKickLogicTests의 실제 ExecuteKick, self/dedup 검증을 확장하고 이동 테스트에 대상 중력·고정중력 경계를 추가한다. 최종 적용 Player/Cat/Dog를 모두 확인한다.

**적용 근거:** GameScene의 플레이어 참조 GUID는 Player `4f6278506903fc14f873eb62985e212d`, Cat `91484e84598f2492aa70c682ee584ffe`, Dog `3138407b874c144adb7c6dcfb5ce42d1`. Cat의 CharacterController와 이동 컴포넌트는 prefab `:235`, `:269`, 킥 마스크는 `:286`; Dog는 `:1213`, Player는 `:96`에 마스크64. 현재 layer0 플레이어가 Rigidbody 킥 경로만으로 날아간다고 간주하지 않는다.

**완료 조건:** 01/02/17의 공통 성공/취소 경로가 정적 검토되고, 승인 후 Host/Client 양쪽에서 잔류 잡기·즉시 저장·SFX 중복 없이 재현된다. 03/04/14는 승인 수치와 실제 플레이어 적용 검증까지 완료되어야 한다. 미제공 물리 수치는 관리자 기술 검토로 남기고 미실행 재현은 `not_run`이다. 확정된 상자 파괴 정책을 다시 답변 대기로 돌리지 않는다.

### M2. 카드 계약·수명 보존 스택·드롭 — 05, 06, 15

| 구분 | 정확한 후보 파일 |
|---|---|
| 지급·인벤토리 | `S/04_Items/EmojiStartingLoadoutData.cs`, `S/03_Player/PlayerInventory.cs`, `S/03_Player/Logic/HotbarItemPolicy.cs`, `D/Items/EmojiStartingLoadout.asset` |
| 카드 상태·투척·회수 | `S/04_Items/InventoryItem.cs` (현재 INetworkStruct: ItemID/Amount/RecoveryCount), `S/05_Projectiles/EmojiProjectile.cs`, `S/04_Items/ItemPickup.cs`, `S/03_Player/PlayerInteractionController.cs` — 관리자 직접 확인 후보 |
| 카드 계약·등록 | `S/04_Items/EmojiCardData.cs`, `D/Items/ItemDatabase.asset` — 계약/등록 변경이 실제 필요한 경우만 |
| 드롭 생성 | `S/Editor/Items/Lab/LabItemAssetBuilder.cs`, `D/Items/Lab/LabEmojiDropTable.asset` |
| 재사용 알고리즘 | `S/04_Items/Lab/WeightedEmojiDropTable.cs` — 기존 Entry/TryDraw/DrawMany 재사용, 새 추첨기 작성 없음 |
| 기존 focused 테스트 | `T/EditMode/Items/EmojiStartingLoadoutTests.cs`, `T/EditMode/HotbarItemPolicyTests.cs`, `T/EditMode/Items/EmojiCards17ReplacementContractTests.cs`, `T/EditMode/Items/LabWeightedDropTests.cs`, `T/Tests/InventoryLogicPrecisionTest.cs` |

현행 카드 에셋의 정확한 후보는 다음과 같다. 기획 기준으로 관리자가 매핑한 집합만 승인된 구현 범위에서 변경하며, 아래 목록 자체가 19종 전체 복원 승인이 아니다.

| 기존 디렉터리 | 현재 에셋 파일명 |
|---|---|
| `D/Items/EmojiCards/` | `Emoji_200_Bad.asset`, `Emoji_201_Bell.asset`, `Emoji_202_Check.asset`, `Emoji_203_ColorBlue.asset` |
| `D/Items/EmojiCards/` | `Emoji_204_ColorRed.asset`, `Emoji_205_ColorYellow.asset`, `Emoji_206_Downward.asset`, `Emoji_207_Good.asset` |
| `D/Items/EmojiCards/` | `Emoji_208_Hmm.asset`, `Emoji_209_Num1.asset`, `Emoji_210_Num2.asset`, `Emoji_211_Num3.asset` |
| `D/Items/EmojiCards/` | `Emoji_212_Num4.asset`, `Emoji_213_Police.asset`, `Emoji_214_Right.asset`, `Emoji_215_Upward.asset`, `Emoji_216_Watch.asset` |

- [ ] **계약 승격 기록:** 초기 !217/Right214/Check202 각5장·종류당9장·확인된 기획 비중을 적용한다. `D/Items/EmojiCards/Emoji_00_Exclamation.asset`와 meta를 역사에서 최소 복원하되 ID를217로 변경하고 기존 Bad200은 보존한다. LegacyEmojiCardGuids와 ProjectOwnedConsumers_ContainNoLegacyEmojiCardGuidReferences는 승인된 ! GUID 예외/카탈로그 계약을 명시해 갱신하며 테스트를 삭제하지 않는다. 19종 전체 복원은 하지 않는다.
- [ ] **슬롯 내부 수명 설계 적용:** 관리자 D2 기술 인계 후 `Internal_TryAddItem(int itemId, int amount, int recoveryCount = 0)`가 모든 유입의 공통 지점이 되게 한다. 종류당 슬롯 하나, 최대9개 개별 RecoveryCount, 획득순 소비, 꽉 찼을 때 기존 원자적 실패 정책을 보존한다. 투척 시 소비한 카드의 수명, 회수 시 해당 카드 수명을 잃지 않는다. 새로운 직렬화 용량과 slot 복제/복원 표면, 투척·회수·지급·UI 표시 전체 호출자 목록은 구현 전 인계 패킷에 확정하며 미확인 파일을 자동 수정 범위에 넣지 않는다.
- [ ] **시작 지급 연결:** 기존 ValidateLoadout과 `D/Items/EmojiStartingLoadout.asset`을 !217/Right214/Check202 각5장으로 함께 변경한다. 종류당9 상한과 기존 중복 지급 방지를 재사용한다. 기존 Bad200의 ID·리소스를 시작 카드 교체와 함께 삭제/덮어쓰지 않는다.
- [ ] **가중치 원인 수정:** 현행17종과 !217을 합친 명시적18종 전체 드롭 풀을 사용한다. 확인된 기획 비중을 각 EmojiCardData.Weight에 적용하고 미기재 방향3종 각7/색상3종 각10은 기존 Weight 유지 기본안으로 둔다. `S/Editor/Items/Lab/LabItemAssetBuilder.cs`의 ID200~213/14개 및 동일가중치1 하드코드를 명시적18종·중복/누락 검사·각 card.Weight 소비로 교체하고 `D/Items/Lab/LabEmojiDropTable.asset`도 같은18개 참조/Weight로 맞춘다. 기존 WeightedEmojiDropTable 추첨/입력 검증은 재사용한다. 19종 전체 복원과 방향2 임의 적용은 하지 않는다.
- [ ] **승인 후 확인:** 기존 테스트에서 각1/MaxStack1 기대값은 승인 계약과 함께 변경하고 null·중복 카드·잘못된 가중치 검증은 유지한다. 슬롯 한도8→9→초과, 서로 다른 RecoveryCount의 FIFO 투척/회수 왕복·복제, 시작 지급15장, 승인 드롭 누적 경계를 확인한다. 드롭1:3 등 기존 결정론적 경계 테스트를 재사용하고 통계 샘플링 테스트를 새로 만들지 않는다.

**완료 조건:** 확정된 기획 카드 정책 적용, 리소스 의존성·GUID 계약 검토, 수명 보존과 단일 종류 슬롯의 실제 소비 경로 확인이 모두 필요하다. 단순 maxStack=9 또는 ID만 병합한 상태는 미완료다. 관리자가 확인한 InventoryItem·EmojiProjectile·ItemPickup·PlayerInteractionController와 기존 PlayerInventory를 직렬화·투척·회수 검토 후보로 삼는다. 이외 추가 의존성은 정확한 승인 파일 목록에 확정한 후 변경한다.

### M2 읽기 전용 조사 결과 — 사용자 승인 후 인계 보완

제품 파일·테스트·Unity를 변경/실행하지 않고 기존 graph와 현재 로컬 코드, `103c67be^` 역사 객체를 읽었다. 아래 file:line은 조사 시점 스냅샷이며 M1 진행에 따라 PlayerInteractionController 줄 번호는 변할 수 있다. 공유 파일은 M1 완료본을 인계받은 대체 Codex가 순차 변경한다.

#### 정확한 수정 후보와 재사용 구분

| 구분 | 정확한 경로 / 변경 또는 재사용 |
|---|---|
| FIFO 필수 수정 | `S/04_Items/InventoryItem.cs:9`~15의 INetworkStruct(ItemID/Amount/RecoveryCount), `S/03_Player/PlayerInventory.cs:361` Internal_TryAddItem, `:435` Internal_CanGrantStartingLoadout, `:506` Internal_TryGrantStartingLoadout, `:686` Internal_ConsumeItem. 생성/삭제/Empty도 같은 상태 불변식을 유지 |
| 시작 카드/카탈로그 필수 수정 | `S/04_Items/EmojiStartingLoadoutData.cs:17`~30 기본1 및 `:57` 검증1, `D/Items/EmojiStartingLoadout.asset:15`~20 카드참조/수량, `D/Items/ItemDatabase.asset`, 위 M2 현행 카드 에셋 목록의 maxStack1. 복원 후보는 `D/Items/EmojiCards/Emoji_00_Exclamation.asset`와 `.asset.meta` |
| 드롭 필수 수정 | `S/Editor/Items/Lab/LabItemAssetBuilder.cs:666` BuildDropTable의 ID200~213/14개/동일1 계약을 명시적18종(현행17+!217)·각 card.Weight 소비로 변경. `D/Items/Lab/LabEmojiDropTable.asset`도18종 전부 동일 매핑. 기존14종 코드는 조사 시점 근거이고 목표가 아님 |
| 수명 전달 경로 재사용·필요 시만 수정 | `S/03_Player/PlayerInteractionController.cs:533`~544 회수, `:1354`~1387 선택 카드 수명으로 스폰 후 소비, `:1420` SpawnEmojiProjectile; `S/04_Items/ItemPickup.cs:397`~404 회수 수명 전달; `S/05_Projectiles/EmojiProjectile.cs:138` 초기화, `:330` 부착 횟수 증가, `:774` pickup 수명 반영. 선두 RecoveryCount 접근을 유지하면 이 파일들의 전달 코드는 변경 없이 재사용 가능하며, 배열 접근 규약이 바뀌는 부분만 수정 |
| 추가 코드 없이 재사용 | `S/03_Player/Logic/HotbarItemPolicy.cs:20` 최대9·ResolveMaxStack, `S/04_Items/Lab/WeightedEmojiDropTable.cs:50` TryDraw·`:97` DrawMany, `S/Editor/Items/ItemDatabaseEditorSynchronizer.cs:56` 중복 ID 검사·`:86` 검색, `S/04_Items/ItemDatabase.cs:23` GetItem·`:40` 중복 검출. `S/01_Managers/GameManager.cs:983`~985의 시작 지급 요청은 기존 inventory API 유지 시 변경 불필요 |

#### 역사 `!` 복원과 의존 GUID

`git ls-tree/show`로 `103c67be^:Assets/_Game/Data/Items/EmojiCards/Emoji_00_Exclamation.asset` 및 meta 실재를 직접 확인했다. asset은 ID200, maxStack9, Weight10, icon/decalSprite fileID21300000이다. **ID200·Weight10은 역사값이다. 이번 관리자 확정에 따라 복원 결과는 ID217·기획 비중3으로 바꾼다.** meta GUID는 `cd04193a242dd493aadde6c3d185c148`이다.

| 직접 의존성 | GUID / 현재 확인 결과 |
|---|---|
| icon·decalSprite | `dcde657e9065c496fad105d2094a885b`: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/이미지카드,타이머/이미지카드_느낌표.png`와 meta가 현재 존재. 이미지1394 bytes, meta spriteMode1. 역사 meta도 같은 GUID이며 역사 이미지 blob1394 bytes. 경로는 실제 파일명의 분해형 한글을 보존 |
| world/equip prefab | `8462c8e0bdbae3c4da1310f3915a536e`: `P/world_card.prefab`와 현재 meta 참조 재사용 |
| projectile prefab | `68655f557de5d41eb865f617838428cc`: `P/Throw_Card.prefab`와 현재 meta 참조 재사용 |
| card material | `cf8c1646c22f2de4db08c787d8488a9e`: `Assets/_Game/Art_2D/Decal_card.mat`와 현재 meta 참조 재사용 |
| decal prefab | `ac89d8bdd7b16e745992d6b7b5281d9d`: `P/Decal_card.prefab`와 현재 meta 참조 재사용 |

따라서 최소 복원 후보는 역사 카드 asset/meta2개이며 Sprite·공용 prefab/material의 복원이나 신규 제작을 자동 추가하지 않는다. Unity import/시각 표시 적합성은 `not_run`이다. 역사 `!` ID200은 현재 Bad200과 충돌하므로 **관리자가 Data 내 미사용을 확인한217**로 바꿔 복원한다. 기존 `D/Items/EmojiCards/Emoji_200_Bad.asset`의 ID200은 보존한다. 이는 관리자 기술 결정이며 ID 답변 대기는 해소되었다. database·loadout·drop 참조를 !217에 맞추고 초기 지급은 !217/Right214/Check202 각5로 연결한다. 기존17종 테스트가 제거를 요구했던 구 GUID 예외는 승인된 카드 복원 범위만 명시적으로 승격하고 나머지 무관한 구카드를 부활시키지 않는다.

#### FIFO 구조와 실제 공통 원인

1. **고정9개 수명 슬롯:** InventoryItem 안에 카드별 RecoveryCount9개를 보존한다. 관리자 최소안은 기존 RecoveryCount를 FIFO 선두로 유지하고 뒤8개를 고정 int 저장으로 두는 것이다. Amount가 유효 길이이며 별도 동적 List/Dictionary·전역 상태·가변 용량 큐를 만들지 않는다. 새로운 Fusion API 시그니처를 추정하지 않고 기존 INetworkStruct의 정수 필드 패턴을 우선한다. 실제 직렬화는 구현 컴파일로 확인한다.
2. **공통 추가·소비:** Internal_TryAddItem에서 동일 ID 슬롯 하나의 잔여량만 계산하고9장 초과는 다른 빈 슬롯을 쓰지 않고 전체 실패시킨다. 새 종류만 첫 빈 슬롯에 넣는다. 획득한 각 카드의 수명을 뒤에 추가하고 Internal_ConsumeItem에서 앞쪽 n개를 제거/이동한 뒤 남는 저장을 비운다. 실패한 획득/스폰에서는 수량·순서를 바꾸지 않는다. 스폰 성공 후 소비하는 현행 순서는 유지하되 같은 선두 스냅샷을 사용한다.
3. **시작 지급 우회 제거:** 현재 Internal_TryGrantStartingLoadout의 `:539`, `:550`는 새 InventoryItem을 직접 써 기존 수명을 버릴 수 있다. CanGrant의 사전 용량 계산도 여러 슬롯 분산을 허용한다. 지급 사전검사와 실제 commit을 동일 단일슬롯/FIFO 규칙으로 맞추고, 기존 HasGrantedStartingLoadout의1회 지급·15장 전체 원자성을 유지한다. 개별 추가 호출3번만 나열해 부분 지급을 허용하지 않는다.
4. **기존 수명 소비 재사용:** Projectile의 ResolveNextAttachment 증가·5회 도달 폭발과 ItemPickup/자동회수의 RecoveryCount 전달을 유지한다. 선두 필드 유지 시 투척 호출자는 그대로 FIFO 앞 카드를 스폰할 수 있다. IsEmpty/Empty·명시적 슬롯 삭제·동일 ID 추가·새 게임 초기화를 함께 점검한다. 일반 Drop 경로는 HotbarItemPolicy.CanDrop으로 이모지 금지이므로 카드 FIFO용 드롭 경로를 새로 만들지 않는다.
5. **직렬화 범위 확인:** PlayerInventory의 Items와 BagItems가 모두 Capacity20의 동일 InventoryItem을 사용한다(`:33`, `:40`). 타입 확장이 가방 배열에도 반영된다는 범위를 관리자에게 인계한다. 기존 동일 패턴 재사용이 우선이며 새 별도 네트워크 서비스는 만들지 않는다. 컴파일/동기화·메모리 비용은 측정 전 통과로 보고하지 않는다.

#### 기존 테스트 계약을 함께 승격할 위치 — 실행 not_run

| 기존 파일/메서드 | 재사용할 검증 및 변경할 기대값 |
|---|---|
| `T/Tests/InventoryLogicPrecisionTest.cs:2603` Test_04_Recovery_Count_Isolation, `:2546` Test_02_Stacking_Logic | 서로 다른 수명을 별도 슬롯으로 보는 구 기대값을 한 슬롯 FIFO 수명 보존으로 승격. 8→9→초과, 혼합 수명 획득순 소비, 실패 시 원상태 보존 |
| 같은 파일 `:1391` Test_09_08F_EmojiCardThrowSuccess_ConsumesAmount1AndMakesSlotEmpty, `:1597` Test_09_08D_EmojiProjectileAutoPickup_StuckCardIsCollectedAndPreservesRecoveryCount, `:3233` Test_07_07_StuckEmojiRecovery_PreservesAttachmentCount | 마지막1장 소비 회귀를 유지하면서 여러 장의 선두 수명 투척→부착→회수 왕복을 실제 호출 경로로 확장. `:1424` Test_09_08G_EmojiProjectile_FifthAttachmentExplodesAndIsNotRecoverable은 유지 |
| `T/EditMode/Items/EmojiCards17ReplacementContractTests.cs:106`, `:215`, `:261` | MaxStack1/17종 및 Legacy GUID 계약을 사용자 승인 기획 정책으로 명시 변경. 테스트 삭제나 전체 구 GUID 검사 해제 금지. `T/EditMode/Items/EmojiStartingLoadoutTests.cs`의 각1 기대값도 각5로 갱신 |
| `T/EditMode/Items/LabItemAssetContractTests.cs:388` LabCrates_ShareFourteenEqualWeightEmojiTableWithCountsFourAndTwo | 생성기의14종/ID200~213/동일가중치 계약을 명시적18종 전체·각 card.Weight와 일치하는 계약으로 승격. 상자 드롭 수4/2는 이번 카드 가중치 수정에 섞어 바꾸지 않는다. M4와 공유하므로 같은 구현자 순차 수정 |
| `T/EditMode/Items/LabWeightedDropTests.cs:37` TryDraw_OneToThreeWeights_UsesZeroAndThreeBoundaries, `:55` DrawMany_WithReplacement_ReturnsExactFour, `:100` TryDraw_TotalAboveIntMaxValue_ReturnsFalseWithoutCallingRange | 기존 누적 가중치 추첨과 범위/overflow/복원추출 검증 재사용. 새 추첨기·통계 Monte Carlo 없이 생성기/실제 에셋의 기획 매핑을 별도 계약으로 확인 |

**기획 비중 확정 기록:** 아래 값은 관리자가 브라우저에서 pages/5570561을 읽기 전용 재확인해 전달한 원문이다. 계획자가 외부 서비스를 조회한 결과는 아니다. 숫자는 정규화 확률이 아닌 상대 비중이며 기존 누적 가중치 추첨으로 처리한다.

| 카드 / 현재 또는 복원 ID | 적용 비중 | 상태 |
|---|---|---|
| !217, Good207, Bad200, Hmm208, Check202 | 각각3 | 원문 확인·적용 확정 |
| Watch216, Police213 | 각각2 | 원문 확인·적용 확정 |
| Bell201, Num1(209), Num2(210), Num3(211), Num4(212) | 각각1 | 원문 확인·적용 확정 |
| Upward215, Downward206, Right214 | 각각7 유지 — 원문 비중 셀은 빈칸 | 관리자 기존 Weight 유지 기본안 적용; 사용자 확정 답변 아님 |
| ColorBlue203, ColorRed204, ColorYellow205 | 각각10 유지 — 원문에3종 없음 | 관리자 기존 Weight 유지 기본안 적용;18종 드롭 풀에 포함 |

미기재6종은 **관리자 기존 Weight 유지 기본안 적용**으로 진행한다(방향3종 각7, 색상3종 각10). 현행 드롭테이블의 동일1을 유지한다는 뜻이 아니다. 사용자 답변으로 방향2가 확정된 것은 아니며 무응답을 사용자 동의로 기록하지 않는다. 드롭 풀은 현재17종+!217의18종 전체로 관리자 기술 결정이 완료되었고,19종 전체 복원은 하지 않는다. !217/Right214/Check202 각5 지급·FIFO와 함께18종 pool/card.Weight 계약을 구현·검수한다. ID217 미사용과 이번 진행 상태는 관리자 제공 사실이며 계획자의 추가 제품/Git 조사는 없다.


### M3. 무작위 단서·펼치기·피드 — 07, 12, 13

| 구분 | 정확한 후보 파일 |
|---|---|
| 권위 배정 | `S/00_Systems/RoundClueDistributor.cs`, `S/01_Managers/GameManager.cs` |
| HUD | `S/06_UI/InGame/InGameHUDViewModel.cs`, `S/06_UI/InGame/InGameHUDView.cs` |
| 기존 focused 테스트 | `T/EditMode/RoundClueDistributorTests.cs`, `T/EditMode/InGameHUDLogicTests.cs`, `T/EditMode/InGameHUDViewTests.cs` |

- [ ] **배정만 무작위화:** 기존 Distribute overload의 인원별 단서 수와 진실 내용은 유지하고 서버 라운드 초기화에서 한 번 섞는다. 기존 GameManager의 RNG 전달 방식과 로컬 테스트용 결정론적 입력을 재사용한다. 클라이언트 재추첨, 매프레임 RNG, 도달 여부를 추측한 새 단서 내용은 추가하지 않는다.
- [ ] **펼침 상태 추가:** 기존 ViewModel의 보유 단서와 RoundClueFormatter를 재사용한다. Cursor Locked 상태에서도 쓰도록 기존 inputactions에 Tab 단서 토글을 추가하는 관리자 기술안을 적용한다. 로컬 입력 이벤트→HUD VM 펼침 상태→기존 CluePanel 표시로 연결하고 클릭 전용 구현은 하지 않는다. 커서 잠금은 유지하며 자신의 전체 단서만 표시하고 로컬 객체 교체/라운드 종료 시 접는다. 새 범용 패널 서비스나 네트워크 단서 복제 경로는 만들지 않는다.
- [ ] **집계 간격 변경:** `k_EmojiAggregationInterval`을2초로 맞춘다. 기존 FlushEmojiFeed의 집계 주기만 변경하며 지도 즉시 알림과 피드 항목의 수명으로 혼동하지 않는다.
- [ ] **승인 후 확인:** RoundClueDistributorTests에서1~4인 배정수·중복/누락·고정 RNG 재현을 확인한다. HUD 기존 테스트에 보유 단서 펼침/접기·라운드 초기화와2초 경계의 표시 소비를 추가한다. 타인 단서가 표시되지 않는지는 Windows Host/Client로 확인한다.

**적용 근거:** 현재 GameScene의 ClueText `:1534`, CluePanel `:33783`, HUD 바인딩 `:5083`을 재사용 후보로 삼는다. 씬 파일의 실제 변경은 M5의 최종 통합에서 한 번에 소유한다. 완성된 UI의 화면 배치·가독성은 정적 텍스트만으로 검증 완료라 하지 않는다.

#### M3 단서 입력 조사 — 관리자 기술안

| 확인 지점 | 근거와 최소안 |
|---|---|
| 커서 잠금 | `S/03_Player/PlayerInputHandler.cs:82`, `:208`~210에서 잠금을 설정/복구하고 `S/03_Player/NetworkCharacterBridge.cs:142`~143도 잠금·숨김 처리한다. CluePanel에 Button만 추가하면 일반 플레이에서 클릭할 수 없다. 단서는 커서를 풀지 않는 키 토글로 처리 |
| 미사용 키 조사 | `Assets`의 inputactions 파일은 `Assets/_Game/Input/DevPirot.inputactions` 하나. Player는 WASD/방향키·Space·E·F·C·Shift·G·1~6·B·마우스, UI는 Navigate/Submit/Cancel/포인터 등을 사용. `Assets/_Game`의 `.cs`/`.inputactions` 범위에서 `tabKey`, `KeyCode.Tab`, `<Keyboard>/tab` 검색 결과 없음. Fire는 Throw와 마우스 좌클릭을 공유하므로 미사용 단서 입력으로 전용하지 않음 |
| 입력 제안 | Player map에 **Tab 토글 액션** 추가. `S/03_Player/PlayerInputHandler.cs:145` SendMessages와 EnableLocalInput 경로를 재사용해 pressed 때 로컬 이벤트를1회 전달한다. pause/결과/비활성 상태에서는 차단하고 key-up에서 다시 토글하지 않는다. 이 UI 입력은 NetworkInputData/MyButtons/RPC에 추가하지 않는다 |
| VM·표시 재사용 | `S/06_UI/InGame/InGameHUDViewModel.cs:179` BindLocalInventory의 로컬 PlayerObject 경로에서 handler 이벤트를 연결하고 Dispose/로컬 객체 교체에 해제한다. 현재 `m_inventory != null` 조기 반환이 다른 로컬 참조 바인딩을 막지 않게 공통 연결 조건을 정리한다. `S/06_UI/InGame/RoundClueFormatter.cs:72` ResolvePriorityText는 이미 모든 보유 단서를 순회하므로 새 단서 formatter/배정 데이터가 필요 없다. 펼침 상태와 패널 크기/노출만 분리 |
| 정확한 추가 후보 | `Assets/_Game/Input/DevPirot.inputactions`, `Assets/_Game/Input/DevPirot.cs`, `S/03_Player/PlayerInputHandler.cs`, 기존 `S/06_UI/InGame/InGameHUDViewModel.cs`, `S/06_UI/InGame/InGameHUDView.cs`, `Assets/_Game/Scenes/GameScene.unity`. inputactions.meta는 generateWrapperCode1, wrapperCodePath가 DevPirot.cs이므로 생성 wrapper도 인계 후보에 포함하되 hand-edit로 별도 입력 JSON을 복제하지 않음. meta 변경·새 입력 시스템은 불필요 |

Player/Cat/Dog prefab의 입력 참조 GUID는 모두 `bee6c3e0b4a104e879868b8c9c16a433`이다(Player `:229`, Cat `:1711`, Dog `:836`). inputactions 변경을 위해 세 prefab에 별도 바인딩을 만들 필요 없다. M1이 PlayerInputHandler를 수정하면 완료본을 받은 뒤 M3를 순차 적용한다.

검증 제안: Windows Host/Client 각자의 Tab1회로 자신의 단서 펼침/접기, 홀드 중 반복 토글 없음, 마우스 이동·시점 유지, Esc pause와 충돌 없음, 결과 표시 중 Tab 무시, 비활성/재연결 후 구독 중복·이전 단서 없음. 기존 `T/EditMode/InGameHUDLogicTests.cs:261` ResolveClueText_RoundCluesTakePriorityWithoutRemovingMissionClue와 `:314` ResolveClueText_WithoutLocalArrestClue_DoesNotRevealDeadline의 내용·비공개 규칙을 재사용한다. 입력 실경로·화면 검증은 `not_run`이다.

### M4. 상자 파괴·중력·이름 경로 — 08, 09, 16

| 구분 | 정확한 후보 파일 |
|---|---|
| 상자 | `S/04_Items/Lab/LabItemDestructible.cs`, `S/04_Items/Lab/LabItemData.cs`, `D/Items/Lab/LabCrate.asset`, `D/Items/Lab/LabSuspiciousCrate.asset`, `P/Items/Lab/LabCrate.prefab`, `P/Items/Lab/LabSuspiciousCrate.prefab` |
| 재생성 원인 | `S/Editor/Items/Lab/LabItemAssetBuilder.cs`, `S/Editor/Items/Lab/LabItemAssetManifest.cs` — M2 완료본에서 순차 수정 |
| 이름 공통 경로 | `S/04_Items/ItemData.cs`, `S/08_Props/InteractableProp.cs`; `S/04_Items/ItemPickup.cs`와 `S/03_Player/PlayerInteractionController.cs`는 읽기·소비 경로 재사용이며 이름 변경만으로 수정할 필요 없음 |
| 한국어 데이터 기술안 | 신규 후보 `S/04_Items/KoreanItemNameTable.cs` 및 `.meta`, `D/Items/KoreanItemNames.asset` 및 `.meta`; 아래 명시한 Lab 데이터21개와 카드18개에 이름 키와 테이블 참조 연결(총39개). 신규 파일은 아직 존재/구현 완료를 뜻하지 않으며 관리자 M4 인계 목록에 확정 |
| 기존 focused 테스트 | `T/EditMode/Items/LabItemDataTests.cs`, `T/EditMode/Items/LabItemAssetBuilderTests.cs`, `T/EditMode/Items/LabItemAssetContractTests.cs`, `T/Tests/LabItemRuntimePlayModeTests.cs`; 실제 킥 중복 collider 경로는 기존 `T/EditMode/PlayerKickLogicTests.cs` 재사용 검토 |

- [ ] **유효공격3회 파괴:** 두 상자1141/1142의 유효공격 횟수를 LabItemDestructible의 기존 ApplyDamage→파괴/드롭/Despawn 경로에서 관리한다. 일반/강공격 각각1회는 관리자 기본안이다. 유효 Object·상태 권위·파괴 가능 데이터·양수 유한 입력·이미 파괴됨 검사를 거친 공격만 누적한다. 1·2회 생존/3회 파괴, spawn/reset 초기화와 파괴 이후 재호출 무효를 보장한다. 다른 Lab 아이템에 상자 정책을 자동 확장하지 않는다. 최종 기술정책은 LabItemData.HitsToDestroy가 ID1141/1142에 고정3을 반환하는 방식이다. 별도 직렬화 횟수 필드·불변값 검증은 제거하며 상자 에셋의 m_hitsToDestroy를 사용하지 않는다. 실제 공격 누적 런타임 상태의 초기화와 기존 비상자 HP 동작은 보존한다.
- [ ] **생성기 파괴 책임 단일화:** BuildPrefab의 InteractableProp 추가·설정 블록을 제거하고 ItemPickup+NetworkObjectGravity+조건부 LabItemDestructible을 재사용한다. 생성기 자체 검사에서 InteractableProp 필수/필드 비교를 제거하고 파괴 가능 Lab은 IDestructible이 정확히 하나, 비파괴 Lab은0개인지 검사한다. InteractableProp을 비활성 플래그만 바꾸거나 컴포넌트 순서를 바꾸는 방식은 첫 인터페이스 선택 문제를 남기므로 사용하지 않는다.
- [ ] **일반상자 중력 정합:** LabCrate의 .7을1로 바꾸는 데이터·manifest·실제 적용 prefab을 함께 처리한다. 기존 조사에서 GameScene 배치6개에 별도 중력 override가 없음을 확인했다. 생성기에서 InteractableProp을 제거하면 NetworkObjectGravity만 중력을 적용한다. 무관한 전체 에셋 재생성은 하지 않는다.
- [ ] **한국어 키 공통 해석:** ItemData에 이름 키·공유 한국어 테이블 참조를 추가하되 기존 m_itemName은 fallback으로 보존한다. ItemName getter가 해석하므로 잡기 안내·HUD 이름·가방 대상이 같은 결과를 쓴다. InteractableProp.GetInteractText도 같은 테이블 해석을 사용한다. 신규 범용 서비스·인터페이스·DI 등록·다국어·언어전환·패키지는 불필요하다.
- [ ] **승인 후 확인:** 아래 실제 기존 테스트의 생성기 경로·이름 소비 경로를 확장한다. 테스트 정의의 존재는 실행 증거가 아니며 현재 tests=not_run. 생성된 상자와 저장된 상자 양쪽에서3타·단일 파괴 책임·중력1을 확인한다.

**완료 조건:** 08은 두 상자가 피해량 HP 대신 유효공격 횟수로1·2회 생존/3회 파괴하고 드롭/Despawn이 한 번이어야 한다. 일반/강공격 각각1회는 관리자 기본안이다. 기존 킥의 한 공격 내 다중 collider 중복 제외를 보존한다. IDestructible.OnDamage에는 공격 식별자가 없으므로 임의의 독립 중복 호출까지 식별·제거했다고 주장하지 않는다. 09는 데이터·적용 prefab·재생성 모두 중력1이며 중력 적용 컴포넌트가 중복되지 않아야 한다. 16은 아래 Lab21개와 카드18개(!217 포함)의 키 저장·한국어 표시·한국어 fallback 및 두 공통 소비 경로를 확인한다. 기존 일반 Prop의 빈 키/한국어 원문 부재는 아래 데이터 한계로 별도 기록한다.

#### M4 한국어 이름 최소 기술안 — 실제 공통 경로와 에셋 매핑

`ItemData.cs:36`의 ItemName은 현재 m_itemName 원문을 반환한다. `ItemPickup.cs:301`~308 GetInteractText뿐 아니라 `PlayerInteractionController.cs:680` ShowItem, `:858`/`:871` 가방 대상 이름도 ItemName을 직접 소비한다. 따라서 ItemPickup의 문자열만 변환하면 HUD/가방에는 키가 남는다. **공통 getter 한 곳에서 변환**하고 UI·VM·컨트롤러는 기존 문자열 소비를 재사용한다. 줄 번호는 읽기 시점이며 M2의 순차 변경 이후에는 함수명으로 다시 대응한다.

관리자 기술안은 **공유 ScriptableObject 테이블 하나**다. 위 신규 클래스가 키/한국어 값 목록과 fallback 해석을 함께 소유하고 ItemData·InteractableProp이 직렬화 참조한다. 테이블 없음·빈 키·미등록 키·빈 한국어 값은 기존 이름으로 반환한다. 기존 이름이 실제로 없으면 현행 gameObject.name/알 수 없는 아이템 경로를 유지하며 한국어 번역을 창작하지 않는다. 매번 Resources.Load·파일 JSON 읽기·전역 서비스 초기화는 하지 않는다. 작은 고정 목록 순회로 시작하고 표시 갱신 때만 해석한다. 성능 개선은 측정 없이 주장하지 않는다.

초기 키 형식 `item.<기존 ID>.name`은 관리자 기술 제안이며 기획 원문 키라고 주장하지 않는다. 아래 표의 파일은 모두 `D/Items/Lab/<파일명>.asset`이다. 한국어 값은 `LabItemAssetManifest.cs:261` 이하 기존 DisplayName 그대로이며, **각 에셋의 기존 m_itemName을 보존한 채** 키와 동일 `D/Items/KoreanItemNames.asset` 참조를 추가한다. 새 GUID 값은 창작하지 않고 승인된 구현에서 생성·연결한다.

| 기존 데이터 파일명 / ID | 제안 키 → 기존 한국어 값 |
|---|---|
| LabLaptopBlack /1101, LabLaptopBlue /1102 | `item.1101.name`→검은색 노트북; `item.1102.name`→파란색 노트북 |
| LabCardKeyRed /1111, LabCardKeyBlue /1112, LabCardKeyYellow /1113; LabFloppyRed /1121, LabFloppyBlue /1122, LabFloppyYellow /1123 | `item.1111.name`→빨간색 카드 키; `item.1112.name`→파란색 카드 키; `item.1113.name`→노란색 카드 키; `item.1121.name`→빨간색 플로피 디스크; `item.1122.name`→파란색 플로피 디스크; `item.1123.name`→노란색 플로피 디스크 |
| LabSmallKeyRed /1131, LabSmallKeyBlue /1132, LabSmallKeyYellow /1133; LabSuspiciousCrate /1141, LabCrate /1142 | `item.1131.name`→빨간색 작은 키; `item.1132.name`→파란색 작은 키; `item.1133.name`→노란색 작은 키; `item.1141.name`→수상한 상자; `item.1142.name`→상자 |
| LabRadio /1151, LabPistol /1152, LabRobotHead /1153, LabFryingPan /1154 | `item.1151.name`→라디오; `item.1152.name`→권총; `item.1153.name`→로봇 머리; `item.1154.name`→후라이팬 |
| LabDeskLight /1155, LabRadar /1156, LabGraphicsCard /1157, LabDDR5Ram /1158 | `item.1155.name`→전등; `item.1156.name`→레이더; `item.1157.name`→그래픽 카드; `item.1158.name`→DDR5 RAM |

BuildData(`LabItemAssetBuilder.cs:713`)는 DisplayName을 기존 fallback으로 계속 저장하고 같은 ID 기반 키·공유 테이블 참조를 저장한다. 테이블은 M4에서 명시적으로 추가하는 기존 한국어 데이터 자산이며 Build의 임의 전역 쓰기 대상이 아니다. 생성기는 테이블을 읽기 전용으로 로드·검사하고 누락이면 생성 시작 전에 보고한다. 테스트용 BuildPaths 밖의 테이블을 생성/수정하는 부작용을 추가하지 않는다. 생성기 작업 중 사용하는 rollback/GUID 보존 계약도 유지한다. 카드18개는 M2 완료본을 인계받아 M4에서 아래 관리자 번역 기본안의 한국어 이름·키·테이블 참조만 순차 반영한다. ItemID/Weight/MaxStack/RecoveryCount/아이콘/프리팹·기존 GUID는 이름 수정으로 변경하지 않는다. 카탈로그 밖 NewEmojiCard 등의 다른 데이터는 자동 번역/재작성하지 않는다.

**카드18종 관리자 번역 기본안:** 사용자는 한국어만 지원하도록 지시했으며 개별 카드 명칭을 직접 지정하지 않았다. 아래 개별 한국어 명칭은 그 요구에 따른 관리자 기술 기본안이며 사용자 지정 원문이나 개별 명칭 확정 답변이 아니다. 외부 조회는 수행하지 않았다. 파일은 모두 `D/Items/EmojiCards/<파일명>.asset`이며 !는 기존 역사 파일명 그대로 ID217을 쓴다. ItemData의 같은 getter·테이블을 사용하고 카드 전용 번역 서비스는 추가하지 않는다. Lab21개는 현재 한국어 이름 그대로 보존한다. 카드에는 기존 영문 m_itemName 대신 아래 관리자 번역 기본안의 한국어를 fallback으로 저장하여 테이블/키가 없을 때도 Exclamation 등의 영문으로 돌아가지 않게 한다.

| 정확한 카드 파일명 / ID | 제안 키 → 관리자 번역 기본안 |
|---|---|
| Emoji_00_Exclamation /217; Emoji_200_Bad /200; Emoji_201_Bell /201; Emoji_202_Check /202 | `item.217.name`→느낌표; `item.200.name`→안좋아요; `item.201.name`→종; `item.202.name`→확인 |
| Emoji_203_ColorBlue /203; Emoji_204_ColorRed /204; Emoji_205_ColorYellow /205; Emoji_206_Downward /206 | `item.203.name`→파란색; `item.204.name`→빨간색; `item.205.name`→노란색; `item.206.name`→아래 |
| Emoji_207_Good /207; Emoji_208_Hmm /208; Emoji_209_Num1 /209; Emoji_210_Num2 /210 | `item.207.name`→좋아요; `item.208.name`→흠..; `item.209.name`→숫자1; `item.210.name`→숫자2 |
| Emoji_211_Num3 /211; Emoji_212_Num4 /212; Emoji_213_Police /213; Emoji_214_Right /214 | `item.211.name`→숫자3; `item.212.name`→숫자4; `item.213.name`→경찰; `item.214.name`→오른쪽 |
| Emoji_215_Upward /215; Emoji_216_Watch /216 | `item.215.name`→위; `item.216.name`→시계 |

카드 이름 역시 ItemData.ItemName을 소비하는 HUD/가방 표시에서 확인한다. ItemPickup.GetInteractText의 기존 EmojiCard 안내 빈 문자열 정책까지 이름 번역을 이유로 변경하지 않는다. M2 카드 계약 테스트의 기존 경로를 재사용해18종의 실제 ItemName 및 테이블 누락 시 한국어 fallback을 검증할 사례를 인계한다. 기존 영어 이름을 검사하는 기대값이 있으면 한국어 지원 요구와 관리자 번역 기본안에 맞게 조정하고 테스트를 삭제하지 않는다. 현재 테스트 실행은 not_run이다.

`InteractableProp.cs:333`은 현재 ObjectNameKey를 그대로 표시하므로 이곳도 동일 테이블을 사용한다. 네트워크 Object가 유효할 때만 ObjectNameKey를 읽고 아직 유효하지 않으면 기존 serialized key를 사용한다. fallback은 기존 이름을 보존하며 새 fallback 필드가 필요한 경우에만 인계 목록에 포함한다. `rg -n 'm_objectNameKey:|m_objectDescKey:' Assets/_Game/Prefabs Assets/_Game/Scenes --glob '*.prefab' --glob '*.unity'` 결과에서 일반 Prop 적용처는 `P/Props/NetworkCrate.prefab:265`와 `P/Props/NetworkBarrel.prefab:272`이며 둘 다 빈 키다. 이 둘에 확인되지 않은 한국어 이름/키를 자동 부여하거나 Lab의 ID로 임의 별칭을 만들지 않는다. 현재 한국어 원문이 없는 일반 Prop까지 번역 완료라고 주장하지 않는다. 관리자 인계에서 실제 기존 이름이 확인된 매핑만 추가한다. 설명 번역 체계는 이번 이름 변경에 끼워 넣지 않는다.

#### M4 재생성3타 우회 원인과 기존 검증 재사용

| 실제 근거 | 최소 조치 / 승인 후 검증 |
|---|---|
| `LabItemAssetBuilder.cs:764` ItemPickup, `:767` InteractableProp, `:778` LabItemDestructible 추가. `:773`은 m_objectNameKey에 DisplayName 한국어를 직접 기록 | Lab 생성에서는 InteractableProp 블록 전체를 제거한다. 키는 ItemData에 저장하고 기존 ItemPickup이 안내/잡기를 담당한다. 현재 manifest21개 IsPickable은 모두 true이고 생성기 Collider는 이미 `:825` isTrigger=!UsesCollision을 적용한다. 별도 잡기/충돌 컴포넌트 추가가 필요하지 않음 |
| `InteractableProp.cs:356` OnDamage는 유효 공격이면 `:363` CurrentHealth=0 후 즉시 폭발. 킥은 먼저 찾은 IDestructible 하나를 호출 | LabItemDestructible에3타를 넣어도 생성된 첫 인터페이스가 Prop이면 우회한다. 생성 시 IDestructible 소유자를 하나로 맞추고 일반 Prop의 기존 파괴 동작까지 변경하지 않는다. 호출자마다 분기·중계 코드를 추가하지 않음 |
| `LabItemAssetBuilder.cs:1177`~1198 자체 검사에서 prop 필수·키==DisplayName 등을 요구 | 추가 블록 제거와 검사 변경을 같은 패치에 포함한다. Lab의 기존 ItemPickup/NetworkObjectGravity/Collider/데이터 연결과 IDestructible 수를 검증한다. `InteractableProp.cs:152`와 NetworkObjectGravity의 중력 중복도 같은 컴포넌트 제거로 해소 |
| 저장된 `P/Items/Lab/LabCrate.prefab:158`, `P/Items/Lab/LabSuspiciousCrate.prefab:158`은 LabItemDestructible 적용, InteractableProp 없음 | 생성 결과를 현재 저장된 Lab 구조에 맞춘다. 생성된 결과와 기존 prefab 둘 다 동일3타 경로여야 한다. 현행 prefab 수정은 필요한 중력/데이터 연결만 적용. 파괴 기준3은 LabItemData.HitsToDestroy의 ID별 고정값이며 prefab/asset에 직렬화하지 않음 |
| 기존 테스트 진입점 | `LabItemAssetBuilderTests.Build_Twice_PreservesGeneratedGuids`에 실제 생성 결과의 단일 파괴 책임/키·테이블 연결 확인을 추가하고 기존 실패 rollback 사례를 보존한다. `LabItemAssetContractTests.LabPrefabs_HaveNetworkPhysicsPickupColliderAndFusionLabel`, `LabPrefabs_ProjectGravityCollisionDataAndReverseReferences`에 저장된 구조와 데이터 계약을 반영한다. 현재 ItemName==DisplayName 기대는 한국어 해석 후에도 유지 가능 |

`LabItemRuntimePlayModeTests`의 `ApplyDamage_WithoutStateAuthority_DoesNotChangeHealth`, `ApplyDamage_LethalTwice_ProcessesDestructionOnce`, `ApplyDamage_NonFiniteDamage_DoesNotChangeHealth`는 실제 ApplyDamage 경로의 권위/유효 입력/한 번 파괴 검증 재사용 후보다. 상자 fixture는3타 기대로 바꾸되 비상자 정책까지 덮어쓰지 않는다. 기존 `PlayerKickContract_IDestructibleCall_ReachesLabItemDestructible`은 알려진 LabItemDestructible을 직접 인터페이스로 호출하므로 생성된 prefab에서 어떤 컴포넌트가 먼저 선택되는지 증명하지 못한다. 별도 focused 사례는 실제 생성된 상자를 기존 PlayerKickLogic.ExecuteKick 대상에 넣어1·2·3번째 공격과 다중 collider 중복 제외를 확인해야 한다. 새 테스트 이름/완성되지 않은 fixture 코드를 현재 진입점처럼 쓰지 않는다. 한국어 검증은 Lab21개+카드18개 총39개의 키/참조/값, 빈·미등록·빈 값 fallback, GetInteractText/HUD/가방 동일 이름을 포함한다. 실행은 전부 not_run이다.

### M5. 단일 라운드 결과·로비 복귀·공유 씬 통합 — 10, 11

| 구분 | 정확한 후보 파일 |
|---|---|
| 결과 | `S/06_UI/InGame/RoundResultView.cs`, `S/06_UI/InGame/RoundResultViewModel.cs`, `S/Data/RoundResultDTO.cs` |
| 라운드 조정 | `S/01_Managers/GameManager.cs` |
| 기존 focused 테스트 | `T/EditMode/InGameHUDLogicTests.cs`, `T/EditMode/NetworkPolicyTests.cs`, `T/EditMode/NetworkManagerLifecycleTests.cs` |
| 씬 통합 대상 | `Assets/_Game/Scenes/GameScene.unity` (관리자 직접 확인)의 CluePanel·HUD·RoundResultLayer 및 플레이어 참조 |

- [ ] **단일 라운드 범위 적용:** NEXT STAGE 노출과 기존 로비 콜백 오연결을 제거하고 남는 컨트롤은 비활성화한다. 결과 후에는 명시적인 로비 버튼과 기존 RequestReturnToLobby/LoadGameScene 경로를 재사용한다. 다음 맵·같은 맵 새 라운드·재화 이월·추가 BuildSettings 설계는 제외한다. StageManager의 구역/게이트 흐름을 다음 스테이지 콘텐츠로 승격하지 않는다.
- [ ] **결과 데이터 연결:** 기존 PlayerId·StageCurrency·IsEscaped의 의미를 보존하고 실제 스폰 선택에 대응하는 캐릭터 식별을 DTO/VM에 전달한다. 이 매핑과 개인재화 표시 연결은 관리자 기술설계로 확정하며 반복 사용자 결정을 요구하지 않는다. PlayerId를 캐릭터 index로 추정하지 않고 기존 결과 화면·캐릭터 표현을 재사용한다. 재화 이월·새 정산/지급 규칙·새 캐릭터 그림은 추가하지 않는다.
- [ ] **표시·버튼 전이:** NEXT STAGE 입력/이벤트를 제거하거나 비활성화하고 로비 복귀 버튼을 유지한다. 실패화면 RESULT 버튼은 VM 이벤트로 상세결과패널을 열고 복귀 시 실패화면 상태를 복원한다. 전이 중 중복 클릭과 이벤트 중복 구독을 방지한다. 기존 성공/실패 타임라인과 제목을 유지하고 참가자별 재화·캐릭터·탈출 표시를 DTO 소비로 연결한다.
- [ ] **GameScene 순차 통합:** M1~M4 인터페이스 확정 후 동일 구현자가 `Assets/_Game/Scenes/GameScene.unity`의 CluePanel·RESULT 버튼·상세결과패널·복귀·로비 바인딩과 NEXT STAGE 제거/비활성화를 순차 적용한다. 기존 RoundResultLayer `:35643`와 결과 표시를 재사용하고 next button `:35712`의 노출·오연결을 제거한다. 관리자 리뷰 중인 씬 스냅샷을 동시에 덮어쓰지 않는다.
- [ ] **승인 후 확인:** DTO 보존뿐 아니라 실패화면 RESULT 버튼→VM 이벤트→상세결과패널 진입·복귀·재진입과 참가자별 표시를 확인한다. RESULT·복귀·로비 중복 클릭은 전이/이벤트1회로 처리하고 NEXT STAGE는 노출·입력·로비 오연결이 없어야 한다. NetworkPolicy/Lifecycle 기존 테스트는 기존 로비 복귀 권위·완료·중복 요청 회귀만 확인한다. Host가 로비 복귀를 결정하고 모든 Client가 로비로 돌아가야 한다.

**완료 조건:** 10은 단일 라운드 정책에 따라 NEXT STAGE 노출·로비 오연결이 제거/비활성화되고 명시적인 결과 후 로비 복귀가1회 처리되어야 한다. 11은 RESULT 버튼·VM 이벤트·상세결과패널 진입/복귀·중복클릭과 실제 캐릭터의 한국어 이름(사진이 있으면 정확한 사진)/개인재화 표시가 검증되어야 한다. 다음 콘텐츠·재화 이월은 완료 조건에 포함하지 않는다. 관리자가 기술설계와 정확한 파일 범위를 인계한 뒤 지정 구현자가 승인 범위에서 수행한다.

#### M5 실제 캐릭터 식별과 결과 슬롯 조사 — 관리자 기술안

| 조사 대상 | 확정 근거 / 최소 연결안 |
|---|---|
| 실제 스폰 선택 | `S/02_Network/PlayerSpawner.cs:347` ResolvePlayerPrefabForSpawn은 서버 spawnIndex 순환, Editor 강제 선택, 무효 추가 prefab의 기본 fallback을 거쳐 prefab을 반환한다. GameScene `:1832`~1837은 기본 Player·Cat·Dog와 Editor testCharacterIndex1. `:327` SetPlayerObject에 실제 객체를 등록한다. **PlayerId%3, 슬롯 순번, 초기 spawnIndex 재계산으로 캐릭터를 추정하지 않는다** |
| 최소 식별 저장 | 관리자 제안은 `S/03_Player/NetworkCharacterBridge.cs`에 prefab 고정 캐릭터 식별값/읽기 프로퍼티를 추가하고 `P/Player.prefab`, `P/Players/Player_Cat.prefab`, `P/Players/Player_Dog.prefab`에 실제 원숭이/고양이/강아지 식별을 명시하는 방식이다. 현재 선택 enum의0/1/2와 의미를 명시적으로 맞추되 미설정은 unknown으로 구분한다. 실제 생성 prefab이 값을 가지므로 새 RPC·네트워크 딕셔너리·Spawner의 선택 알고리즘 변경이 불필요하다. 씬 배치 캐릭터도 해당 값이 명시되어야 하며 미설정이면 다른 동물로 fallback하지 않는다 |
| DTO 연결 | `S/06_UI/InGame/RoundResultViewModel.cs:93`~109에서 이미 GetPlayerObject→PlayerInventory.StageCurrency를 읽는다. 동일 실제 객체의 bridge 식별을 `S/Data/RoundResultDTO.cs`의 참가자 식별 필드로 복사한다. DTO는 Sprite 대신 식별값만 가지고 `RoundResultView`가 식별값→한국어 캐릭터 이름을 표시한다. 확인된 해당 캐릭터 사진이 있을 때만 명시적으로 연결하고 사진이 없으면 한국어 이름만 표시하는 최소안이 완료 기준이다. `S/00_Systems/PlayerSessionDTO.cs:14`의 CharacterTypeId는 현재 선언만 있고 실제 스폰 선택을 기록한 호출이 없어 결과 원본으로 사용하지 않는다(검색: 프로젝트 Scripts의 CharacterTypeId/UpdateRemoteSession) |
| 현재 슬롯 | `Assets/_Game/Scenes/GameScene.unity`의 ResultAspectFrame 아래 PlayerCards/PlayerCard1~4와 RewardAmounts/Reward1~4가 존재. 카드 Image IDs는1=`144836071`,2=`1126530197`,3=`1033034935`,4=`1390674482`; 보상 Image IDs는1=`264122092`,2=`1626471686`,3=`1398574416`,4=`447615995`. 이전 조사에는 카드1,3,2,4 / 보상1,4,3,2로 기록되었으나 이번 YAML 재조회에서는 둘 다1,2,3,4다. 순서 변경 주체는 추정하지 않는다. GetComponentsInChildren 순서에 의존하지 않고 아래 명시적 슬롯 배열을 쓴다. View의4개 명시적 슬롯 묶음에 각 카드/보상/텍스트를 직접 연결하고 동일 DTO 행의 값만 표시 |
| 최소 UI 변경 | RoundResultView 안의 직렬화된4개 슬롯 참조 묶음으로 충분하다. 별도 슬롯 프레임워크/서비스/프리팹 공장은 만들지 않는다. Reward1~4는 모두 `$620.png` Image이므로 기존 RectTransform 위치를 유지한 TMP 표시로 교체해 실제 StageCurrency를 쓴다. 실제 참가자 수만 활성화하고 남은 슬롯을 비운다. 닉네임/캐릭터/재화 값은 서로 같은 참가자 행이어야 한다. 사진이 없는 슬롯은 아래 YAML 최소안처럼 기존 합성 Image를 같은 Rect의 TMP로 교체하여 한국어 캐릭터 이름을 표시한다. 이 이름 최소표시는 현재 수용된 완료 범위다 |

추가 필수 수정 후보는 `S/03_Player/NetworkCharacterBridge.cs`, `P/Player.prefab`, `P/Players/Player_Cat.prefab`, `P/Players/Player_Dog.prefab`, 기존 `S/Data/RoundResultDTO.cs`, `S/06_UI/InGame/RoundResultViewModel.cs`, `S/06_UI/InGame/RoundResultView.cs`, `Assets/_Game/Scenes/GameScene.unity`다. M1의 bridge/prefab 완료본을 이어서 수정한다. `S/02_Network/PlayerSpawner.cs`·PlayerCharacterSelectionLogic은 실제 선택의 읽기 근거이며 위 안에서는 제품 수정이 필요하지 않다.

**Sprite 매핑의 실제 한계:** 현재 슬롯 이미지3종을 로컬 원본으로 직접 확인했다. 아래 PNG는 서로 다른 캐릭터3종의 초상화 세트가 아니다.

| 현재 리소스 | GUID / 직접 확인 결과 |
|---|---|
| `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Nickname 1 Container.png` | `bd12ac104106d4236a1a884347dd5828` — 고양이 그림과 NICKNAME1/WANTED 글자가 합쳐진 카드 |
| 같은 디렉터리 `Nickname 2 Container.png` | `66fad234ac7534a40b3db5f1b8a16a36` — 초상화 없는 NICKNAME2 카드 |
| 같은 디렉터리 `Nickname 3 Container.png` | `bf8a9c3356d7b4f3889677667c2d0f0a` — 초상화 없는 NICKNAME3 카드. 현재3·4번 슬롯이 공유 |
| `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/ingame/$620.png` | `987f73a6d42bf4bae8a3ab155e123957` — 현행 보상4곳의 고정 이미지 |

원숭이·강아지 Sprite 매핑은 이전 조사에서 미증명이었다. 관리자 후속 결정에 따라 **사진이 없으면 실제 prefab 식별에서 한국어 캐릭터 이름만 표시**하면 된다. 기존 선택 의미0=원숭이,1=고양이,2=강아지를 명시적으로 매핑하고, 미설정 식별은 `알 수 없음`으로 표시해 잘못된 동물을 주장하지 않는다. 미설정은 식별 연결 검수에서 별도로 잡는다. 모든 슬롯에 고양이 합성 카드를 재사용하지 않으며, 사진이 없는 슬롯의 합성 카드 Image는 제거/TMP 교체하고 기존 슬롯 RectTransform에 TMP 이름/재화를 표시한다. PlayerId%·슬롯 번호 기반 추정은 금지한다. 새 아트 제작·RenderTexture 시스템·런타임 썸네일 렌더러는 필요하지 않으며 범위 밖이다. 한국어 이름이 실제 prefab과 일치하면 사진 미확정 때문에11 완료를 보류하지 않는다.


#### M5 결과 버튼 입력과 커서 최소 보완

현재 `RoundResultView.Play(dto):178`은 DTO 저장 후 phase 연출만 실행하고, `:272`에서 ShowResultPanel로 자동 전이한다. 실패화면 RESULT 버튼→VM 이벤트→상세 패널/복귀 경로를 이 실제 연출 분기와 연결한다. NEXT STAGE는 단일 라운드 정책으로 제거/비활성화한다.

| 입력 원인 | 최소 수정 후보 / 처리 |
|---|---|
| 결과에서 Cursor None만 설정하면 마우스 OnLook이 다시 잠금 | 기존 `S/06_UI/InGame/PauseMenuLogic.cs`에 결과 화면의 입력 차단 상태를 pause와 구분해 소유시키는 관리자 안. `S/03_Player/PlayerInputHandler.cs:157` IsInputBlocked와 `:109` focus 복구가 그 상태를 함께 보게 한다. `RoundResultViewModel`의 기존 VContainer 생성자 주입으로 결과 진입/종료를 연결한다. 새 입력 서비스 없음 |
| SetPause(true) 재사용 부작용 | PauseMenuLogic.SetPause는 OnPauseStateChanged를 발행하고 `S/06_UI/InGame/PauseMenuView.cs:113`~117이 pause panel을 열므로 결과 화면에서 그대로 호출하지 않는다. 결과 입력 차단은 커서 해제/표시와 플레이 입력 차단만 담당하고 pause UI 이벤트를 열지 않는다 |
| Esc·포커스 충돌 | `S/06_UI/InGame/InGameUIView.cs:117`의 Esc pause 토글이 결과 화면을 덮지 않도록 결과 모드에서 차단한다. RESULT↔상세 복귀 동안에는 입력 차단/커서 해제를 유지하고, 실제 결과 UI 종료·로비 전환의 기존 커서 소유 흐름으로 반환한다. 중복 클릭·OnDisable·Dispose가 상태를 이중 해제하지 않도록 기존 생명주기에 연결 |

후속 검증 진입점은 `T/EditMode/PlayerSpawnerCharacterPrefabTests.cs`의 ResolvePlayerPrefabForSpawn_ValidVariants_ReturnsRoundRobinPrefab / InvalidAdditionalPrefab_ReturnsDefaultPrefab / TestCharacterIndex_ReturnsSelectedPrefab, `T/EditMode/InGameHUDLogicTests.cs:31` RoundResultDTO_RetainsEachParticipantValue, `T/Tests/RuntimePresentationPlayModeTests.cs:208` PauseMenu_ToggleDoesNotStopNetworkSimulationTime을 재사용한다. 테스트 실행은 `not_run`. Windows에서는 PlayerId/참가순서를 바꿔도 실제 생성 캐릭터가 DTO와 일치하는지,1~4인 슬롯 숫자와 카드의 짝, 임의 재화값 표시, 결과 상태의 마우스 이동/포커스 복귀/Tab/Esc/중복 클릭을 확인한다.사진 없는 캐릭터의 정확한 한국어 이름과 잘못된 고양이 이미지 비노출을 확인한다. 사진3종 확보는 완료 게이트가 아니다.

#### M5 scene YAML 최소 패치 인계 — 읽기 전용 확인

아래 기존 ID/행은 `Assets/_Game/Scenes/GameScene.unity`의 이번 정적 조회 기준이다. M3 작업 중이므로 구현자는 최신 완료본에서 해당 ID를 다시 대응하고 씬을 순차 수정한다. 계획자는 scene/UI/폰트를 변경하지 않았다. 신규 ID는 **미사용 확인한 제안값**이며 생성 완료를 의미하지 않는다. 코드 필드·이벤트 추가는 기존 M5 승인 후보 RoundResultView/ViewModel에서 수행하고 아래 명칭은 기술안으로만 사용한다.

| 기존 공통 계층 | GO / Rect / 추가 컴포넌트 ID와 근거 행 |
|---|---|
| RoundResultLayer | GO `1573736712` (:35631), Rect `1573736713` (:35649), View `1573736714` (:35673), CanvasGroup `1573736715` (:35717) |
| ResultAspectFrame | GO `1632288209` (:36959), Rect `1632288210` (:36977), CanvasGroup `1632288211` (:37002), AspectRatioFitter `1632288212` (:37014). 기존16:9 계층·제목 유지 |
| PlayerCards | GO `2057663299` (:47070), Rect `2057663300` (:47086). 중앙 anchor, 위치(0,-180), 크기1200×400 |
| RewardAmounts | GO `1709561151` (:38470), Rect `1709561152` (:38486). 중앙 anchor, 위치(0,30), 크기1200×100 |

**4슬롯 명시 배열:** 아래 이름/금액 쌍을 순서대로 View의 직렬화 슬롯4개에 연결한다. 각 기존 Image의 YAML 본문을 TMP 원형으로 **교체**하고 동일 fileID·GO·Rect·CanvasRenderer를 유지하는 최소안이다. Image와 TMP를 같은 GO에 중복 추가하지 않는다. 이8개 Image ID의 현재 씬 참조는 각 GO의 component 목록뿐임을 조회했다. 변경 후에는 같은 ID가 TMP가 되므로 Image 타입 필드로 연결하지 않는다.

| 슬롯 / 공통 x | 이름 GO / Rect / Image→TMP / CanvasRenderer (GO·Rect·Image 시작 행) | 개인재화 GO / Rect / Image→TMP / CanvasRenderer (GO·Rect·Image 시작 행) |
|---|---|---|
| 1 / -405 | `144836069` / `144836070` / `144836071` / `144836072` (:2926/:2944/:2963) | `264122090` / `264122091` / `264122092` / `264122093` (:5545/:5563/:5582) |
| 2 / -135 | `1126530195` / `1126530196` / `1126530197` / `1126530198` (:26791/:26809/:26828) | `1626471684` / `1626471685` / `1626471686` / `1626471687` (:36884/:36902/:36921) |
| 3 / 135 | `1033034933` / `1033034934` / `1033034935` / `1033034936` (:24581/:24599/:24618) | `1398574414` / `1398574415` / `1398574416` / `1398574417` (:31635/:31653/:31672) |
| 4 / 405 | `1390674480` / `1390674481` / `1390674482` / `1390674483` (:31430/:31448/:31467) | `447615993` / `447615994` / `447615995` / `447615996` (:9359/:9377/:9396) |

이름 Rect250×360, 금액 Rect140×66, 각 local y0·중앙 anchor/pivot를 유지한다. 이름 TMP 배열 `[144836071,1126530197,1033034935,1390674482]`, 재화 TMP 배열 `[264122092,1626471686,1398574416,447615995]`의 같은 index만 한 DTO 참가자에 배정한다. 실제 객체에서 받은 캐릭터 식별→한국어 이름, 해당 참가자 StageCurrency를 표시한다. 미참가 슬롯은 이름 GO와 금액 GO를 함께 숨긴다. 기존 고양이/NICKNAME·$620 Sprite는 TMP 교체로 표시되지 않으며 새 그림은 필요 없다. 이름만으로 참가자 식별이 부족하면 같은 TMP 안에서 기존 DTO PlayerId를 식별용으로 병기할 수 있으나 **캐릭터 결정에 PlayerId를 사용하지 않는다**. 이 추가 문구는 기술 선택이며 닉네임 원본을 창작하지 않는다.

**복제할 TMP/폰트:** ResultTitle의 GO `798496543` (:17146), Rect `798496544` (:17164), TMP `798496545` (:17183), CanvasRenderer `798496546` (:17275)를 원형으로 사용한다. TMP script GUID는 `f4688fdb7df04437aeb418b961361dc5`, class는 `Unity.TextMeshPro::TMPro.TextMeshProUGUI`. `m_fontAsset`은 fileID `11400000`, `m_sharedMaterial`은 fileID `-4896518376792443380`, 둘 다 GUID `87290193e0c734ce284e5475615078b6` (:17205/:17206). 실제 자산은 `Assets/_Game/Art_2D/Fonts/BMJUA_ttf SDF.asset`이다. 기존 정적 CharacterTable(:176726)에서 원숭이·고양이·강아지·알 수 없음·결과 보기·뒤로 및 숫자/쉼표/$ 글리프를 확인했다. 폰트 생성/변경 불필요하며 실제 렌더링은 not_run이다. 원형 제목의64pt를 모든 작은 금액/버튼에 그대로 복사하지 않고 기존 Rect 안의 자동 크기 조절·중앙 정렬로 맞춘다. 슬롯 TMP raycast는0, 버튼 TMP는1. 텍스트 초기값은 빈 값으로 두고 DTO 수신 후 채운다. 기존 ResultTitle 자체의 문구/위치는 변경 요구가 아니다.

| 버튼 / 상태 | 기존 또는 제안 ID·배치 | 바인딩 최소안 |
|---|---|---|
| 로비 — 기존 | GO `1253071235` (:28878), Rect `1253071236` (:28897), Button `1253071237` (:28916), Image `1253071238` (:28960), Renderer `1253071239` (:28990). 좌하단 anchor/pivot(0,0), 위치(80,60),270×91 | 기존 Button 유지. 한국어 라벨은 Image `1253071238`을 동일 ID의 TMP로 교체해 `로비로` 표시; 기존 TargetGraphic ID 그대로 사용 가능. `m_lobbyButton=1253071237`; 기존 func_OnLobbyClicked→OnLobbyRequested→VM.HandleLobbyRequested→GameManager.RequestReturnToLobby 재사용 |
| NEXT STAGE — 숨길 기존 GoButton | GO `2057664312` (:47109), Rect `2057664313` (:47128), Button `2057664314` (:47147), Image `2057664315` (:47191), Renderer `2057664316` (:47221). 우하단 anchor/pivot(1,0), 위치(-80,60),360×147 | GO m_IsActive=0, Button interactable=0, View의 m_nextStageButton 참조 제거/0. Bind/UnbindButtonEvents의 로비 연결, ApplyVisualPreset의 재활성화, SetResultButtonsInteractable의 Next 처리, ValidateReferences 성공 분기의 Next 필수 검사도 함께 제거. YAML 숨김만으로 완료 아님 |
| RESULT(결과 보기) — 신규 제안 | GO `9006005101`, Rect `9006005102`, Renderer `9006005103`, TMP `9006005104`, Button `9006005105` | 기존 GoButton Rect 위치/크기를 복제하고 parent=`1632288210`. Button 원형은 `1253071237`; TargetGraphic=`9006005104`, TMP=결과 보기. 실패 요약에서만 활성화 |
| 뒤로 — 신규 제안 | GO `9006005111`, Rect `9006005112`, Renderer `9006005113`, TMP `9006005114`, Button `9006005115` | RESULT와 같은 위치/크기/parent, TargetGraphic=`9006005114`, TMP=뒤로. 실패 상세에서만 활성화하므로 두 버튼은 겹쳐 노출되지 않음 |

신규 두 버튼은 Image 없이 기존 TMP를 Button의 TargetGraphic으로 사용한다. 각 GO의 component 배열에는 Rect/Renderer/TMP/Button을 명시하고 ResultAspectFrame의 `m_Children`에 두 Rect ID를 추가한다. 버튼 script GUID는 `4e29b1a8efbd4b44bb3f3716e73f07ff` (:28926). 현재 두 기존 버튼의 PersistentCalls는 빈 목록이며 View.Awake→BindButtonEvents가 연결하므로, 신규 버튼도 **기존 Bind/Unbind 방식 한 경로만** 사용한다. Inspector persistent callback을 동시에 추가하지 않는다. 새 View 직렬화 필드는 결과 보기 Button5105/뒤로 Button5115(각 위 전체 ID), PlayerCards GO2057663299/RewardAmounts GO1709561151, 명시 슬롯4쌍을 받도록 구현 시 확정한다.

**실패 전이 최소안:** 기존 ShowResultPanel 도달 시 ResultAspectFrame/배경/제목/로비는 유지하고 PlayerCards+RewardAmounts를 숨겨 실패 요약을 표시한다. 결과 보기 클릭→View 요청 이벤트→VM의 상세 상태 변경→View가 두 기존 그룹을 표시하고 결과 보기 대신 뒤로를 표시한다. 뒤로는 VM에 명시적으로 요약 상태를 요청하며 DTO를 다시 수집하거나 Play를 다시 호출하지 않는다. 새 패널 트리/새 연출 시스템 없이 기존 그룹 쌍을 상세결과 내용으로 쓴다. 성공은 기존 연출 후 상세를 바로 표시하고 실패용 결과 보기/뒤로는 숨긴다. 두 신규 이벤트는 서로 다른 목적 상태를 요청하여 같은 요청 중복 처리는 무효화한다. 기존 Start/Dispose의 View 이벤트 구독/해제에 연결하고 전환 중 입력·중복 클릭 차단을 함께 적용한다. 로비 요청 후에는 신규 두 버튼까지 비활성화한다. 커서 해제/플레이 입력 차단은 위 M5 입력 설계를 적용하며 뒤로에서 플레이 입력을 풀지 않는다.

**승인 후 검증 명세:** 명시4쌍·font/material 참조·유일 fileID·부모/자식 일치·Image 잔류 없음·Next 재활성화/필수검사 제거를 정적으로 확인한다. 같은 결과 DTO로 실패 요약→결과 보기→상세→뒤로→재진입, 로비/결과 보기/뒤로 중복 클릭과1~4인 행 활성화를 기존 M5 focused 경로에서 검증한다. 한글 글리프 존재는 화면 가독성/넘침의 증거가 아니므로 Windows Host/Client에서 금액 자릿수·창 비율·마우스/포커스 복귀를 별도 확인한다. 이번 조사 compile=N/A, tests/runtime/visual/Windows/build=not_run, Editor identity=N/A. M2의 관리자 컴파일 증거는 이 미구현 M5 설계의 검증으로 사용하지 않는다.

#### 입력·캐릭터 식별 추가 파일 인계 목록

이 표는 기존 M3/M5 파일 외에 필요한 표면을 정확히 정리한 것이다. 지정 구현자가 M1 완료본 위에서 순차 수정하며 계획자는 제품을 변경하지 않는다. 새 소스 클래스·아트 파일은 추가하지 않는다.

| 소유 묶음 | 정확한 파일 | 최소 변경 |
|---|---|---|
| M3 입력 | `Assets/_Game/Input/DevPirot.inputactions`, `Assets/_Game/Input/DevPirot.cs`, `S/03_Player/PlayerInputHandler.cs` | Tab 토글 액션·기존 생성 wrapper 갱신·로컬 pressed 이벤트. inputactions.meta와 NetworkInputData/MyButtons 변경 없음 |
| M3 소비 | `S/06_UI/InGame/InGameHUDViewModel.cs`, `S/06_UI/InGame/InGameHUDView.cs`, `Assets/_Game/Scenes/GameScene.unity` | 로컬 이벤트 구독/해제, 펼침 상태, 기존 CluePanel 노출/크기와 Tab 안내. 잠긴 커서 유지 |
| M5 실제 식별 | `S/03_Player/NetworkCharacterBridge.cs`, `P/Player.prefab`, `P/Players/Player_Cat.prefab`, `P/Players/Player_Dog.prefab` | 실제 prefab별 고정 식별값과 읽기 프로퍼티. 기본 원숭이0/고양이1/강아지2 명시, 미설정 unknown. Spawner 선택 알고리즘·PlayerSessionDTO 변경 없음 |
| M5 데이터·표시 | `S/Data/RoundResultDTO.cs`, `S/06_UI/InGame/RoundResultViewModel.cs`, `S/06_UI/InGame/RoundResultView.cs`, `Assets/_Game/Scenes/GameScene.unity` | 실제 객체 식별→참가자 DTO→4개 명시 슬롯의 한국어 캐릭터 이름/개인재화. 사진 없으면 이름 표시, 잘못된 합성 고양이 Image 비활성화 |
| M5 결과 입력 | `S/06_UI/InGame/PauseMenuLogic.cs`, `S/03_Player/PlayerInputHandler.cs`, `S/06_UI/InGame/InGameUIView.cs`, 기존 `S/06_UI/InGame/RoundResultViewModel.cs` | pause UI를 열지 않는 결과 입력 차단 상태, 커서 재잠금/포커스/Esc 충돌 방지. 기존 VContainer 등록·생성자 주입 재사용 |

## 6. 공유 파일 소유·의존관계

| 공유 대상 | 유일 작성자 / 순서 | 충돌 방지 조건 |
|---|---|---|
| PlayerInteractionController | M1 Gemini 완료본 → 현재 Codex 소유 | M2는 수명 전달 호출자 변경이 필요한 경우 M1 완료본을 인계받은 Codex가 순차 수정. 별도 잡기/가방 패치 병렬 적용 금지 |
| PlayerInventory·InventoryItem·카드 계약 | Codex / M2 소유 | M1 저장은 기존 commit 결과를 소비; D2 직렬화 확정 전에 중복 상태 필드 추가 금지 |
| PlayerInputHandler·NetworkCharacterBridge·플레이어 prefab | M1 Gemini 완료본 → Codex / M3/M5 | M1 완료본에서 입력/결과 식별을 순차 수정 |
| ItemPickup·LabItemAssetContractTests | Codex / M2 → M4 | 투척·회수 수명 전달 완료본을 기준으로 M4 이름 계약을 검토한다. 이름 해석은 ItemData getter가 담당하므로 ItemPickup 추가 수정은 필요할 때만 인계 |
| GameManager | Codex / M3 → M5 | 단서 배정 변경 검토본을 기준으로 결과/전이 변경을 이어서 작성 |
| 카드18개 데이터·이름 계약 | Codex / M2 → M4 | M2 완료본의 ID/수량/가중치/개별 수명·GUID를 보존하고 M4가 이름 키·한국어 fallback·테이블 연결만 순차 반영 |
| LabItemAssetBuilder | Codex / M2 → M4 | 카드 가중치와 상자 데이터 생성 원인을 같은 파일에서 순차 통합 |
| GameScene.unity | Codex / M5 단독 통합 | M1 prefab·M3 UI·M5 결과 요구를 모아 순차 저장. 리뷰 병행은 파일 작성 병행을 뜻하지 않음 |

관리자가 확인한 투척·회수 후보, `P/Items/Lab/LabCrate.prefab`, `Assets/_Game/Scenes/GameScene.unity`는 정확한 후보 목록에 반영했다. D2 추가 의존성·복원 리소스 의존성·한국어 키 데이터의 추가 파일은 관리자가 기술설계 인계에서 정확한 경로와 변경 내용을 승인 목록에 확정한다. 이는 정책 답변 재요청 게이트가 아니다. 다음 콘텐츠·재화 이월·범용 로컬라이징 체계는 범위에서 제외한다.

## 7. 승인 후 focused 검증 명세

아래는 실행 제안이며 현재 결과는 전부 `not_run`이다. 새 테스트 클래스명·미확인 CLI 명령을 성공 가능한 진입점처럼 기재하지 않는다. 표의 파일은 기존 확인한 테스트 진입점이고, 새 기대값/사례는 구현 후 해당 파일의 실제 production 소비 경로에 추가할 내용이다.

| 묶음 | 기존 테스트 진입점 | 변경 전 실패/변경 후 수용 조건 |
|---|---|---|
| M1 | PlayerInteractionStateLogicTests, PlayerMovementLogicTests, PlayerKickLogicTests | 조기 해제 잔류 없음, 대상 중력 적용, 웅크린 점프, 실제 킥 대상 판정. 입력/오디오 실경로는 아래 Windows 재현 필수 |
| M2 | EmojiStartingLoadoutTests, HotbarItemPolicyTests, EmojiCards17ReplacementContractTests, InventoryLogicPrecisionTest, LabWeightedDropTests | 승인 계약으로 세종 각5, 종류당9/FIFO 수명 보존, overflow 무손실, GUID 소비자 계약, 가중치 경계 |
| M3 | RoundClueDistributorTests, InGameHUDLogicTests, InGameHUDViewTests | 배정수/내용 보존과 결정론적 무작위 입력, 자신의 단서 펼침·리셋, 피드2초 |
| M4 | LabItemDataTests, LabItemAssetBuilderTests, LabItemAssetContractTests, LabItemRuntimePlayModeTests | 유효공격1·2회 생존/3회 파괴·중복 집계/드롭 방지·횟수 초기화, 일반상자 중력1·재생성 일치, 한국어 키 해석·기존 한국어 이름 fallback |
| M5 | InGameHUDLogicTests, NetworkPolicyTests, NetworkManagerLifecycleTests | RESULT 버튼·VM 이벤트·상세결과패널 진입/복귀·중복클릭, NEXT STAGE 제거/비활성, 기존 로비 복귀 권위·중복 방지, 실제 캐릭터·개인재화 표시 |

Windows 재현은 승인된 같은 변경분의 Host1+Client1에서 시작하며, 단서 인원별 확인만3/4인으로 확장한다. 현재 macOS 문서 작업이나 과거 결과를 Windows 증거로 사용하지 않는다.

| 재현 | 조건 / 관찰 결과 |
|---|---|
| W1 입력·물리 | Host와 Client가 각각 잡기 시작 후250ms 전/후 해제, 소지/조준 대상 가방 저장의 완료 전 해제·대상 변경·성공을 수행한다. 성공 SFX만1회, 잔류 잡기 없음. 웅크린 점프·피격 유지·잡기/킥 해제, 양방향 플레이어 킥, 전역/고정/서로 다른 대상 중력의 밀림과 월드 불이동을 확인한다. |
| W2 카드 | 승인 시작 세종 각5, 동일 종류 다른 RecoveryCount 획득→FIFO 투척→회수→다시 부착을 양쪽에서 확인한다. 슬롯은 종류당 하나,9장 초과에 카드/수명 손실 없음. 네트워크 복제와 기존 부착 수명 의미가 동일해야 한다. |
| W3 단서·피드 | 1/2/3/4인에서 승인 배정수와 서버1회 배정, 자신의 단서만 펼침/접기, 라운드 전환 초기화. 연속 이모지 사용 시2초 집계와 지도 즉시 이벤트를 각각 관찰한다. |
| W4 상자·이름 | Host/Client에서 일반상자에 유효공격1·2회 후 생존,3회에만 파괴를 확인한다. 일반/강공격 각각1회는 관리자 기본안으로 혼합 공격도 확인한다. 기존 킥의 한 공격 내 다중 collider는 한 번만 집계하고 서로 다른 유효공격은 각각 센다. 생성된 상자에서도 동일하게3타여야 한다. 드롭/Despawn1회·spawn/reset 횟수 초기화·단순 충돌 비집계·중력1을 확인한다. Lab21개는 기존 한국어, 카드18종(!217 포함)은 관리자 번역 기본안의 한국어가 표시되어야 하며 키·테이블 누락 시에도 각각 해당 한국어로 fallback한다. |
| W5 결과·전이 | 단일 라운드 성공/실패에서 참가자별 재화·실제 캐릭터·탈출 상태를 확인한다. 실패화면 RESULT 버튼→VM 이벤트→상세결과패널 진입·복귀·재진입과 중복클릭1회 처리를 확인한다. NEXT STAGE 노출·입력·로비 오연결이 없고, 명시적 로비 버튼은 중복 요청에도1회 처리되어 모든 Client가 로비로 돌아가야 한다. 다음 맵·재화 이월 검증은 제외한다. |

허가된 기능 단위 검증이 통과한 후 새 실패·새 변경 없이 전체 테스트를 반복 확대하지 않는다. 향후 코드 변경에는 프로젝트 규칙에 따른 컴파일 확인이 필요하나 이번에는 실행하지 않는다. Unity/직렬화 작업의 Editor 바인딩은 향후 승인 시 프로젝트 하네스에 따라 확정한다. 이번 identity=N/A를 제품 구현 시의 Editor 준비 완료로 재사용하지 않는다.

## 8. 범위·최적화·완료 상태

| 항목 | 상태 |
|---|---|
| 17항목 coverage | M1~M5 5묶음·ID01~17 승인 범위 구현 완료(관리자 최종 보고). 실행·런타임 coverage는 미증명 |
| 전체 프로젝트 milestone | `not_requested`; 전체 모듈 inventory·all Unit/all Integration·prebuild/built 명령·Player Build·외부 CI는 이번 focused 계획 범위에 추가하지 않음 |
| milestone/build metadata | `milestone_id`, evidence path, change-id, build_authority, build_run_id, build_artifact_hash는 `N/A (not_requested)`; 가짜 실행값/증거 경로 생성 없음 |
| 최적화 | 별도 최적화 `not_applicable`. 기존 중복 제거·추첨·인벤토리 정책 재사용. D2 고정 용량 직렬화 비용은 승인 후 확인 대상이며 측정 전 성능 개선을 주장하지 않음 |
| 주요 회귀/중단 조건 | 개별 카드 수명 손실, 중복 저장/드롭, 권위 밖 전이, 타인 단서 노출 발견 시 해당 묶음 미완료. 영향 변경만 재작업하며 임의 전체 롤백/기존 작업 삭제 없음 |

단계별 예상 시간은 관리자 기술설계와 구현 인계 후 산정한다. 직렬화·리소스 인계가 완료되기 전에 임의 완료 시간을 약속하지 않는다. 관리자 초기 검토는 우선 D1 계약 변경 표만2분 내 확인할 수 있다.

계획 문서 완료와 제품 구현 완료를 구분한다. 본 문서는 승인 범위 구현 완료·실행 품질 검증 not_run 상태로 `active/`에 유지한다. 승인 사실은 컴파일·검수·테스트 통과를 뜻하지 않는다. 구현 완료 보고는 각 ID의 `완료 / 기술설계 미완료 / not_proven / not_run`을 구분하고, 실제 변경 경로·컴파일 결과·승인된 focused 테스트 최신 결과·Windows 재현 증거를 연결해야 한다. 중요 지적은 같은 구현자가 수정하고 관리자가 재검토한다. 미실행 필수 증거가 남으면 완료 폴더 이동·CI 통과·Merge·Done으로 표시하지 않는다.

문서 작성 하네스 준수: 이번 정책 반영 시 `.agents/AGENTS.md` 직접 재독, 지정 계획 경로1개만 수정, 제품 변경 없음, 추가 위임·외부조회·Unity·테스트·커밋 없음. 사용자 허용 범위가 스킬 기본 절차보다 우선한다.
