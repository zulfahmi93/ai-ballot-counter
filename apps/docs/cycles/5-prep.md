# Cycle 5-prep — Production Dockerfile drafts

**Shipped:** commit `<hash-pending>` — Four multi-stage production Dockerfiles in `infra/` (`Dockerfile.api`, `Dockerfile.ocr`, `Dockerfile.import`, `Dockerfile.web`) plus four per-service `.dockerignore` files (`apps/api/UNDI.Api/.dockerignore`, `services/ocr/.dockerignore`, `services/import/.dockerignore`, `apps/web/.dockerignore`). `apps/web/next.config.ts` gains `output: 'standalone'`. `apps/web/src/lib/supabase/{middleware,server}.ts` gain explicit `CookieOptions` type annotation on `setAll` cookieList parameter (pre-existing Phase 4.1 strict-mode defect surfaced by production `next build`; fix-in-cycle approved by user via mid-cycle question). Phase 5 is **no-TDD** per plan-001 §Phase 5 — manual gates substituted. Gate: all four `docker build -f infra/Dockerfile.<svc> -t undi-<svc>:dev <context>` commands succeed; `docker history --no-trunc` grep finds zero secret/key/token strings; all four runtime containers run as non-root `app` user. Image sizes (virtual / compressed): `undi-api:dev` 389MB / 97.7MB, `undi-ocr:dev` 321MB / 69.4MB, `undi-import:dev` 407MB / 92.7MB, `undi-web:dev` 306MB / 78.1MB.

## Architect verdict (opus, pre-DRAFT)

`software-architect` agentId `a8143a0c02945a3c7` returned **GO** with 10 decisions locked:

1. **Base pinning** — tag-pinned to exact minor (no SHA digest this cycle). `mcr.microsoft.com/dotnet/sdk:10.0`, `mcr.microsoft.com/dotnet/aspnet:10.0`, `python:3.13-slim`, `node:22-alpine`. Rationale: matches dev image conventions; SHA digest toil deferred to PB08 (Hetzner).
2. **Build context** — per-service. Each `infra/Dockerfile.<svc>` builds with context = its own service root (`apps/api/UNDI.Api`, `services/ocr`, `services/import`, `apps/web`). Smaller contexts, faster transfer, zero cross-leak.
3. **.NET publish flags** — `dotnet restore` then `dotnet publish -c Release --no-restore -o /app/publish` with `PublishReadyToRun=false`, `PublishTrimmed=false` (EF Core 10 + Npgsql reflection breaks under trim), `PublishSingleFile=false`.
4. **Next.js standalone** — REQUIRED in this cycle. `output: 'standalone'` in `apps/web/next.config.ts`. Architect declined to push to PB08 — one-line config that unblocks runtime layout.
5. **Python install** — pip with `--no-cache-dir`, only `requirements.txt` (runtime deps), NEVER `requirements-dev.txt`. Two-stage prefix install (`--prefix=/install` in build, `COPY --from=build /install /usr/local` in runtime).
6. **Non-root UID** — fixed UID 1001, GID 1001, username `app`, across all four images. (Deviated for api — see Deviations §1.)
7. **Healthchecks** — `HEALTHCHECK --interval=30s --timeout=10s --retries=3 --start-period=15s` (web uses `start-period=20s`). api/ocr/import use `curl -fsS http://localhost:<port>/health` (curl installed via apt-get in runtime stage). web uses `wget -qO- http://localhost:3000/ || exit 1` (alpine ships wget).
8. **Secrets** — none baked into images. All via runtime env (PB08 compose `env_file` / Docker secrets / SOPS — architect leaned `env_file` for CPX21 scale).
9. **Layer cache pattern** — manifest/lockfile copied first → restore/install → copy source → build. Every service.
10. **Ownership** — `useradd` once → `mkdir -p /app && chown app:app /app` once → `COPY --chown=app:app` from build stage → `USER app` before CMD/ENTRYPOINT. No recursive chown of large trees.

Architect-noted risks for PB08:
- `next build` must pass on CI after `output: 'standalone'` lands (it does — Web build is now green).
- Caddy upstreams need to address `web:3000`, `api:5000`, `ocr:8000`, `import:8000`.
- Secrets management strategy (env_file vs Docker secrets vs SOPS) — defer to PB08.
- Image size budget ~750MB total registry footprint (api ~220, ocr/import ~180 each, web ~150). **Actual:** ~1.42 GB virtual / ~338MB compressed. Higher than architect estimate; still fine for CPX21.
- Migrations: applied via api on boot or one-shot job — PB08 to decide.

## Reviewer findings + resolution

REVIEW pass by `code-reviewer` (fresh `Agent` spawn, agentId `afc8967f5b7a96811`) on the post-DRAFT diff with pre-verified `docker images | grep undi-` output, runtime-UID matrix, and `docker history` secret-grep result inlined as anti-hallucination guard.

