---
name: 'implement-pr'
description: 'Consolidate all card branches of an Epic into feat/epic-XX and create a Pull Request to main with a Markdown summary of the cards'
agent: 'agent'
argument-hint: 'Epic number (e.g. 01 or EPIC 01)'
---

# Consolidate Epic Branches & Create Pull Request

Consolidate all completed story branches for the requested Epic into an integration branch `feat/epic-XX` and open a Pull Request targeting `main` with a structured Markdown description of all involved cards, strictly following `.github/copilot-instructions.md` and [cards-and-epics.md](../../docs/cards-and-epics.md).

**Requested Epic:** ${input:epicNumber:Enter the Epic number (e.g., 01)}

## Execution Steps

1. **Map Epic Cards:**
   - Read [cards-and-epics.md](../../docs/cards-and-epics.md) and extract the Epic title, objective, and all User Stories (`US-XX.1`, `US-XX.2`, etc.) belonging to `EPIC XX`.
2. **Inspect Branches & Safety Checks:**
   - Fetch remote references (`git fetch --all --prune`) and list local and remote branches (`git branch -a`).
   - Identify all card branches matching `feat/us-XX-*` for the target Epic.
   - Verify the working tree is clean (`git status --porcelain`). If there are uncommitted changes, stop and report them before switching branches.
   - **Strict Git Guardrails:** NEVER commit directly to `main` and NEVER delete any local or remote branch (`git branch -d/-D` and `git push --delete` are strictly forbidden).
3. **Create & Consolidate `feat/epic-XX`:**
   - Verify git branch --show-current equals feat/epic-XX BEFORE executing any git merge command. If git branch --show-current is main, abort immediately.
   - Create `feat/epic-XX` (lowercase, zero-padded two digits, e.g., `feat/epic-01`) from `origin/main` (or `main`): `git checkout -b feat/epic-XX main`.
   - Merge each card branch (`feat/us-XX-*`) sequentially in story order using `git merge --no-ff <branch>` to preserve card history.
   - If a merge conflict occurs, resolve it carefully preserving all card requirements and never deleting code from sibling stories.
4. **Verify Integration Build & Tests:**
   - Run `dotnet test tests/SaveLink.Tests/SaveLink.Tests.csproj` (and `dotnet build SaveLink.sln -c Debug` without running `dotnet workload install` or Android SDK managers).
   - Fix any integration issues or compiler warnings on `feat/epic-XX` before proceeding.
5. **Confirm & Create Pull Request:**
   - Present the list of merged card branches, the test verification result, and the proposed Markdown PR body to the user.
   - Ask for explicit authorization before running `git push` and `gh pr create`.
   - Once authorized, push `feat/epic-XX` (`git push -u origin feat/epic-XX`) and create the Pull Request targeting `main` using `gh pr create --base main --head feat/epic-XX --title "feat(epic-XX): <Epic Title>" --body-file <temp_pr_body.md>` (removing the temporary body file afterward), formatted in Markdown with:
     - **Resumo do Épico** (objetivo e escopo consolidado)
     - **Cards Implementados** (lista com `US-XX.Y`, título, resumo técnico e `Closes #<issue_number>` quando informado)
     - **Validação** (status do build e testes automatizados)