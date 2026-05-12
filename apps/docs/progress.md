# UNDI — Progress Tracker

**Plan:** [plan-001.md](plan-001.md)

## Status

| Phase | Description | Status |
|---|---|---|
| 0 | Repo scaffold | ✅ Done |
| 1 | Supabase schema + seed | 🟨 In progress |
| 2 | Python OCR service | ⬜ Not started |
| 3 | .NET API | ⬜ Not started |
| 4 | Next.js frontend | ⬜ Not started |
| 5 | Docker + deploy | ⬜ Not started |
| 6 | Smart onboarding import | ⬜ Not started |

## Phase 0 cycles

| Cycle | Description | Status |
|---|---|---|
| — | git init + scaffold | ✅ |

**Notes:**
- Host port 5000 conflicts with macOS AirPlay Receiver → API mapped to `5050:5000` (container still 5000).
- All three services pass `/health` via `docker compose up` (gate met).
- Local Python is 3.9; OCR service runs Python 3.13 inside Docker per plan.

## Phase 1 cycles

| Cycle | Description | Status |
|---|---|---|
| 1.1 | Core schema migration | ✅ |
| 1.2 | EF Core DbContext | ✅ |
| 1.3 | Roster seed from teacher images | ⬜ |

**Cycle 1.1 notes:**
- Migration: `supabase/migrations/001_init.sql` — 9 tables, explicit ON DELETE on every FK, NOT NULL on every required FK (8 columns), `confidence` range check, `rosak_reason_matches_status` invariant, GIN indexes on `candidates.groups`/`aliases`, `candidate_eligible_for_category()` helper (`cardinality()` + `@>`, `LANGUAGE sql STABLE`), `set_updated_at()` trigger using `clock_timestamp()` (so timestamps advance within a single tx — `moddatetime`/`now()` does not).
- Tests: `supabase/tests/001_init_test.sql` — 110 pgTAP assertions, all green against ephemeral docker `postgres:16` + `postgresql-16-pgtap`.
- Test harness: stub `auth.users` schema + drop `profiles.id` FK locally so `throws_ok` for `profiles.role` fires the CHECK rather than the FK. Real Supabase keeps the FK. `_chk_fixture` temp table provides parent rows for `§4b`/`§4c`/`§10b` so CHECK violations fire instead of `not_null_violation`.
- Architecture review (opus) caught 3 blockers pre-RED: missing explicit ON DELETE per FK, missing `confidence` range check, `rosak_reason_matches_status` invariant. All resolved in REFACTOR pass 1.
- Code review (haiku) pass 1 flagged FK nullability debt as `[REFACTOR]` — resolved in REFACTOR pass 2 (8 columns tightened to NOT NULL). REVIEW pass 2 returned `APPROVED`.
- `categories.template_id` is RESTRICT not CASCADE (avoids impossible chain with `ballot_cells.category_id` RESTRICT).
- REFACTOR pass 3 (no-defer policy): added 4 Phase 3/4 hot-path indexes — partial `ballot_cells (ballot_id) where status='needs_review'`, `audit_log (cell_id)`, `audit_log (actor_id, created_at desc)`, `categories (template_id, display_order)`. Rewrote `confidence` CHECK to `between 0 and 1`. Added `rosak_reason` trigger-condition doc comment block in migration.

