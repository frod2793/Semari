# Semari Windows 네이티브 런타임 진단 — 2026-11-02

## 원인 및 결론

기존 `BuildSemariLevel01Scene.NativeSmoke`의 line 239 `Unity selected pair direct` 실패의 근본 원인은 **미확정**이다. 이 실패는 연결 및 양방향 데이터 검증 이후 발생했지만 원시 반환값과 후보 형식은 수집하지 않았고, 같은 Editor에서 수행한 아래 별도 진단에서는 네 개 피어 모두 정상 관측되었다. 이후 기존 2피어 smoke 재실행도 통과했지만 최초 실패의 원인이나 수정 여부를 증명하지 않는다. 타이밍이나 일시적인 후보 상태는 가설일 뿐 증명되지 않았다. 제품 수정은 하지 않았으며, 재현 시 실패 피어의 원시 반환값과 비식별 후보 형식을 함께 수집하는 것이 다음 단계다.

고정 libdatachannel v0.24.6 `src/capi.cpp`의 `rtcGetSelectedCandidatePair`는 양쪽 `copyAndReturn` 오류를 우선 반환하고 성공 시 NUL 포함 길이의 최댓값을 반환한다. `NativeRtcDriver`의 provider는 그 반환값을 전달하고 parser는 반환 길이 이내에서 양쪽 NUL과 후보 문법을 검사한다. 기존 synthetic 테스트는 이 길이 규약을 모사하나 실제 네이티브 후보나 실패 시점을 증명하지 않는다. 이번 실제 반환은 61이고 양쪽 문자열 길이 60으로 규약에 부합하며, 실제 후보 형식과 parser 사이의 결정적 불일치는 관찰되지 않았다. 관련 고정 소스 및 해시 근거는 `semari-p2p-transport-integration-2026-11-01.md`를 참조한다.

## 실행 및 결과

- 대상: `E:/Unity_workSpace/Projects/GW_Devpirot`, normal checkout, Unity 6000.3.26f1, PID 39376, port 7800. `unity status --format json`의 물리 경로 일치 및 `unity command editor status --project-path ...`의 ready, compiling=false, stopped 확인. autotick은 전달받은 기존 활성 상태이며 Editor 재시작이나 PlayMode는 하지 않았다.
- `unity command script run --file AgentScripts/VerifySemariWindowsRuntime.cs --entry VerifySemariWindowsRuntime.Run --dry_run true --project-path E:/Unity_workSpace/Projects/GW_Devpirot --format json`: 성공, diagnostics 0, compile 107ms, 실행 없음.
- XML 주석만 수정한 최종 소스의 같은 dry-run: 성공, diagnostics 0, compile 41ms, execute 0ms. 네트워크 검증은 반복하지 않았다.
- 같은 명령에서 `--dry_run true` 제거: 실행 완료, diagnostics 0, 217ms. 스크립트 완료 자체와 아래 검증 결과를 구분한다.
- 메인이 최종 주석 수정본을 별도 실행한 원시 CLI 출력: `Temp/semari-windows-runtime-local3.json`. diagnostics=[], compileMs=39, executeMs=234, 내부 elapsed_ms=231; 아래 네 피어 연결·채널·후보·정리 결과가 모두 동일하게 관찰되었다. 앞의 217ms 결과는 작업자의 별도 이전 실행이다.
- 로컬 엔드포인트 3개, 호스트-클라이언트 링크 2개 및 피어 컨텍스트 4개: 모두 Connected. 네 컨텍스트의 channel open mask=3, 수신 payload identity mask=3; 양쪽 방향 ctrl/state 바이너리 전송 성공.
- 네 피어 각각 native raw return=61; 로컬 및 원격 모두 길이 60, 8 토큰, `a=candidate` 접두사, host 타입, CR/LF 없음. 각 driver 결과 observed=true, relay=false. 주소 및 비밀값은 수집 결과에 출력하지 않았다.
- 각 driver: close 후 active=0, retired=0; dispose 후 active=0, retired=0, queue_closed=true. 이는 이 한 번의 로컬 실행에 대한 관찰이다.
- 메인 담당자 보고: 01:35:10Z 기존 `BuildSemariLevel01Scene.NativeSmoke` 재실행은 diagnostics=[], compileMs=127, executeMs=214, success=true; Connected=2, channels=3/3, receive=3/3, direct=2, handles=0, Dispose=1, 내부 ms=210. 최초 실패를 지우거나 원인 해결로 해석하지 않는다.
- 메인 담당자 보고: 별도 `NativeRtcContractTests` EditMode 37 passed, 0 failed, 0 skipped (`Temp/semari-windows-native-contract-tests.json`, 원본 `Temp/pipeline_test_status.json`); 본 작업자가 재실행하지 않았다.
- Photon 실제 세 사용자 라이브 로비: `blocked_missing_realtime_config`. 사용자가 별도 Realtime 구성이 없다고 확인했으며 다른 자격 증명을 찾거나 재사용하지 않았다. 로컬 세 엔드포인트 결과는 Photon 검증이 아니다.
- TURN/relay: `not_run`, 승인된 무료 정책이 확인된 TURN 구성이 없다. Player build, PlayMode, 전체 테스트 스위트: `not_run`.

## 실패 기록 (collected)

- 증상: 기존 smoke의 selected-pair direct assertion 실패. 환경: 위 Windows Editor; 실제 native 연결과 데이터 roundtrip 이후. 원인: 미확정. 조치: 제품 수정 없이 비식별 진단 스크립트 실행. 검증: 후속 로컬 실행 4/4 direct; 이후 기존 smoke 재실행은 통과했으나 최초 실패의 재현 및 수정 확인은 `not_run`. 재발 방지: 실패 시 raw 반환값·각 후보의 비식별 형식·드라이버 판정을 같은 시점에 기록하고 재현 후에만 최소 수정과 회귀 테스트를 제안한다. 승격: 미승격.
- CLI 구버전 명령 예시 `editor_status`, `list`는 각각 rename/not found 응답; 현재 `editor status` 및 `status`로 대상 확인. 초기 `script run --method`는 잘못된 인자로 거절되었고 `--entry`로 교정해 dry-run 컴파일했다. troubleshooting 색인을 확인했으며 일치 항목은 없었다.

## 하네스 준수

`.agents/AGENTS.md`, 실제 pending 프로필, core/optimization, 현재 Unity CLI/worktree 가이드 및 troubleshooting 색인을 읽고 적용했다. 허용된 진단 스크립트와 이 보고서만 작성했으며 제품 코드·설정·에셋을 수정하지 않았다. Editor CLI를 사용하고 메인에게 소유권을 요청한 후 대상과 상태를 확인했으며, Orca orchestration으로 결과를 전달했다. 별도 서브에이전트 호출은 없었다. 미실행 검증은 위에 명시했다.


