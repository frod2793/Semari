# Semari WebGL 참가 실패: 확정 원인과 수정 계획

작성일: 2026-11-13 · 작성자: 윤승종 · 기준: dev `f43867c3`

**현재 상태: 승인된 Task 1~3 및 후속 ctrl 메시지 8종 수정·검증 완료. 실제 WebGL 3인 참가/Level01 이동·점프/호스트 탭 비가시·복귀 수용 조건 PASS; 남은 콘솔 문제와 not_run은 아래 결과에 분리했다. 커밋·푸시하지 않았다.**

WebGL 라이브러리 객체의 속성에서 생성한 `TextEncoder` 인스턴스가 Emscripten 출력에서 `{}`로 직렬화된다. 호스트의 SDP 인코딩이 `TypeError`로 실패하여 offer가 시그널링 큐에 들어가지 못한다. 호스트는 두 상대 각각 3회 재시도한 뒤 피어를 닫고, 참가자는 준비 완료를 받지 못해 약 45초 후 `Offline Failed`가 된다.

## 1. 수용 조건과 이번 범위

승인 범위는 Task 1~3과 후속 ctrl 메시지 8종 보완이다. 제품 수정은 SemariRtc.jslib 한 개로 제한하고, 외부 회귀·Development 빌드·3인 검증 및 이 문서 결과 갱신을 수행한다. 커밋·푸시와 다른 제품 수정은 하지 않는다.

수정 후 수용 조건은 다음과 같다.

1. 실제 WebGL 빌드에서 SDP·candidate UTF-8 인코딩이 동작하고 피어가 `Connected`까지 진행한다.
2. 격리된 브라우저 컨텍스트 3개가 `?room=<동일 코드>`로 참가해 `3/3`을 표시한다.
3. 3인 Ready → 스테이지 투표 → Level01 → 세 동물의 이동·점프·착지를 다른 화면에서도 확인한다.
4. 호스트 **탭 비가시**에서 클라이언트의 `호스트 일시정지` 표시, 원래 탭 복귀 후 재개를 확인한다. 단순 데스크톱 창 포커스 상실과 구분한다.
5. 예외·콘솔·영상·실제 빌드 결과와 자동 생성 변경 목록을 보고한다. 임의의 성공 신호나 단계 강제 주입은 사용하지 않는다.

## 2. 확정 원인과 직접 증거

| 계층 | 관찰 | 증거 |
|---|---|---|
| 원본 플러그인 | `SemariRtc.jslib:55`가 `$semariRtcState` 속성에서 `new TextEncoder()`를 실행한다 | `Assets/_Game/Plugins/WebGL/SemariRtc.jslib` |
| 빌드 도구 | 설치된 SDK `src/jsifier.js:45`의 `stringifyWithFunctions`는 객체의 own enumerable key만 순회한다. TextEncoder 인스턴스의 own key는 없다 | `/tmp/semari-webgl/evidence/sdk-serialization-proof.json` |
| 실제 빌드 출력 | 변경하지 않은 `site.framework.js:9385`에 `utf8Encoder:{}`가 들어 있다 | `/tmp/semari-webgl/site/Build/site.framework.js` |
| 브라우저 | SDP 생성·`setLocalDescription` 뒤 `encodeUtf8`에서 `this.utf8Encoder.encode is not a function` | `/tmp/semari-webgl/evidence/confirmed-utf8-error.json` |
| 실패 전파 | offer catch → `failPeerAndPurge` → JS 피어 종료 → C# `BrowserRtcDriver.TryPollEvent`/`P2PLinkHub.Poll` 재시도 | `/tmp/semari-webgl/evidence/browser-log-diagnostic.json` |

SDK의 실제 직렬화 함수를 사용한 저장소 밖 재현 결과:

```text
encoderOwnKeys: []
beforeEncode: "function"
serialized: "{utf8Encoder:{}}"
afterEncode: "undefined"
```

