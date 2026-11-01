# Semari P2P 구현 보고 — N3a Native 드라이버(`libdatachannel` v0.24.6) 및 공용 `RtcEventQueue`

- 작성일: 2026-10-31 · 구현자: Antigravity (`task_9690c53c2645` / `ctx_dc60f5e5999b`) · 조율 및 독립 정적 리뷰: Codex 메인
- 물리 실행 루트: `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n3a` (`linked_worktree`, HEAD `e95fe3ad31c98a0e82ddbdeb02aea967774c6e92`)
- 근거 문서:
  - 상세 설계: [`docs/architecture/semari-p2p-design.md`](../architecture/semari-p2p-design.md) (§2.2 N-A, §2.4 드라이버 경계·콜백·큐·quiescence 규칙, §4 공통 DataChannel wire 포맷)
  - P2P 실행 계획: [`docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md`](../superpowers/plans/2026-10-31-semari-p2p-implementation.md) (§3 E-N1, §5.3 N3a Native 드라이버, §8 V-N1·V-N3·V-N5)
  - 선행 N1·N2 구현 보고: [`docs/implementation/semari-p2p-implementation.md`](semari-p2p-implementation.md)
- **현재 상태: N3a 프로덕션 코드 3개(`RtcEventQueue.cs`, `LibDataChannelApi.cs`, `NativeRtcDriver.cs`), EditMode 테스트 소스 2개(`RtcEventQueueTests.cs`, `NativeRtcContractTests.cs`), 빌드·의존성 준비 문서(`semari-p2p-n3a.md`) 작성 완료 / 메인 정적 리뷰 피드백(`msg_5f9a6d61cee1`: ctrl overflow `Failed` 후 stale 이벤트 차단·종단 처리 및 native delete 성공 확인 후에만 `GCHandle` 해제) 반영 완료 / Clang C ABI 오프셋 검증 및 Unity 비의존 `.NET` 컴파일·계약 테스트(16/16) 확인 완료 / child worktree Unity 컴파일·테스트는 `not_run: version_mismatch`(child `6000.3.19f1` vs 확보 Editor `6000.3.26f1`) / 실제 네이티브 바이너리(`datachannel.dll`·`libdatachannel.dylib`) 다운로드·빌드·런타임 실접속은 Integration Owner(`E-N1`) 범위로 `not_run`**

---

## 1. 생성 파일 목록 (허용된 N3a Write Scope)

