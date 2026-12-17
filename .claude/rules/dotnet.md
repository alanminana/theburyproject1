---
paths:
  - "**/*.cs"
  - "**/*.csproj"
---

## .NET especializado

Componentes adaptados de affaan-m/ECC a la arquitectura real del ERP (services sobre `AppDbContext`, sin Repository Pattern; stack de test real sin FluentAssertions/Moq/NSubstitute/Testcontainers/Bogus):

- `dotnet-patterns`: referencia consultiva manual para patrones C#/.NET (`/dotnet-patterns`).
- `csharp-testing`: apoyo para tests C# con el stack real de `TheBuryProyect.Tests` (xUnit, `CustomWebApplicationFactory`, SQLite en memoria, stubs manuales); se activa solo ante tareas de testing C#.
- `.claude/agents/csharp-reviewer.md`: agente de revisión C#/.NET; invocación deliberada, no automática en todo cambio .cs.

El código real, `AGENTS.md`/`CLAUDE.md` y las skills propias del proyecto prevalecen siempre sobre estas recomendaciones adaptadas de ECC.