WebGL 원본 빌드, SwiftShader 헤드리스 Chrome, 일반 Chrome 창에서 모두 참가 실패를 재현했다. 상태 관측 시 호스트에서 `localDescription.type=offer`인 PC 6개가 모두 닫혔고 `iceGatheringState=new`였으며, 참가자에는 PC가 생성되지 않았다. 즉, ICE 설정을 조정하기 전에 이미 로컬 JS 예외가 발생한다.

### 진단과 원본 실행의 구분

- 원본 실패 영상은 변경하지 않은 `/tmp/semari-webgl/site/`의 일반 Chrome 실행이다.
- 별도의 `/tmp/semari-webgl/diagnostic-site/` 복사본에만 catch 예외·피어 종료 stack·큐 enqueue 로그를 추가했다. 인코더 값·네트워크 데이터·재시도 규칙은 바꾸지 않았다.
- 두 번째 헤드리스 관측은 브라우저의 PC 생성·상태 이벤트만 기록했다. 제품 저장소 파일은 편집하지 않았다.
- `chrome://webrtc-internals`도 열어 관측했으나 이번 실행에서는 PC 항목이 나오지 않아 유효한 PeerConnection dump를 확보하지 못했다. 이를 “피어가 생성되지 않았다”는 증거로 사용하지 않는다. PC 관측 로그, 원본 빌드 출력, SDK 직렬화 재현, 예외 stack이 확정 원인의 근거다.
- 기존 graphify 그래프는 구형 `Scripts/02_Network` 구조를 가리켜 현재 Semari 흐름의 권위로 사용하지 않았다. 아래 흐름은 실제 현재 파일을 읽어 확인했다.

## 3. 참가 흐름과 가설 판정

| 단계 | 현재 코드·동작 | 판정 |
|---|---|---|
| URL 파싱 | `RoomEntryAdapter:45`가 `Application.absoluteURL`을 읽고 `RoomEntryRequest.TryParse`가 `room` 키를 검증해 Join 요청을 만든다 | 실제 URL·호스트 코드 일치. 직접 원인 아님 |
| Photon 연결 | `PhotonRoomConfig.CreateClient/CreateSettings`는 `UNITY_WEBGL && !UNITY_EDITOR`에서 WSS를 선택한다. 설정은 기존 config source 경로를 사용한다 | Name/Master/Game Server WSS 연결 관측. UDP 오선택 아님 |
| 방 참가 | 호스트의 `PhotonP2PSessionAdapter.HandlePlayerEntered:651`가 상대 actor를 등록한 뒤 `m_hub.AddPeer`를 호출한다 | 호스트의 원격 피어 생성이 발생했으므로 해당 시도의 Photon 방 참가 자체는 이루어졌다. 다른 지역/AppVersion 때문에 방을 못 찾은 것이 현재 실패 원인 아님 |
| 로컬 offer | `P2PLinkHub.BeginAttempt:475` → `BrowserRtcDriver.CreateOffer` → `SemariRtc_CreateOffer` → `setLocalDescription` → `encodeUtf8` | **여기서 확정 예외** |
| 시그널 발행 | 정상이라면 `enqueueRingEvent(LocalOffer)` → `BrowserRtcDriver.TryPollEvent` → `P2PLinkHub.LocalSignal` → `PhotonP2PSessionAdapter.HandleLocalSignal` → `PhotonSignaling.Send`의 offer 이벤트101 | 실패 시 이 LocalOffer 큐 적재에 도달하지 못한다. Photon 수신 필터를 먼저 고칠 근거 없음 |
| 원격 offer/answer | `PhotonSignaling.Receive`는 멤버·역할·epoch·attempt를 검사하고 `P2PLinkHub.ReceiveSignal`이 클라이언트 피어를 생성한다 | offer가 오지 않아 클라이언트 PC 생성0. 현재 관측으로 필터 자체 결함을 확정하지 않음 |
| ICE | `SemariRtc.jslib`에 `onicecandidate`와 `onicegatheringstatechange`가 등록돼 있다. `RtcPeerConfig`는 `TurnDevCredentialSource.Load` 경로를 사용한다 | 로컬 예외가 후보 수집보다 먼저 피어를 닫는다. STUN/TURN 유효성·실제 relay 경로는 아직 미검증이며 이번 원인으로 단정하지 않음 |
| 재시도·타임아웃 | 호스트 초기 attempt 최대3회. 클라이언트 `InitializeTransport:580`는 준비 완료 제한을45초로 설정하고 `CheckDeadlines:440`가 `FailStart` 처리 | 2상대×3회=PC6개, 약45초 뒤 참가 실패와 일치. 타임아웃 확대는 해결책 아님 |
| Native 차이 | `SemariRootLifetimeScope.CreateRtcDriver`는 WebGL에서 BrowserRtcDriver, 데스크톱에서 NativeRtcDriver를 사용한다 | 데스크톱 성공은 이 JS 인코더의 검증이 아니었다 |

