# Semari E-N1 공식 Native SDK 빌드 증거 — 2026-11-01

- 작성자: 윤승종 · 구현: **현재 파견 Codex 기본 모델/강도**(구체 모델 식별자·추론 강도는 런타임에서 노출되지 않아 임의 단정하지 않음). 과거 Antigravity 구현·quota 실패와 별개의 실행이다.
- 현재 권위: `task_74f2b7f063e1` / `ctx_d6fe9f862d75`, worker `term_5fb8ef99-66ad-4d63-85d3-d9b66dd2de42`, main `term_cee86a73-7b17-4c78-baf2-5c7da37ffe63`. 과거 SDK Task/Dispatch ID 재사용 0.
- 자기 물리 root: `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n3b` (`linked_worktree`, HEAD `e95fe3ad31c98a0e82ddbdeb02aea967774c6e92`). parent `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`는 읽기 전용이다.
- 원문 목표: 기존 승인 N3~N7/E-N1 중 **공식 SDK 빌드를 scratch에서 재개**한다. 이번 증거의 범위는 macOS universal 산출·실 C API·가능시 실 P/Invoke이며, 전체 N3~N7 완료·3인 혼합·브라우저 host·무료 relay 성공을 뜻하지 않는다.
- 승인 쓰기: 이 문서와 `semari-p2p-native-third-party-notices-2026-11-01.md` 두 개뿐이다. 모든 다운로드·빌드·실험·해시·로그는 `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1`에만 있다.

## 1. 현재 결과와 수용 조건 대조

| 원문 수용 조건 | 실제 파일·동작 및 증거 | 판정 범위 |
|---|---|---|
| v0.24.6 공식 SDK, TLS 고정 source | SDK commit `6b1e2e620f1e37f0eafeee702eaea0043cb305fd`, MbedTLS `mbedtls-3.6.5` commit `e185d7fd85499c8ce5ca2a54f5cf8fe7dbe3f8df`; 아래 모든 submodule revision 고정 | source 확보·원본 무수정 |
| macOS 11.0 x86_64+arm64 shared, TLS static | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/artifact/libdatachannel.dylib`; `lipo` 양쪽 슬라이스, `otool -l` 양쪽 `minos 11.0`, TLS 3개 `.a`도 universal | SDK 컴파일 exit 0; Intel 실제 실행은 미실행 |
| 외부 동적 의존 0, CAPI 심볼·ABI | Apple `/usr/lib/libc++.1.dylib`, `/usr/lib/libSystem.B.dylib`만 load; 44개 고유 CAPI 심볼 양쪽 누락 0; C bool=1, 구조체 크기+전체 offset 39항목 C/C# 일치 | 정적 + arm64 런타임 ABI |
| 실제 C API 2Peer | `capi-smoke-arm64-direct.log`: 명시 Offer→Answer+trickle, negotiated stream 0·1, ctrl reliable ordered/state unordered unreliable maxRetransmits 0, 실제 양방향 7바이트 `memcmp`, selected pair 조회, close/delete/cleanup | arm64 동일 기기 직접 연결 exit 0 |
| 실제 C# 원본 P/Invoke 가능시 | 부모 7개 source를 원본 경로 참조, 실제 Unity `MonoPInvokeCallback` 메타데이터, 실제 dylib resolver, `csharp-smoke-final.log`: Connected 2개·수신 3/3·direct 2개·GCHandle 2개 다음 poll 해제·Dispose 잔여 0 | .NET 8 arm64 실제 SDK 실행 exit 0; Unity Player 대체 아님 |
| Windows x64 증거 | local MSVC/MinGW/Windows runtime 없음; 공식 tag release API assets=[] | 빌드·실행 `not_run`, PE/export/dependency 검사는 artifact 부재로 `not_run` |
| 기존 파일·index·N5c 보존 | 기존 visible tracked/untracked 5,375개 내용/삭제/심볼릭 링크 기준 변화 0, index semantic 일치, 부모 pin 전후 동일 | 허용 문서 2개만 추가; 최종 보존 영수증 별도 |

설계 권위는 parent `docs/architecture/semari-p2p-design.md` §2·§4, 실행 계획 E-N1, `docs/implementation/semari-p2p-n3a.md`이다. WebGL-Windows-macOS(Intel+Apple Silicon) 혼합 3인·브라우저 host, Photon 무료 매칭·WebRTC P2P·무료 조건 확인된 relay fallback, Hexagonal Clean+MVVM/UniTask/VContainer 계약은 변경하지 않았다. **고정 plog source LICENSE는 MIT**이며, 이전 문서/패킷의 MPL 표기와 차이를 실제 원문으로 정정해 동반 고지 문서에 기록했다(기존 문서는 수정하지 않음).

## 2. source·TLS·빌드 설정

공식 취득 명령(두 clone 각각 tool 완료 exit 0, 로그 `clone-sdk.log`, `clone-tls.log`):

```bash
git clone --branch v0.24.6 --depth 1 --recurse-submodules https://github.com/paullouisageneau/libdatachannel.git /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/libdatachannel
git clone --branch mbedtls-3.6.5 --depth 1 --recurse-submodules https://github.com/Mbed-TLS/mbedtls.git /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/mbedtls
```

### libdatachannel
```text
6b1e2e620f1e37f0eafeee702eaea0043cb305fd
55f93686c01528224f448c19128836e7df245f72 deps/json (55f93686)
 b89c792e3612faf2f12cf35bcc56857313a06be3 deps/libjuice (v1.7.4)
 24b3bf8f19b6f5ab4cd2bcceb4f4064efca86fd5 deps/libsrtp (24b3bf8)
 94899e0b926ac1b0f4750bfbd495167b4a6ae9ef deps/plog (94899e0)
 fec583d54493f879d2ae44a743423bf8a04371ab deps/usrsctp (heads/master)
