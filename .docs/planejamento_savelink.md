# Planejamento Técnico e Arquitetural: saveLink

**Versão:** 1.0  
**Licença:** MIT (Open-Source)  
**Plataformas Alvo (MVP):** Windows 10/11 e Android 11+  
**Custo de Infraestrutura:** R$ 0,00 (Zero-Cost Architecture)

---

## 1. Visão Geral e Premissas de Custo Zero

O **saveLink** é um sincronizador de arquivos bidirecional em tempo real, projetado com arquitetura híbrida (*Offline-First* + *P2P LAN* + *Cloud Relay*). O objetivo principal é demonstrar domínio em engenharia de software distribuída, comunicação de baixa latência e desenvolvimento multiplataforma com **.NET MAUI** para portfólio técnico.

### Estratégia Custo Zero (Zero-Cost)
Para garantir que o projeto não gere nenhum custo recorrente ou taxa de publicação obrigatória:
* **Sem Armazenamento em Nuvem:** O servidor backend atua estritamente como *Relay* (ponte em memória) e sinalizador. Os arquivos trafegam diretamente entre os dispositivos, eliminando custos com AWS S3 ou Azure Blob Storage.
* **Hospedagem do Relay Gratuito:** O servidor ASP.NET Core SignalR será conteinerizado via Docker e hospedado no **Render (Free Tier)** ou **Fly.io / Koyeb (Free Tier)**. *(Nota: Como tiers gratuitos entram em hibernação após inatividade, o cliente MAUI exibirá um indicador de "Acordando servidor Relay..." durante o primeiro handshake remoto, enquanto a sincronização via rede local (LAN) funciona instantaneamente sem depender da nuvem).*
* **Distribuição Direta (Sem Taxas de Lojas):** 
  * **Android:** Distribuição do `.apk` assinado diretamente na aba **GitHub Releases** (evitando a taxa de US$ 25 da Google Play Console).
  * **Windows:** Distribuição via pacote `.msix` com certificado autoassinado ou executável portátil (`.exe` self-contained) no **GitHub Releases** (evitando custos da Microsoft Store ou certificados EV).

---

## 2. Arquitetura do Sistema e Topologia de Rede

O sistema opera em uma topologia híbrida inteligente que prioriza velocidade máxima e privacidade:

```text
+-------------------------------------------------------------------+
|                        REDE LOCAL (LAN / Wi-Fi)                   |
|                                                                   |
|  +-----------------------+  UDP Multicast   +------------------+  |
|  |   Windows (.NET MAUI) | <--------------> | Android (.MAUI)  |  |
|  |   - FileSystemWatcher |  TCP/WebSockets  | - Foreground Svc |  |
|  |   - SQLite (WAL)      | ===============> | - SQLite (WAL)   |  |
|  +-----------------------+  Direct Stream   +------------------+  |
+-------------------------------------------------------------------+
               |                                       |
               | (Fallback se estiverem em redes       |
               |  diferentes, ex: 4G/5G vs Wi-Fi)      |
               v                                       v
+-------------------------------------------------------------------+
|               CLOUD RELAY (ASP.NET Core 8 + SignalR)              |
|        Hospedagem: Render / Koyeb Free Tier (Docker Linux)        |
|        Função: Sinalização WebRTC/Socket + Relay em Memória       |
+-------------------------------------------------------------------+
```

### Camadas da Solução (.NET 8 / .NET 9)
1. **`SaveLink.Core` (Class Library):** Entidades de domínio, contratos de mensagens, cálculo de hash SHA-256, motor de resolução de conflitos e parser do `.savelinkignore`.
2. **`SaveLink.Infrastructure` (Class Library):** Persistência local com SQLite, serviços de criptografia (AES-256-GCM), cliente SignalR, descoberta UDP LAN e transferência de streams binários.
3. **`SaveLink.Client` (.NET MAUI):** Interface gráfica (XAML), ViewModels (`CommunityToolkit.Mvvm`), serviços nativos de plataforma (System Tray no Windows, Foreground Service no Android) e `SecureStorage`.
4. **`SaveLink.RelayServer` (ASP.NET Core):** Hub SignalR leve sem banco de dados persistente, gerenciando grupos de pareamento e encaminhamento de chunks criptografados.