## 4. 수정 Task 1 — 인코더를 브라우저 런타임에서 초기화

**예상: 5분. 수정 파일: `Assets/_Game/Plugins/WebGL/SemariRtc.jslib` 한 개.**

- [ ] 라이브러리 객체 선언의 `utf8Encoder` 초기값을 `null`로 둔다.
- [ ] `ensureInitialized()` 안에서 지원 여부를 확인하고 `new TextEncoder()`를 한 번 생성한다. 함수 본문은 런타임에 실행되므로 native instance의 prototype이 유지된다.
- [ ] `encodeUtf8`의 기존 수동 UTF-8 fallback을 보존한다. 매 SDP마다 encoder를 새로 만들거나 공통 네트워크 계층을 재설계하지 않는다.
- [ ] offer/answer의 catch에는 동작·peer 식별자·오류 이름 정도의 제한된 진단을 남기는 최소 변경을 검토한다. SDP·ICE 자격 증명·TURN 비밀은 로그에 남기지 않는다.

의도 예시(아직 적용하지 않은 계획):

```javascript
utf8Encoder: null,
// ensureInitialized()의 1회 초기화 경계 내부:
this.utf8Encoder = typeof TextEncoder === "function" ? new TextEncoder() : null;
```

링 용량·wire frame·epoch/attempt/token 검사·시퀀스 소유권·15/45초 타이머·강제 relay 정책·포커스 정책은 그대로 둔다. `BrowserRtcDriver.cs`, `PhotonSignaling.cs`, `PhotonRoomConfig.cs` 수정은 현재 근거로 필요하지 않다.

## 5. 수정 Task 2 — 생성된 WebGL 코드의 회귀 검사

**예상: 5~10분. 테스트 하네스는 `/tmp/semari-webgl-test/`에 두고, 제품 참조나 테스트 전용 API를 추가하지 않는다.**

- [ ] 실제 SDK 직렬화 재현으로 현재 실패가 “브라우저에 TextEncoder가 없음”이 아니라 prototype을 잃은 빌드 객체임을 고정한다. 기존 `/tmp/semari-webgl-test/serialization-proof.cjs`를 재사용한다.
- [ ] 수정한 WebGL을 실제 빌드하고, 복사본에 읽기 전용 검사 접근자만 넣어 런타임 `typeof utf8Encoder.encode === 'function'`을 확인한다.
- [ ] 실제 생성된 코드의 `ensureInitialized`와 `encodeUtf8`를 호출해 ASCII SDP, 한글·보충 문자를 포함한 문자열, candidate를 native TextEncoder 결과와 비교한다. 원본 `.jslib`를 Node에서 바로 실행한 결과만으로 PASS하지 않는다.
- [ ] TextEncoder 미지원 fallback은 별도 복사본 fixture에서 확인한다. 정상 브라우저의 설정이나 사용자 환경을 낮추지 않는다.
- [ ] 기존 관련 EditMode `BrowserRtcContractTests`, `PhotonSignalingTests`, `P2PLinkHubTests`를 승인 범위에서 실행해 프레이밍·중복 제거·재시도 계약을 보존한다. C# 테스트만으로 이번 빌드 직렬화 회귀가 검증됐다고 주장하지 않는다.

테스트는 생성된 산출물의 동작을 검사한다. 소스 문자열에 `utf8Encoder: null`이 있는지만 비교하는 구현 복제 테스트는 만들지 않는다.

## 6. 수정 Task 3 — 실제 3인 WebGL 수용 검증

