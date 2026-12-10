---
description: "Implement a single saveLink User Story card with minimal tokens, tests, commit on current branch, and PR on approval"
agent: "agent"
---

Implement the following saveLink card strictly following `.github/copilot-instructions.md`, the scoped `.instructions.md` files, and the epic context in [cards-and-epics.md](../../docs/cards-and-epics.md):

${input:cardDetails:Paste the card title, issue number, and acceptance criteria}

Execution steps:
1. Identify the parent Epic for this card (`US-XX.Y`) using [cards-and-epics.md](../../docs/cards-and-epics.md) to ensure architectural alignment with sibling stories.
2. Check the current Git branch (`git branch --show-current`). If on `main`, create and switch to `feat/us-XX-Y-short-slug` first. Never commit to `main` and never delete any branch.
3. List the exact files to create or modify (no prose explanation).
4. Implement the code cleanly without any code comments.
5. Add or update unit/integration tests in `tests/SaveLink.Tests` covering the acceptance criteria, then run `dotnet test`.
6. Stage and commit the changes on the current branch using Conventional Commits referencing `#<issue_number>` (e.g., `feat(scope): short description (#<issue_number>)`).
7. Ask for explicit confirmation to push the branch and create the Pull Request (`gh pr create --base main`) with a short Markdown summary citing the parent Epic, the involved cards, and `Closes #<issue_number>`.