| 구분 | 파일 경로 | 책임 및 핵심 구현 |
|---|---|---|
| 공용 큐 | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/RtcEventQueue.cs` | 고정 용량(1024 이벤트 슬롯, 1 MiB 페이로드 링 버퍼) 스레드 안전 FIFO 큐. `TryEnqueue(in RtcEvent, ReadOnlySpan<byte>)`, `TryEnqueueFromIntPtr`, `TryDequeue(out RtcEvent, Span<byte>)`, `PurgePeer`, `Close`, `Reset` 제공 |
| C ABI 바인딩 | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/Native/LibDataChannelApi.cs` | `libdatachannel` `v0.24.6` 공식 C 헤더(`include/rtc/rtc.h`) 기준 `[DllImport("datachannel", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]` 선언, 64-bit 구조체/열거형/콜백 델리게이트 및 `ctrl`/`state` 채널 프리셋 빌더 |
| 네이티브 드라이버 | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/Native/NativeRtcDriver.cs` | `IRtcDriver` 구현. `disableAutoNegotiation=true`, negotiated `ctrl`(id=0, reliable ordered) / `state`(id=1, unordered, unreliable, `maxRetransmits=0`), `rtcSetLocalDescription(pc, "offer"/"answer")` 명시 협상, `[AOT.MonoPInvokeCallback]` 정적 콜백 + `static readonly` 델리게이트 루팅, 피어별 `GCHandle` quiescence 해제, 누락 DLL 시 정직한 `-1` 반환 |
| 단위 테스트 (큐) | `Assets/_Game/Semari/Tests/EditMode/P2P/RtcEventQueueTests.cs` | 1024/1MiB 기본 용량, 엄격한 FIFO 순서, caller 버퍼 부족 시 미소비 보존, 페이로드 링 경계 wrap-around, `state` 초과 드롭 vs `ctrl` 초과 실패 신호, `IntPtr` 직접 복사, `PurgePeer`/`Close` 수명 계약 검증 |
| 단위 테스트 (ABI/계약) | `Assets/_Game/Semari/Tests/EditMode/P2P/NativeRtcContractTests.cs` | `rtcConfiguration`(56B)·`rtcReliability`(12B)·`rtcDataChannelInit`(32B)·`rtcSctpSettings`(48B) `Marshal.SizeOf`/`OffsetOf` 64-bit ABI 검증, 4B `int` enum 검증, `Cdecl`·`[MonoPInvokeCallback]`·`static readonly` 루팅 검증, RFC 3986 ICE URI 포맷 검증, DLL 부재 시 정직한 `-1` 실패 검증, `NativePeerContext` quiescence·협상 가드 검증, `ctrl` overflow `Failed` 발생 시 피어 닫기·stale 이벤트 purge·단일 `Failed` 전달 검증, native delete 실패 시 `GCHandle` 보존(use-after-free 방지) 검증 |
| 구현·빌드 문서 | `docs/implementation/semari-p2p-n3a.md` | N3a ABI 대조표, 협상·스레드·수명 설계, 로컬 빌드 도구 조사 결과, Integration Owner(`E-N1`)용 `libdatachannel v0.24.6` macOS universal / Windows x64 빌드 명령·체크섬·서드파티 라이선스 고지 명세 |

- `.meta` 파일 안내: 수동 `PluginImporter` `.meta` 작성 금지 규칙을 준수하였으며, 신규 스크립트·폴더 `.meta`는 Integration Owner가 부모 통합 루트(`6000.3.26f1`)에 반영할 때 Unity 임포트로 생성한다.

---

## 2. `libdatachannel v0.24.6` 원본 헤더·소스 근거 및 64-bit C ABI 확정

### 2.1 원본 헤더·소스 확인 경로 및 SHA-256

| 원본 파일 (태그 `v0.24.6` 고정) | URL / Scratch 보관 경로 | SHA-256 |
|---|---|---|
| `include/rtc/rtc.h` | `https://raw.githubusercontent.com/paullouisageneau/libdatachannel/v0.24.6/include/rtc/rtc.h` (`/Users/woodenshield/.gemini/antigravity-cli/brain/50596015-b21d-4f77-829c-3f96a4a2cb80/scratch/rtc-v0.24.6.h`) | `ad1e7ed7b0c1c6e3bd7c1404959521a3e654a7bccffeb894a4fa1c82194a520d` |
| `src/capi.cpp` | `https://raw.githubusercontent.com/paullouisageneau/libdatachannel/v0.24.6/src/capi.cpp` (`.../scratch/capi-v0.24.6.cpp`) | `5e0ad7dbc223f5ec8ddb2f93752b15fb0d941681cce58a2ce275b3078ffa22c5` |
| `src/configuration.cpp` | `https://raw.githubusercontent.com/paullouisageneau/libdatachannel/v0.24.6/src/configuration.cpp` (`.../scratch/configuration-v0.24.6.cpp`) | `195da2e98170ac9d42469655d5af9779c7da2cfd4484381719056e0037675240` |
| `src/peerconnection.cpp` | `https://raw.githubusercontent.com/paullouisageneau/libdatachannel/v0.24.6/src/peerconnection.cpp` (`.../scratch/peerconnection-v0.24.6.cpp`) | `67f18f3fae5eb291b2ba515b491a56347d3bfb82cee849d0b7f117a50aa707d3` |
| `src/impl/peerconnection.cpp` | `https://raw.githubusercontent.com/paullouisageneau/libdatachannel/v0.24.6/src/impl/peerconnection.cpp` (`.../scratch/impl-peerconnection-v0.24.6.cpp`) | `6817a64039d08b22c8134bbafadec1839d59fd6bbd991b68b035114f7d0f9757` |
| `CMakeLists.txt` | `https://raw.githubusercontent.com/paullouisageneau/libdatachannel/v0.24.6/CMakeLists.txt` (`.../scratch/CMakeLists-v0.24.6.txt`) | `00eb8b1a915c21bd1f3bce79cfd4ac34ae5f01f4f663cde6cd8d81212b4b03f2` |

### 2.2 C 구조체 크기 및 필드 오프셋 (`clang` 실측 vs C# `Marshal.SizeOf`/`OffsetOf` 일치)

Apple Clang 21.0.0(`arm64-apple-darwin`)으로 `rtc.h`를 직접 컴파일해 측정한 바이트 오프셋과 C# `LibDataChannelApi` 구조체 레이아웃이 100% 일치함을 확인했다.

