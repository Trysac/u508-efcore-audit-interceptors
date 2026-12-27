# Security notes

## Threat model

`Trysac.EfcoreAuditInterceptors` is a library without network or file I/O of its own; it writes through the EF Core context the application gives it.

Defended:

- **Invalid options**: `AuditOptions.MaxValueLength` below 1 or a blank `SystemUser` throw `AuditException` with code `invalid_options`.
- **Missing model configuration**: enabling the change log without `UseAuditLog()` throws `audit_log_not_in_model` instead of writing silently.
- **Oversized values**: strings in the change log are cut at `MaxValueLength`; entity name, key and user are cut at 256 characters; binary values are logged as a size marker, not as content.
- **Partial log writes**: on failure or cancellation the pending log rows are detached, so no `AuditEntry` is left tracked for a retry.
- **Error messages**: they do not contain entity values.
- **Serialization**: values are written with `Utf8JsonWriter` and `System.Text.Json`; no `BinaryFormatter`.

Not defended:

- **Caller identity**: the library trusts the user name returned by `ICurrentUser`; authentication and authorization are the application's job.
- **Bypassed paths**: `ExecuteUpdate` and `ExecuteDelete` run outside the interceptors, so they write no audit fields, no log and do not soft delete.
- **Tampering with the log**: `AuditEntries` is an ordinary table; nothing signs or protects it against writes by other code with database access.
- **Sensitive data in the log**: properties are logged unless marked `[AuditIgnore]`; a password hash must be marked by the application.
- **Hidden rows**: soft delete hides rows by query filter only; `IgnoreQueryFilters()` shows them, and the database still holds them.
- **Supply chain**: dependencies are the EF Core 10 packages pinned by lock files; advisory checks run in the gates, as described in [STACK.md](STACK.md).

## Reporting

To report a vulnerability, see [SECURITY.md](../SECURITY.md).
