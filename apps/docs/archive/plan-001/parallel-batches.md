# Parallel Batch Orchestration (PB01 → PB08)

Single canonical source for all remaining cycles (3.7 → 6.4). Each batch
groups cycles that can run in parallel sessions. User pastes one prompt block
per fresh `/clear` session.

---

## How to use

1. Identify the current batch from the summary table below.
2. For each session in that batch, open a separate terminal / Claude Code
   instance and run `/clear` to start fresh.
3. Paste the session's prompt block (everything between `BEGIN PROMPT` and
   `END PROMPT`) verbatim.
4. Wait for the session to commit + hash-fill. Sub-orchestrator returns a
   ≤ 200-word report.
5. **Do not start the next batch** until every session in the current batch
   reports success and `git log --oneline` shows the expected commits.

Each session prompt is self-contained — it tells the sub-orchestrator to read
the files it needs, spawn its own architect / RED / GREEN / REVIEW / REFACTOR
sub-agents via `Agent`, commit, and report back.

`Agent` tool is reliably available at the top level of a fresh Claude Code
session, so pasting these prompts at top level works around the master →
sub-agent propagation bug documented in `AUTONOMOUS_RUN_STATUS.md`.

---

## Common contract (applies to every session)

Every sub-orchestrator prompt below implies the following rules. Sub-agents
read them from `.claude/CYCLE_PLAYBOOK.md` so they are not repeated inline.

- **Reviewer separation is mandatory.** REVIEW phase MUST be performed by a
  fresh `code-reviewer` sub-agent spawned via the `Agent` tool. The
  orchestrator must NEVER review its own GREEN diff. If `Agent` is
  unavailable, STOP and write `AUTONOMOUS_RUN_STATUS.md`.
- **Commit authorization is granted** for this multi-session run. The
  CLAUDE.md "never auto-commit" rule is overridden for these prompts.
- **One commit per cycle + one hash-fill commit.** Cycle commit stages
  explicit files (NEVER `git add -A`); hash-fill commit updates
  `apps/docs/archive/plan-001/progress.md` + `apps/docs/archive/plan-001/plan-001.md §"Cycle follow-ups"` as
  needed.
- **Architect gate.** Every cycle's plan-001 entry carries an
  `Architecture review:` field. `required` → spawn `software-architect`
  (opus) BEFORE RED, paste verdict into cycle notes. `deferred to X.Y` →
  read X.Y's verdict, treat as load-bearing. `none` → skip.
- **Mandatory reads** in order: `CLAUDE.md`, `.claude/CYCLE_PLAYBOOK.md`,
  the cycle's section in `apps/docs/archive/plan-001/plan-001.md`, then cycle-specific files
  listed inline.
- **Cycle notes** go to `apps/docs/cycles/<X.Y>.md` per playbook
  §"Progress + cycle-notes format".
- **Progress row** in `apps/docs/archive/plan-001/progress.md` gets the cycle hash + link to
  `cycles/X.Y.md` in the hash-fill commit.
- **Commits include the trailer:**
  `Co-Authored-By: Claude Opus 4.7 (1M context) <noreply@anthropic.com>`
- **Max 3 REFACTOR passes.** If reviewer still `NEEDS FIX` after 3, STOP
  and write `AUTONOMOUS_RUN_STATUS.md`.
- **No push, no force-push, no destructive ops.** Period.

---

## Batch summary

| Batch | Sessions | Wall-time hint | Notes |
|---|---|---|---|
| **PB01** | 3.7 ‖ 4.1 ‖ 6.1 | 60–90 min | All start at `b5f492a`. No file overlap. |
| **PB02** | 3.8 ‖ 6.2 ‖ 6.3 | 45–75 min | 3.8 inherits 3.7 verdict; 6.2 inherits 6.1 verdict. |
| **PB03** | 3.9 ‖ 5-prep | 90–120 min | 3.9 is most complex cycle in Phase 3. |
| **PB04** | 3.10 | 60–90 min | Locks REST contract for Phase 4 + 6.4. Includes bulk-categories endpoint. |
| **PB05** | 4.2 | 30–45 min | Solo: validates fetcher pattern against real 3.10 DTOs. |
| **PB06** | 4.3 ‖ 4.4 ‖ 6.4 | 45–75 min | Disjoint Next.js routes. |
| **PB07** | 4.5 ‖ 4.6 | 45–60 min | Review queue + tally. |
| **PB08** | 5-deploy | 60–90 min | docker-compose prod + Caddy + Hetzner. |

Critical path = 7 cycles. Serial would be 14. ~50% wall-time saved.

---

## File ownership map (conflict avoidance)

| Cycle | Primary directories | New top-level files |
|---|---|---|
| 3.7 | `apps/api/UNDI.Api/Matching/`, `Persistence/Enums/` | `RoutingService.cs`, `BallotCellStatus.cs`, `RosakReason.cs` |
| 3.8 | `apps/api/UNDI.Api/Matching/` | `GroupCheck.cs` |
| 3.9 | `apps/api/UNDI.Api/Jobs/`, `Ocr/`, `Matching/` | `BallotJob.cs`, `BallotJobQueue.cs`, `BallotProcessor.cs`, `IOcrClient.cs` etc. |
| 3.10 | `apps/api/UNDI.Api/Endpoints/`, `Services/`, `Program.cs` | `BallotService.cs`, `TallyService.cs`, endpoint files |
| 4.1 | `apps/web/middleware.ts`, `apps/web/lib/`, `apps/web/app/login/` | `supabase.ts`, `useSession.ts` |
| 4.2 | `apps/web/app/elections/`, `lib/api.ts` (foundation) | `ElectionForm.tsx` |
| 4.3 | `apps/web/app/elections/[id]/candidates/`, components | `CandidateTable.tsx`, `TagInput.tsx` |
| 4.4 | `apps/web/app/elections/[id]/upload/` | `useBallotUpload.ts` |
| 4.5 | `apps/web/app/elections/[id]/review/`, components | `ReviewQueue.tsx`, `RosakBadge.tsx` |
| 4.6 | `apps/web/app/elections/[id]/tally/` | `TallyChart.tsx` |
| 5-prep | `infra/Dockerfile.api`, `Dockerfile.ocr` | Dockerfiles only |
| 5-deploy | `infra/docker-compose.yml`, `Caddyfile`, deploy scripts | prod compose, Caddyfile |
| 6.1 | `services/import/` (new dir) | `roster_xlsx.py`, `POST /import/roster` |
| 6.2 | `services/import/` | `template_docx.py`, `template_pdf.py`, `POST /import/template` |
| 6.3 | `services/import/` | `image_vlm.py`, `POST /import/image-template` |
| 6.4 | `apps/web/app/import/` | `CategoryConfirmTable.tsx` |

PB01: no overlap (3 distinct stacks).
PB02: 3.8 `Matching/` vs 6.2/6.3 `services/import/` — disjoint.
PB06: 4.3/4.4 share `apps/web/lib/api.ts` extension only (append new query hooks, no rewrite of existing). 6.4 lives in `app/import/` — disjoint.
PB07: 4.5/4.6 share `lib/api.ts` extension only.

---

# PB01 — three parallel sessions

Entry state: `git log` HEAD = `b5f492a`. `dotnet test → 58 passed`.

## Session A — Cycle 3.7 (Confidence routing + threshold calibration)

BEGIN PROMPT

