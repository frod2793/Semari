# GameLifetimeScope 아키텍처 개선 히스토리 보고서

본 문서는 인게임 핵심 의존성을 주입하는 `GameLifetimeScope`의 구조를 정밀하게 진단하고, SOLID 설계 표준과 VContainer의 공식 생명주기 제어 원칙을 반영하여 수명 주기 책임을 엔트리포인트로 이관한 아키텍처 개편 내용을 상세히 다룹니다.

---

## 1. 개편 배경 및 문제점 진단

기존 인게임 씬의 의존성을 주입하던 `GameLifetimeScope`는 다음과 같은 설계적 한계와 성능 위험 요소를 안고 있었습니다.

### A. SOLID 원칙의 결합도 이슈
- **의존성 해소와 런타임 수명 주기의 혼재**: LifetimeScope는 기본적으로 객체의 결합 메타데이터를 등록(Configure)하는 팩토리 성격을 띠어야 합니다. 그러나 기존 구현에서는 빌드 콜백(`RegisterBuildCallback`) 내에서 직접 `resolver.Resolve<InGameUIView>()` 와 같은 뷰 인스턴스 해소 및 수동 주입(`resolver.Inject`) 처리를 동기적으로 강제 수행했습니다.
- 이는 DI 컨테이너 빌더가 런타임 제어 라이프사이클에 직접적으로 결합되도록 유도하여 SRP(단일 책임 원칙) 및 DIP(의존성 역전 원칙)를 훼손합니다.

### B. FindObjectsByType 남용으로 인한 씬 로딩 오버헤드
- **씬 전체 검색(O(N)) 부하**: 씬 로딩 직후 빌드 콜백 내에서 씬 상에 배치된 `NetworkCharacterBridge`와 `InteractableProp` 객체들을 찾기 위해 `FindObjectsByType`을 2회 수행했습니다.
- 씬의 오브젝트가 많아질수록 메인 스레드 프리징(Stuttering) 현상 및 가비지 컬렉션(GC) 할당으로 이어지는 치명적인 성능 저하 요인이 되었습니다.

---

## 2. 해결 방안 및 아키텍처 재설계

### A. VContainer EntryPoint 패턴 도입 (`IStartable`)
- 컨테이너가 빌드된 직후의 생명주기를 주도적으로 통제하는 전용의 순수 C# 통제 클래스인 `GameSceneLifecycleHandler`를 설계했습니다.
- 이를 통해 `GameLifetimeScope`는 의존성 바인딩 등록만 수행하며, 실제 씬 기동 이후의 의존성 전파와 동적 주입의 실행 권한은 엔트리포인트에 완벽히 양도됩니다.

### B. 수명 주기 흐름의 단방향 통일
- `GameSceneLifecycleHandler`가 생성될 때 필요한 뷰어들을 생성자 주입으로 인계받아, 유니티 엔진 수명 주기가 준비된 씬 시작(`Start()`) 타이밍에 의존성을 안전하게 분배합니다.

```
[GameLifetimeScope] (의존성 바인딩 등록)
       ↓
[VContainer Container Build] (빌드 완료)
       ↓
[GameSceneLifecycleHandler.Start()] (진입점 기동)
   ├─ resolver.Inject(InGameUIView)
   ├─ resolver.Inject(SettingsView)
   └─ 씬 사전 배치 객체 동적 탐색 주입 (Player, Props)
```

---

## 3. 세부 변경 사항 비교

### 이전 아키텍처 (Before)
- `GameLifetimeScope` 빌드 콜백 내부에서 무거운 룩업을 동기 실행
- `resolver.Resolve`를 통한 강제 결합 및 컴포넌트 라이프사이클 흐트러짐

### 개선된 아키텍처 (After)
- `GameLifetimeScope` 내부의 무거운 검색 로직이 삭제되어 빌드 콜백이 극도로 경량화됨.
- `GameSceneLifecycleHandler`가 씬 시작 시점에 뷰어 주입을 조율하여 DI 흐름 추적이 쉬워짐.
- `IStartable`을 통하므로 향후 비동기 로딩 씬 제어와 연동이 유연해짐.

---

## 4. 플레이어 프리팹 컴포넌트 구조 진단 및 머리 조절 토글

### A. 플레이어 프리팹(`Player.prefab`) 구성 진단
- **구조적 배치**: 루트 객체에 핵심 물리 제어(`CharacterController`), 이동 및 킥 로직(`SimpleNetworkPlayerController`), 네트워크 동기화(`NetworkObject`, `NetworkTransform`), 입력 중개(`PlayerInputHandler`), 그리고 비주얼 중개(`NetworkCharacterBridge`)가 일괄 부착되어 있습니다.
- **하위 모델 구조**: 자식 오브젝트로 `Chibi_Monkey_01` 그래픽 모델 인스턴스가 연결되어 있으며, 애니메이션 뼈대 하위의 `Head` 트랜스폼 참조가 `NetworkCharacterBridge`에 직렬화 할당된 구조입니다.
- **의존성 흐름**: 비주얼 브릿지 컴포넌트가 로컬 플레이어 상태일 때 시각 효과(렌더러 및 `localScale`)를 전담하므로, 비주얼 조작 토글을 브릿지 클래스 내부 속성으로 포함하여 응집도를 유지합니다.

### B. 머리 사이즈 조절 온오프 토글 (`m_shrinkHeadLocal`)
- **속성 노출**: `NetworkCharacterBridge` 인스펙터에 `m_shrinkHeadLocal` 토글(기본값: true)을 노출하였습니다.
- **제어 로직**: 로컬 플레이어가 1인칭 카메라 시점을 확보할 때 `m_shrinkHeadLocal`이 활성화되어 있을 경우에만 본 크기 축소(`localScale = Vector3.zero`)를 동반하고, 비활성화 시에는 렌더러의 그림자 처리(`ShadowsOnly`)만 변경되도록 제어 구조를 정교화했습니다.

---
**[히스토리 작성일자: 2026-06-20]**  
**[작성자: 윤승종]**
