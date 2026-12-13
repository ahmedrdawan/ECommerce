# ECommerce

ECommerce is a single-store e-commerce MVP. PostgreSQL persistence is implemented with
EF Core migrations; the design documentation remains the source of truth for business
invariants that are enforced transactionally by application workflows.
ECommerce is a single-store e-commerce MVP. The repository contains the application
foundation and design documentation; PostgreSQL persistence is not yet implemented.

## Stack

- C# and ASP.NET Core targeting .NET 10 (`net10.0`).
- PostgreSQL is the relational database. The schema is created by the EF Core migration
  in `src/ECommerce.Infrastructure/Migrations`.
- PostgreSQL is the planned relational database; see the schema design before
  implementing persistence.
- The target framework, nullable reference types, implicit usings, and analyzer
  policy are shared from `Directory.Build.props`.
- No frontend or hosting provider has been selected yet.

## Product and data documentation

- [MVP scope and business rules](docs/mvp-scope-and-business-rules.md)
- [PostgreSQL relational schema and ERD](docs/postgresql-relational-schema.md)

## Local setup

### Prerequisites

- Git
- The .NET 10 SDK. The repository does not yet contain `global.json`, so an exact
  SDK version is not pinned.

### Get started

1. Clone the repository and change into its directory:

   ```sh
   git clone https://github.com/ahmedrdawan/ECommerce.git
   cd ECommerce
   ```

2. Check that the .NET 10 SDK is available:

   ```sh
   dotnet --info
   ```

3. Install the EF Core CLI used by the migration workflow:

   ```sh
   dotnet tool install --global dotnet-ef --version 10.0.0
   ```

4. Restore and build the solution from the repository root:

```sh
dotnet restore ECommerce.sln
dotnet build ECommerce.sln --configuration Debug
dotnet build ECommerce.sln --configuration Release
```

Run the C# test projects, including architecture and MVP scope document checks, with
`dotnet test ECommerce.sln`.

### PostgreSQL database setup and reset

Set `ConnectionStrings:DefaultConnection` in User Secrets as shown below, then apply
the versioned schema with:

```sh
dotnet ef database update --project src/ECommerce.Infrastructure --startup-project src/ECommerce.Api
```

For an opt-in local convenience flow, set `Database:ApplyMigrationsOnStartup` to
`true` in Development configuration. Development API startup then applies pending
migrations and inserts a small, fixed development-only catalog seed (`Customer`,
`Admin`, one category, and one product). The seed is idempotent and is never executed
outside the `Development` environment. Tests and normal startup leave database access
disabled unless this setting is explicitly enabled.

To reset a local development database, remove and recreate only the database named in
your local connection string, then run `dotnet ef database update` again. The migration
`Down` operation is also available for a controlled reset:

```sh
dotnet ef database drop --project src/ECommerce.Infrastructure --startup-project src/ECommerce.Api --force
dotnet ef database update --project src/ECommerce.Infrastructure --startup-project src/ECommerce.Api
```

Never run the drop command against a shared or production database. The migration
creates the `pgcrypto` extension, all tables and constraints described in the
[PostgreSQL relational schema and ERD](docs/postgresql-relational-schema.md), and the
indexes required for the documented lookup paths.

## Build and code quality

All projects inherit `net10.0`, nullable reference types, and implicit usings from
`Directory.Build.props`; project files contain only project-specific settings.
.NET analyzers use the .NET 10 recommended analysis ruleset, and warnings are treated
as errors. `.editorconfig` defines the shared C# formatting defaults.

## Architecture boundaries

- `ECommerce.Domain` is the innermost project and has no project references.
- `ECommerce.Domain` contains persistence-agnostic catalog entities under
  `src/ECommerce.Domain/Models`.
- `ECommerce.Infrastructure` references `ECommerce.Domain` and owns the EF Core
  context under `src/ECommerce.Infrastructure/Data`, migrations, SQL providers,
  persistence implementations, and external-service integrations.
- `ECommerce.Api` references `ECommerce.Domain` and `ECommerce.Infrastructure`.
  Controllers remain HTTP adapters, while application orchestration and services
  belong in the API project.

The project references must stay unidirectional: Domain <- Infrastructure <- API.
No project may reference a project that depends on it, and SQL/provider details
must not be introduced into the Domain project.

## Development workflow

1. Start from an up-to-date `main` branch and create a branch for one issue:

   ```sh
   git switch main
   git pull --ff-only
   git switch -c feature/123-short-description
   ```

   Use `feature/`, `fix/`, `docs/`, or `chore/` according to the change.
2. Keep changes focused, add or update relevant tests, and run the checks available
   for the project before opening a pull request.
3. Use Conventional Commit messages in the form
   `type(scope): imperative summary`, for example:

   ```text
   docs(readme): document repository workflow
   ```

   Common types include `feat`, `fix`, `docs`, `test`, `refactor`, and `chore`.
4. Open a pull request against `main`, link the issue (for example, `Closes #123`),
   and include a summary and the checks you ran.

## Secrets and local configuration

Never commit credentials, private keys, or machine-specific configuration. Keep local
values in ignored environment files or the .NET Secret Manager; commit only sanitized
templates such as `.env.example`. The repository `.gitignore` excludes local secrets,
IDE files, and generated build/test artifacts.

### Configure local secrets

Run these commands from the repository root. The API project has a `UserSecretsId`,
and ASP.NET Core loads the values from Secret Manager automatically in Development.

```sh
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<database-connection-string>" --project src/ECommerce.Api
dotnet user-secrets set "Jwt:Key" "<jwt-signing-key>" --project src/ECommerce.Api
dotnet user-secrets set "Jwt:Issuer" "<jwt-issuer>" --project src/ECommerce.Api
dotnet user-secrets set "Jwt:Audience" "<jwt-audience>" --project src/ECommerce.Api
dotnet user-secrets set "Jwt:DurationInMinutes" "30" --project src/ECommerce.Api
dotnet user-secrets set "Payment:Stripe:SecretKey" "<stripe-secret-key>" --project src/ECommerce.Api
dotnet user-secrets set "Payment:Stripe:PublishableKey" "<stripe-publishable-key>" --project src/ECommerce.Api
```

Replace every `<...>` placeholder with a local value. Do not commit real values.
In deployment, provide the same keys as environment variables using double
underscores for section separators, for example `Jwt__Key` and
`ConnectionStrings__DefaultConnection`.

### Configure Seq

The Seq sink is disabled unless `Seq:ServerUrl` is configured. Set it with
Secret Manager for local development:

```sh
dotnet user-secrets set "Seq:ServerUrl" "http://localhost:5341" --project src/ECommerce.Api
```
