# Semari Unity 6.6 업그레이드·Web 최적화 실행 계획

승인된 A~F를 feature/unity-6.6-upgrade@b5e76bff에서 worker 단독 실행한다. 물리 root /Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot, 목표6000.6.9f1. 커밋/푸시·사용자 조작 요청·Rabbit_Rush6000.3.26f1 조작 금지. 기존DS2/recovered문서 보존. Unity CLI/Pipeline/공식 batchmode 및 API 직렬화만 사용한다.

## 순서와 수용 조건

1. A 업그레이드: 명시적6.6 실행파일로 batchmode -accept-apiupdate -projectPath exact root. ProjectVersion·UPM해결 결과/패키지 전후를 저장하고 호환 오류만 최소 수정. 컴파일0, EditMode 전체·PlayMode 전체의 passed/failed/skipped와 로그 확보.
2. B Standalone: 같은소스 Development 외부 /tmp/semari-unity66/ 빌드,3인 로비/Ready/Stage/Level01/이동을 실제 UI입력으로 회귀. Actor 입장순서와 로컬 동물을 추측하지 않고 현재UI/scene/phase를 읽는다.
3. C Web 후보: exact4셰이더 stripper는 WebGL target+variant.shaderCompilerPlatform==GLES3x만 제거해 WebGPU/다른API 보존(계약 테스트). Player API로 WebGPU우선+GLES3 fallback, Wasm32 최대메모리4GB미만. DeviceFilter는 실제 장치 제한 근거가 있을 때만 생성; 빈/추측 차단표는 만들지 않는다.
4. D 비교: 6.3 기존 Development 수치는 참고 baseline(다른 엔진/옵션이면 단독최적화 인과 주장 금지). 6.6 같은조건 기본옵션 대비 MaximumSizeReduction(필요시 LTO)·압축·Web전용GPU skinning 후보를 실제 크기/첫로딩/FPS로 비교. STP/GPUResidentDrawer는 지원·프레임병목/화질을 확인하고 동일조건 이득이 있을 때만 채택; 근거 없으면 유지/미채택.
5. E/F: localhost secure context에서 WebGPU와 WebGL2 각각 SystemInfo.graphicsDeviceType 실측로그, 3/3→Ready→Level01→원격이동/애니메이션→진짜호스트탭숨김/재개와 콘솔 기록. ~/Downloads/Semari_영상_20261114_unity66/ 에 영상·측정CSV·README, 의도/자동diff·not_run·제약 정리. 우리Player/Editor/서버/브라우저 종료와 Rabbit불변 재확인.

## 변경 경계

의도 대상: ProjectSettings/ProjectVersion.txt, Unity API로 변경되는 ProjectSettings/Graphics·Player 설정 및 필요한 WebGPU filter자산, Packages/manifest.json·packages-lock.json(호환/권장버전만), Assets/_Game/Editor/WebGlUnusedShaderStripper.cs와 관련 EditMode 테스트, 기존 AgentScripts 빌드패턴 재사용/외부 /tmp 스크립트, 이 계획 문서. 컴파일러·게임동작 호환 수정은 실제 오류 지점만 하며 새 설계는 코디네이터 결정 대상이다. 실행API/FPS 진단은 기존 진단 경로를 먼저 재사용하고 측정용 opt-in 로그만 최소 추가한다.

자동 png.meta/ProjectSettings 변환은 되돌리지 않고 의도와 구분한다. 폰트/씬·프리팹은 필요 없는 전체 재저장 금지. 프로필pending 상태를 확정으로 바꾸지 않는다. installed SDK/Hub/Rabbit/공유compiler 프로세스는 조작하지 않는다.

## 측정 카드

기기/브라우저/해상도/단일·3인/빌드Development·Release/코드최적화/압축/mesh deformation/API/캐시조건을 각행에 기록한다. FPS는 Level01의 실제 게임프레임 샘플이며 브라우저RAF와 구분한다. 첫 로딩은 navigation→실제 로비 준비까지, payload압축/해제바이트를 구분한다. GPU효과와 build-size효과를 합쳐 단일개선율로 보고하지 않는다. 후보가 회귀하면 정확한 API 이전값으로 복원하고 실패 증거를 유지한다.

