# AGENTS.md — saveLink Operational Guide

## Commands
- Restore & Build all: `dotnet build SaveLink.sln -c Debug`
- Run all tests: `dotnet test SaveLink.sln --no-build`
- Build Core & Relay only (Linux/CI fast check): `dotnet test tests/SaveLink.Tests/SaveLink.Tests.csproj`
- Run Relay locally: `dotnet run --project src/SaveLink.Relay/SaveLink.Relay.csproj`

## Execution Protocol for Agents
1. Read only files directly relevant to the requested User Story (`US-XX.Y`). Do not scan unrelated folders.
2. Respect `.github/copilot-instructions.md` and scoped `.github/instructions/*.instructions.md`.
3. Never leave code comments (`//`, `/* */`, `///`) in generated or edited files.
4. Run `dotnet test` after modifying code and fix any compiler warnings or test failures before completing.
5. Check `git branch --show-current`: never commit to `main` and never delete any branch. Create commits only on the active feature branch.
6. Only push and open a Pull Request (`gh pr create`) after explicit user approval, including a concise Markdown summary of the involved cards.