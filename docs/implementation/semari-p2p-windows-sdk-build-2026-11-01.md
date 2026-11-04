# Semari Windows x64 Native SDK 공식 재현 빌드 및 Unity 플러그인 연결 증거 — 2026-11-01

- 작성자: 윤승종
- 적용 완료 작업: `task_9673eadff897` / `ctx_8423d4a98545`.
- 실행 루트: `E:/Unity_workSpace/Projects/GW_Devpirot` (`normal_checkout`, branch `work/semari-remaining-20261101`, HEAD `55144edf`).
- 목표: libdatachannel v0.24.6 및 MbedTLS 3.6.5 공식 고정 소스를 fresh scratch에서 standalone x64 Release /MD로 재현 빌드하고, PE/export/ABI 정합성을 검증한 뒤 Unity 플러그인(`Assets/_Game/Semari/Plugins/Windows/x86_64/datachannel.dll`)으로 배치 및 임포터 구성을 완료한다.

---

## 0. 복구 타임라인 (Recovery Timeline)
1. **이전 세션 (PID 34236)**: Unity Editor가 `Opening project / InitializeAssetDatabase 4%`에서 3분 이상 정체되어 사용자 보존 지침(강제종료/Library삭제 금지)에 따라 대기 중단 후 `blocked / not_run`으로 인계.
2. **복구 재기동 (사용자 명시 승인)**: 이전 PID 34236이 종료되고, 신규 PID 49528 (headless 모드)로 Unity Editor가 기동되어 초기 캐시 재구축 및 패키지 등록 시작.
3. **컴파일 파이프라인 진척**: netcorerun `ScriptCompilationBuildProgram.exe` 완료(8m:44s, ExitCode 0), `bee_backend.exe` (PID 24252) ScriptAssemblies 컴파일 진행.
4. **빌더 준비**: `AgentScripts/ConfigureSemariWindowsNativePlugin.cs`에 Android/iOS getter 검증 추가 및 Roslyn `csc.exe` 컴파일-온리 사전 검증 통과(Exit Code: 0, `plugin-importer-check.dll` 7,168 bytes).
5. **추가 복구**: PID 49528은 더 이상 실행 중이 아니며 종료 원인은 확인되지 않았다. Coordinator가 사용자 승인 범위에서 같은 프로젝트를 PID 37276으로 열었고 라이선스 연결 끊김 대화상자에서 Retry 후 entitlement가 확인됐다. Pipeline은 포트 7800, Unity 6000.3.26f1 및 동일 프로젝트 경로를 보고했으나 `starting`이었다. 초기 스크립트 컴파일 650.966345초, 1441개 노드 exit 0 및 asset refresh 완료 후 extension 초기화에 머물렀다.
6. **이전 복구**: 사용자 승인으로 PID 37276을 종료했으나 CLI close/open이 응답하지 않았다. Editor 부재 확인 후 headless PID 7656을 기동했지만 관측 기간에 Pipeline이 준비되지 않았다.

---


## 후속 복구 및 실제 Editor 영수증 (2026-11-02)

승인된 복구 후 PID 39376이 대상 Editor다. `unity status --json`은 포트 7800, Unity 6000.3.26f1, 정확한 물리 프로젝트 경로 `E:/Unity_workSpace/Projects/GW_Devpirot`를 보고했다. `unity command editor status --project-path E:/Unity_workSpace/Projects/GW_Devpirot --format json`은 동일 경로와 ready, compiling=false, domainReloadInProgress=false를 반환했다. `unity command editor set_auto_tick --enable true --project-path E:/Unity_workSpace/Projects/GW_Devpirot --format json`은 이미 활성화된 상태로 exit 0이었다.