1. **`rtcConfiguration` (`RtcNativeConfiguration`, 총 56 bytes on 64-bit)**:
   - `0`: `const char **iceServers` (`IntPtr`, 8B)
   - `8`: `int iceServersCount` (`int`, 4B + 4B padding)
   - `16`: `const char *proxyServer` (`IntPtr`, 8B)
   - `24`: `const char *bindAddress` (`IntPtr`, 8B)
   - `32`: `rtcCertificateType certificateType` (`int` enum, 4B)
   - `36`: `rtcTransportPolicy iceTransportPolicy` (`int` enum, 4B)
   - `40`: `bool enableIceTcp` (`[MarshalAs(UnmanagedType.I1)]`, 1B)
   - `41`: `bool enableIceUdpMux` (`[MarshalAs(UnmanagedType.I1)]`, 1B)
   - `42`: `bool disableAutoNegotiation` (`[MarshalAs(UnmanagedType.I1)]`, 1B)
   - `43`: `bool forceMediaTransport` (`[MarshalAs(UnmanagedType.I1)]`, 1B)
   - `44`: `uint16_t portRangeBegin` (`ushort`, 2B)
   - `46`: `uint16_t portRangeEnd` (`ushort`, 2B)
   - `48`: `int mtu` (`int`, 4B)
   - `52`: `int maxMessageSize` (`int`, 4B)
2. **`rtcReliability` (`RtcNativeReliability`, 총 12 bytes)**:
   - `0`: `bool unordered` (`I1`, 1B)
   - `1`: `bool unreliable` (`I1`, 1B + 2B padding)
   - `4`: `unsigned int maxPacketLifeTime` (`uint`, 4B)
   - `8`: `unsigned int maxRetransmits` (`uint`, 4B)
3. **`rtcDataChannelInit` (`RtcNativeDataChannelInit`, 총 32 bytes on 64-bit)**:
   - `0`: `rtcReliability reliability` (12B + 4B padding)
   - `16`: `const char *protocol` (`IntPtr`, 8B)
   - `24`: `bool negotiated` (`I1`, 1B)
   - `25`: `bool manualStream` (`I1`, 1B)
   - `26`: `uint16_t stream` (`ushort`, 2B + 4B tail padding)
4. **`rtcSctpSettings` (`RtcNativeSctpSettings`, 총 48 bytes)**:
   - 12개 `int` 필드 (`12 × 4 = 48B`)

### 2.3 협상 동작(`disableAutoNegotiation=true`) 및 채널 설정 근거

- **공식 동작 확인 (`src/peerconnection.cpp` lines 83~168, 291~309)**:
  - `rtcCreateOffer(pc, buf, size)` / `rtcCreateAnswer(pc, buf, size)`는 SDP 문자열만 반환할 뿐 시그널링 상태 전이, 로컬 설명 커밋(`processLocalDescription`), ICE 후보 수집(`gatherLocalCandidates`), `localDescriptionCallback` 호출을 수행하지 않는다.
  - 따라서 `disableAutoNegotiation = true` 상태에서 호스트(`CreateOffer`)는 `rtcSetLocalDescription(pc, "offer")`를, 클라이언트(`CreateAnswer`)는 원격 Offer 적용(`rtcSetRemoteDescription(pc, sdp, "offer")`) 후 `rtcSetLocalDescription(pc, "answer")`를 호출해야 `onLocalDescription` 콜백과 Trickle ICE 수집이 정상 시작된다.
  - `NativePeerContext`의 원자적 플래그(`TryMarkOfferRequested`, `MarkRemoteOfferApplied`, `TryMarkAnswerRequested`)로 중복 협상이나 원격 Offer 미적용 상태의 조기 Answer 생성을 차단한다.
- **DataChannel 설정 (`src/capi.cpp` lines 930~957)**:
  - `ctrl` 채널: `label="ctrl"`, `negotiated=true`, `manualStream=true`, `stream=0`, `unordered=false`, `unreliable=false`, `maxPacketLifeTime=0`, `maxRetransmits=0` (reliable ordered).
  - `state` 채널: `label="state"`, `negotiated=true`, `manualStream=true`, `stream=1`, `unordered=true`, `unreliable=true`, `maxPacketLifeTime=0`, `maxRetransmits=0` (unordered unreliable, 재전송 0).
