# 🔄 EmojiProjectile 리팩토링 계획

## 개요
`EmojiProjectile.cs` (697줄)는 프로젝트 내 가장 비대한 단일 클래스로, 물리 충돌, 표면 부착, 데칼 프로젝션, 시각 동기화, 네트워크 상태 관리 등 다수의 책임을 단일 클래스에서 수행합니다.

**현재 파일**: `Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs`

---

## 📋 현재 구조 분석

### 책임 분류 (SRP 위반)
| # | 책임 | 해당 메서드 | 예상 줄 수 |
|---|------|-----------|----------|
| 1 | 물리 초기화 및 투척 | `Initialize()`, `Spawned()`, `FixedUpdateNetwork()` | ~90줄 |
| 2 | 충돌 감지 및 표면 정렬 | `OnCollisionEnter()`, `AdjustAlignmentToSurface()`, `GetAccurateSurfaceNormal()`, `HandleParenting()`, `IsValidCollision()` | ~100줄 |
| 3 | 데칼 생성 및 관리 | `InitializeDecalGraphic()`, `ExecuteDecalRebuildWithSafety()`, 굽힘 보정 로직 | ~150줄 |
| 4 | 시각 상태 동기화 | `UpdateVisuals()`, `SetStuckState()`, `Render()` | ~100줄 |
| 5 | 네트워크 상태 | 18개 `[Networked]` 프로퍼티, `CheckExceedsLimit()` | ~80줄 |
| 6 | 의존성 관리 | `EnsureDependencies()`, `[Inject]` | ~10줄 |

### 식별된 이슈
- `foreach` 사용 (`CheckExceedsLimit` — 매 충돌 시 `GetAllBehaviours` O(N) 탐색)
- `EnsureDependencies()` FindObject 폴백
- `GetComponentsInChildren<Collider>` 매 데칼 빌드 시 호출 (GC 유발)
- 데칼 로직과 물리 로직의 강결합

---

## 🛠️ 제안 리팩토링 방향

### 구조 분리 (Strategy/Composition)

```
EmojiProjectile (핵심 네트워크 객체 — ~150줄)
├── IProjectilePhysics (투척 물리 전략)
│   └── EmojiProjectilePhysics.cs (중력, 충돌 감지)
├── IDecalProjector (데칼 프로젝션 전략)
│   └── EmojiDecalProjector.cs (데칼 생성, 굽힘 보정, 스프라이트 설정)
└── ProjectileVisualSync.cs (비행/부착 상태 시각 전환)
```

### 성능 개선 포인트
- `CheckExceedsLimit()`: 전역 정적 카운터(`Dictionary<PlayerRef, int>`)로 O(1) 변환
- `GetComponentsInChildren<Collider>`: `Spawned()`에서 1회 캐싱
- `UpdateVisuals()`: 프레임 기반 스로틀링 → 상태 변경 기반 이벤트 호출로 전환

---

## 📅 일정

- **우선순위**: 낮음 (현재 아키텍처 개선 Phase 1~3 완료 후 별도 진행)
- **예상 소요**: 4~6시간
- **전제 조건**: Phase 1-A (네트워크 객체 DI 인프라) 완료 필수

---

## 📅 업데이트 이력
- **[2026-04-20]**: 리팩토링 계획서 작성 (작성자: 윤승종)
