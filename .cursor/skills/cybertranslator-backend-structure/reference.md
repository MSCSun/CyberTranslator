# Backend structure reference

## Assembly map

| Project | Responsibility |
|---------|----------------|
| `CyberTranslator.Core` | Contracts, shared DTOs/constants used across domains |
| `CyberTranslator.Common` | Pure utilities |
| `CyberTranslator.Infrastructure` | SqlSugar entities, migrators, `*Store` implementations, `AddSqlSugarPersistence` / `AddSqlSugarStores` |
| `CyberTranslator.Business.Knowledge` | Knowledge domain (pilot complete) |
| `CyberTranslator.Business.Auth` | Placeholder — Auth/RBAC/Guest/Sessions |
| `CyberTranslator.Business.Novel` | Placeholder — Novel/ShortStory/Assistant |
| `CyberTranslator.Business.Music` | Placeholder — Music/LRC/Whisper |
| `CyberTranslator.Business.Drama` | Placeholder — Drama pipeline |
| `CyberTranslator.Business.Publish` | Placeholder — Fanqie/Qimao/WeChatMp |
| `CyberTranslator.Api` | Host: Controllers, Hubs, JWT, CORS, remaining unmigrated Services |

## Knowledge migration map (done)

| Old (Api) | New |
|-----------|-----|
| `Services/Knowledge/*` | `Business.Knowledge/Services/**` |
| `Models/KnowledgeModels.cs` | `Business.Knowledge/Models/*.cs` |
| `Options/KnowledgeOptions.cs` | `Business.Knowledge/Options/*.cs` |
| `Infrastructure/Entities/Knowledge*.cs` | `Infrastructure/Entities/Knowledge/*.cs` |
| `IKnowledgeChatStore` | `Infrastructure.Abstractions.IKnowledgeChatStore` |
| Program knowledge DI block | `AddKnowledgeBusiness()` |
| `KnowledgeHubProgressNotifier` | stays Api (implements Business `IKnowledgeProgressNotifier`) |

## Suggested next migrations

1. **Auth** — `AuthService`, `RbacService`, `GuestAccessService`, `LoginSessionService`, related Models
2. **Novel** — largest remaining `Services` + `NovelModels.cs` (split one-type-per-file)
3. **Music** / **Drama** / **Publish** — follow Knowledge folder template

## Build

```bash
dotnet build apps/server/CyberTranslator.sln
```

Self-test tool:

```bash
dotnet build tools/knowledge-retrieve-selftest/knowledge-retrieve-selftest.csproj
```