- **스레드 안전·AOT·Quiescence 계약**:
  - 모든 C 콜백은 `[AOT.MonoPInvokeCallback]`이 지정된 `static` 메서드이며 `static readonly` 필드로 루팅되어 가비지 컬렉션으로 인한 댕글링 함수 포인터를 방지한다.
  - 바이너리 메시지 콜백(`OnNativeChannelMessage`, `size >= 0`)은 `Marshal.Copy(IntPtr, m_payloadRing, writeOffset, payloadLength)`로 고정 1 MiB 링 버퍼에 직접 복사하여 메시지당 `new byte[]` 할당이 `0`이다.
  - 콜백 스레드에서 Unity API(`Debug.Log` 포함)를 전혀 호출하지 않으며, `RtcEventQueue` 락 보유 중에는 어떤 `LibDataChannelApi` 함수도 호출하지 않는다(교착 방지).
  - `ClosePeer` 및 `TryPollEvent`에서 `ctrl` overflow `Failed` 또는 큐의 `PeerState=Failed`가 관측되면 즉시 해당 피어를 활성 테이블에서 제거하고(큐 락 밖에서) 네이티브 핸들을 닫은 뒤, 큐에 남아 있던 해당 피어의 이전 `Connected`/`ChannelOpen`/`Message` 등 stale 이벤트를 모두 `PurgePeer`로 제거하고 `Failed` 종단 이벤트만 1회 전달하여 후속 폴링에서 죽은 피어가 부활(resurrect)하지 않도록 보장한다.
  - `DeleteNativeHandlesSafely`는 모든 유효 핸들(`ctrlDcId`, `stateDcId`, `pcId`)의 삭제 반환 코드(`>= 0`)와 무예외 완료를 확인한 경우에만 `true`를 반환하고 그때만 `MarkNativeDeleted()`를 호출한다. 만약 네이티브 삭제가 실패하면 `MarkNativeDeleted`를 설정하지 않고 컨텍스트와 `GCHandle`을 보존하여 늦은 네이티브 콜백의 use-after-free 크래시를 방지하며 성공으로 위장하지 않는다.
  - 정상 삭제 완료 시 `inFlightCallbackCount == 0` 확인 후 **다음 메인 스레드 `TryPollEvent` 프레임**에 `GCHandle.Free()`를 수행한다.

---

## 3. 로컬 빌드 환경 조사 및 Integration Owner(`E-N1`) 네이티브 빌드 준비 명세

> 이번 N3a 레인에서는 지시에 따라 외부 소스 클론·바이너리 빌드·전역 CMake 설치를 수행하지 않았으며, 로컬에 이미 설치된 도구 경로만 읽기 전용으로 조사하여 Integration Owner(`E-N1`)가 즉시 사용할 수 있도록 기록한다.

### 3.1 현재 머신(macOS) 기존 설치 도구 조사 결과

| 도구 | 상태 | 확인된 물리 경로 및 버전 / 아키텍처 |
|---|---|---|
| Apple Clang / Clang++ | 설치됨 | `/usr/bin/clang`, `/usr/bin/clang++` (`Apple clang version 21.0.0 (clang-2100.1.1.101)`, fat binary `x86_64` + `arm64e`) |
| `lipo` | 설치됨 | `/usr/bin/lipo` (macOS universal 바이너리 병합 및 아키텍처 검증 도구) |
| CMake | 전역 `PATH` 미설치, 로컬 번들 존재 | `/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake` (CMake `3.22.1`, `CMakeLists.txt` 최소 요구 `3.21` 충족) |
| OpenSSL | Homebrew `arm64` 단일 아키텍처만 설치됨 | `/opt/homebrew/opt/openssl@3` (`OpenSSL 3.6.5`, `/opt/homebrew/opt/openssl@3/lib/libssl.a`·`libcrypto.a`는 `lipo -info` 확인 결과 **Non-fat `arm64` 전용**). 시스템 `/usr/bin/openssl`은 `LibreSSL 3.3.6` 런타임 CLI임 |

### 3.2 `libdatachannel v0.24.6` 원본 소스 및 서브모듈 구성

- **공식 저장소 및 고정 태그**: `https://github.com/paullouisageneau/libdatachannel.git` — 태그 `v0.24.6`
- **필수 서브모듈 (`.gitmodules` 확인)**:
  - `deps/plog` (`https://github.com/SergiusTheBest/plog.git`) — MPL-2.0
  - `deps/usrsctp` (`https://github.com/paullouisageneau/usrsctp.git`) — BSD-3-Clause
  - `deps/libjuice` (`https://github.com/paullouisageneau/libjuice.git`) — MPL-2.0
  - (`NO_MEDIA=ON`, `NO_WEBSOCKET=ON`, `NO_TESTS=ON`, `NO_EXAMPLES=ON` 빌드 시 `libsrtp`와 `nlohmann/json`은 링크 대상에서 제외됨)

