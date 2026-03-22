# GW_Devpirot Project Architecture & Folder Structure

이 문서는 프로젝트의 디렉토리 구조와 각 폴더의 상세 역할을 설명합니다. 
SOLID 원칙과 MVVM 패턴을 기반으로 한 구조로 설계되었습니다.

---

## 📂 핵심 폴더 구조 (Assets/_Game)

```text
Assets/
└── _Game/                     # 메인 프로젝트 루트
    ├── _DesignSource/         # 기획 및 원천 디자인 리소스 
    │   ├── Mesh/              # 3D 모델 원본 파일 (FBX 등)
    │   ├── Texture/           # 이미지 원본 파일 (TGA, PSD 등)
    │   ├── Material/          # 작업용 베이스 머티리얼
    │   ├── Lighting/          # 라이팅 세팅 및 구우기 데이터
    │   └── Scenes/            # 디자인 검토용 샘플 씬
    ├── Art/                   # 인게임용 최적화 리소스
    │   ├── Animations/        # 캐릭터 및 환경 애니메이션
    │   └── Fonts/             # 사용된 글꼴 (TMP)
    ├── Scripts/               # 게임 로직 (구조화된 C#)
    │   ├── 00_Systems/        # 코어 시스템 (모듈 관리)
    │   ├── 01_Managers/       # 도메인별 매니저 (DI 주입 대상)
    │   ├── 02_Network/        # Fusion 기반 동기화 로직
    │   ├── 03_Player/         # 플레이어 행동 및 물리 제어
    │   ├── 04_Items/          # 데이터 위주의 DTO 클래스
    │   ├── 05_Interfaces/     # 추상화 및 결합도 감소를 위한 규격
    │   └── 06_UI/             # UI View & ViewModel (MVVM)
    ├── Prefabs/               # 재사용 가능한 프리팹 (EmojiCards 등)
    ├── Scenes/                # 빌드용 인게임 씬 (Lobby, Battle)
    └── Settings/              # URP Asset 및 프로젝트 전역 설정
```

---

## 🛠️ 서드파티 및 시스템 폴더 (Assets/)

| 폴더 명 | 역할 및 설명 |
| :--- | :--- |
| **Plugins** | DOTween 등 런타임 최적화 플러그인 |
| **Resources** | `Resources.Load` 용 리소스 (사용 지향 권장) |
| **ThirdParty** | 외부 라이브러리 (Fusion, TextMesh Pro, UniTask 등) |

---

## 📝 상세 설명

### 1. _DesignSource (핵심 수정 사항)
기존에 오타(`_DisginSource`)가 있었던 폴더를 수정한 곳입니다. 
- **Mesh**: 캐릭터와 배경의 기하학적 데이터 원본을 보관합니다.
- **Texture**: 원본 텍스처와 알베도/노멀 맵 등이 포함됩니다.
- **Lighting**: 씬의 정적 라이트맵과 환경 설정을 관리합니다.

### 2. Scripts (아키텍처 레이어)
- 번호(`00~06`)를 통해 의존성 흐름과 레이어를 명시적으로 구분합니다.
- **04_Items**: DTO 패턴을 사용하여 씬 간 데이터 이동을 안전하게 처리합니다.
- **06_UI**: View와 ViewModel을 분리하여 유지보수성을 극대화합니다.

---
*Created by: Senior Client Developer Agent (Antigravity)*