**Cycle 1.2 notes:**
- Project layout split: `apps/api/UNDI.Api/` (web SDK, `RootNamespace`/`AssemblyName = UNDI.Api`) + `apps/api/UNDI.Api.Tests/` (xUnit) + `apps/api/UNDI.Api.sln`. Architect-recommended (opus, pre-RED).
- Packages: `Microsoft.EntityFrameworkCore 10.0.7`, `Npgsql.EntityFrameworkCore.PostgreSQL 10.0.1`. **No `Microsoft.EntityFrameworkCore.Design`** — Supabase migrations stay source of truth; `dotnet ef migrations add` is intentionally not runnable. XML doc on `ApplicationDbContext` documents this guardrail.
- Test harness: `Testcontainers.PostgreSql 4.11.0` + `Respawn 7.0.0`. `PostgresFixture` (collection fixture) spins `postgres:16-alpine`, stubs `auth.users`, applies `supabase/migrations/001_init.sql` verbatim (linked via csproj `<Content Include="..\..\..\supabase\migrations\001_init.sql" CopyToOutputDirectory="PreserveNewest" />`). 4 integration tests + helper tests use Respawn between cases.
- Tests: 27 facts across 4 files — `DbContextRegistrationTests` (2), `EntityMappingTests` (14, pure model-metadata), `PostgresIntegrationTests` (7, roundtrip), `EligibilityHelperTests` (4, strict + permissive group filter).
- Helper signature: `GetEligibleCandidatesAsync(Guid categoryId, Guid electionId, GroupPolicy policy, CancellationToken)`. Strict path calls `candidate_eligible_for_category(uuid, uuid)` via `FromSqlInterpolated` — DB stays single source of truth for the rule. Permissive path: plain LINQ `Where(c => c.ElectionId == electionId)`. Both `AsNoTracking`. Plan §"CYCLE 1.2" sketch was `(categoryId)` only — added `electionId` parameter to keep query bounded; recorded as architect-signed-off.
- Enums (7 total, all snake_case to match schema CHECK values): `ElectionStatus`, `GroupPolicy`, `BallotStatus`, `BallotCellStatus`, `RosakReason`, `AuditAction`, `ProfileRole`. Custom `SnakeCaseEnumConverter<T>` (regex `([A-Z][a-z]+|[A-Z]+(?=[A-Z]|$))`) registered per-enum in `ConfigureConventions`. PascalCase ↔ snake_case round-trip verified by `BallotCell_Status_RoundtripsAsString` + `BallotCell_RosakReason_RoundtripsAsString` integration tests.
- BallotCell triple-FK to Candidate (`SuggestedCandidate`, `OverrideCandidate`) configured with `.WithMany()` no-inverse — no reverse collections on `Candidate`. Same pattern on `AuditLog` (`FromCandidate`, `ToCandidate`).
- `updated_at` columns on `Election`, `Candidate`, `Category`, `Ballot`, `BallotCell`: `[DatabaseGenerated(DatabaseGeneratedOption.Computed)]` + fluent `.ValueGeneratedOnAddOrUpdate()` defence-in-depth. Trigger (`set_updated_at()` + `clock_timestamp()`) owns the column; EF reads but never writes.
- REFACTOR pass 1 (no-defer): reviewer flagged `AuditLog.Action: string` and `Profile.Role: string` as type-safety drift vs the other 5 enums — both promoted to enums (`AuditAction`, `ProfileRole`) and added to `SnakeCaseEnumConverter` registration. `IEntityTypeConfiguration<T>` extracted per entity into `Persistence/Configurations/` (9 files); `OnModelCreating` body collapsed to `ApplyConfigurationsFromAssembly`. Dropped `HasDefaultValue(BallotCellStatus.NeedsReview)` — schema `default 'needs_review'` is the single source. REVIEW pass 2 returned APPROVED.
- Reviewer pass 1 also emitted a false [BLOCKER] claiming tests were missing — rejected (file paths verified, 27 facts confirmed; reviewer did not drill into `Persistence/` subdirectory). REVIEW pass 2 prompt explicitly listed the test paths to prevent recurrence.
- Gate: `dotnet test` from `apps/api/` → `Passed: 27, Failed: 0` against `postgres:16-alpine` via Testcontainers.

## Phase 2 cycles

| Cycle | Description | Status |
|---|---|---|
| 2.1 | Honorific normalizer | ⬜ |
| 2.2 | Gemini client contract | ⬜ |
| 2.3 | POST /ocr endpoint | ⬜ |
| 2.4 | Error responses | ⬜ |
| 2.5 | MLOps metrics | ⬜ |

## Phase 3 cycles

| Cycle | Description | Status |
|---|---|---|
| 3.1 | Exact + alias match | ⬜ |
| 3.2 | Honorific + diacritic normalize | ⬜ |
| 3.3 | Fuzzy match | ⬜ |
| 3.4 | Phonetic match | ⬜ |
| 3.5 | Multi-match ambiguity | ⬜ |
| 3.6 | Group eligibility pre-filter | ⬜ |
| 3.7 | Confidence routing | ⬜ |
| 3.8 | Group violation routing | ⬜ |
| 3.9 | Job queue + ballot processor | ⬜ |
| 3.10 | REST endpoints | ⬜ |

## Phase 4 cycles

| Cycle | Description | Status |
|---|---|---|
| 4.1 | Auth | ⬜ |
| 4.2 | Election setup | ⬜ |
| 4.3 | Candidate management | ⬜ |
| 4.4 | Ballot upload | ⬜ |
| 4.5 | Review queue | ⬜ |
| 4.6 | Tally dashboard | ⬜ |

## Phase 5 cycles

| Cycle | Description | Status |
|---|---|---|
| — | Docker + deploy | ⬜ |

## Phase 6 cycles

| Cycle | Description | Status |
|---|---|---|
| 6.1 | Excel/CSV roster import | ⬜ |
| 6.2 | Word/PDF template import | ⬜ |
| 6.3 | Image → VLM extraction | ⬜ |
| 6.4 | Confirmation UI | ⬜ |
