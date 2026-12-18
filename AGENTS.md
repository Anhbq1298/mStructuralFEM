# Native development
Use mStructural.sln for the independent native line. Keep the legacy preview, web distribution and restricted samples isolated.
Read only the applicable .agents/skills/<area>/SKILL.md and linked references. Inspect existing tests and conventions before editing.
Build Release, run dotnet test mStructural.sln -c Release, verify analytical errors and capture UI changes. Update tasks.json and relevant ADRs. Commit only scoped files.
Reject unsupported inputs explicitly. No dense global systems, silent regularization, proprietary fixtures or unverified production claims.