`unity command script run --file AgentScripts/ConfigureSemariWindowsNativePlugin.cs --entry ConfigureSemariWindowsNativePlugin.Run --project-path E:/Unity_workSpace/Projects/GW_Devpirot --format json`은 diagnostics=[]와 실행 성공을 반환하고 exit 0으로 종료했다. 대상 플러그인만 SaveAndReimport한 후 getter 결과는 Any=false, Editor=true/Windows/x86_64, Win64=true/x86_64, Win32/OSX/Linux/WebGL/Android/iOS=false였다. 기존 csc 빌더 확인도 exit 0이었다.

적용 후 `unity command script recompile --project-path E:/Unity_workSpace/Projects/GW_Devpirot --format json`은 exit 0과 `up_to_date`를 반환했고, `unity command script recompile_status --project-path E:/Unity_workSpace/Projects/GW_Devpirot --format json`은 exit 0, `failed=false`, `errors=[]`, `compilationFailed=false`를 반환했다. 새 클린 컴파일은 실행되지 않았다. Editor 시작 로그 `Temp/semari-windows-restart.log`에는 별도로 Tundra build success와 스크립트 컴파일 40.264초가 기록됐다. 적용 전후 콘솔에는 오류 1개와 경고 1개가 있었으며, 오류는 앞서 사용한 이전 명령명 `editor_status`에 대한 것이고 `editor status`로 정정했다. 컴파일 오류는 아니었다.

JSON 영수증은 `E:/Unity_workSpace/BuildArtifacts/semari-native-windows-20261101/worker-*.json`에 있으며 status, editor-status, autotick, console-before, console-before-errors, importer-run, recompile-trigger, recompile-status, console-after, console-after-errors를 포함한다. Unit/EditMode/PlayMode 테스트, 런타임 네이티브 로딩 및 P2P smoke, scene/Inspector 시각 검증, Player Build, CI, 하네스 lint/policy 검사는 `not_run`이다. 별도 승인된 검증을 위한 Realtime AppId, 실시간 3인 환경 및 relay 조건이 남아 있다.


## 1. 수용 조건 대조 결과

| 수용 조건 | 실제 파일·동작 및 증거 | 판정 |
|---|---|---|
| 공식 v0.24.6 소스 및 TLS 고정 | SDK commit `6b1e2e620f1e37f0eafeee702eaea0043cb305fd`, MbedTLS commit `e185d7fd85499c8ce5ca2a54f5cf8fe7dbe3f8df`; 서브모듈 clean 및 원본 무수정 확인 | 통과 (exit 0) |
| Windows x64 Release /MD 공유 라이브러리 | `E:/Unity_workSpace/BuildArtifacts/semari-native-windows-20261101/sdk-build/datachannel.dll` (1,957,888 bytes); `dumpbin /headers` 머신 `8664 machine (x64)`, 6개 섹션 확인 | 통과 (exit 0) |
| 정적 TLS 및 외부 동적 의존 0 | 정적 MbedTLS (`mbedtls.lib`, `mbedcrypto.lib`, `mbedx509.lib`), libjuice, usrsctp 링크. `dumpbin /dependents` 결과 외부 mbedtls/juice/usrsctp DLL 없음 (Windows/MSVC 기본 런타임 16개 DLL만 의존, self 파일 제외) | 통과 (exit 0) |
| 44개 CAPI Export 심볼 일치 | C# P/Invoke(`LibDataChannelApi.cs`)에서 추출된 44개 고유 엔트리포인트 심볼과 `dumpbin /exports` 결과 100% 일치 | 통과 (exit 0) |
| ABI 정적 검증 (39항목 + bool) | C bool 1바이트, 구조체 4개 크기(`56/12/32/48`), 오프셋 35개 (총 39항목) `cl.exe /std:c++17` compile-only static_assert 통과 | 통과 (exit 0) |
| 플러그인 배치 및 해시 일치 | `Assets/_Game/Semari/Plugins/Windows/x86_64/datachannel.dll`로 복사 완료. SHA256 `EB85A2067416CF503E4BDFE22E97E3DBB298AF4F1F50E057BFC2543443B92E74` 양쪽 100% 일치 | 통과 (exit 0) |
| PluginImporter | 실제 Editor 스크립트 실행 및 재임포트 후 getter: Any=false; Windows Editor x86_64와 Win64 x86_64 활성화; Win32/OSX/Linux/WebGL/Android/iOS 비활성화 | 통과 (exit 0) |
| 기존 파일 및 untracked 보존 | `Assets/ThirdParty/DecalCollider/Renderers/` 보존. Editor 시작 후 Photon `NetworkProjectConfig.fusion`이 Git에서 수정 상태로 표시되나 coordinator의 diff/numstat에는 내용 차이가 없고 LF→CRLF 경고만 관측되어 그대로 보존 | 확인된 상태 기록 |

