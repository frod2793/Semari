# Semari Windows x64 Native SDK 재현 빌드 및 Unity 연결 계획

- 작성자: 윤승종
- 날짜: 2026-11-01 (갱신: 2026-11-02)
- 관련 작업: `task_a92b5022a5d4` / `ctx_1186255e60ad` -> `task_9673eadff897` / `ctx_8423d4a98545`
- 목표: libdatachannel v0.24.6 및 MbedTLS 3.6.5 공식 소스를 기반으로 Windows x64 `datachannel.dll`을 standalone 재현 빌드하고, PE/export/ABI 정합성 검증 후 Unity 6000.3.26f1 플러그인(`Assets/_Game/Semari/Plugins/Windows/x86_64/datachannel.dll`)으로 배치 및 임포터 구성을 완료한다.

## 복구 타임라인 (Recovery Timeline)
1. **이전 세션 (PID 34236)**: Unity Editor가 `Opening project / InitializeAssetDatabase 4%`에서 정체되어 사용자 보존 지침에 따라 대기 중단 후 `blocked / not_run`으로 인계.
2. **복구 재기동 (사용자 명시 승인)**: 이전 PID 34236이 종료되고, 신규 PID 49528 (headless 모드)로 Unity Editor가 기동되어 초기 캐시 재구축 및 패키지 등록 시작.
3. **컴파일 파이프라인 진척**: netcorerun `ScriptCompilationBuildProgram.exe` 완료(8m:44s, ExitCode 0), `bee_backend.exe` (PID 24252) ScriptAssemblies 컴파일 진행.
4. **빌더 준비**: `AgentScripts/ConfigureSemariWindowsNativePlugin.cs`에 Android/iOS getter 검증 추가 및 Roslyn `csc.exe` 컴파일-온리 사전 검증 통과(Exit Code: 0).
5. **이전 복구**: PID 49528은 원인 미확인 상태로 종료됐다. PID 37276은 초기 컴파일과 refresh를 완료했으나 ready에 이르지 못했다. 승인된 종료 후 CLI open이 응답하지 않아 Editor 부재를 확인하고 headless PID 7656을 기동했으나 관측 기간에 Pipeline이 준비되지 않았다.

6. **승인된 후속 복구**: PID 39376, 포트 7800, Unity 6000.3.26f1에서 정확한 물리 프로젝트 경로, ready 및 compiling=false를 확인했다. Importer 스크립트와 getter 검증은 통과했다. 적용 후 recompile은 `up_to_date`를 반환했으며 새 클린 컴파일은 실행되지 않았다. 시작 로그에는 스크립트 컴파일과 Tundra success가 기록됐다. [SDK 보고서](../../implementation/semari-p2p-windows-sdk-build-2026-11-01.md)를 참조한다.

## 작업 체크리스트

- [x] 1. 빌드 자동화 스크립트 작성 (`AgentScripts/BuildSemariWindowsNativeSdk.ps1`)
  - [x] fresh scratch `E:\Unity_workSpace\BuildArtifacts\semari-native-windows-20261101` 생성
  - [x] libdatachannel v0.24.6 (`6b1e2e620f1e37f0eafeee702eaea0043cb305fd`) recursive clone
  - [x] mbedtls 3.6.5 (`e185d7fd85499c8ce5ca2a54f5cf8fe7dbe3f8df`) recursive clone
  - [x] MSVC 19.50 (`cl.exe`), CMake 4.2.3, Ninja, vcvars64 환경 설정
  - [x] MbedTLS 정적 x64 Release /MD 빌드 및 scratch prefix 설치
  - [x] libdatachannel x64 Release /MD 빌드 (CAPI_STDCALL=OFF, NO_MEDIA/NO_WEBSOCKET/NO_EXAMPLES/NO_TESTS=ON)
  - [x] dumpbin 헤더(machine x64, 6 sections), 44개 CAPI export 심볼, 외부 의존성(동적 TLS/juice/usrsctp 부재, CRT 16개만 의존, self 파일 제외) 검증
  - [x] ABI 정합성(C bool 1바이트, 구조체 크기 4개[56/12/32/48], 오프셋 35개 총 39항목 static_assert 컴파일 검증)
  - [x] 검증된 `datachannel.dll`을 `Assets/_Game/Semari/Plugins/Windows/x86_64/`로 복사 (SHA256 보존)
- [x] 2. 빌드 스크립트 실행 및 결과 검증 (entrypoint exit 0, helper ReadToEndAsync/Task 기반 I/O, taskkill 자식트리 종료, UTF-8 No BOM .cmd 적용)
- [x] 3. Unity PluginImporter 구성 스크립트 작성 (`AgentScripts/ConfigureSemariWindowsNativePlugin.cs`)
  - [x] `public static string Run()` 작성
  - [x] AnyPlatform = false
  - [x] Editor = true (OS: Windows, CPU: x86_64)
  - [x] Standalone Win64 = true (CPU: x86_64)
  - [x] Windows32 / OSX / Linux / WebGL / Android / iOS = false
  - [x] SaveAndReimport 및 getter 검증 (Android/iOS getter 추가 완료)
  - [x] Roslyn csc 컴파일-온리 구문/타입 사전 검증 통과 (Exit Code: 0, Unity 프로젝트 컴파일 대체 아님)
- [x] 4. 실제 Unity PluginImporter 적용 및 getter 검증: 통과, exit 0.
- [x] 5. 적용 후 재컴파일 요청 및 상태 확인: exit 0, `up_to_date`, `failed=false`, `errors=[]`; 새 컴파일은 실행되지 않음.
- [x] 6. 문서 작성 및 갱신
  - [x] `docs/implementation/semari-p2p-windows-sdk-build-2026-11-01.md` 작성 및 실제 관측치(크기 1,957,888 바이트, commands.jsonl duration) 정정
  - [x] `Assets/_Game/Semari/Plugins/THIRD_PARTY_NOTICES.md` 갱신
  - [x] `docs/implementation/2026-11-01-semari-progress-and-next-tasks.md` 갱신
  - [x] `.agents/docs/troubleshooting/2026-11-01-windows-powershell-dictionary-contains.md` 작성 및 공식경로 정정
  - [x] `.agents/docs/troubleshooting/README.md` 색인 추가 (Git ignored 상태)
- [x] 7. 최종 검증 및 보고
  - [x] allowlist 파일 변경 정합성 확인
  - [x] coordinator에 `worker_done` 보고 전송

SDK 빌드·Importer 적용·컴파일 상태 확인 범위는 완료됐다. 런타임 검증, 테스트 및 Player Build는 `not_run`으로 남는다.
