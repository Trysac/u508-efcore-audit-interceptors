# Audit and soft delete as EF Core SaveChanges interceptors with a named query filter

Status: accepted (generated, pending human review)

## Context

Audit columns, a change log and soft delete are usually written by hand in each repository, and one forgotten filter exposes deleted rows. The rules must apply in one place for every entity that opts in, the change log must be atomic with the data change, and deleted rows must be hidden without blocking other global filters such as a tenant filter.

## Decision

Implement two SaveChangesInterceptor classes. SoftDeleteInterceptor converts Deleted entries of ISoftDeletable entities into updates of IsDeleted and DeletedAt. AuditInterceptor stamps IAuditable fields and, if enabled, adds AuditEntry rows to the same SaveChanges call so they commit in one transaction. The pending rows are detached when the save fails, is canceled or completes. Deleted rows are hidden by the EF Core 10 named query filter soft-delete, added by UseSoftDeleteFilters() to root entity types that implement ISoftDeletable. Changes are JSON of old and new values and skip properties marked with AuditIgnore. Only EF Core Relational is a runtime dependency; SQLite is used in tests.

## Consequences

Every opt-in entity gets the same behaviour from registration alone and the named filter combines with other filters and can be lifted alone. The library requires EF Core 10. ExecuteUpdate and ExecuteDelete bypass interceptors, so they are a documented limit. Because the log row is created before the save, the key of an insert with a database generated key is not known and is recorded as (generated). Interceptor order matters slightly: SoftDeleteInterceptor should come first so a soft delete stamps the update fields.
