# saveLink — Global Rules

## Stack & Projects
- `.NET 9` (`C# 13`), nullable enabled, implicit usings enabled.
- `src/SaveLink.Core`: pure domain, sync engine, crypto, chunking (`net9.0`, zero OS/UI dependencies).
- `src/SaveLink.App`: `.NET MAUI` client (`net9.0-windows10.0.19041.0;net9.0-android`), strict MVVM (`CommunityToolkit.Mvvm`), SQLite WAL.
- `src/SaveLink.Relay`: `ASP.NET Core SignalR` stateless relay (`net9.0`, RAM-only, no DB/disk).
- `tests/SaveLink.Tests`: `xUnit` + `Moq` + `WebApplicationFactory`.

## Hard Constraints
- NEVER write comments in any code (`//`, `/* */`, or XML doc `///`). Code must be self-explanatory via naming.
- NEVER store raw keys or tokens in SQLite or plaintext files; always use `ISecureKeyStore` (`MAUI SecureStorage`).
- NEVER allocate byte arrays >= 85KB on the heap; always rent/return buffers via `ArrayPool<byte>.Shared`.
- NEVER persist files or user data on disk/database inside `SaveLink.Relay`.
- Prefer async APIs (`CancellationToken` propagated end-to-end).

## Verification & Git Workflow
- Before finishing any task, run `dotnet build` and `dotnet test`.
- Branch naming: `feat/us-XX-Y-short-slug` (one card per branch).
- NEVER commit directly to `main` (if currently on `main`, create/switch to a feature branch first).
- NEVER delete any local or remote branch (`git branch -d/-D` and `git push --delete` are strictly forbidden).
- Agents MAY stage and create commits on the current feature branch using Conventional Commits referencing the card/issue (e.g., `feat(scope): short description (#issue_number)`).
- Agents MUST wait for explicit user authorization before pushing or opening a Pull Request.
- When authorized to open a PR, push the current branch and create the PR targeting `main` (`gh pr create --base main`) with a concise Markdown description listing the involved cards (`US-XX.Y`), summary of changes, and `Closes #<issue_number>`.