---

## 2. 소스 리비전 및 빌드 환경 명세

### A. 소스 리비전 (git recursive clone)
- **libdatachannel v0.24.6**: `6b1e2e620f1e37f0eafeee702eaea0043cb305fd`
  - `deps/json`: `55f93686c01528224f448c19128836e7df245f72`
  - `deps/libjuice` (v1.7.4): `b89c792e3612faf2f12cf35bcc56857313a06be3`
  - `deps/libsrtp`: `24b3bf8f19b6f5ab4cd2bcceb4f4064efca86fd5`
  - `deps/plog`: `94899e0b926ac1b0f4750bfbd495167b4a6ae9ef`
  - `deps/usrsctp`: `fec583d54493f879d2ae44a743423bf8a04371ab`
- **mbedtls mbedtls-3.6.5**: `e185d7fd85499c8ce5ca2a54f5cf8fe7dbe3f8df`
  - `framework`: `457996474728cb8e968ed21953b72f74d2f536b2`

### B. 빌드 도구 절대경로 및 버전
- **MSVC cl.exe**: `C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\VC\Tools\MSVC\14.50.35717\bin\Hostx64\x64\cl.exe` (버전: 19.50.35727)
- **CMake**: `C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe` (버전: 4.2.3-msvc3)
- **Ninja**: `C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\Common7\IDE\CommonExtensions\Microsoft\CMake\Ninja\ninja.exe` (버전: 1.12.1)
- **Windows SDK**: `C:\Program Files (x86)\Windows Kits\10` (버전: 10.0.26100.0)
- **vcvars64.bat**: `C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\VC\Auxiliary\Build\vcvars64.bat`

### C. 주요 CMake 구성 플래그
- **공통**: `-G Ninja`, `-DCMAKE_MAKE_PROGRAM="<ninjaPath>"`, `-DCMAKE_BUILD_TYPE=Release`, `-DCMAKE_POLICY_VERSION_MINIMUM=3.5`, `-DCMAKE_POLICY_DEFAULT_CMP0091=NEW`, `-DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreadedDLL`
- **MbedTLS**: `-DENABLE_PROGRAMS=OFF`, `-DENABLE_TESTING=OFF`, `-DUSE_STATIC_MBEDTLS_LIBRARY=ON`, `-DUSE_SHARED_MBEDTLS_LIBRARY=OFF`, `-DCMAKE_C_FLAGS="/DMBEDTLS_SSL_DTLS_SRTP"`, `-DCMAKE_INSTALL_PREFIX="<tlsInstallDir>"`
- **libdatachannel**: `-DBUILD_SHARED_LIBS=ON`, `-DBUILD_SHARED_DEPS_LIBS=OFF`, `-DNO_MEDIA=ON`, `-DNO_WEBSOCKET=ON`, `-DNO_EXAMPLES=ON`, `-DNO_TESTS=ON`, `-DCAPI_STDCALL=OFF`, `-DUSE_MBEDTLS=ON`, `-DUSE_GNUTLS=OFF`, `-DUSE_NICE=OFF`, `-DPREFER_SYSTEM_LIB=OFF`, `-DCMAKE_CXX_FLAGS="/DMBEDTLS_SSL_DTLS_SRTP"`

