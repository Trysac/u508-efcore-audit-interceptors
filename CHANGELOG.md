# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- EF Core interceptors for audit fields, an optional atomic change log and soft delete, with the named query filter `soft-delete`, `AuditIgnore`, `Restore` and typed `AuditException` errors.
- Initial project structure from the factory utility template.
