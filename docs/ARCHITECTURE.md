# Architecture

`Trysac.EfcoreAuditInterceptors` has no state of its own beyond a per-context pending list: two `SaveChangesInterceptor` classes, a model helper and a context helper.

## Components

| Type | Role |
|---|---|
| `IAuditable`, `ISoftDeletable` | Opt-in interfaces for entities. |
| `ICurrentUser` | Supplies the user name; null or blank becomes `AuditOptions.SystemUser` (`system`). |
| `AuditInterceptor` | Stamps audit fields and optionally adds `AuditEntry` rows to the same save. |
| `SoftDeleteInterceptor` | Converts a deleted `ISoftDeletable` entry into an update of `IsDeleted` and `DeletedAt`. |
| `AuditModelBuilderExtensions` | `UseSoftDeleteFilters()` adds the named filter `soft-delete` to root soft deletable types; `UseAuditLog()` maps `AuditEntry` to table `AuditEntries`. |
| `SoftDeleteContextExtensions` | `Restore(entity)`. |
| `AuditException` | Base error with a stable `Code`. |

## Save flow

1. `SoftDeleteInterceptor` turns `Deleted` entries into `Unchanged` and sets only `IsDeleted` and `DeletedAt`, so the SQL is an `UPDATE` of two columns.
2. `AuditInterceptor` runs `DetectChanges`, stamps `CreatedAt` and `CreatedBy` on inserts, stamps `UpdatedAt` and `UpdatedBy` on updates (and marks the created fields unmodified), then builds one `AuditEntry` per changed entity and adds them to the context. Modified entries without a changed property are skipped.
3. EF Core saves entities and log rows in one transaction. The interceptor keeps the log rows per context; on failure or cancellation it detaches them, so a retry does not write duplicates; after a success it detaches them as well.

The async overrides run the same synchronous code.

## Decisions

- Interceptors, not `SaveChanges` overrides, so any context can opt in by registration.
- The change log is written in the same save, which gives atomicity without a second transaction.
- The filter is a named query filter (EF Core 10), so it combines with other filters and can be lifted alone.
- Register `SoftDeleteInterceptor` before `AuditInterceptor` so a soft delete stamps `UpdatedAt` and `UpdatedBy`.
- Database generated keys are unknown during `SavingChanges`; inserts of such entities log the key `(generated)`.
- `ExecuteUpdate` and `ExecuteDelete` bypass interceptors and are a documented limit.

## Limits enforced

Logged string values are cut at `AuditOptions.MaxValueLength`; entity name, key and user are cut at 256 characters, the column length of `UseAuditLog()`. Error messages never contain entity values.