## 근거와 실행 원장

- Unity6.6 공식 출시/WebGPU문서·설치된6.6 API를 확인해 정확 enum/property를 사용한다. snippet 자체가 아닌 ShaderCompilerData.shaderCompilerPlatform으로 변형별 판단한다.
- 실행 시작: 브랜치/HEAD 확인 완료, baseline dirty3개 보존. .agents/AGENTS.md 직접재독 및 Optimization Base/Unity safety/CLI 가이드 적용. 과거6.3 컴파일러 서버 원인 유입주체는 미확정이며6.6 성공을 과거 원인 확정으로 해석하지 않는다.
- A~F 결과: 아래 최종 결과 참조. 지원되지 않는 기능과 미실행 범위는 PASS로 대체하지 않음.

### A 첫 실행 (2026-11-14)
- 6000.6.9f1 batchmode -accept-apiupdate 실행 exit1. 로그 /tmp/semari-unity66/evidence/upgrade-batch.log, 고유 오류 upgrade-errors.txt. UPM이 URP/ShaderGraph/VFX17.6.0, TestFramework1.8.0, AnimationRigging/Cinemachine/Timeline6.6.0 등으로 자동 해결했다. ProjectVersion은 실패 종료로 아직6000.3.26f1.
- Fusion SceneHandle int 의존 3곳은 hash/문자열 및 typed SceneHandle로 최소 수정, UniTask int TreeView generic alias 적용. 수정 후 컴파일은 아직 not_run.
- VContainer1.17.0 LifetimeScope.GetInstanceID 오류는 [공식1.18.0 릴리스](https://github.com/hadashiA/VContainer/releases/tag/1.18.0)의 Unity6.4+호환 수정으로 해결하도록 manifest pin만1.18.0으로 변경(UPM 해결/회귀 아직 not_run).
- vHierarchy에서 GetInstanceID, EntityId↔int, hierarchyWindowItemOnGUI, SceneHandle↔int 폐기 오류가 여러 파일에 남음. 64비트 ID를 int/hash로 축소해 통과시키지 않는다. 기능 보존 전체 이식과6.6에서 선택적Editor 플러그인 제외 중 범위 결정을 코디네이터에게 요청한다.
- 구형 Demigiant PluginImporter serializedVersion1 최소지원2 경고도 관측. 컴파일 정상화 후 Unity API 재수입으로 판단하며 YAML 수작업은 하지 않는다.

- 코디네이터 승인 msg_27b8e12fad40: Editor 전용 VHierarchy.asmdef defineConstraints에 !UNITY_6000_6_OR_NEWER 한 항목 추가. 소스/직렬화 데이터는 보존하며6.6에서 도구만 제외한다. 복구: Asset Store의6.6 호환판을 적용한 후 이 constraint 한 항목을 제거하고 컴파일/Hierarchy 도구 확인. 유사 Editor 전용 비호환 도구는 같은 원칙 적용 승인.

### A 컴파일·C 스트리퍼 (진행)
- upgrade-batch-4.log 종료0, ProjectVersion6000.6.9f1. Fusion의 자산 EntityId 처리는 full64bit 유지(해시는 해시 계산에만 사용). FusionHierarchyWindowOverlay만6.6+ 제외: 폐기된 int 기반 Hierarchy 콜백과 SceneHandle 비교에 의존하며 Player에 영향 없음. 호환판 도입 후 해당 region의 버전 조건만 제거해 복구.
- Pipeline upgrade는0.10을 alreadyLatest로 잘못 보고했으나 list의최신1.0과 불일치하여 정식 pipeline install --package-version1.0.0으로 갱신. 현재CLI 명령은 editor status/script recompile/test run 등 새 이름 사용. 대상PID73058/port7802/projectPath exactmatch,6.6.9f1,ready/compiling=false 확인. RabbitPID64666/88177 유지.
- 스트리퍼7개 회귀: 변경 전 helper부재로7fail, 변경 후7pass/0fail/0skip. WebGPU/Metal 보존, GLES3x만 삭제,다른target/정확이름 아닌shader 보존.
- 설치된6.6.9f1 reflection enum WasmCodeOptimization은 RuntimeSpeed,RuntimeSpeedLTO,DiskSize,DiskSizeLTO,BuildTimes 5개뿐. MaximumSizeReduction 옵션 없음: 무효 enum이나 임의 emscriptenArgs를 넣지 않으며 지원되는 DiskSize(±LTO)를 후보로 비교한다. [공식6.6 최적화 가이드](https://docs.unity.com/en-us/engine/6000.6/manual/platform-specific/webgl/building-distribution/web-optimization-mobile)도 DiskSizeLTO API를 제시한다.
- 설정 원값:WebGL APIs[OpenGLES3]/auto=true,maximumMemory2048MB,Brotli,meshDeformationGPUBatched(global),DeviceFilter=null,codeOptimizationBuildTimes. 전역 meshDeformation은Web후보빌드 동안만 변경/즉시복원하여Standalone에 영향 남기지 않는다.
- 실제 API/FPS 측정은 SEMARI_WEB_METRICS 외부빌드심볼에 한정된 WebBuildMetrics 어댑터를 사용(일반빌드에는 타입/코드 없음). game Update 호출/5초 경과로측정,RAF를FPS로대체하지 않음.

### B 첫 빌드 및 추가 호환 처리
- Standalone Development 첫 빌드는 Succeeded지만 totalErrors2/Toon/Toon Metal 셰이더 오류(RemapFoveatedRenderingLinearToNonUniform 미정의, _Surface 재정의)가 있어 회귀 PASS로 판정하지 않음. 오류는 BuildReport에서 직접 확인.
- Unity 공식 UPM registry의0.16.1 최신 CHANGELOG를 scratch에 읽어, Unity6.5+ Surface 오류 수정0.15.0 및 FoveatedRenderingKeywords 수정0.15.1을 확인. 불필요한0.16신기능 대신 최소 수정 포함판0.15.1-preview로 pin. 원본 shader/Library 패키지 수작업 수정 없음. 패키지 변경으로 관련 컴파일/전체 테스트/Native빌드를 새 입력에서 재검증한다.

### B 회귀 및 Web 준비
- Toon0.15.1 반영 후 EditMode372pass/0fail/0skip,PlayMode6pass/0fail/0skip 재확인. Native Development 재빌드 Succeeded/errors0/warnings153/29.508s.
- Native3인 방23JLV9의새UI3/3 실제스크린샷,Ready/Stage→Level01 확인. Host비포커스 상태에서Client2 입력 후 Host Cat 좌표(0,0,-2)→(1.47,0,-0.47) 원격반영. 세창40초실제녹화(파일42.898s),자체Player모두정식runtimequit.
- UnityAPI로WebGL 그래픽API[WebGPU,OpenGLES3],auto=false 적용,메모리2048MB유지. PC_RPAsset은기존부터renderScale0.7/STP(enum3)/GPUResidentDrawerMode1/occlusion1이며Mobile은0.8/필터0/Drawer0. 기존값을신규최적화성과로기재하지않고실제Web품질/경로로그로판정한다.
- Orca 내장브라우저를먼저검토:localhost secure=true/navigator.gpu=true/adapter확인,record start/stop도성공. 하지만CDP Emulation.setFocusEmulationEnabled 명령은 Unknown command:cdp이므로실제탭숨김·API별브라우저기능제어는격리Chrome세션fallback사용. 합성visibility이벤트는금지.

### C/D/E Web 실행 (진행)
- Development dual API 빌드 Succeeded/errors0/warnings184/237.035s. 임시uWindowCapture Importer2개는full64bit native ID로검증하고serialized/dirty/meta SHA·크기·mtime 정확복원.
- Chrome157/AppleM5Pro/Metal3/1280x720(게임canvas960x600),WebGPU3인9FZ2HH:3/3→Ready→Stage→Level01→각이동/점프·원격Cat점프관측. 실제SystemInfo.WebGPU/compute=true/Mobile품질·Mobile_RPAsset. 안정샘플113~120FPS. navigation→실제runtime초기화1.189s(Photon로비접속시간과구분).
- WebGPU 호스트진짜document.hidden=true 및클라이언트호스트일시정지문구확인. 첫복귀스크린샷은문구가아직남아있었으므로재개PASS로기록하지않음;후보WebGPU세션에서재개후문구소멸을조건대기로다시검증한다.
- Chromium공식gpu_finch_features의WebGPUService를비활성화한격리브라우저에서requestAdapter=null,동일artifact가SystemInfo.OpenGLES3/compute=false로실제폴백. (WebGPU/disable-blink-features 플래그만으로는비활성화안됨을probe로확인.)3인A2BG6L접속/Ready/Stage/Level01/원격이동·점프성공.실제탭숨김→문구290whitepixels/복귀→0pixels와화면을확인.
- Web Runtime console error/pageerror/requestfailed0. 다만6.6URP가사용하지않는Gaussian/Bokeh DoF/Panini(양API)와FSR(WebGL2)리소스미지원/strip메시지를log/warning으로출력;실제Level01화면에pink/missinggeometry없음.비활성후처리리소스경고와오류를구분해보존한다.
- Release DiskSize+Brotli 후보빌드 Succeeded/errors0/warnings186/350.625s. Development와플래그가다르므로개별엔진/코드최적화인과를단정하지않는다.

### 측정·도구 호환 보강
- Release DiskSizeLTO 빌드 Succeeded/0error/57warning/281.555s;LTO CPU후보 Succeeded/0error/164warning/112.018s. CPU임시MeshDeformation은finally에서GPUBatched 복원,Importer원본상태도각빌드후정확복원.
- Bee실제입력에서DiskSize optimizeForSize=true/useLinkTimeOptimization=false/IL2CPP Release,DiskSizeLTO optimizeForSize=true/useLinkTimeOptimization=true/ReleaseSize 확인. 경로에debug_WebGL_wasm이있어도그이름을설정판정근거로삼지않음.
- DiskSize wasm raw57,665,398B→LTO45,905,177B(20.4%감소);brotli wasm10,602,409B→9,700,800B(8.5%감소),data포함payload총감소는약2.1%. 빌드시간은캐시가달라인과비교불가.
- 동일DiskSize raw파일을Brotli/Gzip으로비교했고해제SHA256동일단언. Brotli payload42,287,343B/Gzip53,666,424B(21.2%감소);localhost서빙로딩검증은후속실행.
- 실제기존AgentScripts/BuildSemariLevel01Scene.cs도6.6 GetInstanceID 폐기오류가있어Importer identity 6호출과snapshot배열을GetEntityId.GetRawData/ulong으로바꿈(7줄교체). 기존Inspect 진입점 script run 성공,씬dirty=false. 실제빌드에서검증된외부helper와동일한full64bit경로이며기존도구를정수해시로대체하지않음.

### 실패 사례 기록 (승인된 계획 문서 안에 수집)
- status:verified / tags:[Unity66,EntityId] / 증상:CS0619 GetInstanceID/SceneHandle/TreeView 폐기 / 환경:macOS6.6.9f1 / 원인:기존SDK·Editor도구의32bit ID API / 해결:정식typed64bit,UniTaskgenericint,VContainer공식호환버전,승인된Editor도구한정제외 / 검증:upgrade-batch1실패→4종료0·전체372/6pass / 재발방지:ID를hash로축소하지않고실제API확인 / 승격상태:미승격.
- status:verified / tags:[URP,Toon] / 증상:MetalRemapFoveatedRenderingLinearToNonUniform/_Surface shadererror2 / 원인:Toon0.13/URP17.6비호환 / 해결:공식CHANGELOG의두fix포함최소0.15.1 / 검증:첫Nativeerror2→후속Native/Web각0 / 재발방지:BuildSucceeded와totalErrors를별도로검사 / 승격상태:미승격.
- status:verified / tags:[Browser,Visibility] / 증상:front ACK직후UI일시정지문구잔존 / 원인:브라우저가시성변화와제품UI반영사이의프레임지연 / 해결:실제document.hidden및스크린샷문구소멸을조건대기 / 검증:첫GPU복귀미충족→WebGL2및ReleaseDiskSizeGPU문구290→0확인 / 재발방지:입력ACK를최종상태증거로쓰지않음 / 승격상태:미승격.

## 최종 결과 (2026-11-14)
A:6000.6.9f1/C#0error,전체EditMode372pass/PlayMode6pass/skip0. B:Native Development0error,실제3인UI→Level01이동·비포커스Host원격입력반영. C:WebGPU우선/GLES3fallback·GLES3x만선별strip,DiskSizeLTO채택/Brotli·기존GPUBatched유지,DeviceFilter/STP/Drawer신규미적용. MaximumSizeReduction은설치API미지원.
D:DiskSize→LTO wasmraw57.67→45.91MB,전체Brotli42.29→41.39MB. idle3인FPS GPU119.992/GL119.997/CPU119.993로120Hz상한동률. navigation→engine초기화LTO GPU0.948s/GL1.055s,로비관측상한2.915s/2.988s. localhost단일샘플이며6.3단독인과·인터넷성능개선주장없음. 동일DiskSizeGzip53.67MB/1.019s 대Brotli42.29MB/1.462s.
E:최종LTO에서각각WebGPU/OpenGLES3실행로그,3/3/Ready/Stage/Level01/원격이동·점프,진짜탭숨김·일시정지·복귀·재개화면확인. 각검증세션error/pageerror/requestfailed0. 비활성후처리resource메시지는log/warning으로보존.
F:Downloads/Semari_영상_20261114_unity66/README.txt,측정CSV/JSON,패키지CSV,Movie7개전체decodePASS. 숨김영상2개는1초단위실제프레임에서정상→문구→소멸수열검증. 자체Player/Editor/Chrome/서버/Orca probe탭종료,RabbitPID64666/88177및6.3.26버전·경로유지.
자동변경:png.meta150개+기타자산6개+ProjectSettings자동/혼합7개,되돌리지않음. 의도ProjectSettings.assetWeb API블록과자동변환혼합에주의. 기존DS2/recovered문서보존. 전체정확목록은출력폴더의의도_변경_파일.txt/자동_변경_파일.txt/git_status.txt.
not_run:미지원MaximumSizeReduction±LTO,STP/Drawer토글비교,타기기/타브라우저/Android/Windows/인터넷,6.3정밀로딩/FPS,GPU시간/전력,음성/Fusion샘플/전체퍼즐,외부CI. CodeOptimization은로컬EditorUserBuildSettings이므로Git외머신에자동전파되지않으며README API레시피로재현한다.
하네스:CLI/Pipeline·공식batch/API직렬화만,정확물리root,수동YAML/MCP/서브워커/커밋/푸시없음. 원문A~F지원범위와실제diff·검증을구분해완료했으며보호대상조작없음.

## LTO 고정 (승인 Task, dev aa40bc87)

목표: 어느 PC의 GUI/CLI/BuildPipeline 경로에서도 Release WebGL에 지난 측정의 정확한 DiskSizeLTO 적용, Development는BuildTimes 유지,다른플랫폼설정불변. 커밋/푸시·Rabbit 조작금지,기존DS2/recovered보존.

선택: (c)의 공통 빌드 준비 콜백을 Assets/_Game/Editor/WebGlBuildOptimization.cs에 Git추적한다. BuildPlayerProcessor.PrepareForBuild는 GUI/메뉴/명령행Player빌드모두에자동호출되는정식진입점이므로특정외부빌더선택이나로컬Library값에의존하지않는다. WebGL Release→DiskSizeLTO,Development→BuildTimes,Standalone/Android등→즉시return. WebGL 모듈이없는Standalone Editor도컴파일할수있도록WebGL전용설정타입은WebGL빌드콜백에서만정식assembly-qualified이름으로해결한다.

대안: (a)BuildProfile은지정한profile을선택해야적용되므로기존GUI/임의BuildPipeline호출전체를고정하지못하고추가씬/Playeroverride복제를유발한다. (b)UserBuildSettings.codeOptimization은Library/로컬Editor설정이며Git추적PlayerSettings의값이아니므로전파되지않는다. 기존AgentScripts는일반Unity GUI빌드에서자동실행되지않으므로특정빌더에만setter를넣지않는다.

공식근거: [Unity6.6 build callbacks](https://docs.unity.com/en-us/engine/6000.6/manual/building-and-publishing/build-customize-build-pipeline/build-callbacks),[DiskSizeLTO API](https://docs.unity.com/en-us/engine/6000.6/manual/platform-specific/webgl/building-distribution/web-optimization-mobile).

검증계획: 실제callback에Release/Development/다른target옵션을전달하는scratchassert로정책과옵션불변확인;로컬최적화값BuildTimes로고의변경후현재씬목록/기존임시PluginImporter복원패턴을유지하여Release WebGL1회빌드;Bee실제optimizeForSize/useLinkTimeOptimization과해제wasm약45.9MB확인. 출력/tmp/semari-lto-fixed/,자동변경은목록만보고. 이번요청밖전체EditMode/PlayMode/3인재실행은not_run.

LTO 고정 실행 기록: 신규 callback 존재 전 scratch fixture는 missing callback으로RED,구현후컴파일0오류 및실제PrepareForBuild 호출4사례(Web Release/Development/Standalone/Android)PASS. Development 옵션의Development|AllowDebugging 비트불변을확인했다. Library/EditorUserBuildSettings.asset은.gitignore9행으로제외되어있으며PlayerSettings.asset에CodeOptimization값은없다. 별도BuildProfile은추가하지않고Git관리경로의Editor콜백1개만추가했다.
검증빌더는LTO를설정하지않고BuildTimes로고의변경한후BuildPipeline.BuildPlayer를호출한다. 실제Bee입력 Player69d298c9:Development=false,ConfigurationName=ReleaseSize,optimizeForSize=true,useLinkTimeOptimization=true 확인;최종wasm와BuildReport는빌드완료후추가.

LTO 고정 최종결과: 로컬BuildTimes→자동콜백DiskSizeLTO 상태에서Release WebGL1회빌드Succeeded/0error/186warning/9분32.546초. 실제입력ReleaseSize/size=true/LTO=true,해제wasm45,905,177B(이전LTO대비0B차이),Brotli9,700,800B. Release이후로컬LTO가남은상태에서도Development실제콜백호출→BuildTimes,Development|AllowDebugging 및Editor개발flag불변을추가assert했다(정책검증총5사례). 최종로컬값은LTO로복원했다. 임시Windows PluginImporter2개는serialized/dirty/meta SHA·크기·mtime 정확복원했다.
변경파일: Assets/_Game/Editor/WebGlBuildOptimization.cs 및Unity생성meta,본계획문서3개. 새BuildProfile/PlayerSettings변경없음. 자동변경png.meta150개는보존하고/tmp/semari-lto-fixed/automatic-files.json에정확목록기록했다. 증거/실행용scratch/wasm결과는/tmp/semari-lto-fixed/.
not_run: 실제다른PC·GUI클릭·Development Player빌드·전체EditMode/PlayMode·3인회귀·외부CI. 정식공통콜백의호출범위는공식문서와현재BuildPipeline실행으로판정하며미실행경로를실행PASS로표시하지않음. 하네스직접재독,exactroot/6.6identity,CLI/Pipeline/API직렬화,커밋/푸시/MCP/수동YAML/서브워커/Rabbit조작없음.
