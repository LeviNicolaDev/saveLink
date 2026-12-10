---
description: "Unit and integration testing standards using xUnit, Moq, and WebApplicationFactory"
applyTo: "tests/SaveLink.Tests/**/*.cs"
---

# SaveLink.Tests Rules

- Framework: `xUnit` with `Moq` for interfaces.
- Naming convention: `MethodName_Scenario_ExpectedResult`.
- File system tests must create an isolated `Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))` directory and delete it in `Dispose()` / `IAsyncLifetime.DisposeAsync()`.
- SignalR integration tests must use `WebApplicationFactory<Program>` with in-memory `HubConnection` clients (no external network calls).
- Do not write comments inside test methods; use clear Arrange / Act / Assert spacing.