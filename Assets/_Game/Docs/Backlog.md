# 🚀 차기 개발 작업 백로그 (Development Backlog)

본 문서는 플레이어 시스템 고도화 및 UI 시스템 구축을 위한 향후 작업 예정 목록을 관리합니다.

---

## 📦 1. 상호작용 시스템 (Interaction System)
- **[ ] 물건 집기 기능 (Object Pickup)**
    - **상세**: 기존 `PlayerEmojiController`의 이모지 카드 집기/던지기 로직을 범용화하여 일반 사물(Prop)에도 적용.
    - **핵심**: `IPickable` 인터페이스 정의 및 네트워크 동기화 보완.
- **[ ] 발차기를 이용한 사물 조작 (Kick & Physics)**
    - **상세**: 현재 구현된 발차기(Kick) 공격 판정을 사물에 적용하여 '밀어내기' 또는 '파괴' 기능 구현.
    - **핵심**: `Rigidbody` 충격량 적용 및 파괴 가능한 오브젝트(`IDestructible`) 처리.

---

## 🛠️ 2. UI & 설정 시스템 (UI & Settings)
- **[ ] 일시 정지 메뉴 (Pause Menu)**
    - **상세**: 인게임 ESC 키 입력 시 활성화되는 메뉴 레이아웃 구축.
    - **핵심**: 게임 일시 정지(Local only for Network) 및 메인 메뉴/방 나가기 기능.
- **[ ] 환경 설정 팝업 (Settings Popup)**
    - **상세**: 오디오, 그래픽 및 기타 옵션 조절 팝업.
- **[ ] 조작 키 및 감도 설정 (Input & Sensitivity Settings)**
    - **상세**: 마우스 감도(Sensitivity) 조절 및 사용자 정의 키 바인딩(Rebinding) 시스템 구축.
    - **핵심**: `InputSystem`의 `Rebinding` API 활용 및 로컬 데이터 저장(`PlayerPrefs` or JSON).

---

## 🔧 3. 아키텍처 리팩토링 (Architecture Refactoring)
- **[ ] EmojiProjectile 클래스 분리 리팩토링**
    - **상세**: 697줄의 거대 클래스를 SRP 원칙에 따라 물리/데칼/시각 동기화 모듈로 분리.
    - **참고**: [Refactoring_EmojiProjectile.md](Refactoring_EmojiProjectile.md) 상세 계획서 참조.
    - **전제 조건**: 네트워크 객체 DI 인프라(Phase 1-A) 완료 후 진행.

---

## 📅 업데이트 이력 (Update History)
- **[2026-04-20]**: 아키텍처 리팩토링 섹션 추가 — EmojiProjectile 분리 계획 기록 (작성자: 윤승종)
- **[2026-03-29]**: 백로그 생성 및 로드맵 구체화 (작성자: 윤승종)

---
*Created by: 윤승종*