---

## 3. 검증 상세 증거

### A. 산출물 해시 및 경로
- Scratch DLL: `E:\Unity_workSpace\BuildArtifacts\semari-native-windows-20261101\sdk-build\datachannel.dll`
- Unity Plugin DLL: `E:\Unity_workSpace\Projects\GW_Devpirot\Assets\_Game\Semari\Plugins\Windows\x86_64\datachannel.dll`
- 파일 크기: 1,957,888 bytes
- **SHA-256**: `EB85A2067416CF503E4BDFE22E97E3DBB298AF4F1F50E057BFC2543443B92E74` (양쪽 동일)

### B. PE 헤더 아키텍처
- `dumpbin /headers`:
  ```text
  FILE HEADER VALUES
              8664 machine (x64)
                 6 number of sections
        6AE74461 time date stamp Sun Nov  1 22:53:37 2026
                 0 file pointer to symbol table
                 0 number of symbols
                F0 size of optional header
              2022 characteristics
                     Executable
                     Application can handle large (>2GB) addresses
                     DLL
  ```

### C. 44개 CAPI Export 심볼 대조
`LibDataChannelApi.cs`의 P/Invoke 선언과 `dumpbin /exports` 출력 간 100% 일치 확인:
1. `rtcAddRemoteCandidate`
2. `rtcCleanup`
3. `rtcClose`
4. `rtcClosePeerConnection`
5. `rtcCreateAnswer`
6. `rtcCreateDataChannel`
7. `rtcCreateDataChannelEx`
8. `rtcCreateOffer`
9. `rtcCreatePeerConnection`
10. `rtcDelete`
11. `rtcDeleteDataChannel`
12. `rtcDeletePeerConnection`
13. `rtcGetBufferedAmount`
14. `rtcGetDataChannelReliability`
15. `rtcGetDataChannelStream`
16. `rtcGetLocalDescription`
17. `rtcGetLocalDescriptionType`
18. `rtcGetRemoteDescription`
19. `rtcGetRemoteDescriptionType`
20. `rtcGetSelectedCandidatePair`
21. `rtcGetUserPointer`
22. `rtcInitLogger`
23. `rtcIsClosed`
24. `rtcIsNegotiationNeeded`
25. `rtcIsOpen`
26. `rtcMaxMessageSize`
27. `rtcPreload`
28. `rtcSendMessage`
29. `rtcSetBufferedAmountLowCallback`
30. `rtcSetBufferedAmountLowThreshold`
31. `rtcSetClosedCallback`
32. `rtcSetDataChannelCallback`
33. `rtcSetErrorCallback`
34. `rtcSetGatheringStateChangeCallback`
35. `rtcSetIceStateChangeCallback`
36. `rtcSetLocalCandidateCallback`
37. `rtcSetLocalDescription`
38. `rtcSetLocalDescriptionCallback`
39. `rtcSetMessageCallback`
40. `rtcSetOpenCallback`
41. `rtcSetRemoteDescription`
42. `rtcSetSignalingStateChangeCallback`
43. `rtcSetStateChangeCallback`
44. `rtcSetUserPointer`

### D. 동적 의존성 (Dependents)
- 내부 모듈(MbedTLS, usrsctp, libjuice)은 정적 링크되어 관련 외부 DLL 요구 없음.
- `dumpbin /dependents` 결과에서 self 파일인 `datachannel.dll`을 제외한 실제 런타임 의존성 (총 16개 Windows CRT 및 시스템 DLL):
  1. `WS2_32.dll`
  2. `bcrypt.dll`
  3. `KERNEL32.dll`
  4. `MSVCP140.dll`
  5. `VCRUNTIME140.dll`
  6. `VCRUNTIME140_1.dll`
  7. `api-ms-win-crt-convert-l1-1-0.dll`
  8. `api-ms-win-crt-filesystem-l1-1-0.dll`
  9. `api-ms-win-crt-heap-l1-1-0.dll`
  10. `api-ms-win-crt-locale-l1-1-0.dll`
  11. `api-ms-win-crt-math-l1-1-0.dll`
  12. `api-ms-win-crt-runtime-l1-1-0.dll`
  13. `api-ms-win-crt-stdio-l1-1-0.dll`
  14. `api-ms-win-crt-string-l1-1-0.dll`
  15. `api-ms-win-crt-time-l1-1-0.dll`
  16. `api-ms-win-crt-utility-l1-1-0.dll`

