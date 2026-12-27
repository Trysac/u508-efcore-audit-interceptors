# Stack

## Used

| Tool | Why |
|---|---|
| .NET 10 + C# 14 | `net10.0`, nullable reference types; the SDK version is pinned in `global.json`. |
| EF Core 10 (`Microsoft.EntityFrameworkCore.Relational`) | Interceptors, named query filters and the change tracker. |
| Microsoft.EntityFrameworkCore.Sqlite (dev) | Real SQLite database in the tests. |
| dotnet CLI + MSBuild | The standard build; one solution `Library.sln`. |
| dotnet format | Whitespace and code style (`.editorconfig`). |
| .NET analyzers (`latest-recommended`) | Quality, reliability and security rules in the build, warnings as errors. |
| xUnit + FsCheck | Example-based and property-based tests. |
| coverlet | Line coverage of the library. |
| NuGet lock files | `packages.lock.json` per project, restored in locked mode. |
| GitHub Actions + Dependabot | CI wrapper over the local gates; dependency updates. |

## Discarded

| Tool | Why not |
|---|---|
| `AnalysisMode` All | Hundreds of style-only rules; `latest-recommended` keeps the rules that find bugs. |
| StyleCop.Analyzers | `dotnet format` and `.editorconfig` cover layout without another package. |
| Central package management | One library and one test project; each project lists its own packages. |