### 3.3 macOS Universal (`x86_64` + `arm64`) `libdatachannel.dylib` 빌드 절차 (Integration Owner용)

- **중요 사전 조건**: 현재 `/opt/homebrew/opt/openssl@3`의 정적/동적 라이브러리는 `arm64` 단일 아키텍처이므로, `CMAKE_OSX_ARCHITECTURES="x86_64;arm64"`로 universal `libdatachannel.dylib`를 링크하려면 `x86_64`와 `arm64` 슬라이스를 모두 포함한 OpenSSL 3(또는 MbedTLS 3) 정적 라이브러리가 준비되어야 한다.
- **권장 CMake 빌드 명령 (`NO_MEDIA=ON`, `NO_WEBSOCKET=ON`)**:
  ```bash
  CMAKE_BIN="/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/PlaybackEngines/AndroidPlayer/SDK/cmake/3.22.1/bin/cmake"

  git clone --branch v0.24.6 --depth 1 --recurse-submodules https://github.com/paullouisageneau/libdatachannel.git libdatachannel-v0.24.6

  "$CMAKE_BIN" -S libdatachannel-v0.24.6 -B build-macos-universal \
    -DCMAKE_BUILD_TYPE=Release \
    -DBUILD_SHARED_LIBS=ON \
    -DNO_MEDIA=ON \
    -DNO_WEBSOCKET=ON \
    -DNO_EXAMPLES=ON \
    -DNO_TESTS=ON \
    -DCAPI_STDCALL=OFF \
    -DCMAKE_OSX_DEPLOYMENT_TARGET=11.0 \
    -DCMAKE_OSX_ARCHITECTURES="x86_64;arm64" \
    -DOPENSSL_USE_STATIC_LIBS=TRUE \
    -DOPENSSL_ROOT_DIR="<universal-openssl-root>"

  "$CMAKE_BIN" --build build-macos-universal --config Release --parallel
  lipo -info build-macos-universal/libdatachannel.dylib
  ```
- **산출물 배치 경로 (`E-N1`)**: `Assets/_Game/Semari/Plugins/macOS/libdatachannel.dylib` (실제 파일명 및 심볼릭 링크가 아닌 실체 바이너리로 복사 후 `otool -L`에서 외부 Homebrew 절대 경로 의존이 없는지 확인)

### 3.4 Windows x64 (`datachannel.dll`) 빌드 절차 (Integration Owner용)

- **권장 CMake 빌드 명령 (MSVC x64)**:
  ```powershell
  cmake -S libdatachannel-v0.24.6 -B build-win-x64 -A x64 `
    -DCMAKE_BUILD_TYPE=Release `
    -DBUILD_SHARED_LIBS=ON `
    -DNO_MEDIA=ON `
    -DNO_WEBSOCKET=ON `
    -DNO_EXAMPLES=ON `
    -DNO_TESTS=ON `
    -DCAPI_STDCALL=OFF `
    -DOPENSSL_USE_STATIC_LIBS=TRUE `
    -DOPENSSL_ROOT_DIR="<win-x64-openssl-root>"

  cmake --build build-win-x64 --config Release --parallel
  ```
- **주의 (`CAPI_STDCALL=OFF`)**: `LibDataChannelApi.cs`의 모든 함수와 콜백은 `CallingConvention.Cdecl`(기본값 `CAPI_STDCALL=OFF`)로 고정되어 있으므로 Windows 빌드에서도 반드시 `CAPI_STDCALL=OFF`를 유지한다.
- **산출물 배치 경로 (`E-N1`)**: `Assets/_Game/Semari/Plugins/Windows/x86_64/datachannel.dll`

### 3.5 서드파티 라이선스 고지 준비 정보 (`THIRD_PARTY_NOTICES.md` 반영용)

Integration Owner가 `Assets/_Game/Semari/Plugins/THIRD_PARTY_NOTICES.md`를 생성할 때 포함해야 할 필수 고지 항목:

1. **libdatachannel (`v0.24.6`)**: Mozilla Public License 2.0 (MPL-2.0), Copyright (c) 2019-2024 Paul-Louis Ageneau — 동적 라이브러리(`datachannel.dll` / `libdatachannel.dylib`)로 링크하며 원본 소스 무수정 사용 시 MPL-2.0 제1조·제3.3조에 따라 소스 저장소 URL(`https://github.com/paullouisageneau/libdatachannel/tree/v0.24.6`) 및 MPL-2.0 전문 안내를 고지한다.
2. **libjuice (sub-dependency)**: Mozilla Public License 2.0 (MPL-2.0), Copyright (c) 2020 Paul-Louis Ageneau.
3. **usrsctp (sub-dependency)**: BSD 3-Clause License, Copyright (c) 2011-2015 Michael Tuexen, Robin Seggelmann, Irene Ruengeler, Randall Stewart.
4. **plog (sub-dependency)**: Mozilla Public License 2.0 (MPL-2.0), Copyright (c) 2014-2023 Sergey Podobry.
5. **OpenSSL 3.x (TLS/DTLS backend)**: Apache License 2.0, Copyright (c) The OpenSSL Project Authors.

