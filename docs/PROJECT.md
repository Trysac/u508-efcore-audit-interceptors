# Project record

## Objective

EF Core interceptors for audit fields, a change log and soft delete, with global query filters that hide deleted rows. Audit columns and soft delete are applied in one place for every entity that opts in, instead of by hand in each repository class.

## Scope

- In scope: the public API documented in [README.md](../README.md): audit field stamping, an optional change log in the same save, soft delete with a named query filter, and `Restore`.
- Out of scope: audit storage outside the database, a user interface, and `ExecuteUpdate` and `ExecuteDelete`, which bypass interceptors.

## Timeline

| Date | Event                                                 |
| ---- | ----------------------------------------------------- |
| 2026 | Repository created from the factory utility template. |

## Effort metrics

Measured values only; a value that has not been measured stays "pending measurement".

| Metric                  | Value               |
| ----------------------- | ------------------- |
| Tokens (input / output) | 627250 / 108712     |
| Hours (human)           | pending measurement |
| Cost (USD)              | 0.8750              |