**예상: 캐시 상황에 따라 빌드 1~10분, 브라우저 검증·녹화 5~10분.**

대상: Unity `6000.3.26f1`, 물리 프로젝트 `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, Development WebGL 산출물 `/tmp/semari-webgl/`.

- [ ] CLI/Pipeline batchmode로 빌드한다. 기존 외부 빌더의 Windows DLL2개 메모리 제외·정확 복원·메타 SHA/size/mtime 검사를 유지한다. 저장소의 플랫폼 설정을 임의 저장하지 않는다.
- [ ] MIME·압축 헤더·COOP/COEP를 갖춘 로컬 서버에서 격리된 컨텍스트3개를 연다. 호스트 자동 방 생성, 두 페이지의 `?room=<코드>` 참가와3/3을 실제 화면으로 확인한다.
- [ ] 3인 Ready → 첫 스테이지 → Level01 → 각 로컬 동물의 이동·점프·착지를 원격 화면에서 확인한다. DevTools로 phase/Ready/호스트 신호를 강제 설정하지 않는다.
- [ ] 일반 Chrome의 호스트 컨텍스트에서 다른 탭을 열어 `document.visibilityState=hidden`을 실제로 확인한다. 클라이언트 HostPaused 오버레이와 호스트 복귀 후 재개를 녹화한다. 합성 visibilitychange만 확인했다면 실제 탭 시험과 분리해 보고한다.
- [ ] 브라우저 콘솔과 WebRTC 연결 상태, 가능하면 webrtc-internals dump를 보존하고 세 페이지 영상을 합성한다. 영상 길이·해상도·전체 디코딩을 확인한 뒤 브라우저·서버·우리 Player/배치를 종료한다.

첫 인코더 수정 뒤에도 연결이 실패하면 새 로그로 후속 원인을 별도 분리한다. 이번 원인을 고쳤다는 이유로3인 수용 조건을 PASS로 바꾸지 않는다.

## 7. 현재 검증 결과·위험

- WebGL Development 빌드는 성공: 오류0, 경고114, 7분15.017초. 모듈 설치도 확인했다. 빌드 성공과 실제 멀티 접속 성공은 다르다.
- 원본 헤드리스·일반 Chrome 모두 방 생성까지만 성공. 두 참가자는 약45초 후 실패했다. 3인 Ready/Level01/원격 동작/호스트 탭 비가시 오버레이는 `not_run`이다.
- 원본 브라우저 `pageerror`·console type `error`는0이었지만 Unity가 `console.log`로 출력한 unsupported shader 오류4종×페이지3=12건과 참가 실패 warning2건이 있었다. “브라우저 오류0”으로 축약하지 않는다.
- unsupported shader는 별도 문제이며 이번 참가 실패와의 인과는 확인되지 않았다. 인코더를 고친 뒤 실제 Level01 렌더링을 검증해야 한다.
- UTF-8 인코더를 런타임 초기화해도 이후 ICE/NAT/TURN·answer 경로의 추가 결함이 없다고 보장하지 않는다. 현재는 offer 발행 전에서 막혔다.

## 8. 산출물·보존 경계

영상·스크린샷·한국어 결과 보고: `~/Downloads/Semari_테스트영상_20261113/webgl/`.

주요 조사 증거:

```text
/tmp/semari-webgl/evidence/summary.txt
/tmp/semari-webgl/evidence/build-manifest.json
/tmp/semari-webgl/evidence/browser-log-attempt1.json
/tmp/semari-webgl/evidence/browser-log-attempt2.json
/tmp/semari-webgl/evidence/browser-log-headful.json
/tmp/semari-webgl/evidence/browser-log-diagnostic.json
/tmp/semari-webgl/evidence/confirmed-utf8-error.json
/tmp/semari-webgl/evidence/sdk-serialization-proof.json
/tmp/semari-webgl/evidence/webrtc-internals-state.json
/tmp/semari-webgl/evidence/auto-changed-files.json
```

빌드 전환이 자동으로 텍스처 메타150개와 `ProjectSettings.asset`을 변경했다. 기존 `.DS_Store`2개를 포함한 당시 tracked dirty는153개였다. `PerformanceTestRun*`4개도 중간에 생성됐으나 최종 status에는 없다. 이후 제거 주체는 미확인이며 worker는 삭제·복원하지 않았다. 이 worker는 메타·설정 자동 변경을 되돌리지 않았으며 코디네이터가 처리한다. 조사 중 새로 추가하는 저장소 파일은 이 계획 문서 한 개뿐이다.

직전 데스크톱 개선3건은 잠금 해제 후 최신 Standalone 빌드로 보완 검증했고 `fixes/desktop_fixes_session.mov` 및 `lobby_return_3of3.png`에 기록했다. 이는 WebGL 검증의 대체 증거가 아니다.

하네스 준수: 작업마다 직접 재독, Unity CLI/Pipeline만 사용, 제품 수정·추가 worker·커밋·푸시 없음, Rabbit_Rush 조작 없음, 보호·검증 기준 완화 없음. Inspector 재할당·직렬화 제품 필드 변경·새 이벤트 구독은 이번 계획에서 발생하지 않는다.


## 9. 승인 후 실행 중간 결과 — 2026-11-13

Task1의 인코더 런타임 초기화(제품2줄) 적용. 실제 SDK 직렬화 회귀에서 수정 전 TypeError를 재현하고 수정 후 normal3/fallback3 통과. 실제 새 생성 WebGL코드의 브라우저 검사에서도 encoder method=function 및 normal3/fallback3 통과. 관련 EditMode23/23, Development WebGL 빌드 오류0·경고108·36.249초.

후속 차단: 호스트는3/3이지만 두 클라이언트는 InRoom0/3·빈 슬롯을 유지해3인Ready에 이르지 못함. 새 로비 UiSnapshot(type17,262B)이 WebGL JS 최종seq 정규화 목록에서 누락됐음을 확인했다. `SemariRtc.jslib.isValidSemariProtoPacket`에 type13~18과42/43이 없고, C# WebGL Send는 의도적으로 JS에 seq 단독소유를 맡긴다. 현재 UiSnapshot의 seq0이 Welcome0 뒤에도 그대로 전송돼 ctrl 중복 제거에서 거절되는 것이 직접 원인이다.

저장소 밖 실제 SemariRtc_Send 회귀: Welcome0 수신 뒤 nextCtrlSeq=1 상태에서 UiSnapshot 두 개가 seq0/0(정규화false, nextCtrlSeq=1 유지), 기존 LobbyReady11은 seq1(정규화true)로 전송됨. 증거 `/tmp/semari-webgl-fix/evidence/ui-sequence-proof.json`, `ui-sequence-red.log`, `followup-host-3of3.png`, `followup-client-0of3.png`.

이 후속 수정은 아직 적용하지 않았다. 제안은 같은 jslib의 엄격한 메시지 크기 목록을 C# ValidateShape와 일치시키는 것(Nickname13=79,SwapRequest14=22,SwapReply15=15,StageVote16=16,UiSnapshot17=262,LoadingReadyStatus18=16,EmojiRequest42=15,EmojiEvent43=19; Emoji는 현재 C#규칙처럼ctrl)이며, 일반바이너리 무변형 통과·잘못된크기 정규화 금지·JS seq 단독소유를 유지한다. 실행에는 코디네이터의 범위 확장 결정이 필요하다. Level01·탭비가시/복귀는 현재 not_run이다.

## 10. 후속 수정 승인과 C#↔jslib 대조표

코디네이터가 2026-11-13 추가8개 case 및 회귀·재빌드·3인 검증을 승인했다. 근거는 `WireMessageType.cs`의 enum과 `P2PLinkHub.ValidateShape`의 헤더 포함 전체 크기다. state 채널은 Input/Snapshot만 사용하므로 아래8개는 모두ctrl이다.

| C# 메시지 | ID | 전체 bytes | JS 정규화 채널 |
|---|---:|---:|---|
| Nickname | 13 | 79 | ctrl0 |
| SwapRequest | 14 | 22 | ctrl0 |
| SwapReply | 15 | 15 | ctrl0 |
| StageVote | 16 | 16 | ctrl0 |
| UiSnapshot | 17 | 262 | ctrl0 |
| LoadingReadyStatus | 18 | 16 | ctrl0 |
| EmojiRequest | 42 | 15 | ctrl0 |
| EmojiEvent | 43 | 19 | ctrl0 |

저장소 밖 `test-wire-shapes.cjs`는 C# enum·ValidateShape에서 종류/길이를 직접 추출해 JS와 대조한다. 수정 전 유효Nickname13 인식에서 실패했고, 수정 후 정상8종·길이±1·잘못된채널·일반바이너리·원본버퍼불변·Heartbeat공유seq·65535wrap을 포함한37case가 통과했다. 인코더SDK회귀6개도 재확인 통과. 범위는 같은 jslib의8개case 추가이며 다른 제품 파일은 수정하지 않았다.

## 11. 최종 실행 결과

- 제품 diff: SemariRtc.jslib +10/-1행; 런타임 TextEncoder 초기화와 위8개 strict case만 변경했다. C#·설정·씬 수동 편집 없음.
- 회귀: SDK 인코더6건, 실제 SemariRtc_Send37건 PASS; 최종 생성 framework 복사본의 native/fallback6건 및8종 shape 정상/길이±1/채널오류 검사 PASS. 관련 EditMode23/23 PASS(인코더 수정 후,8종 추가 전 C# 계약 테스트).
- 최종 Unity CLI/Pipeline WebGL Development 빌드 /tmp/semari-webgl-fixed/site: Succeeded, errors0 warnings108,32.108884초. 저장소 밖 빌더 사용; 배포 원본 검사 주입 없음.
- 실제 수용 조건1~5 PASS: 4DM9EL 세 페이지 모두3/3 → Ready → 스테이지 → Level01 → Dog/Cat/Hamster 이동·점프·착지 원격 확인. VSUQB6 별도 세션에서 실제 hidden→visible, 두 클라이언트 ‘호스트 일시정지’ 표시/해제와 이동 재개 확인.
- 비가시 도구 제한을 해결하기 위해 /tmp 설치 Playwright의 기본 Emulation.setFocusEmulationEnabled 호출만 false로 변경했다; 빈 페이지에서 실제 hidden→visible 재현 후 최종 세션 수행. 제품 document 속성/이벤트 합성·성공 상태 주입 없이 검증했다. 앞선 visible 유지 시도는 PASS에서 제외했다.
- 영상: ~/Downloads/Semari_테스트영상_20261113/webgl/webgl_multi_session.mov(102.44초,2880x600,3페이지 합성), webgl_host_tab_hidden.mov(20.08초,1920x600,두 클라이언트). 모두25fps·무음·ffprobe/전체 디코딩 확인. 이전 실패 영상 old_ 접두 및 중간 실패 old_webgl_partial_roster.mp4 보존.
- 콘솔 미해결: 각 페이지 Unity log shader ERROR4종(총12), 메인 pageerror pointer-lock WrongDocumentError2/NotAllowedError1, 최종 비가시 WrongDocumentError1; browser error/requestfailed0과 구분. 기본지형/캐릭터/동기화 성립; 일반 수동 조작 재현 여부 미확인. 추가 제품 수정하지 않았다.
- 자동 변경151개(PNG.meta150 + ProjectSettings1) 그대로 보존; 정확 목록 및 tracked154개 전체 상태는 Downloads/webgl/evidence/automatic-changes.txt와 git-status.txt. 기존 DS_Store2/recovered md 보존. 새 PerformanceTestRun 없음.
- 산출물 상세/로그/프레임/해시: 같은 폴더 README_webgl.txt 및 evidence/. 플레이어/테스트 브라우저/우리 HTTP 서버 종료, GW 배치 잔존 없음; Rabbit 제어 없음.
- not_run: PlayMode 전체·전체 EditMode·다른 브라우저/모바일·배포 호스팅·원격 단말/NAT/TURN 성능·장시간 안정성·음성. 하네스 직접 재독, 승인 구현 worker 단독, exact-root CLI/Pipeline, MCP·커밋·푸시 없음.
