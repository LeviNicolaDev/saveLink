---
description: "MVVM, XAML, SQLite WAL, SecureStorage, and Windows/Android platform rules for SaveLink.App"
applyTo: "src/SaveLink.App/**/*"
---

# SaveLink.App (.NET MAUI) Rules

## MVVM & UI
- Strict MVVM using `CommunityToolkit.Mvvm` (`ObservableObject`, `[ObservableProperty]`, `[RelayCommand]`).
- Zero business logic or I/O in `.xaml.cs` code-behind; code-behind only calls `InitializeComponent()` and sets `BindingContext`.
- Use compiled bindings (`x:DataType`) in all XAML pages/templates to avoid reflection overhead.
- Support Light/Dark themes via `AppThemeBinding` and localization via `.resx` (`en-US` default, `pt-BR`).
- Navigation via `MAUI Shell` routes registered in `AppShell.xaml.cs`.

## Local Persistence & Observability
- Use `sqlite-net-pcl` in `FileSystem.AppDataDirectory/savelink.db`.
- Execute `PRAGMA journal_mode=WAL;` and `PRAGMA synchronous=NORMAL;` on database initialization.
- Track transfer progress via `LastAckedChunkIndex` in `TransferQueueEntity` for byte-offset resume on reconnect.
- Use `Serilog` with rolling file sink and in-memory sink bound to the Settings diagnostics view.

## Hybrid Networking & Background
- LAN discovery: UDP Multicast (`239.255.42.99:45990`) with HMAC-SHA256 signed beacons; direct TCP socket for LAN file streams (no size limit).
- Cloud fallback: `HubConnection` (`Microsoft.AspNetCore.SignalR.Client`) with `WithAutomaticReconnect()` and 500MB per-file cap.
- Windows (`Platforms/Windows`): intercept window close to minimize to System Tray.
- Android (`Platforms/Android`): run sync loop inside a `ForegroundService` (`dataSync`) + periodic `WorkManager` reconciliation.