---
description: 'Convenções de estilo, nomenclatura natural em português e simplicidade para código C# no saveLink'
applyTo: '**/*.cs'
---

# Estilo de Código C# — saveLink

## Idioma e Nomenclatura
- Escreva em **português natural e claro** quando fizer sentido no contexto do domínio e da implementação: especialmente **nomes de métodos, variáveis locais, parâmetros, propriedades de negócio e classes de domínio/serviço** (ex.: `CalcularHashAsync`, `dispositivoPareado`, `caminhoOrigem`, `ServicoSincronizacao`).
- **Não traduza** nomes canônicos de classes de plataforma/entrypoint do .NET/MAUI (`MainActivity`, `MainApplication`, `AppDelegate`, `MauiProgram`), classes de teste (`<NomeDaClasse>Tests`), nem termos técnicos consagrados em inglês quando a tradução ficar artificial ou forçada.
- Mantenha em inglês contratos de protocolo/wire, DTOs/mensagens de rede, rotas HTTP (`/health`) e tipos/APIs do ecossistema (`VectorClock`, `ChunkHeader`, SignalR, `ArrayPool<byte>`).
- Use `PascalCase` para tipos, métodos, propriedades e constantes; `camelCase` para parâmetros e variáveis locais; prefixe interfaces com `I` (`IRepositorioArquivos`) e campos privados com `_camelCase` (`_repositorioLocal`).
- Mantenha sufixos técnicos padrão do .NET (`Async`, `Dto`, `Entity`, `Tests`).

## Estrutura e Simplicidade dos Métodos
- Prefira **métodos curtos, coesos e com responsabilidade única** (idealmente até 25–30 linhas). Extraia métodos privados bem nomeados quando houver etapas distintas.
- Use **early return (guard clauses)** no início do método para validar argumentos e pré-condições, evitando `if/else` profundamente aninhados.
- Prefira código direto e legível a abstrações genéricas prematuras ou cadeias complexas de LINQ difíceis de depurar.
- Use recursos modernos do C# com sobriedade: *file-scoped namespaces*, `is null` / `is not null`, `ArgumentNullException.ThrowIfNull(...)` e *pattern matching* simples.
- **Zero comentários:** nunca escreva comentários (`//`, `/* */`, `///`) no código; a clareza deve vir dos nomes de métodos e variáveis.