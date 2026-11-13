# Semari WebGL compiler investigation / recording v2

기준 dev 9c2590df, Unity6000.3.26f1, 정확 root GW_Devpirot. 사용자 추가 승인: WebGL 실패 원인 조사·최소 대응; 코디네이터 후속 범위는 6.3 빌드1회와 원인 판별·문서화이며 6.6 설치/SDK/Rabbit/공유서버 종료는 금지. 제품 카메라 결함 수정은 별도 승인 msg_f1e80fbdd61e.

## 확인한 증거

- 과거 실패: SDK csc `/shared`, Unity.VisualScripting.Core 등에서 `SwitchConstantValueHelper.CompareSwitchCaseLabelConstants` MissingMethodException. 이는 컴파일러 내부 호출 대상의 ABI 불일치이며, 소스 컴파일 진단(CSxxxx)과 다르다.
- 현재 SDK Core/CSharp 모두 assembly4.3.0.0/file4.300.122.52613; 프로젝트 Editor 전용 Roslyn Core/CSharp는4.12.0.0/file4.1200.24.57207. 버전 차이는 실재하지만 참조 목록에 있는 것과 컴파일러 프로세스가 로드한 것은 구분한다.
- Standalone/WebGL의 Unity.VisualScripting.Core Player RSP: 프로젝트 Roslyn 참조 없음, 동일한 Unity 내장 analyzer3개. Editor RSP에는 프로젝트 Roslyn이 참조로 있으나 analyzer로 지정되지 않았다. RoslynAnalyzer 라벨은 Pipeline IlInterpreterAnalyzer1개뿐이고 Assets/Plugins/Roslyn4개에는 없다.
- 이번 우리 Editor19864의 자식 VBCSCompiler19865: lsof에 SDK Core/CSharp/VisualBasic4.3 경로만 확인. Unity 내장 generator 및 Pipeline analyzer의 임시 복사본은 로드됐으나 프로젝트 Roslyn4.12 경로는 없다. Rabbit Editor64666/88177는 read-only 상태 확인만 했다.
- SDK csc의 분기 switch 소형 코드: 기본 `/shared`와 직접 CLI의 `/shared:semari-v2-unique` 둘 다 exit0. PlayerSettings 추가 인수 RSP에 `/shared:...`를 넣으면 CS2007이었던 앞 작업과 별개 경로다; 이 소형 코드 통과를 전체 빌드 성공으로 확대하지 않는다.
- /tmp에 SDK 복제본을 만들고 Core·Immutable·Metadata만 프로젝트 버전으로 혼합한 통제 실험은 Immutable8.0 FileLoadException으로 실패했다. 원 SDK/프로젝트 DLL은 변경하지 않았으며 과거와 같은 MissingMethodException 재현 증거로 사용하지 않는다.

## 판정과 대응

고정된 프로젝트 소스·Player Roslyn 참조 또는 항상 적용되는 analyzer 문제가 현재도 같은 오류를 내는지는 이번 실제 빌드로 판정한다. 이번에는 새 Editor/컴파일 서버를 사용했고 WebGL C# 단계를 통과하여 IL2CPP 네이티브 코드 컴파일에 도달했다. 따라서 현재 동일 프로젝트에서 WebGL만 항상 실패하는 결정적 소스 오류라는 가설은 지지되지 않는다.

과거 프로세스의 로드 DLL 목록이 없으므로 어느 프로젝트/패키지가 어떤 DLL을 유입시켰는지 확정할 수 없다. 과거 실패의 직접 원인은 Roslyn 내부 ABI 불일치이고, 이전 공유 서버 상태/캐시 문제는 새 서버에서 소실된 현상과 부합하는 추론이다. Rabbit가 오염시켰다거나 프로젝트 Roslyn4.12가 서버에 로드됐다고 단정하지 않는다.