---

## 4. 검증 결과 및 `not_run` 기록

### 4.1 실행한 Unity 비의존 검증 (허용 범위)

1. **Clang C 헤더 ABI 오프셋 실측 (`rtc.h` `v0.24.6`)**:
   - 명령: `clang -I.../scratch .../scratch/check_abi.c -o .../scratch/check_abi && .../scratch/check_abi`
   - 종료 코드: `0`
   - 결과: `sizeof(rtcConfiguration)=56`, `sizeof(rtcReliability)=12`, `sizeof(rtcDataChannelInit)=32`, `sizeof(rtcSctpSettings)=48` 및 모든 필드 `offsetof` 확인.
2. **Unity 비의존 `.NET` C# 분리 어셈블리(`Semari.Adapters` → `Semari.Tests.EditMode`) 컴파일 및 계약·큐 단위 테스트 실행**:
   - 명령: `dotnet run --project /Users/woodenshield/.gemini/antigravity-cli/brain/50596015-b21d-4f77-829c-3f96a4a2cb80/scratch/test/Semari.Tests.EditMode.csproj`
   - 종료 코드: `0`
   - 결과: `NativeRtcDriver.cs`에 `[assembly: InternalsVisibleTo("Semari.Tests.EditMode")]`를 선언한 상태에서 `Semari.Adapters` 라이브러리 어셈블리와 이를 참조하는 `Semari.Tests.EditMode` 어셈블리를 분리 컴파일하여 `RtcEventQueueTests`(7개) + `NativeRtcContractTests`(9개) **총 16/16 통과** (컴파일 오류·경고 0건).
   - 한계 명시: 이 `.NET` 검증은 scratch의 최소 shim(`EngineShims.cs`: `UnityEngine.Debug`/`AOT.MonoPInvokeCallbackAttribute`, `TestRunnerShims.cs`: `NUnit.Framework.Assert`)을 사용한 Unity 비의존 문법·로직 검증이므로 실제 Unity Editor 컴파일(`V-N1`) 및 TestRunner(`V-N2`)를 대체하지 않는다. 또한 오버플로 종단·`GCHandle` 보존 회귀 테스트는 큐 + 주입된 deleter/synthetic 컨텍스트 기반으로 검증한 것이며, 실제 `datachannel.dll` / `libdatachannel.dylib` 바이너리를 로드한 런타임 P2P 연결 검증은 바이너리 부재로 미실행(`not_run`)이다.

### 4.2 미실행 검증 (`not_run`) 및 사유

- **child worktree Unity 컴파일 (`V-N1`) 및 Unity TestRunner (`V-N2`)**: `not_run: version_mismatch` — 이 child worktree의 `ProjectSettings/ProjectVersion.txt`는 `6000.3.19f1`(HEAD)이고 현재 확보된 Editor는 `6000.3.26f1`이므로 버전 격리 규칙에 따라 child에서 Unity를 실행하지 않았다(메인 검수 후 Integration Owner가 부모 `6000.3.26f1`에 통합해 수행).
- **네이티브 플러그인 바이너리 아키텍처 확인 (`V-N3`) 및 실접속 검증 (`V-N5`)**: `not_run` — 네이티브 DLL/dylib 빌드 및 배치는 `E-N1`(Integration Owner) 범위이며 현재 바이너리가 존재하지 않는다.
- **하네스 핵심 규칙 준수**: `.agents/AGENTS.md` 전문 재독, `project-profile.conf`(`pending`) 유지, Editor 격리(version mismatch 시 `not_run` 기록 및 타 Editor 미사용), Orca 오케스트레이션 통신, scratch baseline 대비 허용 범위 외 파일 변경 0건 보존을 모두 준수함.
