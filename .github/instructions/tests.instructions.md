---
description: "Unit and integration testing standards using xUnit, Moq, and WebApplicationFactory"
applyTo: "SaveLink.Tests/**/*.cs"
---

# SaveLink.Tests Rules

- Framework: `xUnit` with `Moq` for interfaces.
- Naming convention: `<Metodo>_Quando<Cenario>_Deve<Resultado>()` in clear Portuguese (e.g., `ExecutarAsync_QuandoTagForaDaMatriz_DeveRecusarSemConsultarHistorian()`).
- Name test variables explicitly (e.g., `resultadoObtido`, `arquivoEsperado`, `dispositivoRemoto`) instead of generic single letters or vague names.
- File system tests must create an isolated `Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))` directory and delete it in `Dispose()` / `IAsyncLifetime.DisposeAsync()`.
- SignalR integration tests must use `WebApplicationFactory<Program>` with in-memory `HubConnection` clients (no external network calls).
- Do not write comments inside test methods; use clear Arrange / Act / Assert spacing.