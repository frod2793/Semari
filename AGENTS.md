# Project agent instructions

- Use the installed `unity` CLI as the standard interface for this Unity project. Read `.agents/skills/unity-cli/SKILL.md` and `.agents/skills/unity-pipeline/SKILL.md` before Editor work.
- Check `unity status --json`, target this project explicitly when multiple Editors are available, and enable `unity command set_autotick --enable true` before unattended work.
- Edit C# on disk; use `unity recompile` and the connected Editor's test commands to verify changes. Use CLI commands or file-backed `run_script` builders for scene, prefab, Animator and animation asset edits.
- Prefer CLI over the legacy `unityMCP` connector. Preserve existing user changes and unsaved scenes. Do not close the Editor without saving or overwrite unrelated assets.
- Keep reusable Editor automation in `AgentScripts/`, outside `Assets/`, and run it with `unity command run_script`. Use `eval` only for short inspections.
