# Verification Matrix

| Area | Command/evidence | Pass condition |
| --- | --- | --- |
| Restore/build | `dotnet restore` / `dotnet build Brain.slnx -c Release` | Exit 0, zero warnings |
| Unit | `dotnet test tests/Brain.UnitTests -c Release` | All tests pass |
| Integration | `dotnet test tests/Brain.IntegrationTests -c Release` | PostgreSQL isolation/audit pass |
| Contract | `dotnet test tests/Brain.ContractTests -c Release` | REST/OpenAPI/MCP contract pass |
| Architecture | Filtered architecture test | No forbidden project reference |
| Secret scan | `pwsh -File scripts/secret-scan.ps1` | Zero findings |
| REST smoke | `curl /health/live`, `/health/ready`, `/openapi/v1.json` | Valid status/schema |
| Scalar smoke | Browser `/scalar` | UI loads and endpoint selectable |
| MCP smoke | Local stdio test client | Handshake and allowlisted tools pass |
| Isolation | Two workspaces/three projects fixture | No cross-scope result |
| Visual QA | Browser screenshots at configured breakpoints | No blocking layout/flow issue |

