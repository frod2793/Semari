# GW_Devpirot Project

## 📖 프로젝트 개요 (Overview)
이 프로젝트는 **Unity**와 **Photon Fusion**을 기반으로 한 멀티플레이어 게임 프로젝트입니다.
**'Clean Code'** 철학을 바탕으로 유지보수성, 확장성, 성능 최적화를 최우선으로 고려합니다.

## 🛠 기술 스택 (Tech Stack)
*   **Engine**: Unity 6.3
*   **Networking**: Photon Fusion 2.x
*   **Async**: Cysharp.Threading.Tasks (UniTask)
*   **Animation**: DG.Tweening (DOTween)
*   **Input**: Unity Input System (New)

---

## 📂 폴더 구조 (Folder Structure)

프로젝트의 에셋은 **서드 파티 라이브러리**와 **게임 고유 에셋**을 명확히 분리하여 관리하며, SOLID 원칙과 MVVM 패턴을 기반으로 인덱싱된 구조를 따릅니다.

### 📦 핵심 폴더 구조 (Assets/_Game)
```text
Assets/
└── _Game/                     # 🏠 메인 프로젝트 루트 (팀 작업 공간)
    ├── _DesignSource/         # 🎨 기획 및 원천 디자인 리소스 (Mesh, Texture 등)
    ├── Art/                   # ✨ 인게임용 가공 리소스 (Animations, Fonts)
    ├── Scripts/               # 📜 게임 로직 (구조화된 C#)
    │   ├── 00_Systems/        # 코어 시스템 (모듈 관리)
    │   ├── 01_Managers/       # 도메인별 매니저 (DI 주입 대상)
    │   ├── 02_Network/        # Fusion 기반 동기화 로직
    │   ├── 03_Player/         # 플레이어 행동 및 물리 제어
    │   ├── 04_Items/          # 데이터 위주의 DTO 클래스
    │   ├── 05_Interfaces/     # 추상화 및 결합도 감소를 위한 규격
    │   └── 06_UI/             # UI View & ViewModel (MVVM)
    ├── Prefabs/               # 🧱 게임 프리팹 (EmojiCards, 캐릭터 등)
    ├── Scenes/                # 🎬 빌드용 인게임 씬 (Lobby, Battle)
    └── Settings/              # ⚙ URP Asset 및 프로젝트 전역 설정
```

### 🛠️ 외부 플러그인 (Assets/ThirdParty)
| 폴더 명 | 역할 및 설명 |
| :--- | :--- |
| **Plugins** | DOTween 등 런타임 최적화 플러그인 |
| **ThirdParty** | 외부 라이브러리 (Fusion, TextMesh Pro, UniTask 등) |

---

## 📜 협업 및 스크립트 작성 규칙 (Collaboration & Scripting Rules)

모든 팀원은 아래 규칙을 준수하여 코드의 일관성을 유지하고 협업 효율을 높여야 합니다.

### 1. 코딩 컨벤션 (Coding Conventions)

#### 네이밍 규칙 (Naming)
*   **클래스/메서드/프로퍼티**: `PascalCase`
    *   `public class PlayerController`
    *   `public void Attack()`
    *   `public int Health { get; private set; }`
*   **Private/Internal 필드**: `m_` 접두사 + `camelCase`
    *   `[SerializeField] private float m_moveSpeed;`
    *   `private NetworkRunner m_runner;`
*   **인터페이스**: `I` 접두사
    *   `public interface IDamageable`
*   **Bool 변수**: `is`, `has`, `can` 등으로 시작 권장
    *   `private bool m_isGrounded;`

#### 아키텍처 및 패턴 (Architecture & Patterns)
*   **SOLID 원칙 준수**: 특히 단일 책임 원칙(SRP)을 지켜 클래스가 비대해지는 것을 방지합니다.
*   **비동기 처리**: Unity Coroutine 대신 **`UniTask`**를 적극 활용합니다. (`async void` 사용 금지 -> `async UniTaskVoid`)
*   **트위닝**: 움직임 제어 시 **`DOTween`**을 사용합니다.
*   **최적화**: `Update` 루프 내 메모리 할당(new), Boxing, LINQ 사용을 엄격히 지양합니다 (Zero Allocation).

---

### 2. 주석 및 문서화 규칙 (Comments & Documentation)

모든 스크립트 작성 시 **작성자**와 **기능**을 명시해야 합니다.

#### 파일/클래스 헤더 (File Header)
스크립트 최상단 클래스 정의 위에 다음 형식의 XML 주석을 반드시 작성합니다.

```csharp
/// <summary>
/// [기능]: 이 클래스가 수행하는 주요 역할에 대해 간략히 기술합니다.
/// [작성자]: (팀원 이름 또는 닉네임)
/// </summary>
public class MyScript : MonoBehaviour
{
    ...
}
```

**예시:**
```csharp
/// <summary>
/// [기능]: 대기실 UI를 관리하며 플레이어 입장/퇴장을 처리합니다.
/// [작성자]: DevPirot Team
/// </summary>
public class WaitingRoomUI : MonoBehaviour
{
    ...
}
```

#### 리전 관리 (Region Management)
코드의 가독성을 위해 `#region`을 사용하여 논리적인 블록을 구분합니다. **모든 리전 이름은 한글로 작성합니다.**

*   **권장 리전 목록**:
    *   `#region UI 참조 (Inspector)`
    *   `#region 내부 필드 (Private Fields)`
    *   `#region 유니티 생명주기 (Unity Lifecycle)`
    *   `#region 초기화 (Initialization)`
    *   `#region 네트워크 콜백 (Network Callbacks)`
    *   `#region 공개 메서드 (Public Methods)`
    *   `#region 이벤트 핸들러 (Event Handlers)`

#### 디버그 로그
*   로그 메시지는 **한글**로 작성하며, 어떤 클래스에서 호출되었는지 명확히 알 수 있도록 합니다.
    *   `Debug.Log($"[ClassName] 플레이어가 접속했습니다: {player}");`

---

## ⚡ Git 커밋 및 워크플로우
*   **Feature Branch**: 기능 개발 시 `feature/기능명` 브랜치를 생성하여 작업합니다.
*   **Commit Message**: `[태그] 내용` 형식을 따릅니다.
    *   `[Feat] 로비 UI 구현`
    *   `[Fix] 네트워크 연결 오류 수정`
    *   `[Refactor] 플레이어 이동 로직 최적화`
    *   `[Docs] README 업데이트`