```

### mbedtls
```text
e185d7fd85499c8ce5ca2a54f5cf8fe7dbe3f8df
457996474728cb8e968ed21953b72f74d2f536b2 framework (mbedtls-4.0.0_tf-psa-crypto-1.0.0)
```

`source-revisions.json`에 remote URL·HEAD tree도 저장했다. 두 source checkout의 `git status --porcelain=v1`는 빈 문자열이며 원본 수정 0이다. `deps/json`, `deps/libsrtp`는 재귀 취득됐지만 NO_MEDIA/NO_WEBSOCKET/NO_TESTS/NO_EXAMPLES에 의해 최종 링크 대상이 아니다. MbedTLS framework는 source generation/build 지원 submodule이며 SDK 동적 의존이 아니다.

| 설정 | 실제 값·확인 근거 |
|---|---|
| CMake | `/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake` 3.22.1-g37088a8; PATH의 `cmake` 없음과 설치 부재를 혼동하지 않음 |
| compiler/host | `/usr/bin/clang`, `/usr/bin/clang++`, Apple clang 21.0.0, host macOS 27.0.1 arm64, SDK 26.5; `/usr/bin/make`; 동시 compiler 예산 `--parallel 4` |
| SDK supported CMake 옵션 | `BUILD_SHARED_LIBS=ON`, `BUILD_SHARED_DEPS_LIBS=OFF`, `NO_MEDIA=ON`, `NO_WEBSOCKET=ON`, `NO_EXAMPLES=ON`, `NO_TESTS=ON`, `CAPI_STDCALL=OFF`, `USE_MBEDTLS=ON`, `USE_GNUTLS=OFF`, `USE_NICE=OFF`, `PREFER_SYSTEM_LIB=OFF`; v0.24.6 `CMakeLists.txt`의 option 선언 확인 |
| 공통 target | `CMAKE_BUILD_TYPE=Release`, `CMAKE_OSX_ARCHITECTURES=arm64;x86_64`, `CMAKE_OSX_DEPLOYMENT_TARGET=11.0` |
| TLS static | MbedTLS supported `ENABLE_PROGRAMS=OFF`, `ENABLE_TESTING=OFF`, `USE_STATIC_MBEDTLS_LIBRARY=ON`, `USE_SHARED_MBEDTLS_LIBRARY=OFF`, PIC=ON; install prefix는 scratch `tls-universal` |
| 필수 TLS 구성 | TLS `CMAKE_C_FLAGS=-DMBEDTLS_SSL_DTLS_SRTP`, SDK `CMAKE_CXX_FLAGS=-DMBEDTLS_SSL_DTLS_SRTP`; 원본 헤더 수정 없이 공식 feature macro를 양쪽 동일 적용 |
| TLS 경로 고정 | `MbedTLS_INCLUDE_DIR`, `MbedTLS_LIBRARY`, `MbedCrypto_LIBRARY`, `MbedX509_LIBRARY`를 scratch의 include와 세 정적 archive에 명시. Homebrew OpenSSL 사용 0 |
| dylib install name | CMake `CMAKE_INSTALL_NAME_DIR=@rpath`, `CMAKE_BUILD_WITH_INSTALL_NAME_DIR=ON`; 실제 ID `@rpath/libdatachannel.0.dylib` |

TLS install에는 추가 `libeverest.a`·`libp256m.a`도 생성되지만 두 feature macro는 기본 비활성이다. 이 둘은 `nm -gU`에 global symbol이 없고 최종 SDK `link.txt`에도 없어 최종 artifact에 링크되지 않았다(`tls-unused-archives.log`). 이 두 archive를 제품 배포 대상으로 지정하지 않았다.

최종 cache와 실제 compiler/link 입력은 `tls-build/CMakeCache.txt`, `sdk-build/CMakeCache.txt`, 각 `CMakeFiles/*/flags.make`, `sdk-build/CMakeFiles/datachannel.dir/link.txt`에 있다. `commands.jsonl`은 각 명령 argv·cwd·start·seconds·exit 및 허용된 빌드 환경 키(PATH/CC/CXX/CFLAGS/CXXFLAGS/LDFLAGS/SDKROOT/MACOSX_DEPLOYMENT_TARGET/CMAKE_PREFIX_PATH/PKG_CONFIG_PATH)만 기록한다. PATH 외 해당 환경 키는 모두 unset이며 인증 환경 변수·credential 값은 조회하지 않았다.

## 3. artifact와 실제 smoke

- artifact 실체: `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/artifact/libdatachannel.dylib` (symlink 아님, 5,746,168 bytes)
- SHA-256: `3c1f5e21e4f50a178e1db7ecb6f92aa7c53afb571c9ae3d65941d063ede67f49`
- 빌드 실체 `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build/libdatachannel.0.dylib`와 artifact 복사본 바이트 동일. C API 실행은 빌드본을 링크하고, P/Invoke는 최종 artifact 절대 경로를 실제 로드했다.
- `lipo-info`: `x86_64 arm64`. `otool-D`: `@rpath/libdatachannel.0.dylib`; 최종 파일 이름은 `libdatachannel.dylib`이며 .NET은 절대 경로로 연다. 후속 패키징 담당자는 Unity loader 및 다른 native consumer의 install-name 해석을 확인해야 한다.
- 동적 의존: 아래 `otool-L.log` 원문. `@rpath/libdatachannel.0.dylib`는 자기 ID이고 외부 의존이 아니다. Homebrew·scratch 절대 동적 의존·LC_RPATH 없음. 실행 smoke의 테스트용 rpath는 SDK 자체 의존과 구분한다.

```text
/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/artifact/libdatachannel.dylib (architecture x86_64):
	@rpath/libdatachannel.0.dylib (compatibility version 0.0.0, current version 0.0.0)
	/usr/lib/libc++.1.dylib (compatibility version 1.0.0, current version 2100.43.0)
	/usr/lib/libSystem.B.dylib (compatibility version 1.0.0, current version 1356.0.0)
/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/artifact/libdatachannel.dylib (architecture arm64):
	@rpath/libdatachannel.0.dylib (compatibility version 0.0.0, current version 0.0.0)
	/usr/lib/libc++.1.dylib (compatibility version 1.0.0, current version 2100.43.0)
	/usr/lib/libSystem.B.dylib (compatibility version 1.0.0, current version 1356.0.0)
```

실제 C API 최종 결과:

```text
[후보] 피어=0 반환=58 로컬=host 원격=host
[후보] 피어=1 반환=58 로컬=host 원격=host
[결과] 성공=1 열린채널=3/3 수신마스크=3/3 소요ms=82 정리완료=1
```

실제 C# 최종 결과:

```text
[메타데이터] /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/csharp/bin/Debug/net8.0/UnityEngine.CoreModule.dll
[결과] 실제2Peer Connected=2 채널open=3/3 수신=3/3 selectedPair=direct/2 GCHandle해제=2 잔여=0 Dispose완료=1 소요ms=83
```

두 smoke 모두 내부 연결 deadline 20초·프로세스 전체 timeout 30초(초과 시 exit124 실패), 외부 Photon·TURN·STUN 서버 설정 없음, 동일 기기 local socket 연결이다. fake callback/가짜 Connected/관리 fake API/shim 0이며 콜백 컨텍스트는 native delete/cleanup까지 살아 있다. C++ 콜백은 mutex 큐로 시그널을 main에 넘기고, C# 원본은 `RtcEventQueue`를 실제 통과한다. C#은 하나의 실제 드라이버 인스턴스에 두 피어를 생성하므로 다른 드라이버의 global cleanup과 섞지 않는다.

`csharp/Smoke.csproj`는 부모 source 7개를 직접 Compile Include로 참조한다. AOT attribute 및 Debug 타입은 실제 `/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine/UnityEngine.CoreModule.dll`만 참조했고, 복사된 DLL SHA-256 `1cee61d50e2bc325a632e219511d994f2bbdd185c8bf895abb3b15b9757edb61`는 원본과 일치한다. 성공 실행 경로에서 Unity API 호출은 0이며 경고 경로는 실행하지 않았다. `Debug`는 실패 경로에 존재하므로 이 외부 호스트에서 그 경로의 Unity internal call 동작은 검증하지 않았다. .NET SDK 8.0.424, 컴파일 경고·오류 0.

ABI: `abi.c` 실측과 관리 reflection `Marshal.SizeOf/OffsetOf` 전체 39항목 동일 (`abi-comparison.json`). 구조체 크기 `56/12/32/48`, C bool=1, 모든 bool 필드 I1, P/Invoke 44개 고유 이름과 선언의 Cdecl/ExactSpelling, 14개 delegate Cdecl을 확인했다. `abi-static.cpp`의 동일 offset asserts는 **arm64와 x86_64 각각 compiler 검사 exit0**이며 x86 실행 검증은 아니다. `rtcGetSelectedCandidatePair`는 C 헤더 5인자 `(int,char*,int,char*,int)`, 구현 `capi.cpp:681`의 NUL 포함 두 길이 최대 반환과 관리 `[Out]byte[]` 호출이 일치하고 실제 direct 2개를 관측했다. stream 옵션은 생성 직후 C API getter로 검증했다.

부모 원본 SHA-256 (상대 경로의 기준은 parent):

| 읽기 전용 source | SHA-256 |
|---|---|
| `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/RtcPeerConfig.cs` | `995fcd9a1ed6d5fa6a61e7be51bfdd24c5959bc77352a4825137a0a5d43e261d` |
| `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/RtcEventQueue.cs` | `5fdc63491d0c799c4044dea97669f273ae1e73c5c35765add155ebd67ea7c06f` |
| `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/RtcIceServer.cs` | `d4e795315a981b73246c387c8462e6bf7da75c49efab47eb71fffee442c91b3d` |
| `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/RtcEvent.cs` | `7208a85a0368f7309b5eb91c52c2c615a765c5b997fe8b1c591cdb15503c7c47` |
| `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/IRtcDriver.cs` | `4d05790a188a06f57a9cc41f9fff5d70940d1f862b86fa0a9b48afa917cebaa7` |
| `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/Native/NativeRtcDriver.cs` | `fd8d78c149b0ce4310a86f9db9422110666212c149eb88d5fb7d31e9679778c6` |
| `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/Native/LibDataChannelApi.cs` | `08e18e1919b4fa774eace39b474962dac603fbde0917a782eb7a04b089de60e4` |

## 4. 실패 진단·변경된 입력·재검증

`.agents/docs/troubleshooting/README.md`는 이 root에 없었고 `.agents`의 troubleshooting/failure 색인 검색도 결과가 없었다. 보호 파일을 새로 만들지 않고 본 보고서에 기록한다.

| 관측 위치·실패 | 원인·변경 조치 | 실제 재검증 |
|---|---|---|
| `sdk-build.log`, exit2, `dtlstransport.cpp:380/421` | 기본 MbedTLS에서 DTLS-SRTP 선언 비활성. MbedTLS config 원문 2013~2041의 공식 feature macro를 TLS·SDK compiler 모두 정의 | TLS 재빌드/설치 후 SDK `sdk-build-srtp` exit0. 원본 source 무수정 |
| `capi-compile.log`, exit1 | SDK 링크가 끝나기 전에 smoke 링크를 실행해 `library datachannel not found`. 작업자 순서 오류 | SDK 빌드 exit0 확인 후 같은 compile를 `capi-compile-ready`로 재실행 exit0 |
| `capi-smoke-arm64.log`, exit1 | 채널 왕복/정리는 완료했지만 smoke가 선택 쌍을 host만 허용. 최초 실패 로그는 정확한 후보 type을 저장하지 않아 당시 type은 unknown. SDK libjuice `agent.c`는 직접 연결의 peer-reflexive 생성을 지원 | smoke 진단에 실제 host/prflx type을 추가하고 직접 후보 host/prflx만 허용. 원문 AC는 selected pair 조회이며 host-only 조건은 요구 아님. `capi-smoke-arm64-direct` 실제 host/host 2개 및 왕복/정리 exit0. SDK 변경 없음 |
| `capi-smoke-x86_64.log`, exit1 | `arch: ... Bad CPU type in executable`; 이 host에서 x86_64 실행 translator 없음 | Rosetta 설치 0, 실행 코드 미착수로 Intel 런타임 `not_run: process_launch_failed`. x86_64 슬라이스 compile/lipo/nm·offset asserts 증거와 분리 |

동일 입력·동일 실패 반복 0. TLS 선택은 main 질문 후 `msg` 응답으로 MbedTLS 유지 수용을 받았다. 실패를 skip/PASS로 바꾸지 않았다.

## 5. Windows·미실행·재개

`windows-inspection.json`: 로컬 `cl`, `clang-cl`, `x86_64-w64-mingw32-gcc/g++`, `lld-link`, `wine/wine64` 모두 미발견이며 host는 macOS arm64다. 외부 Windows 호스트/계정 접속을 시도하지 않았다. 공식 [v0.24.6 release](https://github.com/paullouisageneau/libdatachannel/releases/tag/v0.24.6)와 [동일 tag 공개 release API](https://api.github.com/repos/paullouisageneau/libdatachannel/releases/tags/v0.24.6)를 확인했고 assets 배열이 비어 사전 빌드 Windows DLL을 내려받지 않았다(`official-release.json` 보존). source zip/tar는 Windows binary가 아니다.

| 항목 | 상태·재개 조건 |
|---|---|
| Windows x64 SDK build/실행·PE architecture/export/dependency 검사 | `not_run`: Windows toolchain/host 및 공식 v0.24.6 binary 부재. 다음 입력은 사용자가 허용한 Windows x64 MSVC+TLS static 도구 환경 또는 동일 tag 공식 검증 가능 DLL. 플랫폼 요구 유지 |
| Intel macOS runtime | `not_run: process_launch_failed`; 실제 Intel Mac 또는 이미 준비된 번역 환경에서 아래 smoke 재개. 새 모듈/도구 설치는 하지 않음 |
| Unity compile/EditMode/PlayMode/Player Build/plugin import | `not_run: 현재 Task는 Editor 실행 금지·SDK scratch 전용`. child `ProjectVersion.txt=6000.3.19f1`; SDK compiler identity의 Editor/Pipeline pid/port/projectPath/editor_status=N/A |
| WebGL/Windows/macOS 혼합3인·브라우저 host·Photon 실접속·NAT·무료 relay | `not_run`; 전체 N3~N7/크로스멀티/무료 relay 성공 주장 없음 |
| 설치·서명·notarization·IL2CPP AOT·최소 OS 실제 기기 | `not_run`; Assets/Plugins/meta·ProjectSettings/Packages·제품 C#·부모 쓰기 0. 후속 Integration Owner가 copypath와 검증 시점 결정 |

Intel/로컬 SDK 재개 명령(증거가 바뀌었을 때만 실행):

```bash
arch -x86_64 /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-smoke
dotnet /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/csharp/bin/Debug/net8.0/Smoke.dll /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/artifact/libdatachannel.dylib
```

Windows 도구가 확보된 후 새 승인 범위에서 실행할 명세(이번 실행 아님): 같은 고정 SDK source에 `cmake -S libdatachannel -B build-win-x64 -A x64 -DBUILD_SHARED_LIBS=ON -DBUILD_SHARED_DEPS_LIBS=OFF -DNO_MEDIA=ON -DNO_WEBSOCKET=ON -DNO_EXAMPLES=ON -DNO_TESTS=ON -DCAPI_STDCALL=OFF -DUSE_MBEDTLS=ON` 및 동일 feature macro/Win x64 정적 MbedTLS 경로를 전달하고 `cmake --build build-win-x64 --config Release --parallel 4` 후 실제 DLL의 PE machine·44개 export·dependency·실 smoke를 검증한다. macOS 파일을 DLL로 이름 변경하지 않는다.

## 6. 하네스 준수·보존·남은 위험

자기 AGENTS/.agents/AGENTS/CLAUDE/conf와 Core architecture/naming/runtime/unity-safety/validation, agent-tooling/parallel/CLI/worktree 문서를 직접 읽었다. `confirmation_status=pending` 보존, 역할은 기존 파견 구현자이며 재파견 0, Orca orchestration 단일 보고·main 독립 검수 경로를 사용한다. 병렬은 parent N4/타 child N5b와 write scope가 분리되며 이 레인의 TLS→SDK→링크는 실제 의존성 때문에 순차, compiler 동시 예산4 이하를 지켰다. Karpathy 최소변경/TDD assertion smoke/실패 원인 진단/완료 전 실검증을 적용했다. 도구·전역 설치/외부 계정/유료/remote CI/공개 업로드/Git mutation 0, hook 우회0; Codex에서 보호 hook 강제 동작 증거는 `unknown`이며 설치만으로 실행을 주장하지 않는다.

기존 visible 파일 content/deletion·index semantics·N5c source와 parent pin 변화 0. `.agents` 설정은 읽기만 했고 상태 확정·갱신하지 않았다. 정책/hook 변경은 없으므로 대표 3사례 policy fixture는 N/A. 제품 문서 이외 변경·Inspector `func_` 연결·직렬화 필드·이벤트 구독 변경은 N/A. 컴파일은 문서 자체 N/A, SDK C/C++/scratch C# 실제 컴파일 exit0로 분리한다.

남은 위험: macOS 11 target 설정은 실제 11.0 기기 호환 증거가 아니며 Intel/Windows/Unity·IL2CPP·배포 서명·실제 혼합3인·relay는 미검증이다. artifact와 로그는 /private/tmp에 있어 OS 정리 전 Integration Owner가 보존 위치를 결정해야 한다. 현재 제품에 SDK를 설치하거나 배포하지 않았다. 라이선스 전문과 고정 source 링크는 동반 고지 문서를 함께 전달한다.

main 독립 정적 검수는 macOS universal SDK 빌드·arm64 실제 C API/.NET smoke 범위로 수용되었다. main은 원본 7개 source 연결·바이트 비교·GCHandle assertion·실행 로그·ABI39개·기존 5,375개 보존을 직접 확인했고 Unity/Intel/Windows/3인/relay `not_run` 유지 후 현재 Task/Dispatch의 `worker_done succeeded`를 지시했다. 응답 원문은 `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/main-review-acceptance.txt`에 보존한다. 이는 제품 통합·전체 N3~N7 수용이 아니다.

## 7. 명령 영수증

모든 아래 명령 cwd는 `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1`. name별 로그와 `commands.jsonl` 원문이 대응하며 실패도 삭제하지 않았다.

| 명령 이름 | exit | 소요 | 로그 |
|---|---:|---:|---|
| `tls-configure` | 0 | 1.006초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-configure.log` |
| `tls-build` | 0 | 5.127초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-build.log` |
| `tls-install` | 0 | 0.128초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-install.log` |
| `sdk-configure` | 0 | 3.481초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-configure.log` |
| `sdk-build` | 2 | 8.730초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build.log` |
| `tls-configure-srtp` | 0 | 0.179초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-configure-srtp.log` |
| `csharp-build` | 0 | 2.334초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/csharp-build.log` |
| `tls-build-srtp` | 0 | 6.344초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-build-srtp.log` |
| `tls-install-srtp` | 0 | 0.098초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-install-srtp.log` |
| `sdk-configure-srtp` | 0 | 0.178초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-configure-srtp.log` |
| `capi-compile` | 1 | 0.606초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-compile.log` |
| `sdk-build-srtp` | 0 | 11.977초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build-srtp.log` |
| `capi-compile-ready` | 0 | 0.611초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-compile-ready.log` |
| `capi-smoke-arm64` | 1 | 1.152초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-smoke-arm64.log` |
| `csharp-smoke` | 0 | 0.370초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/csharp-smoke.log` |
| `capi-compile-candidate` | 0 | 0.609초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-compile-candidate.log` |
| `capi-smoke-arm64-direct` | 0 | 0.537초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-smoke-arm64-direct.log` |
| `capi-smoke-x86_64` | 1 | 0.007초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-smoke-x86_64.log` |
| `abi-compile` | 0 | 0.377초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/abi-compile.log` |
| `abi-native` | 0 | 0.420초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/abi-native.log` |
| `csharp-build-final` | 0 | 1.821초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/csharp-build-final.log` |
| `abi-managed` | 0 | 0.033초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/abi-managed.log` |
| `csharp-smoke-final` | 0 | 0.142초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/csharp-smoke-final.log` |
| `abi-x86_64-compile` | 0 | 0.051초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/abi-x86_64-compile.log` |
| `abi-arm64-compile` | 0 | 0.027초 | `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/abi-arm64-compile.log` |

### 실제 명령 argv

`tls-configure`:
```bash
/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake -S /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/mbedtls -B /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-build -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=/usr/bin/clang '-DCMAKE_OSX_ARCHITECTURES=arm64;x86_64' -DCMAKE_OSX_DEPLOYMENT_TARGET=11.0 -DCMAKE_POSITION_INDEPENDENT_CODE=ON -DENABLE_PROGRAMS=OFF -DENABLE_TESTING=OFF -DUSE_STATIC_MBEDTLS_LIBRARY=ON -DUSE_SHARED_MBEDTLS_LIBRARY=OFF -DCMAKE_INSTALL_PREFIX=/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-universal
```

`tls-build`:
```bash
/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake --build /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-build --parallel 4
```

`tls-install`:
```bash
/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake --install /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-build
```

`sdk-configure`:
```bash
/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake -S /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/libdatachannel -B /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=/usr/bin/clang -DCMAKE_CXX_COMPILER=/usr/bin/clang++ '-DCMAKE_OSX_ARCHITECTURES=arm64;x86_64' -DCMAKE_OSX_DEPLOYMENT_TARGET=11.0 -DBUILD_SHARED_LIBS=ON -DBUILD_SHARED_DEPS_LIBS=OFF -DNO_MEDIA=ON -DNO_WEBSOCKET=ON -DNO_EXAMPLES=ON -DNO_TESTS=ON -DCAPI_STDCALL=OFF -DUSE_MBEDTLS=ON -DUSE_GNUTLS=OFF -DUSE_NICE=OFF -DPREFER_SYSTEM_LIB=OFF -DMbedTLS_INCLUDE_DIR=/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-universal/include -DMbedTLS_LIBRARY=/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-universal/lib/libmbedtls.a -DMbedCrypto_LIBRARY=/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-universal/lib/libmbedcrypto.a -DMbedX509_LIBRARY=/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-universal/lib/libmbedx509.a -DCMAKE_INSTALL_NAME_DIR=@rpath -DCMAKE_BUILD_WITH_INSTALL_NAME_DIR=ON
```

`sdk-build`:
```bash
/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake --build /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build --parallel 4
```

`tls-configure-srtp`:
```bash
/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake -S /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/mbedtls -B /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-build -DCMAKE_C_FLAGS=-DMBEDTLS_SSL_DTLS_SRTP
```

`csharp-build`:
```bash
dotnet build /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/csharp/Smoke.csproj --nologo --ignore-failed-sources -p:RestoreSources= -p:NuGetAudit=false
```

`tls-build-srtp`:
```bash
/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake --build /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-build --parallel 4
```

`tls-install-srtp`:
```bash
/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake --install /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/tls-build
```

`sdk-configure-srtp`:
```bash
/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake -S /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/libdatachannel -B /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build -DCMAKE_CXX_FLAGS=-DMBEDTLS_SSL_DTLS_SRTP
```

`capi-compile`:
```bash
/usr/bin/clang++ -std=c++17 -Wall -Wextra -arch arm64 -arch x86_64 -mmacosx-version-min=11.0 -I/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/libdatachannel/include /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/smoke.cpp -L/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build -ldatachannel -Wl,-rpath,/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build -o /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-smoke
```

`sdk-build-srtp`:
```bash
/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake --build /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build --parallel 4
```

`capi-compile-ready`:
```bash
/usr/bin/clang++ -std=c++17 -Wall -Wextra -arch arm64 -arch x86_64 -mmacosx-version-min=11.0 -I/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/libdatachannel/include /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/smoke.cpp -L/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build -ldatachannel -Wl,-rpath,/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build -o /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-smoke
```

`capi-smoke-arm64`:
```bash
/usr/bin/arch -arm64 /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-smoke
```

`csharp-smoke`:
```bash
dotnet /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/csharp/bin/Debug/net8.0/Smoke.dll /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/artifact/libdatachannel.dylib
```

`capi-compile-candidate`:
```bash
/usr/bin/clang++ -std=c++17 -Wall -Wextra -arch arm64 -arch x86_64 -mmacosx-version-min=11.0 -I/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/libdatachannel/include /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/smoke.cpp -L/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build -ldatachannel -Wl,-rpath,/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/sdk-build -o /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-smoke
```

`capi-smoke-arm64-direct`:
```bash
/usr/bin/arch -arm64 /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-smoke
```

`capi-smoke-x86_64`:
```bash
/usr/bin/arch -x86_64 /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/capi-smoke
```

`abi-compile`:
```bash
/usr/bin/clang -arch arm64 -arch x86_64 -mmacosx-version-min=11.0 -I/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/libdatachannel/include /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/abi.c -o /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/abi
```

`abi-native`:
```bash
/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/abi
```

`csharp-build-final`:
```bash
dotnet build /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/csharp/Smoke.csproj --no-restore --nologo
```

`abi-managed`:
```bash
dotnet /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/csharp/bin/Debug/net8.0/Smoke.dll /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/artifact/libdatachannel.dylib --abi-only
```

`csharp-smoke-final`:
```bash
dotnet /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/csharp/bin/Debug/net8.0/Smoke.dll /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/artifact/libdatachannel.dylib
```

`abi-x86_64-compile`:
```bash
/usr/bin/clang++ -std=c++17 -arch x86_64 -mmacosx-version-min=11.0 -fsyntax-only -I/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/libdatachannel/include /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/abi-static.cpp
```

`abi-arm64-compile`:
```bash
/usr/bin/clang++ -std=c++17 -arch arm64 -mmacosx-version-min=11.0 -fsyntax-only -I/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/libdatachannel/include /private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/abi-static.cpp
```
