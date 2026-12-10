---
name: implement-pr
description: Consolidate all completed card branches (feat/us-XX-*) of an Epic into feat/epic-XX and open a Pull Request to main with a Markdown summary of the cards. Use when asked to consolidate an epic, merge epic branches, or create an epic PR.
---

# Consolidate Epic Branches & Create Pull Request

Consolidate all completed story branches for the requested Epic into `feat/epic-XX` and open a Pull Request targeting `main`, strictly following `.github/copilot-instructions.md` and `docs/cards-and-epics.md`.

## Execution Steps

1. **Map Epic Cards:** Read `docs/cards-and-epics.md` and extract the Epic title, objective, and all User Stories (`US-XX.1`, `US-XX.2`, etc.) belonging to `EPIC XX`.
2. **Inspect Branches & Guardrails:**
   - Fetch remote references (`git fetch --all --prune`) and list branches (`git branch -a`).
   - Identify all card branches matching `feat/us-XX-*` for the target Epic.
   - Verify the working tree is clean (`git status --porcelain`). If there are uncommitted changes, stop and report them.
   - NEVER commit directly to `main` and NEVER delete any local or remote branch.
3. **Create & Consolidate `feat/epic-XX`:**
   - Create `feat/epic-XX` (zero-padded two digits, e.g., `feat/epic-01`) from `origin/main` (or `main`): `git checkout -b feat/epic-XX main`.
   - **Mandatory Branch Guardrail:** Verify `git branch --show-current` equals `feat/epic-XX` BEFORE executing any `git merge` command. If `git branch --show-current` is `main` (or anything other than `feat/epic-XX`), abort immediately.
   - Merge each card branch (`feat/us-XX-*`) sequentially in story order using `git merge --no-ff <branch>`.
4. **Verify Integration:** Run `dotnet test tests/SaveLink.Tests/SaveLink.Tests.csproj` and fix any integration issues or compiler warnings on `feat/epic-XX`.
5. **Confirm & Create Pull Request:**
   - **Mandatory PR Body Rule (Windows PowerShell):** NEVER pass `--body` with inline `\n` escape sequences. ALWAYS write the Markdown body with real newlines to a UTF-8 temporary file first (e.g., `Set-Content -Path pr-body.md -Encoding UTF8`), create the PR using `gh pr create --base main --head feat/epic-XX --title "feat(epic-XX): <Epic Title>" --body-file pr-body.md`, and remove `pr-body.md` afterward.
   - Present the list of merged branches, test results, and proposed Markdown PR body to the user, and wait for explicit authorization.
   - Once authorized, push `feat/epic-XX` (`git push -u origin feat/epic-XX`) and run `gh pr create --base main --head feat/epic-XX --title "feat(epic-XX): <Epic Title>" --body-file <temp_pr_body.md>` (deleting the temporary body file afterward), including **Resumo do Épico**, **Cards Implementados** (`US-XX.Y` + `Closes #<issue_number>`), and **Validação**.