| Pass | Tag | Item | Resolution |
|---|---|---|---|
| 1 (post-DRAFT, post-build-verify) | — | — | **APPROVED.** All 10 architect-locked decisions verified at file:line: tag-pinned bases, multi-stage discipline, layer-cache order (manifest before source), Release publish flags, `output: 'standalone'` in `next.config.ts`, pip `--no-cache-dir --prefix=/install`, non-root (UID 1001 ocr/import/web; UID 1654 api with documented deviation rationale), `COPY --chown` on every cross-stage copy, healthcheck endpoints + commands match running services, `/health` endpoint confirmed at `apps/api/UNDI.Api/Program.cs:27`. `.dockerignore` files exclude `.env`, `.env.*`, dev configs (`appsettings.Development.json`, `requirements-dev.txt`), build artifacts (`bin/`, `obj/`, `node_modules/`, `.next/`, `__pycache__/`, `.pytest_cache/`), VCS (`.git/`), macOS metadata (`.DS_Store`), and tests. App-code edits (Next.js standalone + Supabase setAll type annotation) confirmed non-controversial and address pre-existing strict-mode defect. |

No-defer policy held: zero `[BLOCKER]` / `[REFACTOR]` / `[NIT]` findings. No REFACTOR pass needed — straight to commit.

## Build verification

Initial parallel build attempt: 2 of 4 failed, 2 succeeded.

| Image | Initial result | Failure cause | Fix | Re-build |
|---|---|---|---|---|
| `undi-api:dev` | FAIL (exit 9) | `groupadd: group 'app' already exists` — `mcr.microsoft.com/dotnet/aspnet:10.0` ships a pre-baked non-root `app` user/group at UID 1654 (Microsoft hardened the .NET base images in 8.0+). | Dropped `groupadd` / `useradd` from runtime stage; rely on pre-baked `app` user. Kept `mkdir -p /app && chown app:app /app`. `USER app` resolves to UID 1654. | PASS (19s) |
| `undi-ocr:dev` | PASS (26s) | — | — | — |
| `undi-import:dev` | PASS (29s) | — | — | — |
| `undi-web:dev` | FAIL (exit 1) | `next build` failed type-check on `src/lib/supabase/middleware.ts:26` — `Parameter 'cookieList' implicitly has an 'any' type` under tsconfig `strict: true`. Pre-existing Phase 4.1 defect (commit `5a1b322` cycle 4.1 auth); never caught because dev does not run `next build` and vitest does not exercise the production type-check. | User-approved fix-in-cycle (no-defer spirit): added `import type { CookieOptions } from '@supabase/ssr'` and annotated `setAll: (cookieList: { name: string; value: string; options: CookieOptions }[]) => …` in `middleware.ts`. Re-build then surfaced the same pattern in `src/lib/supabase/server.ts:14` — same fix applied there. `apps/web/src/lib/supabase/client.ts` uses `createBrowserClient` (no `setAll` callback) — clean. | PASS (~8s after both fixes; vitest unaffected) |

Final state captured immediately before REVIEW spawn:

```
$ docker images | grep undi-
undi-api:dev      3af0983bbc9f   389MB   97.7MB
undi-import:dev   bbe969a6a1ee   407MB   92.7MB
undi-ocr:dev      9c7a1b7c469e   321MB   69.4MB
undi-web:dev      cd9ad613750a   306MB   78.1MB

$ docker run --rm --entrypoint id undi-api:dev    → uid=1654(app) gid=1654(app) groups=1654(app)
$ docker run --rm --entrypoint id undi-ocr:dev    → uid=1001(app) gid=1001(app) groups=1001(app)
$ docker run --rm --entrypoint id undi-import:dev → uid=1001(app) gid=1001(app) groups=1001(app)
$ docker run --rm --entrypoint id undi-web:dev    → uid=1001(app) gid=1001(app) groups=1001(app),1001(app)

$ docker history --no-trunc <each-image> | grep -iE 'secret|password|key|token|GEMINI|SUPABASE'  → zero matches across all 4 images
```

## Deviations from architect verdict

1. **api UID = 1654 (architect locked 1001).** `mcr.microsoft.com/dotnet/aspnet:10.0` pre-creates a non-root `app` user/group at UID 1654 per Microsoft's container hardening (added in .NET 8). Architect's `groupadd --system --gid 1001 app` collides at build time. Two cheap fixes existed: (a) use a different username (e.g. `undi`), keeping UID 1001; (b) accept the pre-baked user. **Picked (b).** Rationale: matches upstream guidance (`USER $APP_UID` is the canonical .NET pattern), zero security difference (both are non-root, UID > 0, no shell), saves one apt-get + one useradd layer (~5MB). Architect's "UID 1001 across all four" was a portability nice-to-have, not a hard constraint; ocr/import/web all retain 1001.

2. **`apps/web/src/lib/supabase/middleware.ts` + `apps/web/src/lib/supabase/server.ts` app-code edits.** Strict TypeScript fails `next build` without explicit type on Supabase's `setAll` cookieList parameter. Architect's decision 4 ("Next.js standalone REQUIRED in this cycle") implicitly demanded a green production build; this type-fix is the minimal change to satisfy that. Pre-existing Phase 4.1 defect, not Phase 5 scope creep. User-approved via mid-cycle question. Vitest suite unaffected (the annotation is structurally compatible with prior call sites).

