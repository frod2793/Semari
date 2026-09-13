# 스테이지 BGM 기획 일치 구현 계획

> **구현 담당:** 구현 서브 에이전트만 제품 파일을 수정한다. 메인 에이전트는 계획·검수만 수행한다.

## 목표와 판정 기준

기획서 `인게임 SFX`의 **"스테이지마다 개별적인 BGM 적용"**을 현재 한 라운드 `GameScene`에 적용한다.

- 현재 결함: `GameAudioCatalog.asset`의 `m_stageBgm`이 `null`이며 재생 API·씬 수명 호출이 없다.
- 완료 기준: GameScene 진입 시 메인 테마를 정지하고 스테이지 BGM을 한 번 재생한다. Title/OutGame에서는 메인 테마를 재생한다. 동일 clip 요청은 재시작하지 않고, clip 미배정은 예외 없는 no-op이다.
- 별도 완료 조건: 실제 Stage BGM AudioClip이 프로젝트에 배정되어야 기획 충족으로 판정한다. 현재 원본은 로컬 팀 자료와 프로젝트에 없다.

## 변경 범위

| 경로 | 작업 |
| --- | --- |
| `Assets/_Game/Scripts/00_Systems/Audio/IGameAudioService.cs` | `PlayStageBgm()` 계약 추가 |
| `Assets/_Game/Scripts/00_Systems/Audio/GameAudioService.cs` | 기존 BGM AudioSource·볼륨 정책을 재사용한 null-safe StageBgm 재생 |
| `Assets/_Game/Scripts/00_Systems/Audio/MainThemeLifetimeHandler.cs` | GameScene에서 `StopMainTheme()` 후 `PlayStageBgm()` 호출 |
| `Assets/_Game/Tests/EditMode/Audio/GameAudioServiceTests.cs` | null no-op 및 중복 재생 계약 |
| `Assets/_Game/Tests/EditMode/Audio/MainThemeLifetimeTests.cs` | 씬별 BGM 호출 계약 |
| `Assets/_Game/Tests/EditMode/Audio/GameplayAudioTriggerTests.cs` | Mock 인터페이스 계약 갱신 |

`GameAudioCatalog.asset`, scene, prefab, 외부 오디오 파일은 Stage BGM 원본이 확정되기 전 변경하지 않는다.

## 구현 순서

1. **실패 계약 작성** — `StageBgm`이 있는 카탈로그에서 재생되고, null이면 안전하게 반환되는 테스트를 추가한다.
2. **최소 재생 경로 구현** — 기존 `m_bgmSource`, `EffectiveBgmVolume`, `PlayMainTheme()`의 중복 방지 규칙만 재사용해 `PlayStageBgm()`을 구현한다.
3. **씬 수명 연결** — `MainThemeLifetimeHandler.EvaluateSceneAudio()`의 GameScene 분기에만 Stage 호출을 추가하고, 기존 비게임 씬 메인 테마 경로를 보존한다.
4. **컴파일·회귀 확인** — 수정 경로 `git diff --check`, `dotnet build GW_Devpirot.sln --no-restore --nologo`, 가능하면 Unity EditMode Audio 테스트를 실행한다. 열린 Editor 충돌 시 Unity 검증은 `not_run`으로 남긴다.

## 검수와 남은 입력

- 구현자는 `.agents/AGENTS.md`를 직접 재독하고 관련 없는 dirty 변경, 커밋·푸시, 신규 오디오 시스템 생성을 금지한다.
- Unity 실행 검증은 대상 Editor를 저장·종료한 뒤에만 수행한다.
- Stage BGM 파일이 제공되면 승인된 AudioClip만 `Assets/_Game/Audio/BGM/`에 import하고 `GameAudioCatalog.asset`의 `m_stageBgm`에 연결한 뒤 동일 테스트를 재실행한다.
