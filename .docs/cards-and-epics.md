# saveLink — Mapa de Épicos e Histórias

## [EPIC 01] Fundação, Arquitetura da Solução e Core Domain
- **Objetivo:** Estruturar solution .NET 9 (`Core`, `App`, `Relay`, `Tests`) e regras puras sem dependências de UI/SO.
- **US-01.1:** Setup da Solution .NET 9, projetos e DI.
- **US-01.2:** Entidades (`TrackedFileItem`, `DispositivoPareado`), `VectorClock` e DTOs de protocolo.
- **US-01.3:** Hash SHA-256 e fatiamento (64KB–256KB) com `ArrayPool<byte>`.
- **US-01.4:** Parser `.savelinkignore` e escopo híbrido (pasta raiz ou arquivos específicos).

## [EPIC 02] Persistência Offline-First, SQLite WAL e Lixeira Segura
- **Objetivo:** Garantir resiliência offline, retomada de transferência e proteção contra exclusão acidental.
- **US-02.1:** Banco SQLite local em modo WAL e repositórios de metadados.
- **US-02.2:** Fila persistente (`TransferQueueEntity`) e retomada a partir do último chunk confirmado.
- **US-02.3:** Soft-delete via tombstone movendo para `.savelink_trash` com expurgo após 7 dias.

## [EPIC 03] Segurança Ponta-a-Ponta (E2EE) e Pareamento via QR Code
- **Objetivo:** Criptografar payloads ponta-a-ponta e vincular dispositivos permanentemente.
- **US-03.1:** Cifragem/decifragem de chunks com `AES-256-GCM` (`[Nonce 12B][Tag 16B][Ciphertext]`).
- **US-03.2:** Handshake `ECDH` (P-256) e pareamento permanente via QR Code ou PIN de 6 dígitos.
- **US-03.3:** Armazenamento de chaves e tokens no `MAUI SecureStorage` (Keystore / DPAPI).

## [EPIC 04] Motor de Sincronização Local e Resolução de Conflitos
- **Objetivo:** Monitorar alterações locais (< 1,5s) e resolver conflitos sem perda de dados.
- **US-04.1:** `FileSystemWatcher` recursivo com debounce (400ms) e espera de liberação de lock do SO.
- **US-04.2:** Reconciliação periódica de hashes SHA-256 e detecção de exclusões offline.
- **US-04.3:** Resolução de conflitos **Keep Both** (`<nome>_conflito_<Device>_<yyyyMMdd_HHmmss><ext>`).

## [EPIC 05] Camada de Rede Híbrida (LAN P2P + Cloud Relay Gratuito)
- **Objetivo:** Priorizar P2P na rede local e fazer fallback automático para Relay stateless gratuito na nuvem.
- **US-05.1:** Descoberta na LAN via UDP Multicast (`239.255.42.99:45990`) com beacons HMAC-SHA256.
- **US-05.2:** Servidor e cliente TCP direto na LAN com framing binário e sem limite de tamanho.
- **US-05.3:** Servidor `SaveLink.Relay` stateless em ASP.NET Core SignalR (RAM-only, `/health`).
- **US-05.4:** Roteador híbrido (`HybridTransportRouter`) alternando LAN ↔ Relay (limite 500MB no Relay).

## [EPIC 06] Interface .NET MAUI (MVVM) e Execução em Segundo Plano
- **Objetivo:** Entregar UI multiplataforma (Windows/Android) em MVVM estrito e operação contínua em background.
- **US-06.1:** `MAUI Shell`, temas Light/Dark (`AppThemeBinding`) e localização (`en-US` / `pt-BR`).
- **US-06.2:** Telas de Onboarding e Pareamento via QR Code (`ZXing.Net.Maui`) / PIN.
- **US-06.3:** Dashboard principal (status LAN/Relay/Offline, ping, velocidade MB/s e histórico).
- **US-06.4:** Explorador de arquivos, restauração de `.savelink_trash` e tela de Configurações/Logs Serilog.
- **US-06.5:** Execução em background: System Tray no Windows e `ForegroundService` + `WorkManager` no Android.

## [EPIC 07] Testes Automatizados, Observabilidade, Docker e Release Custo Zero
- **Objetivo:** Validar qualidade, hospedar o Relay sem custos e automatizar releases no GitHub.
- **US-07.1:** Testes unitários (xUnit + Moq) e testes de integração do SignalR (`WebApplicationFactory`).
- **US-07.2:** Dockerfile multi-stage (`aspnet:9.0-alpine`) e deploy gratuito (Render / Koyeb).
- **US-07.3:** Workflows GitHub Actions para CI de testes e publicação de APK + Windows ZIP no GitHub Releases.