### E. ABI 정적 검증 (39항목 + bool 1개)
`abi-static.cpp` compile-only static_assert 검증 통과 (exit 0):
- `sizeof(bool) == 1`
- 구조체 크기:
  - `sizeof(rtcConfiguration) == 56`
  - `sizeof(rtcReliability) == 12`
  - `sizeof(rtcDataChannelInit) == 32`
  - `sizeof(rtcSctpSettings) == 48`
- 오프셋 검증 (총 35개):
  - `rtcConfiguration` (14개): iceServers(0), iceServersCount(8), proxyServer(16), bindAddress(24), certificateType(32), iceTransportPolicy(36), enableIceTcp(40), enableIceUdpMux(41), disableAutoNegotiation(42), forceMediaTransport(43), portRangeBegin(44), portRangeEnd(46), mtu(48), maxMessageSize(52)
  - `rtcReliability` (4개): unordered(0), unreliable(1), maxPacketLifeTime(4), maxRetransmits(8)
  - `rtcDataChannelInit` (5개): reliability(0), protocol(16), negotiated(24), manualStream(25), stream(26)
  - `rtcSctpSettings` (12개): recvBufferSize(0), sendBufferSize(4), maxChunksOnQueue(8), initialCongestionWindow(12), maxBurst(16), congestionControlModule(20), delayedSackTimeMs(24), minRetransmitTimeoutMs(28), maxRetransmitTimeoutMs(32), initialRetransmitTimeoutMs(36), maxRetransmitAttempts(40), heartbeatIntervalMs(44)

---

## 4. 명령 실행 영수증

모든 scratch 명령 실행 기록은 `E:\Unity_workSpace\BuildArtifacts\semari-native-windows-20261101\commands.jsonl`에 보존됨:

### A. 최초 Clean Build 관측치 (역사 기록 보존)
- `tls-configure`: exit 0 (소요: 5.104초, timestamp: 2026-11-01T13:52:34.5586950Z)
- `tls-build`: exit 0 (소요: 5.727초, timestamp: 2026-11-01T13:52:40.3191770Z)
- `tls-install`: exit 0 (소요: 0.296초, timestamp: 2026-11-01T13:52:40.6175542Z)
- `sdk-configure`: exit 0 (소요: 29.673초, timestamp: 2026-11-01T13:53:10.2928564Z)
- `sdk-build`: exit 0 (소요: 27.767초, timestamp: 2026-11-01T13:53:38.0607449Z)
- `dumpbin-headers`: exit 0 (소요: 0.054초, timestamp: 2026-11-01T13:53:38.1173951Z)
- `dumpbin-exports`: exit 0 (소요: 0.076초, timestamp: 2026-11-01T13:53:38.1963249Z)
- `dumpbin-dependents`: exit 0 (소요: 0.062초, timestamp: 2026-11-01T13:53:38.2612710Z)
- `abi-compile`: exit 0 (소요: 0.210초, timestamp: 2026-11-01T13:54:12.3584858Z)

