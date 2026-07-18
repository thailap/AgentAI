# MCP stdio lane evidence

- `dotnet build src/Brain.Mcp/Brain.Mcp.csproj -c Release`: PASS (0 warnings, 0 errors).
- `dotnet test tests/Brain.UnitTests/Brain.UnitTests.csproj -c Release --no-restore`: PASS (12/12).
- `dotnet test tests/Brain.ContractTests/Brain.ContractTests.csproj -c Release --filter FullyQualifiedName~McpToolContractTests`: PASS (2/2).
- Stdio host supports JSON-lines `initialize` and `tools/list`; catalog is restricted to eight scoped tools. Mutations are explicitly marked and require bounded input/idempotency schema.
- Full contract suite currently has an unrelated REST health declaration failure in `ApiContractSmokeTests` (owned by REST lane).
