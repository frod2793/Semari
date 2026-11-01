# Project agent instructions

- Use the installed `unity` CLI as the standard interface for this Unity project. Read `.agents/skills/unity-cli/SKILL.md` and `.agents/skills/unity-pipeline/SKILL.md` before Editor work.
- Check `unity status --json`, target this project explicitly when multiple Editors are available, and enable `unity command set_autotick --enable true` before unattended work.
- Edit C# on disk; use `unity recompile` and the connected Editor's test commands to verify changes. Use CLI commands or file-backed `run_script` builders for scene, prefab, Animator and animation asset edits.
- Prefer CLI over the legacy `unityMCP` connector. Preserve existing user changes and unsaved scenes. Do not close the Editor without saving or overwrite unrelated assets.
- Keep reusable Editor automation in `AgentScripts/`, outside `Assets/`, and run it with `unity command run_script`. Use `eval` only for short inspections.

## 하네스 준수 (최우선 — 이탈 금지)

- 모든 세션과 서브 에이전트는 세션 시작 시와 각 Task 착수 전에 이 실행 루트의 `.agents/AGENTS.md`를 직접 읽고 적용한다. 읽지 않은 상태로 계획·구현·검증·커밋을 진행하지 않으며, 준수가 불확실하면 다시 읽는다. 완료 보고에는 하네스 핵심 규칙 준수 여부를 명시한다.
- 현재 하네스 운영의 권위는 새 `.agents/AGENTS.md`와 연결 문서이며, 프로필 상태의 권위는 실제 `.agents/config/project-profile.conf`다. 기존 본문의 `confirmed`·Unity 버전·기술 스택 설명은 실제 conf의 현재 상태를 대신하지 않는다. 이번 초기 감지는 `pending` 후보이며, 사용자 확인 없이 확정하거나 새 프로젝트 아키텍처 승인으로 해석하지 않는다.
- Unity 작업은 `.agents/docs/onboarding/unity-cli.md`와 `.agents/docs/onboarding/unity-worktree-cli.md`를 우선 따른다. 기존 본문의 옛 MCP 안내와 현재 없는 `.agents/skills/unity-cli/SKILL.md`·`.agents/skills/unity-pipeline/SKILL.md` 참조 대신 이 현행 CLI·Pipeline 가이드를 운영 진입점으로 사용한다.
- 기존 게임·아키텍처·명명·커밋 규칙과 제품 사양은 보존하며, 이 절은 최신 범용 하네스의 운영 라우팅만 추가한다. 현재 사용자 승인 범위와 검증 권한을 넓히지 않고, 미실행 검증은 `not_run`으로 기록한다.
- 실패 시 `.agents/docs/troubleshooting/README.md`의 색인을 확인하고 해당 양식으로 기록한다. Claude hook의 설정 등록과 실제 강제 동작 증거를 구분하며, 설치만으로 Codex에서 보호 hook이 실행된다고 주장하지 않는다.
