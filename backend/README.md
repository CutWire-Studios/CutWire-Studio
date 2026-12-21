# CutWire Studio backend

.NET 10, Clean Architecture. See `../docs/architecture.md`.

## Layering

Dependencies point inward only: `Domain` <- `Application` <- `Infrastructure` <- `Api`. Domain has no dependencies (entities, `Result`/`Error`). Application holds use-case handlers (`ICommandHandler`/`IQueryHandler`, plain DI services, no MediatR) and the abstractions they need (`IAppDbContext`, `IBlobStore`, `IClock`); it may reference EF Core types (`DbSet`) but never Npgsql or ASP.NET. Infrastructure implements those abstractions (EF/Npgsql, filesystem blob store, recurring jobs). Api is the host: endpoints translate `Result`/`Error` to RFC 7807 problems in one place (`Http/ProblemMapping.cs`). Enforced by `ArchitectureTests`.

Validation is hand-rolled: handlers return `Error.Validation(code, message, errors)` with a field-to-messages dictionary, which maps straight onto the problem `errors` extension. The upcoming quality gates are a custom rule pipeline, so FluentValidation would add a dependency without simplifying them.

## Community catalog API

Write endpoints need a cookie session or a bearer with `community:publish`, and the `not-banned` policy; multipart and raw bodies both pass the CSRF check (header plus `Origin`). Reads are anonymous and only show published items (owners and moderators also see their own drafts and hidden items).

| endpoint | notes |
| --- | --- |
| `POST /items` | create a draft `{kind,title,summary,description,category,tags,license}` |
| `PATCH /items/{id}` | partial metadata edit |
| `PUT /items/{id}/package` | raw body or multipart `file`; draft only |
| `PUT /items/{id}/media/{role}` | raw body or multipart `file` |
| `POST /items/{id}/publish`, `POST /items/{id}/versions[?changelog=]`, `DELETE /items/{id}` | publish, new version, soft delete |
| `GET /items?kind&q&tags&category&sort=top\|trending\|new\|downloads&owner&status&cursor&limit` | cards, opaque cursor, default sort `top`, limit 24 (max 50); `status` is for owners and moderators |
| `GET /items/{kind}/{slug}`, `GET /items/{id}` | detail |
| `GET /items/{id}/download?version=` | records a download, 302 to `/files/{sha}?name=` (`X-Studio-Install` is optional) |
| `GET /users/{handle}` | profile and paged items |
| `GET /meta/kinds`, `/meta/quality-rules`, `/meta/english-<hash8>.bloom` | client rules |

List and detail responses carry weak ETags. `Downloads:IpHashKey` is the HMAC key for stored IP hashes (set it in production). The `download-rollup` job (`DownloadRollup:Interval`, default 10 minutes) counts distinct downloaders per item per UTC day and refreshes `downloads_total`. `/files/{sha}?name=` adds a sanitised `Content-Disposition: attachment` filename. Tags are seeded from `asset-kinds.json` at startup. Gate and error details are in `../docs/quality-gates.md`.

## Votes, reports and moderation

- `PUT|DELETE /items/{id}/vote {value: 1|-1}`, `POST /items/{id}/reports {reason, note?}` (reasons: spam, low_quality, broken, offensive, copyright, malware, other), `GET /me/items?status=`. Vote weight is 0.5 for T0 accounts younger than 3 days, else 1; unverified emails cannot vote. Votes and reports are rate limited per user (`RateLimiting:VotePermitLimit/VoteWindow`, `ReportPermitLimit/ReportWindow`).
- Auto-hide (`Moderation` section): weighted downvotes >= 8 and share >= 0.7, or >= 3 open reports from distinct T1+ users; hidden items get a `cleanup_schedule` row 14 days out.
- `/mod/*` (moderator or admin): `GET queue?type=reported|hidden|flagged`, `GET audit?actor=&target=`, `GET users?q=`, `POST items/{id}/restore|remove|schedule-purge`, `POST items/bulk {ids, action, reason, days?}`, `POST reports/{id}/dismiss|uphold`, `POST flags/{id}/resolve`, `POST users/{id}/ban|unban|trust`, `POST users/{id}/roles {moderator}` (admin only). Every action writes `moderation_actions`. The same actions are available in the server-rendered admin dashboard at `/admin` (cookie session only; see `docs/architecture.md`), which also manages roles (admins only: grant/revoke `moderator` and `admin`), stock provider settings, distribution visibility and categories.
- Jobs: `cleanup-purge` (15 min; also restores `owner_banned` items after a temporary ban ends), `trust-levels` (24 h), `hot-score-decay` (1 h), `download-events-prune` (24 h, 90 days), configured under `ModerationJobs`.

