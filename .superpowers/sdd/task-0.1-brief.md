# Task 0.1: Khởi tạo solution và quality gates

Create a .NET 10 solution with projects: `src/Brain.SharedKernel`, `src/Brain.Domain`, `src/Brain.Application`, `src/Brain.Infrastructure`, `src/Brain.Api`, `src/Brain.Mcp`, and tests `tests/Brain.UnitTests`, `tests/Brain.IntegrationTests`, `tests/Brain.ContractTests`.

Required files: `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `Brain.slnx`, `.editorconfig`, `README.md`. Enable nullable, implicit usings and warnings as errors. Project dependency rule: Domain→SharedKernel only; Application→Domain/SharedKernel; Infrastructure→Application/Domain; Api/Mcp→Application/SharedKernel. Api/Mcp must not reference Infrastructure directly.

TDD: first add an architecture test at `tests/Brain.UnitTests/Architecture/ProjectDependencyTests.cs` that fails because projects do not exist, run it and capture the expected failure, then scaffold projects and implement the test. Run `dotnet restore`, the filtered architecture test, and `dotnet build Brain.slnx --configuration Release`; output must be exit 0 with no warnings. Do not implement business behavior yet. Preserve existing docs and CR files. Report to `.superpowers/sdd/task-0.1-report.md` with status, files, commands/output summary, commit SHA and concerns.
