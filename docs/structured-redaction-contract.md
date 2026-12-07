# Structured-field redaction and rendered messages

The governance logger applies this contract to structured `IEnumerable<KeyValuePair<string, object>>` states:

- If governance neither redacts nor changes any original field value, the supplied formatter retains its existing behavior.
- After a field changes or is redacted, the original-state formatter is not invoked. The adapter reports actual redacted keys internally, including keys whose final value already equals the replacement marker. This prevents closures over original positional field values from reintroducing those values in the rendered message.
- For a usable `{OriginalFormat}` logging template, the logger renders sanitized values with the Microsoft logging formatter. Alignment, format specifiers, escaped braces, nulls, enumerable values, and repeated positional placeholders are supported. Every occurrence of a redacted field is replaced; repeated unchanged fields retain their positional values.
- For custom states without a usable template, the rendered message is JSON of the sanitized state. Malformed templates and missing template arguments use the same fallback. This intentionally replaces arbitrary custom formatting after redaction. Ordinary rendering failures also use sanitized JSON; if serialization fails (for example, cycles or unsupported values), the message is the fixed non-sensitive diagnostic `[CerbiStream] Sanitized structured event could not be formatted.` Structured context and the original exception still reach the downstream logger, but that final diagnostic does not contain rendered debugging fields.
- The downstream exception object, level, event identity, category and scopes retain their existing handling.
- Detailed scoring, when enabled, receives the same sanitized message for changed structured states. The regression harness uses no external exporter.

This is not universal text sanitization. Exception contents, literal template text, unstructured messages, nested object properties, configured alias values (the existing alias expansion retains them), concurrent mutation of caller-owned state, and custom formatters for unchanged states are outside the tested redaction domain. Do not place sensitive values in those locations and claim they are protected by this change.

## MEL console path

When governance is enabled, `AddCerbiStream(...)` clears sibling MEL providers and defaults to a
governed console **inner** factory when `EnableConsoleOutput` is true (developer/testing presets).
`AddCerbiGovernanceRuntime(...)` and `WithInnerFactoryProvider` use the same inner-factory model.
Structured template messages are re-rendered with redacted values. Verified shape:

`Order {OrderId} user {ssn} pw {password}` → `Order 7 user ***REDACTED*** pw ***REDACTED***`

Limitation: providers re-added as **siblings** after registration (or custom setups that skip the
clear/inner defaults) still receive the original ungoverned state. Put sinks behind governance
(`WithInnerFactoryProvider` / `AddCerbiGovernanceRuntime`) when rendered console/file text must be redacted.

Governance/profile load failures are fail-safe: they are reported to stderr/trace and the original
event is forwarded to the inner logger. They never throw out of `ILogger.Log*`.

Disallowed-field fallback violations are added only when the field exists. Existing violations are retained. An existing `PolicyDisallowedField` or `Forbidden` violation for the same field prevents an equivalent fallback violation; unrelated violations do not suppress it.