### B. 최신 Entrypoint 실행 관측치 (BOM 없는 UTF-8 .cmd, Task 기반 I/O, taskkill 트리 종료)
- `tls-configure`: exit 0 (소요: 0.523초, timestamp: 2026-11-01T14:12:42.2342534Z)
- `tls-build`: exit 0 (소요: 0.146초, timestamp: 2026-11-01T14:12:42.4087012Z)
- `tls-install`: exit 0 (소요: 0.293초, timestamp: 2026-11-01T14:12:42.7038834Z)
- `sdk-configure`: exit 0 (소요: 0.263초, timestamp: 2026-11-01T14:12:42.9706002Z)
- `sdk-build`: exit 0 (소요: 0.145초, timestamp: 2026-11-01T14:12:43.1183969Z)
- `dumpbin-headers`: exit 0 (소요: 0.084초, timestamp: 2026-11-01T14:12:43.2066827Z)
- `dumpbin-exports`: exit 0 (소요: 0.085초, timestamp: 2026-11-01T14:12:43.2936410Z)
- `dumpbin-dependents`: exit 0 (소요: 0.080초, timestamp: 2026-11-01T14:12:43.3751156Z)
- `abi-compile`: exit 0 (소요: 0.257초, timestamp: 2026-11-01T14:12:43.6732646Z)
- DLL 복사 결과: 대상 경로의 DLL SHA256 일치 확인 (`EB85A2067416CF503E4BDFE22E97E3DBB298AF4F1F50E057BFC2543443B92E74`), copy skip으로 기존 DLL 완벽 보존.

### C. C# 임포터 스크립트 Roslyn csc Standalone 컴파일 증거
- 명령: `csc.exe /t:library /out:plugin-importer-check.dll /lib:<UnityNetStandardCompatDir> /r:mscorlib.dll /r:netstandard.dll /r:System.dll /r:System.Core.dll /r:System.Runtime.dll /r:UnityEngine.dll /r:UnityEditor.dll ConfigureSemariWindowsNativePlugin.cs`
- 산출물: `E:\Unity_workSpace\BuildArtifacts\semari-native-windows-20261101\plugin-importer-check.dll` (7,168 bytes)
- 로그: `E:\Unity_workSpace\BuildArtifacts\semari-native-windows-20261101\logs\csc-compile-check.log`
- 결과: exit 0 (소요: 0.229초, timestamp: 2026-11-01T14:13:44Z)
- **주의**: 이 검증은 순수 C# 구문 및 Unity 에디터 API 타입 유효성을 확인하기 위한 compile-only 사전 검증이며, 실제 Unity 프로젝트 내부 컴파일이나 에디터 run_script 실행을 대체하지 않습니다.

---

## 5. not_run 및 남은 위험

- 빌드 스크립트 후속 수정: 실행마다 별도 로그 디렉터리를 사용하고 Git revision/status/submodule 명령의 종료 코드를 확인한다. 수정 전 전체 빌드 entrypoint는 exit 0이었고, 수정 후에는 PowerShell parser exit 0 및 scratch `check-script-fix.ps1`의 고유 경로와 6개 종료 코드 분기 확인만 수행했다. 최종 수정본의 전체 빌드 재실행은 `not_run`이다.
- 적용 전후 DLL 크기는 1,957,888바이트, SHA256은 `EB85A2067416CF503E4BDFE22E97E3DBB298AF4F1F50E057BFC2543443B92E74`로 같았다. Windows 폴더, x86_64 폴더, DLL의 GUID도 각각 `65a0066b1caf11d479202351c8c6b56b`, `c5385832bd220d5429d853f098e0b6b7`, `c208aa400bd47a24aad31da3d6dcbd6c`로 유지됐다.
- 이 스크립트의 기본 scratch/project 경로와 Visual Studio 18, MSVC 14.50.35717 경로는 이 Windows 환경에 고정되어 이식에 조정이 필요하다. 과거 누적 dumpbin 로그는 서로 다른 실행의 출력을 섞을 수 있으므로 후속 실행은 분리된 로그를 사용한다.
- 복구 관측: 기존 sandbox PATH 접근 거부와 라이선스 클라이언트 연결 끊김이 발생했다. 후자는 Retry 후 entitlement 확인 및 초기화 진행을 관측했지만 별도의 재현 검증은 `not_run`이다. WindowsStandalone native extension 미발견 경고가 있었으며 모듈 설치는 수행하지 않았다.
- 단위/EditMode/PlayMode 테스트, native loading 및 P2P smoke, scene/Inspector 시각 검증, Player Build, CI, harness lint/policy 검사는 모두 `not_run`이다. Realtime AppId, live 3인 환경 및 relay 조건은 별도 준비와 승인된 검증이 필요하다.