대응은 SDK 원본이나 공유 서버를 변경하지 않는 우리 Editor/서버의 새 세션이다. 현재 성공 경로에 불필요한 영구 PlayerSettings 인수나 DLL 변경은 넣지 않는다. 공유 이름을 PlayerSettings RSP에 고정하는 방식은 CS2007 때문에 채택하지 않는다. 원인이 다시 발생하면 실패 직후 VBCS PID·로드 모듈·RSP·SDK hashes를 함께 보존하고, 전용 TMPDIR 환경의 새 배치 세션을 비교하는 것이 다음 분리 실험이다. 6.6 업그레이드 뒤 재검증 예정 범위를 6.3 반복 우회로 대신하지 않는다.

## 카메라 조사 정정

녹화 중 다른 시각에 수집한 Motor 좌표와 Body 좌표를 비교해 부모/자식 추적 결함으로 잘못 판단했다. 회귀 fixture가 수정 전부터 PASS여서 가정을 재검토했고, 실제 Level01이 참조하는 Dog/Cat/Hamster 프리팹3개 모두 `motor.transform == motor.Entity.Body.transform`을 Unity API로 확인했다. 따라서 제안한 Body.transform 치환은 같은 객체를 다시 주는 무효 변경이다.

우리 helper 추출과 테스트 추가는 원래 SHA256/현재 자체 패치 exact match를 확인한 뒤 제거했다. 제품 코드 diff는 남기지 않는다. 벽에서 떨어지도록 실제 입력으로 이동하자 원래 코드에서도 자기 캐릭터와 카메라 이동이 정상 관측되었다(open-cat.png). 가까운 벽에서 카메라 거리가 줄고 자기 몸을 숨기는 기존 동작을 추적 결함으로 판정하지 않는다. 잘못된 초기 가설/수정 전부터 통과한 테스트 결과도 evidence에 보존하며 회귀 RED→GREEN으로 보고하지 않는다.

## 실행 결과

진행도100% — Standalone Development errors0/warnings112/36.425초, WebGL Development 실제 BuildReport errors0/warnings116/926.958초 성공. WebGL 래퍼의 복원 idle 거부는 별도 API 복원으로 serialized/dirty/meta/native instance exact 확인했다. SDK 원본3개 SHA256 불변.

최종 MOV7개를 ~/Downloads/Semari_영상_20261113_v2/ 에 저장했고 모두 ffprobe/ffmpeg -xerror 전체 디코딩0과 핵심 프레임을 확인했다. 01=160초1920x1080, 02~04=각약22초1920x1080, 05=60초1920x1080(실제 비포커스 원격Cat 이동 후 새로비3/3), 06=234.53초1920x1080, 07=21.17초1280x720(실제 탭 숨김/호스트일시정지/재개). 05는 누락 검수 뒤 새 방LQBQLV의 한 연속 녹화로 교체했다. 상세 README/파일 SHA/디코드 로그는 결과 폴더 evidence 참조.

최종 브라우저 pageerror0/unsupported shader ERROR0; error1은 TemplateData/fullscreen-button.png 일시 ERR_CONNECTION_RESET이다. 그래픽 ReadPixels/쿠키 RGBA8 fallback 경고는 기록만 했다. 중간 pointer-lock 문서/사용자 제스처 오류는 수정하지 않았다.

의도 diff는 이 문서1개뿐이며 제품 C# 수정 없음. 자동 변경은 PNG.meta150+ProjectSettings 총151파일, baseline DS2/recovered문서3개 보존, Decal_card.mat 변경 없음. 우리 Player/브라우저/서버/Editor/녹화프로세스 종료, Rabbit64666/88177 유지, 커밋/푸시 없음.

not_run: 과거 서버의 모듈덤프·동일 혼입 경로 재현, Unity6.6 업그레이드 후 검증, 전체 테스트 suite/외부CI. 과거 ABI 불일치의 유입 주체는 미확정이며 새 서버에서 실제 전체빌드가 회복됐다는 증거와 분리한다. 하네스 CLI/Pipeline exact-root·자기 창 포커스 예외 승인·원본/dirty 보존·API 복원·미실행 PASS 금지 준수.
