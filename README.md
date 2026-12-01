# ECommerce

ECommerce is a single-store e-commerce MVP. This repository is currently at the
project-foundation stage; the application solution and source projects have not yet
been scaffolded.

## Stack

- C# and ASP.NET Core targeting .NET 10 (`net10.0`).
- No exact SDK version is pinned in `global.json` yet.
- No database, frontend, or hosting provider has been selected yet.

## Product documentation

- [MVP scope and business rules](docs/mvp-scope-and-business-rules.md)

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

3. Restore and build the solution from the repository root:

```sh
dotnet restore ECommerce.sln
dotnet build ECommerce.sln
```

There are no .NET test projects yet. Add them under `tests/` as application behavior
is implemented, then run `dotnet test ECommerce.sln`.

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