You are the Cycle 3.7 orchestrator for UNDI. Confidence routing + production threshold calibration + rosak_reason docstring mirror. Fresh context. Run ARCHITECT (required) → RED → GREEN → REVIEW (fresh `code-reviewer` sub-agent) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization is given for this run. Reviewer separation mandatory — spawn fresh `code-reviewer` via `Agent` for REVIEW. If `Agent` is unavailable, STOP and write `AUTONOMOUS_RUN_STATUS.md`.

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md` — especially §"Architect gate", §"Reviewer separation", §"Reviewer hallucination guard".
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 3.7" + §"Cycle follow-ups" rows targeting 3.7.
4. `apps/docs/archive/plan-001/cycles/3.3.md`, `cycles/3.4.md`, `cycles/3.5.md` — calibration follow-up context.
5. `apps/api/UNDI.Api/Matching/` (full directory).
6. `apps/api/UNDI.Api/Persistence/Entities/BallotCell.cs`.
7. `apps/api/UNDI.Api/Persistence/Enums/` — verify `BallotCellStatus.cs` + `RosakReason.cs` shapes vs schema.
8. `supabase/migrations/001_init.sql` lines 120–160 — schema check constraint is authoritative for `rosak_reason` + `status` enum values.

Architecture review: **REQUIRED (opus)**. Spawn `software-architect` BEFORE RED. Verdict ≤ 400 words, `GO`/`NO-GO`. Lock:

- `RoutingService` public shape, location, DI lifetime.
- `BallotCellStatus` enum values + layout (must match `001_init.sql:148`).
- `RosakReason` enum values (must match `001_init.sql:150-152`).
- `MatchingOptions` knobs: `AcceptConfidenceFloor` (default `0.85m`), `PhoneticConfidenceFloor` (default `0.75m`), `PhoneticFuzzyMinConfidence` (default `FuzzyThreshold`).
- Routing-table shape for the REFACTOR pass (`IReadOnlyDictionary<(MatchType, bool, bool), …>`).
- `RoutingService.cs` XML-doc comment mirroring `001_init.sql:125-138` rosak_reason trigger conditions verbatim.

NO-GO → STOP + STATUS.md.

RED (`sonnet` — `dotnet-expert`): plan-001 lines 717–727's `[Theory]` verbatim:

```csharp
[Theory]
[InlineData(0.90, "Exact",    false, false, "Accepted")]
[InlineData(0.70, "Fuzzy",    false, false, "NeedsReview")]
[InlineData(0.50, "Fuzzy",    false, false, "NeedsReview")]
[InlineData(0.0,  "NoMatch",  false, false, "Rosak:NoMatch")]
[InlineData(0.0,  "NoMatch",  true,  false, "Rosak:Illegible")]
[InlineData(0.0,  "NoMatch",  false, true,  "Rosak:MultiName")]
[InlineData(0.80, "Ambiguous",false, false, "NeedsReview")]
public void Route_ExpectedStatus(decimal conf, string matchType, bool rosak, bool multiName, string expected) { … }
```

GREEN (`sonnet` — `dotnet-expert`): `RoutingService.Route(MatchResult, bool rosak, bool multiName) → (BallotCellStatus, RosakReason?)` per plan-001 line 729. Priority order: `rosak` → `multiName` → `NoMatch` → `Ambiguous` → `Confidence ≥ AcceptConfidenceFloor` → else NeedsReview.

Also wire `PhoneticConfidenceFloor` + `PhoneticFuzzyMinConfidence` into `Matcher.cs` step-4 (3.4/3.5 follow-ups). Pin behaviour: raise `FuzzyThreshold = 0.95m` and verify phonetic-only hits at 0.75 still publish (no collateral drop).

REVIEW (fresh `code-reviewer` via `Agent`, sonnet): plan-001 line 731 checklist + verify enum values match schema exactly + verify rosak_reason docstring is present + verify 3.3/3.4/3.5 calibration follow-up rows are marked **Resolved** in plan-001 §"Cycle follow-ups". Anti-hallucination guard: include `ls apps/api/UNDI.Api/Matching/` + `grep -n "RosakReason\|BallotCellStatus" apps/api/UNDI.Api/Persistence/Enums/` in REVIEW prompt body.

REFACTOR (`sonnet` — `dotnet-expert`): extract static routing table per architect-locked shape; `Route(…)` becomes thin dispatcher.

Embedded follow-ups (ship in THIS cycle):
- 3.3 production threshold calibration — architect picks the final `FuzzyThreshold` / `PublishConfidenceFloor` / `AcceptConfidenceFloor` values; mark plan-001 row **Resolved** with cycle hash.
- 3.4/3.5 `PhoneticConfidenceFloor` + `PhoneticFuzzyMinConfidence` knobs — pin via tests.
- 1.1 rosak_reason routing-service docstring mirror — mark 3.7-portion **Resolved**.

Gate: ~58 baseline + 7 Theory rows + 2 pinning tests ≈ **67 passed**. Confirm exact count in report.

Commit (subject ≤ 50 chars):

```
feat(api): cycle 3.7 — confidence routing
```

Stage: `apps/api/UNDI.Api/Matching/RoutingService.cs`, `MatchingOptions.cs`, `Matcher.cs`, `Persistence/Enums/BallotCellStatus.cs`, `RosakReason.cs`, `Program.cs`, `apps/api/UNDI.Api.Tests/Matching/RoutingServiceTests.cs`, `MatcherTests.cs`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/3.7.md`, `apps/docs/archive/plan-001/plan-001.md`. Drop unchanged files.

After cycle commit: `git rev-parse --short HEAD` → fill row 3.7 in `progress.md` + mark 3 follow-up rows **Resolved** in plan-001 → hash-fill commit `docs(progress): fill cycle 3.7 commit hash`.

Out of bounds: no EF migrations, no Channel/BackgroundService (3.9), no REST (3.10), no Python changes.

STOP conditions: architect NO-GO; 3 REFACTOR passes without APPROVED; `dotnet test` fails for non-RED reason; enum cannot align with schema constraint.

Final report (≤ 200 words): files modified, architect agent ID + verdict, gate count, two commit hashes, confirmation of three follow-ups marked Resolved, deviations.

END PROMPT

---

## Session B — Cycle 4.1 (Next.js auth)

BEGIN PROMPT

