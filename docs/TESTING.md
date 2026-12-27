# Testing

## Running

```sh
dotnet test Library.sln                # xUnit and FsCheck tests
dotnet run --project scripts/Check --  # the local gates
```

## Tests that exist

Tests live in `tests/` in the namespace `Trysac.EfcoreAuditInterceptors.Tests`:

- `AuditFieldsTests.cs`: insert and update stamping of `CreatedAt`, `CreatedBy`, `UpdatedAt` and `UpdatedBy`, the injected `TimeProvider`, and the `system` user.
- `ChangeLogTests.cs`: one `AuditEntry` per changed entity, `Changes` JSON, and `[AuditIgnore]`.
- `OptionsAndErrorsTests.cs`: invalid options, `AuditException` codes, and the missing-model error.
- `SoftDeleteTests.cs`: `Remove` becomes an update, filter hiding and `IgnoreQueryFilters()`, and `Restore`.
- `SoftDeletePropertyTests.cs`: FsCheck property tests of soft delete invariants.
- `ReadmeExampleTests.cs`: runs the README usage example against SQLite.
- `TestSupport.cs`: shared helpers, including the open in-memory SQLite connection.

The tests use an open in-memory SQLite connection, never the EF in-memory provider, and no network.

## Policy

- Tests exercise the public API and assert returned values, thrown exceptions and their messages.
- Property tests (FsCheck `[Property]`) state invariants.
- Tests are deterministic: no network, no wall clock, no dependence on test order.

## Layout

Fixtures, if any, go in `tests/fixtures/` and are read from `AppContext.BaseDirectory`.
