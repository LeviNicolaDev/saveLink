---
name: implement-card
description: Implement a single saveLink User Story card (US-XX.Y) with unit/integration tests, clean code without comments, and a commit on a feature branch. Use when asked to implement a card, user story, or issue from docs/cards-and-epics.md.
---

# Implement saveLink User Story Card

Implement the requested saveLink card strictly following `.github/copilot-instructions.md`, the scoped `.github/instructions/*.instructions.md` files, and the epic context in `docs/cards-and-epics.md`.

## Execution Steps

1. **Identify Parent Epic:** Read `docs/cards-and-epics.md` and locate the parent Epic (`EPIC XX`) for the requested story (`US-XX.Y`) to align with sibling stories.
2. **Branch Safety Check:** Check `git branch --show-current`. If on `main`, create and switch to `feat/us-XX-Y-short-slug` first. NEVER commit directly to `main` and NEVER delete any local or remote branch.
3. **Plan File Changes:** List the exact files to create or modify (no prose explanation).
4. **Implement Code:** Write clean code without any comments (`//`, `/* */`, or `///`).
5. **Verify & Test:** Add or update tests in `tests/SaveLink.Tests` covering the acceptance criteria and run `dotnet test tests/SaveLink.Tests/SaveLink.Tests.csproj` (never run `dotnet workload install` or Android SDK managers).
6. **Commit on Feature Branch:** Stage and commit the changes on the current branch using Conventional Commits referencing `#<issue_number>` (e.g., `feat(scope): short description (#<issue_number>)`).
7. **Request PR Approval:** Ask for explicit user confirmation before pushing or creating a Pull Request (`gh pr create --base main`).