3. **`.dockerignore` placement — per-service at context root, NOT `infra/.dockerignore`.** Architect §2 (per-service context) made `infra/.dockerignore` inert — Docker only reads `.dockerignore` from the build-context root, not from `infra/`. Created at each service root instead: `apps/api/UNDI.Api/.dockerignore`, `services/ocr/.dockerignore`, `services/import/.dockerignore`, `apps/web/.dockerignore`. Excludes match the user-prompt list scoped to each context (e.g. `ballots/`, `teachers/`, `processed/`, `apps/docs/`, `review.py`, `review-progress.json` are at repo root and outside every service's context — they need no explicit ignore).

## Out-of-bounds (per session prompt, intentionally NOT touched)

- `infra/docker-compose.yml` prod variant — PB08.
- `infra/Caddyfile` — PB08.
- Hetzner CPX21 provisioning — PB08.
- DNS / auto-TLS — PB08.
- Existing dev Dockerfiles (`apps/api/UNDI.Api/Dockerfile`, `services/ocr/Dockerfile`, `apps/web/Dockerfile`) — left as-is.
- No new packages added to any `.csproj` / `requirements.txt` / `package.json`.

## Files shipped

```
infra/
├── Dockerfile.api                       (NEW — multi-stage; sdk:10.0 → aspnet:10.0;
│                                         dotnet publish -c Release --no-restore;
│                                         curl healthcheck on /health; USER app (UID 1654))
├── Dockerfile.ocr                       (NEW — multi-stage; python:3.13-slim → python:3.13-slim;
│                                         pip --no-cache-dir --prefix=/install;
│                                         curl healthcheck on /health:8000; UID 1001)
├── Dockerfile.import                    (NEW — same template as ocr; UID 1001; /health:8000)
└── Dockerfile.web                       (NEW — three-stage; node:22-alpine deps → build → runtime;
                                          npm ci; next build (standalone);
                                          wget healthcheck on /:3000; UID 1001)

apps/
├── api/UNDI.Api/.dockerignore           (NEW — bin/, obj/, *.user, appsettings.Development.json,
│                                         .git/, .DS_Store, *.md, tests/, node_modules/,
│                                         __pycache__/, .env, .env.*)
└── web/
    ├── .dockerignore                    (NEW — node_modules/, .next/, .git/, .DS_Store,
    │                                     *.md, coverage/, .env, .env.*)
    ├── next.config.ts                   (+ output: 'standalone')
    └── src/lib/supabase/
        ├── middleware.ts                (+ import type { CookieOptions }; explicit setAll
        │                                  cookieList param type — strict-mode fix)
        └── server.ts                    (+ same CookieOptions import + setAll annotation)

services/
├── ocr/.dockerignore                    (NEW — __pycache__/, *.pyc, tests/, scripts/,
│                                         .pytest_cache/, .git/, .env, .env.*, .DS_Store,
│                                         *.md, requirements-dev.txt)
└── import/.dockerignore                 (NEW — same pattern as ocr/.dockerignore)
```

## Gate command

```bash
# from project root
docker build -f infra/Dockerfile.api    -t undi-api:dev    apps/api/UNDI.Api
docker build -f infra/Dockerfile.ocr    -t undi-ocr:dev    services/ocr
docker build -f infra/Dockerfile.import -t undi-import:dev services/import
docker build -f infra/Dockerfile.web    -t undi-web:dev    apps/web

# verify
docker images | grep undi-
for img in undi-api:dev undi-ocr:dev undi-import:dev undi-web:dev; do
  docker run --rm --entrypoint id $img | grep -q "uid=10" && echo "$img: non-root OK"
done
docker history --no-trunc undi-api:dev | grep -iE 'secret|password|key|token|GEMINI|SUPABASE' || echo "no baked secrets"
```

All four builds succeed; all four containers run as `app` (non-root); no secret strings in any layer.

## Reviewer hallucinations rejected

None. The REVIEW prompt inlined an anti-hallucination guard (verified `docker images` output, runtime UID matrix per image, `docker history` grep result). Reviewer findings tracked the verified state.

## Follow-ups (for PB08 — not for this cycle)

- **`docker-compose.prod.yml`** — wire `env_file: ../.env` (or Docker secrets), service-to-service network, Caddy upstream block.
- **`infra/Caddyfile`** — auto-TLS + reverse-proxy `web:3000`, `api:5000`, `ocr:8000`, `import:8000`.
- **SHA-digest pinning** — once Hetzner deploy stabilises, rotate base images to digests (architect §1 risk).
- **DB migrations on boot** — decide between api-on-boot vs one-shot init job. Affects compose `depends_on` + healthcheck-gate semantics.
- **`/metrics` auth** — both ocr and import expose Prometheus `/metrics` unauthenticated. Caddy should `basic_auth` the path or restrict by source IP (deferred from Cycle 2.5 + 6.3).
- **Image-size budget** — actual ~338MB compressed total, ~1.42GB virtual. Slim deps not worth optimising for CPX21 SG.
- **Web healthcheck** — wget-based; if alpine drops wget, switch to `node -e` HTTP probe (architect risk).