You are the Cycle 4.1 orchestrator for UNDI. Next.js + Supabase auth. Fresh context. Run ARCHITECT (required) → RED → GREEN → REVIEW (fresh `code-reviewer`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization is given. Reviewer separation mandatory — fresh `code-reviewer` via `Agent`. If `Agent` unavailable, STOP + `AUTONOMOUS_RUN_STATUS.md`.

This cycle is parallel-safe with Cycle 3.7 (different stack, different files). Do not touch `apps/api/` or `services/`.

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 4.1" (lines 834–849) + §"Phase 4" preamble.
4. `apps/web/` — full directory inventory; identify whether Next.js 16 is already scaffolded (if not, scaffold per Phase 0).
5. `apps/web/package.json` — confirm Supabase JS SDK + TanStack Query installed; install if missing (`@supabase/ssr`, `@supabase/supabase-js`, `@tanstack/react-query`).
6. `.env` at repo root — Supabase keys (`NEXT_PUBLIC_SUPABASE_URL`, `NEXT_PUBLIC_SUPABASE_ANON_KEY`); if missing, STOP + STATUS.md with the missing keys named.

Architecture review: **REQUIRED (opus — Supabase auth + middleware pattern, security-sensitive)**. Spawn `software-architect` BEFORE RED. Verdict ≤ 400 words, `GO`/`NO-GO`. Lock:

- Supabase client split: `lib/supabase/server.ts` vs `lib/supabase/client.ts` (RSC vs client).
- `middleware.ts` matcher pattern — which routes require auth.
- Session refresh strategy (Supabase `@supabase/ssr` cookie pattern).
- `useSession` hook shape + TanStack Query integration.
- Redirect-loop guard — `/login` vs `/auth/callback` exemption from middleware.
- Magic-link flow: `signInWithOtp` redirect URL, callback handler at `/auth/callback`.
- Test strategy — Vitest + React Testing Library; mock Supabase or hit a test Supabase project?

NO-GO → STOP + STATUS.md.

RED (`haiku` — `react-expert`): plan-001 lines 838–843 verbatim. Use Vitest (or whichever runner architect locks) + React Testing Library:

```typescript
test('unauthenticated → redirected to /login');
test('magic link login → lands on /elections');
```

If Vitest infra missing, scaffold it as part of RED (architect verdict prescribes scope).

GREEN (`sonnet` — `react-expert`):
- `lib/supabase/server.ts` + `lib/supabase/client.ts` (per architect split).
- `middleware.ts` with matcher pattern.
- `app/login/page.tsx` with `signInWithOtp` form.
- `app/auth/callback/route.ts` handler.
- `lib/hooks/useSession.ts`.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-001 line 846 checklist + redirect-loop guard + session-refresh correctness + middleware matcher excludes `/auth/callback` + magic-link redirect URL config + cookie security flags (`httpOnly`, `secure`, `sameSite`). Anti-hallucination guard: include `cat apps/web/middleware.ts` + `grep -rn "supabase" apps/web/lib/` in REVIEW prompt.

REFACTOR (`sonnet` — `react-expert`): loading skeleton on `/login`, error toast on login failure, extract email-input zod schema.

Gate: new test suite green; assume ~3 new tests pass (the two specified + redirect-loop guard).

Commit (subject ≤ 50 chars):

```
feat(web): cycle 4.1 — supabase auth
```

Stage: `apps/web/middleware.ts`, `apps/web/lib/supabase/server.ts`, `lib/supabase/client.ts`, `lib/hooks/useSession.ts`, `app/login/page.tsx`, `app/auth/callback/route.ts`, `apps/web/package.json`, `apps/web/package-lock.json` (or pnpm-lock.yaml), `apps/web/__tests__/auth.test.tsx` (or wherever architect locks), `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/4.1.md`.

Hash-fill commit: `docs(progress): fill cycle 4.1 commit hash`.

Out of bounds: no `apps/api/`, no `services/`, no REST API calls (no 3.10 surface yet), no other Phase 4 cycles.

STOP conditions: Supabase keys absent from `.env`; architect NO-GO; 3 REFACTOR passes without APPROVED; `npm test` fails for non-RED reason.

Final report (≤ 200 words): files modified, architect agent ID + verdict, lib choices (e.g. `@supabase/ssr` vs custom), gate count, two commit hashes, deviations.

END PROMPT

---

## Session C — Cycle 6.1 (Excel/CSV roster import)

BEGIN PROMPT

You are the Cycle 6.1 orchestrator for UNDI. Excel/CSV roster import — Python service. Fresh context. Run ARCHITECT (required) → RED → GREEN → REVIEW (fresh `code-reviewer`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization is given. Reviewer separation mandatory — fresh `code-reviewer` via `Agent`. If `Agent` unavailable, STOP + STATUS.md.

This cycle is parallel-safe with 3.7 and 4.1 (Python + new service directory). Do not touch `apps/`.

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 6.1" (lines 983–999) + §"Phase 6" preamble.
4. `services/ocr/main.py` and `services/ocr/models.py` — Python service pattern + Pydantic models (you will mirror this in the new import service).
5. `services/ocr/pyproject.toml` (or `requirements.txt`) — current Python deps.
6. `supabase/migrations/001_init.sql` — `candidates` table shape (your output JSON must round-trip into this table later via a .NET endpoint).

Architecture review: **REQUIRED (opus — file format contract + roster import pipeline shape)**. Spawn `software-architect` BEFORE RED. Verdict ≤ 400 words, `GO`/`NO-GO`. Lock:

- Service location: `services/import/` (new) vs extension of `services/ocr/`. Recommendation: new service to keep concerns separate.
- FastAPI app skeleton: `services/import/main.py` + Pydantic models in `services/import/models.py`.
- File format contract: `extract_roster_from_file(path: str | bytes, mime: str) → list[Candidate]`.
- `Candidate` Pydantic shape — must include `full_name: str`, `aliases: list[str]`, `groups: list[str]` (free-text tags), per CLAUDE.md "no hardcoded gender" rule.
- Groups inference rule — from column headers (e.g. `Gender` column with values `M`/`F` → `groups=["M"]` or `["F"]`); architect locks the inference algorithm.
- CSV fallback path — auto-detect via mime / extension; UTF-8 + BOM stripping.
- Duplicate detection — by normalized `full_name` (lower + strip diacritics, reuse the Cycle 2.1 normalizer if importable, or duplicate the rule).
- Endpoint shape: `POST /import/roster` accepts multipart file, returns `{candidates: [...], duplicates: [...], errors: [...]}` (preview before commit).
- Dependencies to add: `openpyxl`, optionally `chardet` for CSV.

NO-GO → STOP + STATUS.md.

RED (`haiku` — `python-expert`): plan-001 lines 987–993 verbatim:

```python
def test_xlsx_extract_candidates():
    result = extract_roster_from_file("tests/fixtures/sample.xlsx")
    assert all("full_name" in c for c in result)
    assert all(isinstance(c.get("groups", []), list) for c in result)
```

Add additional facts:
- `test_csv_extract_with_bom` — UTF-8 BOM stripped, parses cleanly.
- `test_groups_inferred_from_gender_column` — column "Gender" → `groups=["M"]` or `["F"]`.
- `test_duplicate_detection` — two rows with same normalized name → flagged in `duplicates`.

Create test fixtures under `services/import/tests/fixtures/`: `sample.xlsx`, `sample_bom.csv`, `sample_dupes.xlsx`. Use `openpyxl` to programmatically generate xlsx fixtures in a `conftest.py` (don't commit binary blobs).

GREEN (`sonnet` — `python-expert`): per plan-001 line 995. `services/import/main.py`, `models.py`, `roster.py` (extraction logic). Wire `POST /import/roster` returning preview JSON.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-001 line 997 checklist + groups inference vs hardcoded gender (CLAUDE.md rule) + BOM handling + duplicate detection + Pydantic validation errors are surfaced (not 500s). Anti-hallucination guard: include `ls services/import/` + `head -50 services/import/main.py` in REVIEW prompt.

REFACTOR (`sonnet` — `python-expert`): preview-before-commit semantics — `POST /import/roster?preview=true` returns the parse result without writing; subsequent confirm step (out of scope here) actually persists. Document the contract in cycle notes.

Gate: ~4 new tests pass; existing `services/ocr/` tests still pass.

Commit (subject ≤ 50 chars):

```
feat(import): cycle 6.1 — xlsx roster import
```

Stage: `services/import/main.py`, `services/import/models.py`, `services/import/roster.py`, `services/import/pyproject.toml`, `services/import/tests/`, `services/import/conftest.py`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/6.1.md`. Update `infra/docker-compose.yml` if a new container is added (architect locks).

Hash-fill commit: `docs(progress): fill cycle 6.1 commit hash`.

Out of bounds: no .NET API, no React, no `services/ocr/` modifications beyond reading.

STOP conditions: architect NO-GO; 3 REFACTOR passes without APPROVED; `pytest` fails for non-RED reason; Python 3.13 unavailable in test env.

Final report (≤ 200 words): files modified, architect agent ID + verdict, deps added, gate count, two commit hashes, deviations.

END PROMPT

---

# PB02 — three parallel sessions

Entry state: PB01 fully committed. `git log` shows 3.7 + 4.1 + 6.1 (each with hash-fill).

## Session A — Cycle 3.8 (Group violation routing)

BEGIN PROMPT

You are the Cycle 3.8 orchestrator for UNDI. Group violation routing (permissive mode). Fresh context. Run RED → GREEN → REVIEW (fresh `code-reviewer`) → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory. If `Agent` unavailable, STOP + STATUS.md.

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 3.8" (lines 737–763).
4. `apps/docs/archive/plan-001/cycles/3.7.md` — architect verdict locked here. 3.8 inherits.
5. `apps/api/UNDI.Api/Matching/RoutingService.cs` (post-3.7 impl).
6. `apps/api/UNDI.Api/Matching/GroupFilterService.cs`.
7. `apps/api/UNDI.Api/Persistence/Enums/GroupPolicy.cs`.

Architecture review: deferred to Cycle 3.7. Do NOT spawn architect — read 3.7's verdict from `cycles/3.7.md`. The verdict may have pinned `GroupCheck` shape; if not, implementer picks a reasonable shape.

RED (`sonnet` — `dotnet-expert`): plan-001 lines 745–756 verbatim — three `[Fact]`s covering Permissive `NeedsReview`, Strict `Rosak:GroupViolation`, and a happy-path `GroupCheck.Ok()` regression pin. Add the 3.7 Theory (7 InlineData rows) as a regression suite (just confirm it still passes — do not duplicate).

GREEN (`sonnet` — `dotnet-expert`): extend `RoutingService.Route(...)` to accept `GroupCheck` + `GroupPolicy`. Priority: rosak → multiName → groupCheck.Violated → 3.7 logic.

```csharp
public readonly record struct GroupCheck(bool Violated, string? RequiredGroup, string[]? CandidateGroups)
{
    public static GroupCheck Ok() => new(false, null, null);
    public static GroupCheck Violation(string requiredGroup, string[] candidateGroups)
        => new(true, requiredGroup, candidateGroups);
}
```

(Adjust shape per 3.7 architect verdict.)

REVIEW (fresh `code-reviewer` via `Agent`, sonnet): plan-001 line 761 + verify Strict path comment explains "only fires on empty-groups candidates that slipped through pre-filter" + 7 prior Theory rows still pass + GroupCheck immutability. Anti-hallucination guard: include `grep -n "GroupCheck\|GroupPolicy" apps/api/UNDI.Api/Matching/` in REVIEW prompt.

REFACTOR (`sonnet` — `dotnet-expert`): merge 3.7 + 3.8 into single `Route(MatchResult, GroupCheck, GroupPolicy, bool rosak, bool multiName)` overload. Keep 3.7 three-arg overload as thin shim (or delete if no caller — plan-001 line 763 implies merge).

Gate: 3.7 gate count + 3 new facts. Use exact 3.7 gate count from `cycles/3.7.md` as baseline.

Commit (subject ≤ 50 chars):

```
feat(api): cycle 3.8 — group violation routing
```

Stage: `apps/api/UNDI.Api/Matching/RoutingService.cs`, `Matching/GroupCheck.cs`, `apps/api/UNDI.Api.Tests/Matching/RoutingServiceTests.cs`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/3.8.md`.

Hash-fill commit: `docs(progress): fill cycle 3.8 commit hash`.

Out of bounds: no EF, no Channel/BackgroundService/IOcrClient (3.9), no REST (3.10).

STOP conditions: 3.7 verdict missing GroupCheck guidance AND implementer cannot defend chosen shape against reviewer; 3 REFACTOR passes without APPROVED.

Final report (≤ 200 words): files modified, `GroupCheck` shape chosen, gate count, two commit hashes, deviations.

END PROMPT

---

## Session B — Cycle 6.2 (Word/PDF template import)

BEGIN PROMPT

You are the Cycle 6.2 orchestrator for UNDI. Word/PDF template (categories) import — Python service. Fresh context. Run RED → GREEN → REVIEW (fresh `code-reviewer`) → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory. If `Agent` unavailable, STOP + STATUS.md.

Parallel-safe with 3.8 and 6.3 (different files in `services/import/`).

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 6.2" (lines 1003–1019).
4. `apps/docs/archive/plan-001/cycles/6.1.md` — architect verdict locked there. 6.2 inherits.
5. `services/import/main.py`, `models.py`, `roster.py` (post-6.1 impl).

Architecture review: deferred to Cycle 6.1. Do NOT spawn architect — read 6.1's verdict. The verdict locked the import-pipeline shape; you extend with template parsing.

RED (`haiku` — `python-expert`): plan-001 lines 1009–1013 verbatim:

```python
def test_docx_extract_categories():
    cats = extract_categories_from_file("tests/fixtures/sample.docx")
    assert all("title" in c for c in cats)
    assert all("required_group" in c for c in cats)  # can be null
```

Add facts:
- `test_pdf_extract_categories_fallback` — pdfplumber path on a sample PDF.
- `test_group_hint_in_parentheses_parsed` — e.g. `"Ketua Kelas (Lelaki)"` → `required_group="Lelaki"`.
- `test_no_group_hint_defaults_null` — `"President"` → `required_group=None`.

Programmatically generate fixtures in `conftest.py` (use `python-docx` for docx, `reportlab` or similar for pdf).

GREEN (`sonnet` — `python-expert`): per plan-001 line 1015. `services/import/template.py`. Wire `POST /import/template` returning `{categories: [...]}`.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-001 line 1017 checklist + null default + PDF fallback + heading-vs-table detection + group-hint regex robustness. Anti-hallucination guard: include `head -50 services/import/template.py` in REVIEW prompt.

REFACTOR (`sonnet` — `python-expert`): unified MIME-type detection — single `POST /import/auto` that dispatches to roster vs template based on detected content; or keep separate endpoints, architect decides at review time.

Gate: 6.1 gate count + 4 new tests.

Commit (subject ≤ 50 chars):

```
feat(import): cycle 6.2 — docx/pdf template
```

Stage: `services/import/template.py`, `services/import/main.py`, `services/import/models.py`, `services/import/pyproject.toml`, `services/import/tests/`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/6.2.md`.

Hash-fill commit: `docs(progress): fill cycle 6.2 commit hash`.

Out of bounds: no .NET, no React, no `services/ocr/`, no VLM (that's 6.3).

STOP conditions: 6.1 verdict not in `cycles/6.1.md` (must wait until PB01 committed); `pdfplumber` or `python-docx` install fails.

Final report (≤ 200 words): files modified, deps added, gate count, two commit hashes, deviations.

END PROMPT

---

## Session C — Cycle 6.3 (Image → VLM categories)

BEGIN PROMPT

You are the Cycle 6.3 orchestrator for UNDI. Image of blank ballot → VLM category extraction (Gemini). Fresh context. Run ARCHITECT (required) → RED → GREEN → REVIEW (fresh `code-reviewer`) → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory. If `Agent` unavailable, STOP + STATUS.md.

Parallel-safe with 3.8 and 6.2 (different file in `services/import/`; both inherit 6.1 pipeline shape).

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 6.3" (lines 1023–1040).
4. `apps/docs/archive/plan-001/cycles/6.1.md`.
5. `services/import/` (post-6.1 + 6.2-architect tree).
6. `services/ocr/gemini_client.py` — existing Gemini integration pattern.
7. `ballots/b-00001.jpeg` — test fixture for the gate.

Architecture review: **REQUIRED (opus + `llm-architect` — VLM prompt schema + accuracy gate threshold)**. Spawn `software-architect` (opus) AND `llm-architect` (opus) BEFORE RED. Verdict ≤ 500 words, `GO`/`NO-GO`. Lock:

- Gemini model choice — `gemini-3.1-flash-lite` (per CLAUDE.md tech stack) vs a stronger model for VLM. Architect picks; if upgrade needed, document cost delta.
- Prompt template — "List all voting categories in this ballot image. For each: title, required_group (any classification label visible, e.g. Lelaki/Perempuan/Sedan/SUV/null if none). Return JSON: [{title, required_group}]". Refine per `llm-architect` recommendation.
- JSON schema enforcement — use Gemini's JSON mode + Pydantic validation; reject + retry on schema violation.
- Accuracy gate threshold — plan-001 says "< 3 categories" triggers partial; architect locks the exact threshold and whether to also gate on per-category confidence.
- `partial: true` response semantics — when low confidence, return partial extraction + flag for human review.
- Test strategy — use real Gemini against `ballots/b-00001.jpeg` (network test, marked with `@pytest.mark.real_gemini`); plus mock-based unit tests.
- Accuracy tracking metric — `ai-engineer` adds a counter to `services/ocr/metrics.py` (or `services/import/metrics.py`) for category-extraction accuracy.

NO-GO → STOP + STATUS.md.

RED (`sonnet` — `python-expert`): plan-001 lines 1027–1034 verbatim:

```python
def test_image_extract_categories(real_gemini):
    cats = extract_categories_from_image("ballots/b-00001.jpeg")
    assert len(cats) >= 5
    assert all("title" in c for c in cats)
    assert all("required_group" in c for c in cats)
```

Add unit tests:
- `test_mock_gemini_returns_valid_schema` — mock returns valid JSON, parsed correctly.
- `test_mock_gemini_returns_invalid_json_retries` — first call returns malformed JSON, second succeeds.
- `test_low_confidence_returns_partial_flag`.

GREEN (`sonnet` — `python-expert` + `llm-architect`): `services/import/image_vlm.py`. Wire `POST /import/image-template` (multipart file → categories JSON).

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-001 line 1038 + accuracy gate + null default + confidence threshold + retry on schema violation. Anti-hallucination guard: include `head -60 services/import/image_vlm.py` + `grep -n "gemini" services/import/` in REVIEW prompt.

REFACTOR (`sonnet` — `python-expert`): `partial: true` semantics on low confidence; `ai-engineer` (spawn separately) adds OTel counter for accuracy. Cross-link to Cycle 2.5 metrics shape.

Gate: real_gemini test passes against `ballots/b-00001.jpeg` (≥ 5 categories); mock tests pass deterministically.

Commit (subject ≤ 50 chars):

```
feat(import): cycle 6.3 — VLM image extract
```

Stage: `services/import/image_vlm.py`, `services/import/main.py`, `services/import/models.py`, `services/import/pyproject.toml`, `services/import/tests/`, `services/import/metrics.py` (if added), `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/6.3.md`.

Hash-fill commit: `docs(progress): fill cycle 6.3 commit hash`.

Out of bounds: no .NET, no React, no `services/ocr/` modifications beyond reading.

STOP conditions: Gemini API key absent from `.env`; architect NO-GO; real_gemini test cannot reach ≥ 5 categories on the fixture (calibrate prompt; if still failing after 3 prompt iterations, STOP + STATUS.md with prompt log).

Final report (≤ 200 words): files modified, both architect agent IDs + verdicts, Gemini model used, gate count, two commit hashes, deviations.

END PROMPT

---

# PB03 — two parallel sessions

Entry state: PB02 fully committed. `git log` shows 3.8 + 6.2 + 6.3 (each with hash-fill).

## Session A — Cycle 3.9 (Job queue + ballot processor + RosterIndex precompute)

BEGIN PROMPT

You are the Cycle 3.9 orchestrator for UNDI. Most complex cycle in Phase 3 — job queue, BackgroundService, IOcrClient, Polly retry, RosterIndex precompute. Fresh context. Run ARCHITECT (required) → RED → GREEN → REVIEW (fresh `code-reviewer`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory. If `Agent` unavailable, STOP + STATUS.md.

Allocate ~2× the wall-time of a typical 3.x cycle. Architect verdict is load-bearing for 3.10.

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 3.9" (lines 767–791).
4. `apps/docs/archive/plan-001/cycles/3.7.md`, `cycles/3.8.md` — routing contract you call.
5. `apps/api/UNDI.Api/Matching/` (full).
6. `apps/api/UNDI.Api/Persistence/Entities/` (full); identify `Ballot`, `BallotCell`, and whether `BallotJob` already exists.
7. `apps/api/UNDI.Api.Tests/Persistence/PostgresFixture.cs` (or equivalent Testcontainers pattern from Cycle 1.2).
8. `services/ocr/main.py`, `gemini_client.py`, `models.py` — Python `/ocr` contract you call.
9. `supabase/migrations/001_init.sql` — find `ballots` + any `ballot_jobs` table.

Architecture review: **REQUIRED (opus — Channel + BackgroundService design, retry policy, scope lifetime)**. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 500 words, `GO`/`NO-GO`. Lock:

- `IOcrClient` interface (`PostAsync(OcrRequest) → Task<OcrResponse>`) + DI lifetime (singleton with `IHttpClientFactory`).
- `OcrRequest` DTO — `imageUrl`, `categories`, `ballotValues` (pre-filtered candidates via `GroupFilterService`).
- `BallotJob` shape — DB-persisted (new EF migration) vs in-memory only. Architect picks.
- `Channel<BallotJob>` — bounded vs unbounded; producer/consumer cardinality.
- `BackgroundService` per-job scope creation (scoped `DbContext`).
- Retry policy — `Polly` resilience pipeline. `OcrNetworkError` → retry 3×; `OcrQuotaError` → no retry, set Ballot.Error.
- Concurrent job safety — at-most-once consumption guarantee.
- `BallotProcessingMetrics` — mirrors `services/ocr/metrics.py` label schema via OTel.
- **RosterIndex precompute (3.3/3.4/3.5 follow-up)** — internal `IndexedCandidate[]` with precomputed normalized names + DM codes. `Matcher.Match(string, RosterIndex)` consumes precomputed; per-call overload still builds internally. Cycle 3.1 equivalence test is the regression pin.

NO-GO → STOP + STATUS.md.

RED (`haiku` — `dotnet-expert`): plan-001 lines 773–784 verbatim — two `[Fact]`s covering happy-path processing + `OcrQuotaError` → `BallotStatus.Error`. Use Testcontainers Postgres (reuse Cycle 1.2's `PostgresFixture`).

Add facts:
- Precompute spy test — `RosterIndex.Build(roster)` precomputes normalized names + DM codes; spy `Normalizer.Prepare` call count equals `roster.Count + sum(aliases)` (Build) + 1 (Match input).
- `OcrNetworkError` retry test — mock fails twice then succeeds; ballot status `Done`.

GREEN (`sonnet` — `dotnet-expert`): per plan-001 line 787. `Channel<BallotJob>` + `BackgroundService`; per-category `GroupFilterService.GetEligibleCandidates(category, candidates, policy)`; `Matcher.Match` (using precomputed `RosterIndex`); `RoutingService.Route(matchResult, groupCheck, policy, rosak, multiName)`; persist `BallotCell` rows; `SaveChangesAsync`.

Exception paths: `OcrQuotaError` / post-retry `OcrNetworkError` → `Ballot.Status = Error` + populated `ErrorMessage`; unexpected exception → swallow + log + `Status = Error`.

REVIEW (fresh `code-reviewer` via `Agent`, sonnet): plan-001 line 789 + retry rule correctness + per-category `GetEligibleCandidates` call site + per-job scope + Cycle 3.1 regression pin still green + plan-001 §"Cycle follow-ups" row for "RosterIndex precompute" marked **Resolved**. Anti-hallucination guard: include `docker ps` excerpt + `dotnet test --logger "console;verbosity=normal"` showing Testcontainers fixture URL.

REFACTOR (`sonnet` — `dotnet-expert`): Polly retry policy formalised; batch cell insert (single `SaveChangesAsync`); `BallotProcessingMetrics` OTel counters mirror `services/ocr/metrics.py`.

Gate: 3.8 gate + ~2 main facts + ~2 spy/retry tests + ~2 REFACTOR pinning tests ≈ **76–78 passed**.

Commit (subject ≤ 50 chars):

```
feat(api): cycle 3.9 — ballot processor
```

Stage: `apps/api/UNDI.Api/Matching/RosterIndex.cs`, `Matcher.cs`, `GroupFilterService.cs`, `apps/api/UNDI.Api/Ocr/IOcrClient.cs`, `OcrClient.cs`, `OcrRequest.cs`, `OcrResponse.cs`, `OcrError.cs`, `apps/api/UNDI.Api/Jobs/BallotJob.cs`, `BallotJobQueue.cs`, `BallotProcessor.cs`, `BallotProcessingMetrics.cs`, `apps/api/UNDI.Api/UNDI.Api.csproj`, `Program.cs`, `apps/api/UNDI.Api.Tests/Jobs/BallotProcessorTests.cs`, `apps/api/UNDI.Api.Tests/Matching/MatcherTests.cs`, `supabase/migrations/` (new migration if `BallotJob` is DB-persisted), `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/3.9.md`, `apps/docs/archive/plan-001/plan-001.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 3.9 commit hash`.

Out of bounds: no REST endpoints (3.10); no Python OCR changes; no React.

STOP conditions: Docker daemon down; Cycle 3.1 regression pin broken and not recoverable in 3 REFACTOR passes; architect NO-GO.

Final report (≤ 200 words): files, architect agent ID + verdict, Polly version, gate count, two commit hashes, confirmation precompute follow-up Resolved.

END PROMPT

---

## Session B — Cycle 5-prep (Dockerfile drafts)

BEGIN PROMPT

You are the Cycle 5-prep orchestrator for UNDI. Pre-deploy preparation: draft `Dockerfile.api` and `Dockerfile.ocr`. No deploy yet — that's PB08. Fresh context. No TDD per Phase 5; substitute manual gates. Run ARCHITECT (required) → DRAFT → REVIEW (fresh `code-reviewer`) → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory. If `Agent` unavailable, STOP + STATUS.md.

Parallel-safe with 3.9 (different stack, different files in `infra/`).

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"Phase 5" (lines 965–974).
4. `apps/api/UNDI.Api/UNDI.Api.csproj` — confirm .NET 10 LTS + dependencies.
5. `services/ocr/pyproject.toml` (or `requirements.txt`) — Python 3.13 deps.
6. `services/import/pyproject.toml` (if 6.1 created it) — import service deps.
7. `infra/docker-compose.yml` (dev) — current container setup pattern.

Architecture review: **REQUIRED (opus — Dockerfile multi-stage best practices + base image security)**. Spawn `software-architect` BEFORE drafts. Verdict ≤ 400 words, `GO`/`NO-GO`. Lock:

- `Dockerfile.api` — multi-stage with `mcr.microsoft.com/dotnet/sdk:10.0` build, `mcr.microsoft.com/dotnet/aspnet:10.0` runtime. Trim/PublishReadyToRun flags. Non-root user. Healthcheck endpoint.
- `Dockerfile.ocr` — base `python:3.13-slim`. Multi-stage build with uv or pip. Non-root user. Healthcheck.
- `Dockerfile.import` (if 6.1 created the import service) — same pattern as ocr.
- `Dockerfile.web` — Next.js 16 standalone output; `node:22-alpine` runtime.
- `.dockerignore` — exclude `bin/`, `obj/`, `node_modules/`, `__pycache__/`, `.env`, `ballots/`, `teachers/`, `processed/`, `.git/`.
- Base image pinning by SHA digest? (Architect decides; tag-only is acceptable for now if pinned to specific minor.)

NO-GO → STOP + STATUS.md.

DRAFT (`haiku` — `devops-engineer`): write the Dockerfiles + `.dockerignore`. Build each locally to confirm:

```bash
docker build -f infra/Dockerfile.api -t undi-api:dev .
docker build -f infra/Dockerfile.ocr -t undi-ocr:dev .
# (and import + web if applicable)
```

Capture image sizes + final user UID. Document in cycle notes.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): base image versions match plan-001 stack table; non-root user; no secrets baked in; `.dockerignore` excludes `.env`, `ballots/`, `teachers/`, `processed/` per CLAUDE.md "data rules". Anti-hallucination guard: include `docker images | grep undi-` output in REVIEW prompt.

REFACTOR (`sonnet` — `devops-engineer`): multi-stage optimization — separate build vs publish vs runtime stages. Layer caching for `dotnet restore` / `pip install`. Healthcheck commands.

Gate: all Dockerfiles build successfully locally; image sizes documented; no secrets in layers (run `docker history --no-trunc <image>` to verify).

Commit (subject ≤ 50 chars):

```
chore(infra): cycle 5-prep — dockerfile drafts
```

Stage: `infra/Dockerfile.api`, `Dockerfile.ocr`, `Dockerfile.import` (if exists), `Dockerfile.web`, `.dockerignore`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/5-prep.md`.

Hash-fill commit: `docs(progress): fill cycle 5-prep commit hash`.

Out of bounds: no `docker-compose.yml` prod changes (that's PB08); no Caddyfile; no Hetzner deploy; no DNS.

STOP conditions: architect NO-GO; any Dockerfile fails to build locally and cannot be fixed in 2 REFACTOR passes.

Final report (≤ 200 words): Dockerfiles drafted, image sizes, base images chosen, gate (build success), two commit hashes, deviations.

END PROMPT

---

# PB04 — solo session

Entry state: PB03 fully committed. `git log` shows 3.9 + 5-prep (each with hash-fill).

## Session A — Cycle 3.10 (REST endpoints + bulk-categories)

BEGIN PROMPT

You are the Cycle 3.10 orchestrator for UNDI. REST endpoints — last cycle in Phase 3, locks the contract Phase 4 + 6.4 consume. Fresh context. Run ARCHITECT (required) → RED → GREEN → REVIEW (fresh `code-reviewer`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory. If `Agent` unavailable, STOP + STATUS.md.

**SCOPE EXTENSION:** plan-001 §"CYCLE 3.10" lists 10 endpoints; this run adds an 11th — `POST /api/elections/{id}/categories/bulk` — consumed by Cycle 6.4 (Smart onboarding confirmation UI). See "Bulk categories addendum" below.

Allocate generous wall-time. Architect verdict locks REST surface used by all of Phase 4.

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 3.10" (lines 795–826) AND §"CYCLE 6.4" (lines 1044–1059) for the bulk-categories consumer.
4. `apps/docs/archive/plan-001/cycles/3.7.md`, `cycles/3.8.md`, `cycles/3.9.md` — domain contracts your endpoints surface.
5. `apps/api/UNDI.Api/` — full directory.
6. `apps/api/UNDI.Api/Program.cs` — current Minimal API root.
7. `apps/api/UNDI.Api/Persistence/ApplicationDbContext.cs`.
8. `supabase/migrations/001_init.sql` — schema your endpoints read/write.

Architecture review: **REQUIRED (opus — REST surface contract used by all of Phase 4 + 6.4)**. Spawn `software-architect` BEFORE RED. Verdict ≤ 500 words, `GO`/`NO-GO`. Lock:

- URL conventions — plural resources per plan-001 lines 815–826.
- DTO shape per endpoint — request + response. Phase 4 React relies on this; document it formally in the cycle notes.
- Status code policy — 200 / 201 (Location) / 202 (ballotId) / 204 / 207 (bulk partial) / 404 / 422.
- Error response — RFC 9457 problem details vs custom.
- Auth — Supabase JWT validation via JWKS; pattern for forwarding to Supabase Storage.
- Pagination shape for `GET /api/elections/{id}/review` — cursor vs offset; cursor recommended.
- Tally SQL — likely `SELECT category, candidate_name, COUNT(*) FROM ballot_cells WHERE status='accepted' GROUP BY …`.
- Service extraction (REFACTOR) — `BallotService` (upload + GET) + `TallyService` (aggregate + CSV).
- OpenAPI strategy — `Microsoft.AspNetCore.OpenApi` (net10.0 default) vs Swashbuckle.
- Supabase Storage upload — server-side proxy vs presigned URL returned to client. Architect picks.
- **Bulk-categories semantics** — all-or-nothing (return 201 + ids OR 422 with errors) vs partial success (return 207 with per-item status). Architect locks; default to all-or-nothing for simplicity unless 6.4 UX needs partial.

NO-GO → STOP + STATUS.md.

RED (`haiku` — `dotnet-expert`): plan-001 lines 801–805 verbatim, plus 404 cases, plus bulk-categories facts:

```csharp
[Fact] async Task UploadBallot_Returns202_WithBallotId();
[Fact] async Task GetCells_Returns200_WithCellsArray();
[Fact] async Task PatchCell_Accept_Returns204();
[Fact] async Task GetTally_OnlyCountsAcceptedCells();
[Fact] async Task GetTally_Returns200_WithCategoryGroups();
[Fact] async Task GetBallot_UnknownId_Returns404();
[Fact] async Task PatchCell_UnknownId_Returns404();
[Fact] async Task BulkCreateCategories_Returns201_WithIds();
[Fact] async Task BulkCreateCategories_EmptyList_Returns422();
[Fact] async Task BulkCreateCategories_DuplicateInBatch_HandledPerArchitectVerdict();
```

Use `WebApplicationFactory<Program>` with Testcontainers Postgres + seed.sql.

GREEN (`sonnet` — `dotnet-expert`): per plan-001 line 808. All 11 endpoints:

```
POST   /api/elections                                  → 201 {electionId}
GET    /api/elections/{id}                             → 200 {election, stats}
POST   /api/elections/{id}/candidates                  → 201 {candidateId}
DELETE /api/candidates/{id}                            → 204
POST   /api/elections/{id}/ballots                     → 202 {ballotId}        (enqueues 3.9 BallotJobQueue)
GET    /api/ballots/{id}                               → 200 {status, cells[]}
GET    /api/elections/{id}/review                      → 200 paginated NeedsReview + top-3
PATCH  /api/cells/{id}                                 → 204 (action: accept|override|confirm_rosak|review_accept)
GET    /api/elections/{id}/tally                       → 200 [{category, candidates:[{name,votes}]}]
GET    /api/elections/{id}/export                      → 200 text/csv
POST   /api/elections/{id}/categories/bulk             → 201 [{categoryId}]    (consumed by Cycle 6.4)
```

REVIEW (fresh `code-reviewer` via `Agent`, sonnet): plan-001 line 810 + 404 on unknown IDs + tally only counts `Accepted` + auth header on Storage upload + DTO shapes match architect verdict + all 11 endpoints exist + bulk-categories error path correct. Anti-hallucination guard: include `grep -rn "MapGet\|MapPost\|MapPatch\|MapDelete" apps/api/UNDI.Api/` in REVIEW prompt.

REFACTOR (`sonnet` — `dotnet-expert`): OpenAPI annotations on every endpoint (`.WithName(...).Produces<T>(...).ProducesProblem(...)`); extract `BallotService` + `TallyService`; verify `/openapi.json` reflects every endpoint.

### Bulk categories addendum

Endpoint: `POST /api/elections/{id}/categories/bulk`.

Request body shape (architect locks final names):

```json
{
  "categories": [
    { "title": "President", "required_group": null },
    { "title": "Ketua Kelas (Lelaki)", "required_group": "Lelaki" }
  ]
}
```

Response (success path):

```json
{ "categoryIds": ["uuid1", "uuid2"] }
```

Response (failure path) — depends on architect-locked semantics (all-or-nothing 422 vs partial 207). Bulk-validation errors must reference the input index.

Gate: 3.9 gate + ~10 endpoint facts ≈ **86–88 passed** (slightly higher than the plan-001 sketch's 83–85 due to bulk-categories).

Commit (subject ≤ 50 chars):

```
feat(api): cycle 3.10 — REST endpoints
```

Body cites 11 endpoints (including bulk-categories for 6.4).

Stage: `apps/api/UNDI.Api/Endpoints/` (whatever architect locks), `apps/api/UNDI.Api/Services/BallotService.cs`, `Services/TallyService.cs`, `Program.cs`, `apps/api/UNDI.Api/UNDI.Api.csproj`, `apps/api/UNDI.Api.Tests/Endpoints/`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/3.10.md`.

Hash-fill commit: `docs(progress): fill cycle 3.10 commit hash`.

Out of bounds: no Phase 4 React code; no Phase 5 deploy; no matching/routing changes.

STOP conditions: Supabase Storage credentials absent from `.env`; architect NO-GO; 3 REFACTOR passes without APPROVED.

Final report (≤ 200 words): files, architect agent ID + verdict, OpenAPI lib choice, gate count, two commit hashes, bulk-categories semantics chosen (all-or-nothing vs partial), deviations.

END PROMPT

---

# PB05 — solo session

Entry state: PB04 committed. REST contract locked. Architect verdict from 4.1 (PB01) locks Phase 4 fetcher pattern.

## Session A — Cycle 4.2 (Election setup + group policy)

BEGIN PROMPT

You are the Cycle 4.2 orchestrator for UNDI. Election setup form + group-policy toggle. Fresh context. Run RED → GREEN → REVIEW (fresh `code-reviewer`) → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory. If `Agent` unavailable, STOP + STATUS.md.

First Phase 4 cycle to consume real 3.10 REST contract. Validates the fetcher pattern locked by 4.1 architect. Solo session (no parallel) to avoid contention on `apps/web/lib/api.ts`.

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 4.2" (lines 852–867).
4. `apps/docs/archive/plan-001/cycles/4.1.md` — architect verdict locked fetcher + form pattern.
5. `apps/docs/archive/plan-001/cycles/3.10.md` — REST DTO for `POST /api/elections` (the cycle you're calling).
6. `apps/web/` — post-4.1 tree.
7. `apps/web/lib/supabase/client.ts` — for auth header on API calls.

Architecture review: deferred to Cycle 4.1. Do NOT spawn architect — read 4.1's verdict from `cycles/4.1.md`.

RED (`haiku` — `react-expert`): plan-001 lines 856–861 verbatim:

```typescript
test('ElectionForm renders name + group-policy toggle (strict/permissive)');
test('submit calls POST /api/elections');
test('invalid form shows zod errors');
```

Add facts:
- `test('group_policy default is strict')` — sane default per CLAUDE.md "strict pre-filters".
- `test('successful submit redirects to /elections/{id}')`.

GREEN (`sonnet` — `react-expert`): `app/elections/new/page.tsx` + `ElectionForm.tsx` (react-hook-form + zod); `useMutation` via TanStack Query; toast on success/error.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-001 line 865 + tooltip on group-policy explains strict vs permissive (citing CLAUDE.md domain rules) + zod error UX + auth header attached to POST + loading state on submit. Anti-hallucination guard: include `head -50 apps/web/app/elections/new/page.tsx` + `cat apps/web/lib/api.ts` in REVIEW prompt.

REFACTOR (`sonnet` — `react-expert`): extract `ElectionFormSchema` + `ElectionForm` from page; loading skeleton; disabled state during mutation.

Gate: 4.1 gate + 5 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 4.2 — election setup
```

Stage: `apps/web/app/elections/new/page.tsx`, `apps/web/components/ElectionForm.tsx`, `apps/web/lib/schemas/election.ts`, `apps/web/lib/api.ts` (extend with createElection mutation), `apps/web/__tests__/elections.test.tsx`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/4.2.md`.

Hash-fill commit: `docs(progress): fill cycle 4.2 commit hash`.

Out of bounds: no candidate management (4.3); no ballot upload (4.4); no review queue (4.5); no tally (4.6).

STOP conditions: 4.1 verdict missing fetcher pattern; 3.10 DTO for `POST /api/elections` does not match plan-001 §"CYCLE 3.10"; 3 REFACTOR passes without APPROVED.

Final report (≤ 200 words): files, gate count, two commit hashes, fetcher pattern confirmation (or deviation note).

END PROMPT

---

# PB06 — three parallel sessions

Entry state: PB05 committed. `apps/web/lib/api.ts` has `createElection` mutation. Other Phase 4 cycles extend with own mutations (append-only; no rewrites).

## Session A — Cycle 4.3 (Candidate management)

BEGIN PROMPT

You are the Cycle 4.3 orchestrator for UNDI. Candidate management with group tags. Fresh context. Run RED → GREEN → REVIEW (fresh `code-reviewer`) → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory.

Parallel-safe with 4.4 + 6.4 (disjoint Next.js routes). Shared file: `apps/web/lib/api.ts` — APPEND-ONLY (add `createCandidate` + `deleteCandidate` mutations; do not rewrite existing 4.2 entries).

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 4.3" (lines 871–886).
4. `apps/docs/archive/plan-001/cycles/4.1.md` (fetcher pattern), `cycles/4.2.md` (precedent).
5. `apps/docs/archive/plan-001/cycles/3.10.md` — REST DTOs for `POST /candidates`, `DELETE /candidates/{id}`.
6. `apps/web/` post-4.2 tree.

Architecture review: deferred to Cycle 4.1.

RED (`haiku` — `react-expert`): plan-001 lines 875–880 verbatim:

```typescript
test('CandidateTable shows full_name + group tags + aliases');
test('AddGroupTag input appends tag to groups[]');
test('DeleteCandidate removes optimistically');
```

Add facts:
- `test('AddGroupTag rejects duplicate tag')`.
- `test('alias chips visually distinct from group chips')`.

GREEN (`sonnet` — `react-expert`): `app/elections/[id]/candidates/page.tsx` + `CandidateTable.tsx` + `TagInput.tsx` (used for both groups + aliases); TanStack Query optimistic updates.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-001 line 884 + duplicate-tag prevention + alias vs group visual distinction + optimistic update rollback on error + delete confirmation dialog. Anti-hallucination guard: include `head -60 apps/web/app/elections/[id]/candidates/page.tsx` in REVIEW prompt.

REFACTOR (`sonnet` — `uiux-expert`): `TagInput` component reused for groups + aliases; empty state for "no candidates yet"; loading skeleton.

Gate: 4.2 gate + 5 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 4.3 — candidate management
```

Stage: `apps/web/app/elections/[id]/candidates/`, `apps/web/components/CandidateTable.tsx`, `TagInput.tsx`, `apps/web/lib/api.ts` (extend), `apps/web/__tests__/candidates.test.tsx`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/4.3.md`.

Hash-fill commit: `docs(progress): fill cycle 4.3 commit hash`.

Out of bounds: no ballot upload (4.4); no review queue (4.5); no Phase 6.

STOP conditions: 3.10 DTOs for candidate endpoints don't match 4.3 expectations; 3 REFACTOR passes without APPROVED.

Final report (≤ 200 words): files, gate count, two commit hashes, deviations.

END PROMPT

---

## Session B — Cycle 4.4 (Ballot upload)

BEGIN PROMPT

You are the Cycle 4.4 orchestrator for UNDI. Ballot upload — multi-file dropzone + progress + polling. Fresh context. Run RED → GREEN → REVIEW (fresh `code-reviewer`) → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory.

Parallel-safe with 4.3 + 6.4. Shared file: `apps/web/lib/api.ts` — APPEND-ONLY (add `uploadBallot` + `getBallotStatus`).

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 4.4" (lines 890–905).
4. `apps/docs/archive/plan-001/cycles/4.1.md`, `cycles/4.2.md`.
5. `apps/docs/archive/plan-001/cycles/3.10.md` — DTOs for `POST /ballots` (returns 202 + ballotId) and `GET /ballots/{id}` (polled for status).
6. `apps/web/` post-4.3 tree.

Architecture review: deferred to Cycle 4.1.

RED (`haiku` — `react-expert`): plan-001 lines 894–899 verbatim:

```typescript
test('dropzone accepts JPEG/PNG/WEBP; rejects PDF');
test('each file shows progress bar');
test('all Done → "Go to Review" button');
```

Add facts:
- `test('file > 20MB rejected with toast')`.
- `test('polling stops when status === Done or Error')`.
- `test('per-file error state on failed upload')`.

GREEN (`sonnet` — `react-expert`): `app/elections/[id]/upload/page.tsx` + `useBallotUpload.ts` hook; shadcn/ui `Progress`; polling via TanStack Query `refetchInterval` until terminal state.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-001 line 903 + 20MB enforced on client AND server (architect notes from 3.10) + polling termination + per-file isolation (one failure doesn't block others) + cleanup on unmount. Anti-hallucination guard: include `head -60 apps/web/app/elections/[id]/upload/page.tsx` + `cat apps/web/hooks/useBallotUpload.ts` in REVIEW prompt.

REFACTOR (`sonnet` — `react-expert`): retry-once on transient failure; extract hook for reuse in 6.4 image import; abort controller for unmount cleanup.

Gate: 4.3 gate + 6 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 4.4 — ballot upload
```

Stage: `apps/web/app/elections/[id]/upload/page.tsx`, `apps/web/hooks/useBallotUpload.ts`, `apps/web/lib/api.ts` (extend), `apps/web/__tests__/upload.test.tsx`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/4.4.md`.

Hash-fill commit: `docs(progress): fill cycle 4.4 commit hash`.

Out of bounds: no review queue (4.5); no tally (4.6).

STOP conditions: 3.10 ballot upload DTO mismatch; 3 REFACTOR passes without APPROVED.

Final report (≤ 200 words): files, gate count, two commit hashes, deviations.

END PROMPT

---

## Session C — Cycle 6.4 (Confirmation UI)

BEGIN PROMPT

You are the Cycle 6.4 orchestrator for UNDI. Smart onboarding confirmation UI — extracted categories shown as editable table → bulk save. Fresh context. Run RED → GREEN → REVIEW (fresh `code-reviewer`) → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory.

Parallel-safe with 4.3 + 4.4 (different route `app/import/`). Shared file: `apps/web/lib/api.ts` — APPEND-ONLY (add `bulkCreateCategories` + import endpoints).

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 6.4" (lines 1044–1059).
4. `apps/docs/archive/plan-001/cycles/4.1.md`, `cycles/4.2.md`, `cycles/4.3.md`.
5. `apps/docs/archive/plan-001/cycles/3.10.md` — DTO for `POST /api/elections/{id}/categories/bulk` (added in this run).
6. `apps/docs/archive/plan-001/cycles/6.1.md`, `cycles/6.2.md`, `cycles/6.3.md` — Python import endpoints you call.
7. `apps/web/` post-4.4 tree.

Architecture review: deferred to Cycle 6.3 (smart onboarding pipeline) + Cycle 4.1 (fetcher pattern). Read both verdicts.

RED (`haiku` — `react-expert`): plan-001 lines 1048–1054 verbatim:

```typescript
test('extracted categories shown as editable table');
test('group_required is editable free-text or null');
test('Save calls POST /api/elections/{id}/categories/bulk');
test('unsaved changes warn on navigate');
```

Add facts:
- `test('uploads image → calls Python /import/image-template → shows categories')` (integration; mock Python service).
- `test('bulk partial failure renders per-row error indicators')` (per 3.10 bulk semantics).

GREEN (`sonnet` — `react-expert`): `app/import/page.tsx` — file picker (image | xlsx | docx | pdf) → POST to appropriate Python `/import/*` endpoint → render extracted categories in TanStack Table (inline editable) → Save → `bulkCreateCategories` to .NET; `beforeunload` guard.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-001 line 1058 + bulk partial-success handling + group_required nullable in UI + import step flow clear (1: pick file → 2: review → 3: save) + auth header on all three services (Python import + .NET bulk + Supabase). Anti-hallucination guard: include `head -80 apps/web/app/import/page.tsx` in REVIEW prompt.

REFACTOR (`sonnet` — `uiux-expert`): step indicator at top of page; loading skeletons; error toast on each step; "redo" button to re-upload.

Gate: 4.4 gate + 6 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 6.4 — onboarding confirm UI
```

Stage: `apps/web/app/import/page.tsx`, `apps/web/components/CategoryConfirmTable.tsx`, `apps/web/lib/api.ts` (extend with bulk + import endpoints), `apps/web/__tests__/import.test.tsx`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/6.4.md`.

Hash-fill commit: `docs(progress): fill cycle 6.4 commit hash`.

Out of bounds: no review queue (4.5); no tally (4.6); no deploy (PB08).

STOP conditions: 3.10 bulk-categories endpoint missing from `cycles/3.10.md`; 6.3 image-template endpoint missing from `cycles/6.3.md`; 3 REFACTOR passes without APPROVED.

Final report (≤ 200 words): files, gate count, two commit hashes, bulk-error UI approach, deviations.

END PROMPT

---

# PB07 — two parallel sessions

Entry state: PB06 committed. `apps/web/lib/api.ts` has all CRUD mutations + import + bulk-categories.

## Session A — Cycle 4.5 (Review queue — critical)

BEGIN PROMPT

You are the Cycle 4.5 orchestrator for UNDI. Review queue — the critical UX of the app. Fresh context. Run ARCHITECT (required) → RED → GREEN → REVIEW (fresh `code-reviewer`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory.

Parallel-safe with 4.6 (different route). Shared file: `apps/web/lib/api.ts` — APPEND-ONLY (add `getReviewQueue` + `patchCell`).

This is the most visible UX in the app. Keyboard-first interaction. Reviewer scrutiny will be high.

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 4.5" (lines 909–942) — note the LAYOUT block at lines 930–942.
4. `apps/docs/archive/plan-001/cycles/3.7.md` — `RosakReason` enum values (for badges).
5. `apps/docs/archive/plan-001/cycles/3.10.md` — DTOs for `GET /review` (paginated) and `PATCH /cells/{id}` (action enum).
6. `apps/web/` post-6.4 tree.

Architecture review: **REQUIRED (opus — critical UX, keyboard shortcuts, queue advance semantics)**. Spawn `software-architect` BEFORE RED. Verdict ≤ 400 words, `GO`/`NO-GO`. Lock:

- Page layout — left ballot image (with active-cell red outline overlay), right cell info + candidate options. Reference plan-001 LAYOUT block.
- Keyboard shortcut scheme — `1/2/3` select candidate, `R` mark rosak, `←/→` previous/next, `Esc` clear focus.
- Queue advance semantics — optimistic advance (next cell loads while PATCH in flight); rollback on error.
- Pagination — cursor-based per 3.10 architect; prefetch next page when queue length drops below threshold.
- `useKeyboardShortcuts` hook — cleanup on unmount; respect modifier keys (don't fire if `Ctrl/Cmd` pressed).
- `RosakBadge` component — one variant per `RosakReason` enum value (5 values).
- Image overlay — SVG bounding box for active cell; coords from ballot data.
- Empty queue state — celebration screen + link back to tally.
- Accessibility — keyboard shortcuts have visible hint cards; focus rings preserved.

NO-GO → STOP + STATUS.md.

RED (`sonnet` — `uiux-expert` + `react-expert`): plan-001 lines 913–921 verbatim:

```typescript
test('renders ballot image left + cell info right');
test('keys 1/2/3 select candidate + PATCH + advance');
test('key R marks rosak + advance');
test('progress counter decrements');
test('empty queue → Done state');
test('group_violation cell shows amber GroupBadge');
```

Add facts (per architect):
- `test('keyboard shortcuts cleanup on unmount')`.
- `test('optimistic advance rolls back on PATCH 4xx')`.
- `test('prefetch next page when queue drops below threshold')`.
- `test('Cmd+R does NOT trigger rosak action (modifier guard)')`.

GREEN (`sonnet` — `react-expert`): `app/elections/[id]/review/page.tsx` + `ReviewQueue.tsx` + `RosakBadge.tsx` + `useReviewQueue.ts` + `useKeyboardShortcuts.ts`.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-001 line 925 + keyboard cleanup + optimistic rollback + image load error + modifier-key guards + all 5 `RosakReason` badge variants present + tooltip per badge. Anti-hallucination guard: include `head -80 apps/web/app/elections/[id]/review/page.tsx` + `cat apps/web/hooks/useReviewQueue.ts` in REVIEW prompt.

REFACTOR (`sonnet` — `uiux-expert`): `RosakBadge` handles all 5 reasons with distinct colour + tooltip; image-load skeleton; keyboard hint card slide-up.

Gate: 6.4 gate + 10 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 4.5 — review queue
```

Stage: `apps/web/app/elections/[id]/review/page.tsx`, `apps/web/components/ReviewQueue.tsx`, `RosakBadge.tsx`, `apps/web/hooks/useReviewQueue.ts`, `useKeyboardShortcuts.ts`, `apps/web/lib/api.ts` (extend), `apps/web/__tests__/review.test.tsx`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/4.5.md`.

Hash-fill commit: `docs(progress): fill cycle 4.5 commit hash`.

Out of bounds: no tally (4.6); no deploy (PB08).

STOP conditions: architect NO-GO; 3 REFACTOR passes without APPROVED; image overlay coords not surfaced in 3.10 cell DTO (would require 3.10 amendment — STOP and flag).

Final report (≤ 200 words): files, architect agent ID + verdict, gate count, two commit hashes, keyboard scheme finalized, deviations.

END PROMPT

---

## Session B — Cycle 4.6 (Tally dashboard)

BEGIN PROMPT

You are the Cycle 4.6 orchestrator for UNDI. Tally dashboard — bar charts + CSV export. Fresh context. Run RED → GREEN → REVIEW (fresh `code-reviewer`) → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory.

Parallel-safe with 4.5 (different route). Shared file: `apps/web/lib/api.ts` — APPEND-ONLY (add `getTally` + `exportCsv`).

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"CYCLE 4.6" (lines 946–962).
4. `apps/docs/archive/plan-001/cycles/4.5.md` — architect verdict (deferred to 4.5).
5. `apps/docs/archive/plan-001/cycles/3.10.md` — DTOs for `GET /tally` + `GET /export`.
6. `apps/web/` post-6.4 tree.

Architecture review: deferred to Cycle 4.5.

RED (`haiku` — `react-expert`): plan-001 lines 950–955 verbatim:

```typescript
test('BarChart per category with candidate names');
test('CSV export button triggers download');
test('total votes badge correct');
```

Add facts:
- `test('empty tally state when no Accepted cells')`.
- `test('CSV download has correct MIME type and filename')`.

GREEN (`sonnet` — `react-expert`): `app/elections/[id]/tally/page.tsx` + `TallyChart.tsx`; Recharts `BarChart`; CSV via anchor with `download` attribute.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-001 line 959 + empty state + CSV MIME (`text/csv; charset=utf-8`) + chart accessibility (a11y title + ARIA labels). Anti-hallucination guard: include `head -60 apps/web/app/elections/[id]/tally/page.tsx` in REVIEW prompt.

REFACTOR (`sonnet` — `uiux-expert`): group-coloured bars (one colour per `required_group`); loading skeleton.

Gate: 4.5 gate + 5 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 4.6 — tally dashboard
```

Stage: `apps/web/app/elections/[id]/tally/page.tsx`, `apps/web/components/TallyChart.tsx`, `apps/web/lib/api.ts` (extend), `apps/web/__tests__/tally.test.tsx`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/4.6.md`.

Hash-fill commit: `docs(progress): fill cycle 4.6 commit hash`.

Out of bounds: no deploy (PB08).

STOP conditions: 3.10 tally DTO mismatch; 3 REFACTOR passes without APPROVED.

Final report (≤ 200 words): files, gate count, two commit hashes, deviations.

END PROMPT

---

# PB08 — solo session

Entry state: PB07 committed. All app code stable. Phase 4 done.

## Session A — Cycle 5-deploy (Docker compose + Caddy + Hetzner)

BEGIN PROMPT

You are the Cycle 5-deploy orchestrator for UNDI. Final deploy — docker-compose prod, Caddy auto-TLS, Hetzner CPX21 SG, DNS. Fresh context. No TDD per Phase 5 — substitute deploy smoke tests. Run ARCHITECT (required) → DEPLOY → SMOKE TEST → COMMIT → HASH-FILL. Report back ≤ 200 words.

Commit authorization given. Reviewer separation mandatory for any code-touching steps. If `Agent` unavailable for architect/code-reviewer, STOP + STATUS.md.

Solo session — production-touching ops.

Mandatory reads:

1. `CLAUDE.md`
2. `.claude/CYCLE_PLAYBOOK.md`
3. `apps/docs/archive/plan-001/plan-001.md` §"Phase 5" (lines 965–974).
4. `apps/docs/archive/plan-001/cycles/5-prep.md` — Dockerfile drafts already shipped in PB03.
5. `infra/Dockerfile.api`, `Dockerfile.ocr`, `Dockerfile.import`, `Dockerfile.web` — verify they still build against the post-PB07 codebase.
6. `infra/docker-compose.yml` — current dev compose.
7. `.env` — production secrets must be present (Supabase service-role key, Gemini key, DB URL); if missing, STOP + STATUS.md.

Architecture review: **REQUIRED (opus — Caddy + Hetzner + auto-TLS + secrets handling)**. Spawn `software-architect` BEFORE deploy. Verdict ≤ 500 words, `GO`/`NO-GO`. Lock:

- `infra/docker-compose.yml` production — services: `api`, `ocr`, `import`, `web`, `caddy`. Network topology. Volume mounts for persistent data (none needed if Supabase is fully managed).
- `infra/Caddyfile` — `:443` with auto-TLS via Let's Encrypt; reverse-proxy rules per service.
- Hetzner CPX21 SG — provisioning steps (Cloud-init or manual? Architect picks).
- DNS — A/AAAA records pointing to Hetzner IP; pre-deployment DNS check.
- Secrets handling — `.env` mounted into compose, NEVER committed; production `.env` separate from dev (suggest `.env.prod`).
- Deploy procedure — `git pull` on server + `docker compose up -d` + Caddy reload. Smoke test endpoint list.
- Rollback plan — `docker compose down` + previous image tag.
- Healthchecks — every service has `/healthz` (api + import + ocr) or equivalent; Caddy uses them for upstream selection.

NO-GO → STOP + STATUS.md.

DEPLOY (`haiku` — `devops-engineer`):

1. Write `infra/docker-compose.yml` production.
2. Write `infra/Caddyfile`.
3. Write `infra/.env.example` (production template; no real secrets).
4. Document Hetzner provisioning steps in `infra/DEPLOY.md`.
5. Document DNS setup in `infra/DEPLOY.md`.
6. Do NOT actually deploy to Hetzner from this session unless the user is at the keyboard — production deploys require interactive confirmation. Mark the deploy step as "manual confirmation required" in the cycle notes and provide the exact shell commands.

SMOKE TESTS (post-deploy, documented but not run unless user confirms):
- `curl https://<domain>/api/healthz` → 200
- `curl https://<domain>/healthz` (web) → 200
- `curl -X POST https://<domain>/api/elections -H "Authorization: Bearer <test-jwt>" -d '{"name":"smoke","group_policy":"strict"}'` → 201
- Playwright E2E from plan-001 line 832: upload ballot → review queue → approve cell → tally +1. Run against prod URL.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): Caddyfile correctness (auto-TLS config), compose secrets handling (no `.env` baked in), DNS docs accurate, rollback procedure documented. Anti-hallucination guard: include `cat infra/docker-compose.yml` + `cat infra/Caddyfile` in REVIEW prompt.

Gate: all compose services build + start locally (`docker compose -f infra/docker-compose.yml up -d` then `docker compose ps` shows all healthy); Caddyfile syntax-check (`caddy validate --config infra/Caddyfile`); DEPLOY.md is complete.

Commit (subject ≤ 50 chars):

```
chore(infra): cycle 5 — deploy compose + caddy
```

Stage: `infra/docker-compose.yml`, `infra/Caddyfile`, `infra/.env.example`, `infra/DEPLOY.md`, `apps/docs/archive/plan-001/progress.md`, `apps/docs/archive/plan-001/cycles/5.md`.

Hash-fill commit: `docs(progress): fill cycle 5 commit hash`.

Out of bounds: no app code changes; no Phase 4 polish; no Phase 6 additions.

STOP conditions: production secrets absent from `.env.prod`; Dockerfile rebuild fails on post-PB07 code; architect NO-GO; Caddyfile validation fails.

Final report (≤ 200 words): files, architect agent ID + verdict, deploy artifacts created, smoke test plan, manual-deploy steps user must run, two commit hashes, deviations.

END PROMPT

---

# Inter-batch verification (run between PBs)

After every batch:

1. `git log --oneline -20` — confirm expected cycle + hash-fill commits at the top.
2. **Stack-touching tests:**
   - PB01: `dotnet test apps/api/UNDI.Api.slnx` (3.7) + `cd apps/web && npm test` (4.1) + `cd services/import && pytest` (6.1).
   - PB02: dotnet test (3.8) + import pytest (6.2 + 6.3).
   - PB03: dotnet test (3.9) + `docker build -f infra/Dockerfile.api` smoke (5-prep).
   - PB04: dotnet test (3.10).
   - PB05–PB07: `cd apps/web && npm test` after each.
   - PB08: smoke tests per the cycle's gate.
3. `grep -r "AUTONOMOUS_RUN_STATUS" /Users/zulfahmi/Desktop/ballot-counter --include="*.md" -l` — no STATUS.md should exist mid-run.
4. Confirm `apps/docs/archive/plan-001/progress.md` rows for the cycles are filled with hashes.
5. Confirm `apps/docs/archive/plan-001/plan-001.md §"Cycle follow-ups"` follow-up rows are Resolved as expected (especially after PB01's 3.7).

---

# Stop conditions (across all batches)

If any of these occurs, STOP and review:

- Any cycle writes its own `AUTONOMOUS_RUN_STATUS.md` → user reviews that cycle's failure mode before retrying.
- Working tree dirty between batches with uncommitted work from prior cycle → investigate; do not start next batch.
- Architect NO-GO on any cycle → user redesigns before retrying.
- Test gate regression (cycle N reports lower test count than cycle N-1) → investigate before committing.
- Git push or force-push attempted by any cycle → that is a contract violation; user investigates.
- Cycle attempts to delete tracked files outside its declared file-ownership scope.

---

# Final state (after PB08)

- `apps/docs/archive/plan-001/progress.md` shows all 14 cycles (3.7–3.10, 4.1–4.6, 5-prep, 5, 6.1–6.4) green with hashes.
- `git log --oneline -30` shows ~28 new commits (14 cycle + 14 hash-fill) on top of `b5f492a`.
- `dotnet test` ≈ 86–88 passed.
- `cd apps/web && npm test` ≈ 35–40 passed (rough estimate; depends on test density per cycle).
- `cd services/import && pytest` ≈ 12–15 passed.
- `infra/DEPLOY.md` documents the production deploy procedure.
- No `AUTONOMOUS_RUN_STATUS.md` in repo root.
- No remote push, no force ops, no destructive history.
