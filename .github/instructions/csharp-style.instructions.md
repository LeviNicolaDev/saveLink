---
description: 'Convenções pessoais de estilo, nomenclatura em português e simplicidade para código C# no saveLink'
applyTo: '**/*.cs'
---

# Estilo de Código C# — saveLink

## Idioma e Nomenclatura
- Escreva nomes de **classes, interfaces, registros, métodos, propriedades, parâmetros, variáveis locais e constantes em português claro e sem abreviações obscuras** (ex.: `CalcularHashArquivoAsync`, `dispositivoPareado`, `caminhoOrigem`).
- Use `PascalCase` para tipos, métodos, propriedades e constantes; use `camelCase` para parâmetros e variáveis locais; prefixe interfaces com `I` (`IRepositorioArquivos`).
- Prefixar campos privados com `_camelCase` (`_repositorioLocal`).
- Mantenha sufixos técnicos padrão do .NET quando aplicável (`Async` para métodos assíncronos, `Dto` para transferência, `Entity` para persistência).
- **Exceção de compatibilidade:** mantenha em inglês apenas contratos de protocolo/wire já definidos nas especificações (`VectorClock`, `ChunkHeader`, rotas HTTP como `/health`) ou identificadores exigidos por APIs do .NET/MAUI.

## Estrutura e Simplicidade dos Métodos
- Prefira **métodos curtos, coesos e com responsabilidade única** (idealmente até 25–30 linhas). Se um método fizer validação, transformação e persistência ao mesmo tempo, extraia métodos privados bem nomeados.
- Use **early return (guard clauses)** no início do método para validar argumentos e pré-condições, evitando `if/else` aninhados em vários níveis.
- Prefira código direto e legível a abstrações genéricas prematuras ou cadeias complexas de LINQ difíceis de depurar.
- Use recursos modernos do C# com sobriedade: *file-scoped namespaces*, `is null` / `is not null`, `ArgumentNullException.ThrowIfNull(...)` e *pattern matching* simples.
- **Zero comentários:** nunca escreva comentários (`//`, `/* */`, `///`) no código; a clareza deve vir exclusivamente dos nomes de métodos e variáveis.