---

## 3. Especificações Técnicas Detalhadas

### 3.1. Descoberta e Transporte
* **Descoberta LAN:** Envio de pacotes UDP Broadcast/Multicast a cada 3 segundos na porta `45890` contendo um payload JSON assinado com o `DeviceId` e a porta TCP local.
* **Sinalização:** ASP.NET Core SignalR sobre WebSockets seguros (`WSS`).
* **Transferência Binária (Chunking):** Arquivos são lidos via `FileStream` utilizando `ArrayPool<byte>.Shared` em blocos de **128 KB** (evitando alocações na *Large Object Heap* e mantendo o uso de RAM abaixo de 150 MB mesmo em vídeos de 2 GB+).
* **Limites:** Sem limite de tamanho em rede local (LAN); limite configurável de **500 MB** por arquivo quando roteado via servidor Relay gratuito para evitar timeouts de proxy.

### 3.2. Escopo de Monitoramento e Filtros
* **Modos de Seleção:** O usuário pode escolher sincronizar uma **pasta raiz completa** ou adicionar **arquivos específicos individuais** à lista de monitoramento.
* **Filtros (`.savelinkignore`):** Parser baseado em expressões *glob* na raiz sincronizada. Ignora por padrão arquivos temporários (`*.tmp`, `*.lock`, `~$*`, `.DS_Store`, `Thumbs.db`) e a pasta interna `.savelink_trash`.

### 3.3. Banco de Dados Local (SQLite - Modo WAL)
Persistência via `sqlite-net-pcl` com *Write-Ahead Logging* (WAL) ativado para leitura e escrita simultâneas sem bloqueios.

**Tabela `TrackedFiles`:**
| Coluna | Tipo | Descrição |
| :--- | :--- | :--- |
| `Id` | `GUID (PK)` | Identificador único global do arquivo na malha. |
| `RelativePath` | `TEXT` | Caminho relativo à pasta sincronizada (ou nome do arquivo avulso). |
| `Sha256Hash` | `TEXT` | Hash SHA-256 do conteúdo atual do arquivo. |
| `SizeBytes` | `INTEGER` | Tamanho exato em bytes. |
| `LastModifiedUtc` | `INTEGER` | Timestamp UTC em ticks da última alteração. |
| `VectorClock` | `TEXT` | JSON representando a versão lógica por dispositivo (ex: `{"Win1": 4, "And1": 2}`). |
| `SyncStatus` | `INTEGER` | `0: Synced`, `1: PendingUpload`, `2: Syncing`, `3: Conflict`, `4: Deleted`. |
| `LastConfirmedChunk` | `INTEGER` | Índice do último bloco confirmado para retomada após queda de rede. |

### 3.4. Resolução de Conflitos e Exclusão
* **Detecção Híbrida:** `FileSystemWatcher` captura eventos em tempo real (< 1,5s após liberação do *file lock* pelo SO), complementado por um *reconciliador periódico* (a cada 5 minutos) que recalcula hashes para garantir consistência.
* **Conflitos Offline (*Keep Both*):** Se dois dispositivos modificarem o mesmo arquivo enquanto desconectados, o *Vector Clock* detectará divergência. A versão com timestamp UTC mais recente mantém o nome original; a mais antiga é renomeada automaticamente para:  
  `nome_arquivo_conflito_[NomeDispositivo]_[YYYYMMDD-HHmmss].ext`
* **Soft-Delete (Lixeira Segura):** Ao excluir um arquivo, um registro *Tombstone* é propagado. Nos dispositivos pares, o arquivo não é apagado imediatamente, mas movido para a pasta oculta `.savelink_trash` por **7 dias** antes da remoção definitiva.

### 3.5. Segurança e Pareamento Persistente
* **Pareamento via QR Code:** O dispositivo A gera um par de chaves assimétricas (ECDH) e exibe um QR Code contendo o `GroupId`, sua chave pública e o endpoint do Relay. O dispositivo B lê o QR Code, deriva uma chave simétrica compartilhada e registra o vínculo.
* **Persistência:** A chave derivada e os tokens são salvos nativamente via `SecureStorage` (Android Keystore e Windows DPAPI), mantendo os dispositivos pareados por tempo indeterminado sem exigir novo login.
* **Criptografia Ponta-a-Ponta (E2EE):** Além do TLS 1.3 no transporte, cada chunk de arquivo é cifrado com **AES-256-GCM** antes de sair do dispositivo. O servidor Relay nunca tem acesso ao conteúdo dos arquivos.