## Stock (ex-marketplace)

Anonymous-friendly (`X-Studio-Install` id plus per-IP limits; signed-in users get per-account quota where a provider's scope is `account`). Contract: `web/packages/api-client/src/stock.ts`.

| endpoint | notes |
| --- | --- |
| `GET /marketplace`, `GET /marketplace/sources/{source}/items[/{id}]`, `POST /marketplace/resolve`, `POST /marketplace/installs` | browse, link lookup and install for stock, SFX, Drift Assets and community items (see `docs/marketplace.md`). Stock ids are `base64url("provider:type:native")`; image installs finish inline, others run on the worker queue. `429 stock.quota_exceeded` carries `retryAfter` (+ `Retry-After`). A failed job refunds its slot |
| `GET /stock/files/{token}`, `/stock/media/{token}`, `/stock/sfx/files/{previews\|library}/{path}` | sealed download result, sealed preview relay, SFX audio (all Range-capable, no per-IP limiter) |

Catalog types: `video`, `photo`, `audio`, `music`, `greenscreen`. Providers appear only when configured:

| id | config | types |
| --- | --- | --- |
| `pexels` / `pexels_greenscreen` | `Stock:Providers:Pexels:ApiKey` | photo, video / greenscreen |
| `unsplash` | `Stock:Providers:Unsplash:AccessKey` | photo |
| `pixabay` / `pixabay_greenscreen` | `Stock:Providers:Pixabay:ApiKey` | photo, video / greenscreen |
| `jamendo` | `Stock:Providers:Jamendo:ClientId` | music |
| `freetouse` | on unless `Stock:Providers:Freetouse:Enabled=false` | music |
| `youtube`, `youtube_music`, `instagram`, `facebook`, `tiktok`, `vimeo`, `x`, `soundcloud` | on when yt-dlp is found: `Stock:Providers:Ytdlp:{Enabled,Path,CookiesFile,ExtractorArgs,PluginDirs,PotBaseUrl,ForceIPv6}` | video / audio (resolve links; YouTube also searches) |

Other settings (all under `Stock:`): `SearchCacheTtl` (7 days; provider responses are cached in memory and in the `provider_cache` table), `Jobs:{Workers,QueueCapacity,PerClientJobs,JobTimeout,FileTtl,MaxDownloadBytes,ResolveWorkers,ResolveTimeout}`, `Ffmpeg:{Path,ProbePath,AudioFormat}`, `Media:{SealKey,PreviewTtl,InternalUrl,Imgproxy:{Prefix,Key,Salt,Ttl}}` (set `SealKey`, otherwise sealed URLs die with the process; imgproxy is optional and receives only sealed relay links), `Sfx:Path` (directory with `sfx.json`, `library/`, `previews/`; reloaded when the file changes), `DriftAssets:{Repo,Release,BaseUrl,Interval}` (GitHub release `index.json` + `drift-assets.tar.gz`, verified against the index and mirrored into blobs; empty `Repo` disables it), `Expiry:Interval`. Quota defaults, enablement and order live in `provider_settings` (seeded once, edit the rows to retune); `asset_categories` and `sfx_categories` hide, relabel or reorder categories. Jobs: `stock-expiry` (releases expired result blobs for the blob GC, prunes the quota ledger and cache) and `drift-assets-sync`. `RateLimiting:StockWritePermitLimit/StockWriteWindow` limit `POST /marketplace/resolve|installs`.

## Drift AI Recipes

`GET /recipes` lists the recipes from `recipes.json` in `Recipes:Path` (built by CutWire-Ansible `scripts/build-recipes.py`, mounted read-only; re-read when the file changes). With no path, no index or an empty index it returns `available: false` and the web section shows "coming soon". `GET /recipes/files/{path}` serves only the zips, MP4s and WebP posters the current index names (Range-capable, no per-IP limiter); media names carry a content key and are `immutable`, zips are cached for an hour with the zip's sha256 as ETag. No database tables.

## Security headers

`Api/Http/SecurityHeaders.cs` sets CSP, HSTS, COOP/CORP and friends per route class (SPA, API, byte routes), configurable under `SecurityHeaders` (set `CspReportOnly=true` to trial a policy; violations post to `/api/v1/csp-report`). See `../docs/security.md`.

## Run (dev)

```sh
podman run -d --rm --name studio-pg -p 127.0.0.1:5432:5432 \
  -e POSTGRES_USER=studio -e POSTGRES_PASSWORD=studio -e POSTGRES_DB=studio \
  docker.io/library/postgres:17-alpine
dotnet run --project src/CutWire.Studio.Api   # http://localhost:8087, migrations apply on startup
podman stop studio-pg
```

Configuration is standard ASP.NET (appsettings + env vars, `__` as separator): `ConnectionStrings__Default`, `Storage__BlobRoot`, `PublicUrl`, `Database__AutoMigrate`, `Jobs__Enabled`, `BlobGc__Retention`, `RateLimiting__PermitLimit`, `Spa__Root`, `ASPNETCORE_URLS`, `DriftClient__Keys__0` (HMAC key for signed Drift requests, see `../docs/marketplace.md`), `Synth__PublicUrl` (CutWire Synth origin, empty disables the integration), `Auth__Clients__Synth__Secret` (client secret for the `synth` OIDC client), `Stock__Sfx__CachePath` (SFX peaks and hashes cache file; empty keeps them in memory), `Recipes__Path` (Drift AI Recipes folder; empty disables the section). Auth, email and OAuth settings (`Auth__*`, `Email__Smtp__*`) are described in `docs/auth.md`.

Outside Development the app refuses to start without `Stock__Media__SealKey` (32+ chars), a non-default DB password, a real `AllowedHosts` and OpenIddict certificates; `Security__AllowInsecureDefaults=true` opts out for local runs. Trusted reverse proxies: `ForwardedHeaders__KnownProxies__0`, `ForwardedHeaders__KnownNetworks__0` (CIDR). See `../docs/security.md`.

NuGet restore is locked (`packages.lock.json`): after changing a package version run `dotnet restore --force-evaluate` and commit the lock files.

In Development the SPAs are served from `../web/dist` (found by walking up from the content root); `Spa__Root` overrides this.

## Test

```sh
export DOCKER_HOST=unix:///run/user/$UID/podman/podman.sock
export TESTCONTAINERS_RYUK_DISABLED=true   # if Ryuk fails under rootless podman
dotnet test
```

`dotnet test` runs on Microsoft.Testing.Platform (`global.json`). Integration tests start `postgres:17-alpine` via Testcontainers. `OpenApiTests` regenerates `openapi.json` (consumed by `web/packages/api-client`); it needs no database:

```sh
dotnet test --project tests/CutWire.Studio.IntegrationTests --filter-class '*OpenApiTests'
```

## Migrations

```sh
dotnet tool restore
dotnet ef migrations add <Name> -p src/CutWire.Studio.Infrastructure -s src/CutWire.Studio.Api -o Persistence/Migrations
```

## Publish

```sh
dotnet publish src/CutWire.Studio.Api -c Release -r linux-x64 -o out
```

Produces a self-contained single-file `CutWire.Studio.Api` (about 58 MB) with `web/dist/**` embedded when it exists (Release builds; `-p:EmbedSpa=false` to skip). `appsettings.json` is written next to it and is optional if everything is supplied by environment variables.

## Adding an app host

Add an `AppHost(prefix, dir, headers)` to `AppHostRegistry.Default` (`Api/Spa/AppHost.cs`). Each gets SPA fallback for extensionless paths, `index.html` as `no-cache`, and `assets/*` as immutable. `/api`, `/connect`, `/mcp` and `/files` never fall back.
