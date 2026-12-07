# Troubleshooting CerbiStream

This guide lists common issues and resolutions for both developers and operators.

## Build/restore issues
- Newtonsoft.Json missing: Code now uses System.Text.Json. Ensure your app targets .NET8 and restores packages.
- SqlClient errors: The library references System.Data.SqlClient4.9.0. Ensure restore succeeds on your build agents.
- Moq/xUnit missing (tests): The UnitTests project references xUnit, Moq, and Castle.Core. Run `dotnet restore` at the solution root.

## Runtime issues
- Governance not applied / PII still visible in console
 - Prefer `builder.Logging.AddCerbiStream()` (clears sibling providers and wires a governed console)
 - If you call `AddConsole()` / Serilog / App Insights as **siblings**, those sinks receive the original ungoverned state
 - Put destinations behind `WithInnerFactoryProvider` or `AddCerbiGovernanceRuntime(innerFactory, ...)`
 - Verify profile name and policy path (`CERBI_GOVERNANCE_PATH` or app base directory)

- Redaction not happening
 - Field might not be listed in `disallowedFields` or marked `Forbidden` under `fieldSeverities`
 - Default profile does **not** redact `email` — add it explicitly if needed
 - Violation codes commonly include `ForbiddenField` / disallowed-field equivalents from the runtime

- Policy changes not taking effect
 - GovernanceRuntimeAdapter caches fields until file timestamp changes; touch or rewrite the file

- Relaxed logging mode
 - If `GovernanceRelaxed` is true in the payload, validation/redaction are bypassed

## Diagnostics checklist
- Log out `GovernanceViolations` and `GovernanceProfileVersion` for audit
- Use application-level health endpoints to verify policy is loaded
- Add a startup self-test log that includes a known forbidden field (e.g., `ssn`) in non-prod and assert redaction

## Support data to gather
- Effective profile name and policy path
- Last modified timestamp of the policy file
- A sample log payload before/after governance provider is applied