- PluginImporter 적용 및 getter 확인: 실제 Editor에서 통과했다. 위 영수증을 참조한다.
- 적용 후 재컴파일 요청 및 상태 확인: exit 0, `up_to_date`, `failed=false`, `errors=[]`, `compilationFailed=false`이며 새 컴파일은 실행되지 않았다.
- **타임아웃 프로세스 트리 정리 런타임 트리거**: `taskkill.exe /PID <pid> /T /F` 기반 자식 트리 강제종료 로직이 스크립트에 구현되었으나, 정상 실행 중 타임아웃이 발생하지 않아 실제 타임아웃 핸들러 동작은 `not_run`.
- **실플랫폼 P2P 라이브 통신**: 이번 작업은 SDK 빌드 및 플러그인 연결 준비 범위이며 실제 NAT/릴레이 및 3인 멀티플레이 smoke는 `not_run`.
- **NUnit / PlayMode 테스트**: 현재 요청 범위에 포함되지 않아 `not_run`.
- **Player Build**: Unity Player Build는 별도 명시 승인 시 수행되는 범위로 `not_run`.
- **Windows x86 32비트**: 본 산출물은 64비트(x64) 전용이며 32비트 빌드는 요구 범위 밖으로 `not_run`.

---

## 6. Git 변경 추적 및 파일 상태 구분 (Actual Delivery Set)

- **A. Git Modified (기존 추적 파일 수정)**:
  - `Assets/_Game/Semari/Plugins/THIRD_PARTY_NOTICES.md` (라이선스 고지 및 산출물 명세 반영)
  - `docs/implementation/2026-11-01-semari-progress-and-next-tasks.md` (진행 상황 및 SDK 연결 추가)
- **B. Git Untracked (이번 작업으로 신규 생성된 산출물/스크립트/문서)**:
  - `AgentScripts/BuildSemariWindowsNativeSdk.ps1` (SDK 빌드 자동화 스크립트)
  - `AgentScripts/ConfigureSemariWindowsNativePlugin.cs` (PluginImporter 자동화 스크립트)
  - `Assets/_Game/Semari/Plugins/Windows/x86_64/datachannel.dll` (새로 산출/배치된 네이티브 바이너리 에셋, SHA256 `EB85A2067416CF503E4BDFE22E97E3DBB298AF4F1F50E057BFC2543443B92E74` 보존)
  - `docs/implementation/semari-p2p-windows-sdk-build-2026-11-01.md` (본 보고서)
  - `docs/superpowers/plans/2026-11-01-semari-windows-native-sdk.md` (작업 계획 문서)
- **C. Git Ignored (.gitignore에 의해 git status에 미표시된 하네스 문서)**:
  - `.agents/docs/troubleshooting/2026-11-01-windows-powershell-dictionary-contains.md` (트러블슈팅 사례 기록)
  - `.agents/docs/troubleshooting/README.md` (트러블슈팅 색인)
  - *참고: 하네스 규칙에 따라 ignored 파일을 강제로 git add/stage하거나 .gitignore 설정을 임의 수정하지 않음.*
- **D. 보존된 기존 사용자 미추적 자산 (Preexisting User Untracked Asset)**:
  - `Assets/ThirdParty/DecalCollider/Renderers/` (기존 사용자 자산으로 100% 보존, 변경 0건)
