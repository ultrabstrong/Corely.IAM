# SQLite Migrations

## Why

A host prototyping on a single small server wants SQLite: one file, no database server, and the same
relational behavior as the shipped providers. IAM already runs on SQLite in its integration and
functional tiers, but only through `EnsureCreated`, so a host on SQLite had no way to upgrade its IAM
schema. `IamDbContext` is internal, so the migrations can only live in a project IAM trusts, as the
SQL Server and MySQL ones do. Bellwether asked for it.

## What

- `Corely.IAM.DataAccessMigrations.Sqlite`, beside the SQL Server and MySQL projects: a design time
  factory, a context factory for the CLI, and one migration, `InitialMigration`, holding the full
  schema at 8.1.0. SQLite's history starts there; later migrations are added to all three providers
  by `AddMigration.ps1`.
- `Corely.IAM` grants it `InternalsVisibleTo`, as it does the other migration projects.
- `corely-iam-db` accepts `Sqlite` for `--provider` and `CORELY_IAM_DB_PROVIDER`, with
  `Data Source=CorelyIam.db` as its placeholder connection string, and ships the SQLite migrations.
- No compiled model package for SQLite: the compiled models are optional, and an app on SQLite builds
  the model at first use.

## As built

1. **Generated with `dotnet ef migrations add InitialMigration`** in the new project, like the others.
2. **`SqliteMigrationTests` in the integration tier** applies the migrations to an in-memory SQLite
   database, checks nothing is pending and that the model has no changes the migrations miss, then
   registers and signs in a user on that schema. It needs no container, so it runs by default rather
   than in the provider matrix, whose upgrade tests start from migrations SQLite never had.
3. **The CLI's unit tests** parse `Sqlite` and check its placeholder connection string.
4. **`Corely.IAM.DevTools` is unchanged.** It keeps its own provider list for its configuration file;
   SQLite there can follow when someone needs it.
5. **Unreleased:** Corely.IAM stays 8.1.0 and the CLI 8.1.0. Proved in Bellwether on a local build.
