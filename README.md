# Spotify Manager

Spotify Manager creates a user-owned remix of a source playlist and tracks source changes without overwriting the user's edits.

This branch introduces the first runnable slice of the new architecture:

- .NET 10 modular backend with provider-neutral application and domain layers
- Spotify adapter behind explicit provider interfaces and strategies
- PostgreSQL persistence with an initial EF Core migration
- separate API, worker, and one-shot database migrator processes
- Angular 22 standalone web shell with PrimeNG, Tailwind CSS, and NgRx state boundaries
- a Docker Compose development stack with PostgreSQL and Mailpit

The previous Nx implementation remains in the repository while features are migrated into `src/` and `apps/web/`.

PrimeNG 22 packages are pinned for Angular 22 compatibility, but rendered PrimeNG controls require a valid PrimeUI license. The first shell therefore uses accessible native controls styled by the preserved design tokens; PrimeNG components should be enabled only after the project license is configured.

## Run the stack

Create and trust the local developer certificate once:

```powershell
.\scripts\setup-dev-https.ps1
```

Then start the stack:

```powershell
docker compose up --build -d
```

Open:

- Web: https://localhost:4900
- API status: https://localhost:4900/api/v1/system/status
- API readiness: https://localhost:4900/health/ready
- Mailpit: http://localhost:8025

Stop the stack with `docker compose down`. The PostgreSQL volume is retained.

### Connect Spotify

Copy `.env.example` to `.env`, create an application in the Spotify Developer Dashboard, and provide its client ID and client secret. Register this local callback exactly:

```text
https://localhost:4900/api/v1/auth/spotify/callback
```

When credentials are absent, the application remains runnable and clearly reports that Spotify setup is required. OAuth state is single-use, session tokens are stored as hashes, provider tokens are encrypted using database-persisted data-protection keys, and access tokens refresh through a provider-specific strategy.

Digest emails are delivered to Mailpit during local development. Enable a digest from a fork's change-review page, then inspect captured messages at `http://localhost:8025`.

## Validate locally

The repository pins .NET in `global.json`. From a machine with .NET 10 and Node 24.18.1 or newer:

```powershell
dotnet restore SpotifyManager.slnx
dotnet build SpotifyManager.slnx --no-restore -c Release
dotnet test SpotifyManager.slnx --no-build -c Release

cd apps/web
npm ci
npm run build
npm test -- --watch=false
```

## Current boundary

The authenticated playlist library, playlist inspection and fork creation, source snapshot polling, non-destructive change proposals, manual review, and due-only email digests are implemented. Applying selected proposals to a remix and production email-address verification are the next vertical slices.

The captured deployed UI reference is documented in `docs/legacy-ui-baseline/README.md`.