---

## 4. Roadmap de Desenvolvimento em Etapas

### Etapa 1: Fundação, Domínio e Persistência Local (Semanas 1-2)
* Criação da Solution (.NET 8) com projetos `Core`, `Infrastructure`, `Client` e `RelayServer`.
* Implementação do modelo SQLite em modo WAL e repositórios de metadados.
* Desenvolvimento do motor de hash SHA-256 utilizando `Stream` e `ArrayPool<byte>`.
* Implementação do parser de regras `.savelinkignore` e lógica de *Vector Clock*.
* **Entregável:** Testes unitários (xUnit + Moq) validando detecção de mudanças, cálculo de hash e resolução de conflitos.

### Etapa 2: Motor de Rede Híbrido e Servidor Relay (Semanas 3-4)
* Desenvolvimento do `SaveLink.RelayServer` com ASP.NET Core SignalR (gerenciamento de salas/grupos em memória).
* Implementação do cliente SignalR com política de reconexão exponencial (*Polly*).
* Implementação do serviço de descoberta UDP Multicast na LAN e conexão direta TCP/WebSocket local.
* Implementação da camada de criptografia E2EE (ECDH + AES-256-GCM) e integração com `SecureStorage`.
* **Entregável:** Teste de integração transferindo um arquivo de 500 MB entre dois processos locais via LAN e via Relay.

### Etapa 3: Serviços Nativos e Monitoramento de Arquivos (Semana 5)
* Implementação do `FileSystemWatcher` com *debounce* (aguardando liberação de lock de escrita do SO) e suporte a pastas ou arquivos avulsos.
* Implementação da fila persistente de upload/download com retomada por chunk e lixeira `.savelink_trash`.
* **Windows:** Configuração de minimização para a *System Tray* (bandeja do sistema) e inicialização opcional com o Windows.
* **Android:** Configuração de `ForegroundService` com notificação persistente de status e permissões de armazenamento (`MANAGE_EXTERNAL_STORAGE` / Scoped Storage).
* **Entregável:** Sincronização funcionando em segundo plano entre Windows e Android.

### Etapa 4: Interface Gráfica (.NET MAUI) e UX (Semana 6)
* Estruturação da navegação via `MAUI Shell` e padrão MVVM estrito (`CommunityToolkit.Mvvm`).
* **Tela 1 (Onboarding/Pareamento):** Gerador de QR Code (`QRCoder`) e leitor de câmera (`ZXing.Net.Maui`).
* **Tela 2 (Dashboard):** Cards de dispositivos pareados, badge de conexão (`LAN Direta` em verde vs `Cloud Relay` em azul), velocidade em MB/s e ping.
* **Tela 3 (Arquivos):** Lista de itens monitorados, seletor de pasta/arquivos, status de sincronização e acesso rápido à lixeira.
* **Tela 4 (Configurações e Logs):** Alternância de tema (Light/Dark automático), idioma (PT-BR / EN-US) e visualizador de logs do Serilog.
* **Entregável:** Aplicativo funcional com UI responsiva e suporte a temas.

### Etapa 5: Observabilidade, CI/CD e Publicação Gratuita (Semana 7)
* Configuração de logs estruturados com **Serilog** (sink em arquivo rotativo + exibição na UI).
* Criação do `Dockerfile` otimizado (multi-stage build) para o `RelayServer` e deploy gratuito no Render/Koyeb.
* Configuração de **GitHub Actions** para:
  * Rodar testes unitários automaticamente a cada PR.
  * Compilar e gerar o `.apk` (Android) e o pacote Windows automaticamente ao criar uma tag `v*.*.*`, publicando-os no **GitHub Releases**.
* **Entregável:** Repositório público documentado com GIFs de demonstração, arquitetura e binários prontos para download.