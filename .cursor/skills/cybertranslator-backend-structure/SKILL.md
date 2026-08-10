---
name: cybertranslator-backend-structure
description: >-
  CyberTranslator backend layering and coding standards for Core, Common,
  Infrastructure, and Business.* class libraries. Use when adding a new business
  domain, migrating Api Services into Business libraries, creating class
  libraries, enforcing one-type-per-file, wiring DI via AddXxxBusiness, or
  continuing Knowledge-style migrations for Auth/Novel/Music/Drama/Publish.
---

# CyberTranslator Backend Structure

## Layout

```
apps/server/
  CyberTranslator.sln
  Directory.Build.props
  CyberTranslator.Api/                 # Host only: Controllers, Hubs, Authorization, Program
  src/
    CyberTranslator.Core/              # Cross-cutting contracts (no SqlSugar / no ASP.NET UI)
    CyberTranslator.Common/            # Pure helpers (no business rules)
    CyberTranslator.Infrastructure/    # Entities, SqlSugar stores, migrators
    CyberTranslator.Business.Knowledge/
    CyberTranslator.Business.Auth/     # placeholder → migrate next
    CyberTranslator.Business.Novel/
    CyberTranslator.Business.Music/
    CyberTranslator.Business.Drama/
    CyberTranslator.Business.Publish/
```

## Dependency direction (strict)

```
Api → Business.* → Core, Common
Api → Infrastructure → Core, Common
Business.* → Infrastructure   # allowed when services need Entities / store abstractions
Business.* ↛ Api
Infrastructure ↛ Api
Infrastructure ↛ Business.*  # store interfaces that return Entities live in Infrastructure.Abstractions
```

Persistence interfaces (`IUserStore`, `IKnowledgeChatStore`, …) live in **`CyberTranslator.Infrastructure.Abstractions`** because they expose SqlSugar entities. Business service interfaces (`IKnowledgeService`, `ILayoutOcrClient`, …) live in **`Business.*.Abstractions`**.

## Business library folder rules

| Folder | Contents |
|--------|----------|
| `Abstractions/` | `I*` business interfaces only |
| `Models/` | API/DTO records — **one type per file** |
| `Options/` | `IOptions` classes — **one type per file** |
| `Services/` | Implementations (`Parsers/`, `Graph/`, `Workers/` ok) |
| `DependencyInjection/` | `AddXxxBusiness(IServiceCollection)` |

Namespace = root + relative path, e.g. `CyberTranslator.Business.Knowledge.Abstractions`.

## One type per file (mandatory)

- Each `class` / `interface` / `record` / `enum` / `struct` / `static class` → its own `.cs` file named after the type.
- **Forbidden:** `XxxModels.cs` dumps; interface+impl+DTO in one file.
- **Allowed:** `partial` of the same type (`KnowledgeService.cs` + `KnowledgeService.Chat.cs`).

## DI wiring

1. Business library exposes `AddXxxBusiness()`.
2. Api `Program.cs` only orchestrates:
   - `AddSqlSugarPersistence` + `AddSqlSugarStores`
   - `AddKnowledgeBusiness()` (and future `AddAuthBusiness()` …)
   - Host-only adapters (SignalR hub notifiers, `IFfmpegPathProvider`, `IDatabaseSeedHook`)
3. Do not register hub-dependent types inside Business libraries.

## New business domain checklist

Copy this and track progress:

```
- [ ] Create/fill CyberTranslator.Business.<Domain> (or use existing placeholder)
- [ ] Move interfaces → Abstractions/ (one file each)
- [ ] Move DTOs → Models/ (one file each); delete Api Models dump
- [ ] Move Options → Options/ (one file each)
- [ ] Move implementations → Services/
- [ ] If stores return Entities: interface in Infrastructure.Abstractions; SqlSugar* in Infrastructure.Persistence
- [ ] Add Add<Domain>Business() and call it from Program.cs
- [ ] Delete old Api Services/<Domain> sources
- [ ] Update Controller/Hub usings
- [ ] dotnet build CyberTranslator.sln
```

## Core contracts already shared

- `CyberTranslator.Core.Llm`: `ILLMClient`, `VisionImageInput`, `ModelPurpose`
- `CyberTranslator.Core.Media`: `IWhisperTranscriptionClient` (impl stays in Api Music until Music business migrates)
- `CyberTranslator.Core.Persistence`: `IDatabaseSeedHook`
- `CyberTranslator.Core.Models`: shared DTOs used by stores (`UserAccount`, `PagedResult<>`, …)

LLM **implementations** (`OllamaLLMClient`, `OpenAIChatClient`, `ModelRouter`) stay in Api until a dedicated AI infra library is extracted.

## Pilot reference

Knowledge is the completed pilot. See [reference.md](reference.md) for path mapping and remaining migration order.

## Anti-patterns

- Referencing `CyberTranslator.Api` from any `src/` project
- Leaving store interfaces in Api `Services/` after Infrastructure move
- Putting multiple public types in one file “for convenience”
- Registering SignalR hub types inside Business DI extensions
