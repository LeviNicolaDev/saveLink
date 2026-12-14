# AGENTS.md — saveLink Operational Guide

## Commands
- Restore & Build all: `dotnet build SaveLink.sln -c Debug`
- Run all tests: `dotnet test SaveLink.sln --no-build`
- Build Core & Relay only (Linux/CI fast check): `dotnet test SaveLink.Tests/SaveLink.Tests.csproj`
- Run Relay locally: `dotnet run --project SaveLink.Relay/SaveLink.Relay.csproj`

## Execution Protocol for Agents
1. Read only files directly relevant to the requested User Story (`US-XX.Y`). Do not scan unrelated folders.
2. Respect `.github/copilot-instructions.md` and scoped `.github/instructions/*.instructions.md`.
3. Never leave code comments (`//`, `/* */`, `///`) in generated or edited files.
4. Run `dotnet test` after modifying code and fix any compiler warnings or test failures before completing.
5. Check `git branch --show-current`: never commit to `main` and never delete any branch. Create commits only on the active feature branch.
6. Only push and open a Pull Request (`gh pr create`) after explicit user approval, including a concise Markdown summary of the involved cards.

## Layered Rules & Reference Docs
- Ao criar ou editar arquivos `.cs`, siga rigorosamente `.github/instructions/csharp-style.instructions.md`.
- Ao criar ou editar testes em `SaveLink.Tests/**`, siga rigorosamente `.github/instructions/tests.instructions.md`.
- Always follow the global constraints in `.github/copilot-instructions.md` (zero code comments, `ArrayPool<byte>` for buffers >= 85KB, `ISecureKeyStore` for secrets, no disk/DB in `SaveLink.Relay`).
- When editing `SaveLink.Core/**`, read `.github/instructions/core-sync.instructions.md`.
- When editing `SaveLink.App/**`, read `.github/instructions/maui-client.instructions.md`.
- When editing `SaveLink.Relay/**`, read `.github/instructions/relay-server.instructions.md`.
- When editing `SaveLink.Tests/**`, read `.github/instructions/tests.instructions.md`.
- Epic and User Story map: `.docs/cards-and-epics.md`.