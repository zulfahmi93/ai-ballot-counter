# Parallel Batch Orchestration — plan-002 (P2.B01 → P2.B03)

Single canonical source for all plan-002 cycles (002.1 → 002.6). Each batch groups cycles that can run in parallel sessions. User pastes one prompt block per fresh `/clear` session, each inside its own git worktree.

---

## How to use

1. Identify the current batch from the summary table below.
2. For **each session** in that batch, set up a fresh worktree (see [Worktree convention](#worktree-convention)).
3. In each worktree directory, open a separate Claude Code instance and run `/clear`.
4. Paste the session's prompt block (everything between `BEGIN PROMPT` and `END PROMPT`) verbatim.
5. Wait for the session to commit + hash-fill. It returns a ≤ 200-word report.
6. **Do not start the next batch** until every session in the current batch reports success.
7. Verify state per [Inter-batch verification](#inter-batch-verification) before moving on.
8. Merge cycle branches back to `main` per [Merge protocol](#merge-protocol), then clean up worktrees.

Each session prompt is self-contained: it tells the orchestrator to read the files it needs, run architect / RED / GREEN / REVIEW / REFACTOR phases (using `Agent` at depth-1 for fresh `code-reviewer` per cycle-orchestration.md), commit, and report back.

`Agent` tool is reliably available at the top level of a fresh Claude Code session, so pasting these prompts at top level works. Nested subagent spawning (depth-2) is NOT supported — sessions must not call `Agent` from inside a sub-agent.

---

## Common contract (applies to every session)

Every session prompt below implies the following rules. The session reads them from `.claude/rules/cycle-orchestration.md` so they are not repeated inline.

- **Reviewer separation is mandatory.** REVIEW phase MUST be performed by a fresh `code-reviewer` sub-agent spawned via the `Agent` tool. The orchestrator session must NEVER review its own GREEN diff. If `Agent` is unavailable, STOP and write `AUTONOMOUS_RUN_STATUS.md` at the worktree root.
- **Commit authorization is granted** for this multi-session run. The CLAUDE.md "never auto-commit" rule is overridden for these prompts.
- **One commit per cycle + one hash-fill commit.** Cycle commit stages explicit files (NEVER `git add -A`); hash-fill commit updates `docs/progress.md` (cycle hash) + optionally `docs/plan-002.md` §"Cycle follow-ups" if NITs were deferred.
- **Architect gate.** Every cycle's plan-002 entry carries an `Architecture review:` field. `required` → spawn `software-architect` (model per the field) BEFORE RED; paste verdict into cycle notes. `deferred to X.Y` → read X.Y's verdict; treat as load-bearing. `none` → skip.
- **Mandatory reads** in order:
  1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md` (monorepo root — auto-loaded from cwd in worktree, since worktree is under rintis-ai/).
  2. `CLAUDE.md` (project root — auto-loaded; lives inside the worktree).
  3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/cycle-orchestration.md`.
  4. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/tdd.md`.
  5. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/commit.md`.
  6. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/review-checklist.md`.
  7. `docs/plan-002.md` §"CYCLE 002.X" — the cycle's spec (relative path from worktree root).
  8. `docs/progress.md` — current status table.
  9. Cycle-specific files listed inline.
- **Cycle notes** go to `docs/cycles/<X.Y>.md` per cycle-orchestration.md §"Cycle notes format".
- **Progress row** in `docs/progress.md` gets the cycle hash + link to `cycles/<X.Y>.md` in the hash-fill commit.
- **Commits include the trailer:** `Co-Authored-By: Claude Opus 4.7 (1M context) <noreply@anthropic.com>`.
- **Max 3 REFACTOR passes.** If reviewer still `NEEDS FIX` after 3, STOP and write `AUTONOMOUS_RUN_STATUS.md`.
- **No push, no force-push, no destructive ops.** Period.
- **Worktree-only writes.** Session writes files inside its worktree only. Never touch `/Users/zulfahmi/Desktop/rintis-ai/projects/ballot-counter/` (main worktree) directly.

---

## Worktree convention

Per cycle:

- **Worktree path:** `/Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-<cycle-id>/` (sibling of `projects/` under monorepo root, hidden via leading `.`).
- **Branch name:** `cycle/<cycle-id>` (e.g. `cycle/002.1`, `cycle/002.2`).
- **Setup** (run from `/Users/zulfahmi/Desktop/rintis-ai/projects/ballot-counter` before opening Claude Code):

  ```bash
  mkdir -p /Users/zulfahmi/Desktop/rintis-ai/.worktrees
  git worktree add /Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-002.1 -b cycle/002.1
  cd /Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-002.1
  # now open Claude Code here, `/clear`, paste the session prompt
  ```

- **Cleanup** (after the cycle branch is merged into `main`):

  ```bash
  cd /Users/zulfahmi/Desktop/rintis-ai/projects/ballot-counter
  git worktree remove /Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-002.1
  git branch -d cycle/002.1
  ```

Each session prompt starts with a worktree-verification step (the session confirms `git worktree list` shows it's NOT in the main worktree, then STOPs if it's running from the wrong place).

---

## Merge protocol

After every batch reports success:

1. From main worktree (`/Users/zulfahmi/Desktop/rintis-ai/projects/ballot-counter`), `git checkout main && git pull --ff-only` (no-op if no upstream changes).
2. For each cycle branch from the batch, in dependency order (within a batch they're file-disjoint, so order is mostly cosmetic):
   - `git merge --ff-only cycle/<cycle-id>` — should be fast-forward because each branch was rooted at the same base.
   - If not fast-forward, INVESTIGATE — file ownership map was probably violated.
3. Run [Inter-batch verification](#inter-batch-verification) on `main`.
4. Clean up worktrees + branches per [Worktree convention](#worktree-convention).

---

## Batch summary

| Batch | Sessions | Wall-time hint | Notes |
|---|---|---|---|
| **P2.B01** | 002.1 | 30–60 min | Solo. Nav glue; unblocks tab-nav for manual testing of 002.2–6. |
| **P2.B02** | 002.2 ‖ 002.4 ‖ 002.6 | 60–120 min | Disjoint stacks: bbox (db+api+ocr+web), xlsx→roster (web+python), ops sweep (infra). |
| **P2.B03** | 002.3 ‖ 002.5 | 45–90 min | 002.3 needs 002.2 (touches `ReviewQueue.tsx`); 002.5 needs 002.2 (migration slot in `supabase/migrations/`). Both run after P2.B02. |

Critical path = 3 batches (002.1 → 002.2 → 002.3). Serial would be 6. ~50% wall-time saved on the parallel batches.

---

## File ownership map (conflict avoidance)

| Cycle | Primary directories | New top-level files |
|---|---|---|
| 002.1 | `apps/web/app/`, `apps/web/components/`, `apps/web/app/elections/[id]/` (shared layout) | `ElectionsTabNav.tsx`, root `page.tsx` reshape |
| 002.2 | `supabase/migrations/`, `services/ocr/`, `apps/api/UNDI.Api/Persistence/Entities/BallotCell.cs`, `apps/api/UNDI.Api/Services/BallotProcessingService.cs`, `apps/api/UNDI.Api/DTOs/`, `apps/web/components/BallotImage.tsx` | new migration `00X_bbox.sql`, `BbOX` value converter |
| 002.3 | `apps/api/UNDI.Api/Endpoints/CellEndpoints.cs`, `apps/api/UNDI.Api/Persistence/Enums/`, `apps/web/components/ReviewQueue.tsx`, `apps/web/hooks/useKeyboardShortcuts.ts` | audit variant enum entry, R-hotkey handler |
| 002.4 | `apps/web/app/import/roster/`, `apps/web/lib/api.ts` (extend), `apps/web/app/import/page.tsx` (xlsx mime ext) | `RosterImportPage`, `RosterConfirmTable.tsx`, `roster-flow.tsx` |
| 002.5 | `supabase/migrations/`, `supabase/storage/`, `apps/api/UNDI.Api/Services/BallotService.cs` | `ballots_bucket.sql` storage policy, signed-URL helper |
| 002.6 | `infra/Dockerfile.*`, `infra/docker-compose.yml` (healthcheck only), `scripts/tag-cycle.sh`, optional `.github/workflows/` | new helper script `tag-cycle.sh` |

P2.B02 conflict check:
- 002.2 vs 002.4 — disjoint (db+api+ocr+web component vs web/app/import/roster + lib/api.ts extension; `lib/api.ts` extension is append-only — no overlap with 002.2's `BallotImage.tsx`).
- 002.2 vs 002.6 — disjoint (app code vs `infra/Dockerfile.*` + healthcheck).
- 002.4 vs 002.6 — disjoint (web vs infra).

P2.B03 conflict check:
- 002.3 vs 002.5 — disjoint (api endpoints + web review vs supabase storage policy + api BallotService).
- Both depend on 002.2 (002.3 touches ReviewQueue.tsx which 002.2 modifies for bbox overlay; 002.5 lands a migration that must come after 002.2's `bbox` migration).

---

# P2.B01 — solo session

Entry state: `git log` shows the merge commit `ecdb934` (rintis-ai monorepo integration) + `394b349` (scripts/dev.sh). `npm test` baseline TBD by session.

## Session A — Cycle 002.1 (Navigation glue)

BEGIN PROMPT

You are the Cycle 002.1 orchestrator for UNDI (ballot-counter). Navigation glue: root redirect, `/elections/[id]/*` tab nav, "Import roster" entry-point on `/elections` list. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify (first action):** run `git worktree list`. Your cwd MUST be `/Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-002.1` on branch `cycle/002.1`. If not, STOP and tell the user to set up the worktree per `docs/parallel-batches-002.md` §"Worktree convention".

Commit authorization is given for this run. Reviewer separation mandatory — spawn fresh `code-reviewer` via `Agent` for REVIEW. If `Agent` is unavailable, STOP + write `AUTONOMOUS_RUN_STATUS.md`.

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md` (monorepo root).
2. `CLAUDE.md` (worktree root — project rules).
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/cycle-orchestration.md` (architect gate, reviewer separation, hallucination guard, cycle notes format, definition of done).
4. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/tdd.md` (RED → GREEN gate → REVIEW → REFACTOR; test quality; no-defer).
5. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/commit.md`.
6. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/review-checklist.md`.
7. `docs/plan-002.md` §"CYCLE 002.1".
8. `docs/progress.md`.
9. `apps/web/` — full directory inventory; identify current root `page.tsx`, `/elections/page.tsx`, `/elections/[id]/{candidates,upload,review,tally}/page.tsx`, and any existing shared layout.
10. `apps/web/middleware.ts` — confirm post-plan-001 auth middleware doesn't conflict with new root-redirect logic.

Architecture review: **REQUIRED (opus)**. Spawn `software-architect` (opus) via `Agent` BEFORE RED. Verdict ≤ 400 words, `GO`/`NO-GO`. Lock:

- Nav surface — header tabs vs sidebar for `/elections/[id]/*` (4-route pattern).
- Whether `ElectionsTabNav` is a separate shared component or inlined in `app/elections/[id]/layout.tsx`.
- Root `page.tsx` redirect implementation — server component with `redirect()` from `next/navigation` vs middleware-level.
- Active-tab highlight strategy — `usePathname` vs URL-state hook.
- "Import roster" entry-point shape — per-row button vs list-header CTA.
- `?param=` threading semantics — do tab switches preserve query params? Architect locks.

NO-GO → STOP + STATUS.md.

RED (`sonnet`, in-session implementer): three tests per plan-002.md §"CYCLE 002.1" RED block. Verbatim test names + assertions.

GREEN (`sonnet`, in-session implementer): root `app/page.tsx` server-side auth check → `redirect('/login' | '/elections')`; `ElectionsTabNav` component on `app/elections/[id]/layout.tsx`; `/elections` list row enriched with "Import roster" link.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-002.md §"CYCLE 002.1" REVIEW checklist + review-checklist.md §UI cycles + active-tab highlight correct + `?param=` threading preserved + aria labels on tab links + no broken routes. Anti-hallucination guard: include `ls apps/web/app/elections/[id]/` + `cat apps/web/app/elections/[id]/layout.tsx` (if it exists) in REVIEW prompt body.

REFACTOR (`sonnet`, in-session): apply review; extract `ElectionsTabNav` to shared component if used by ≥ 3 routes.

Gate: pre-cycle `npm test` baseline + 3 new tests passing. Confirm exact count in report.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 002.1 — navigation glue
```

Stage: `apps/web/app/page.tsx`, `apps/web/app/elections/[id]/layout.tsx` (new), `apps/web/components/ElectionsTabNav.tsx` (new — if architect locks extracted), `apps/web/app/elections/page.tsx` (Import-roster link), `apps/web/app/__tests__/root-redirect.test.tsx`, `apps/web/app/elections/[id]/__tests__/tab-nav.test.tsx`, `apps/web/app/elections/__tests__/import-entry.test.tsx`, `docs/progress.md`, `docs/cycles/002.1.md`. Drop unchanged files.

After cycle commit: `git rev-parse --short HEAD` → fill row 002.1 in `docs/progress.md` → hash-fill commit `docs(progress): fill cycle 002.1 commit hash`.

Out of bounds: no `apps/api/`, no `services/`, no `supabase/`, no wizard onboarding (that's plan-003), no Phase 5 infra.

STOP conditions: architect NO-GO; 3 REFACTOR passes without APPROVED; `npm test` fails for non-RED reason; cwd not in expected worktree.

Final report (≤ 200 words): worktree confirmed, files modified, architect agent ID + verdict (1-line summary), gate count (before/after), two commit hashes (cycle + hash-fill), deviations from plan-002.md §"CYCLE 002.1".

END PROMPT

---

# P2.B02 — three parallel sessions

Entry state: P2.B01 merged into `main`. `git log --oneline` shows cycle 002.1 + hash-fill on top.

## Session A — Cycle 002.2 (Ballot-cell bbox image overlay)

BEGIN PROMPT

You are the Cycle 002.2 orchestrator for UNDI. Bbox overlay vertical slice: schema → OCR prompt → processor → DTO → web SVG overlay. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify (first action):** `git worktree list` must show cwd = `/Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-002.2` on branch `cycle/002.2`. If not, STOP.

This cycle is parallel-safe with 002.4 + 002.6 — disjoint file ownership per `docs/parallel-batches-002.md` §"File ownership map".

Commit authorization given. Reviewer separation mandatory.

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md`.
2. `CLAUDE.md` (worktree root).
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md`.
4. `docs/plan-002.md` §"CYCLE 002.2".
5. `docs/progress.md`.
6. `supabase/migrations/001_init.sql` — `ballot_cells` table shape; identify next migration number.
7. `apps/api/UNDI.Api/Persistence/Entities/BallotCell.cs` — current EF entity.
8. `apps/api/UNDI.Api/DTOs/` (or wherever `ReviewCellItem` lives) — current DTO shape.
9. `apps/api/UNDI.Api/Services/BallotProcessingService.cs` — where bbox gets written alongside `raw_ocr_text`.
10. `services/ocr/main.py`, `services/ocr/gemini_client.py`, `services/ocr/models.py` — OCR prompt + response shape.
11. `apps/web/components/BallotImage.tsx` (or wherever the ballot image is rendered in `/elections/[id]/review/`).
12. `ballots/b-00001.jpeg` — fixture for OCR integration test.

Architecture review: **REQUIRED (opus)** — cross-cuts schema → OCR → DTO → web; locks bbox JSON shape across the entire pipeline. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 500 words, `GO`/`NO-GO`. Lock:

- Bbox JSON shape — `{x, y, w, h}` normalized 0–1 floats OR pixel ints. Architect picks (recommend normalized 0–1 for image-size independence).
- EF property — `Bbox` as `Bbox?` value converter, or `jsonb` raw + helper accessor.
- DTO field naming — `bbox` (snake_case in JSON, per existing convention) on `ReviewCellItem`.
- OCR prompt v2 — append "for each cell, also return `bbox: {x, y, w, h}` in normalized image coords (0–1)". Architect locks the exact prompt diff.
- Null-safety end-to-end — legacy rows have no bbox; null tolerance required at every layer.
- SVG overlay scaling — `<svg viewBox>` matches image intrinsic size; `<rect>` coords scale automatically.
- Whether to backfill bbox for existing rows or treat them as null forever. Architect picks (recommend: null forever; new rows only).

NO-GO → STOP + STATUS.md.

RED (`sonnet`, in-session): tests per plan-002.md §"CYCLE 002.2" RED block (web active-cell overlay) + add:
- Migration test (pgTAP or Testcontainers): `ballot_cells.bbox` column exists, type `jsonb`, nullable.
- API integration test: `ReviewCellItem` round-trips bbox; null-tolerant deserialization.
- OCR integration test (`@pytest.mark.real_gemini`): `b-00001.jpeg` → bbox returned for at least one cell, format matches schema.

GREEN (`sonnet`, in-session): migration `ALTER TABLE ballot_cells ADD COLUMN bbox jsonb`; OCR prompt v2; `BallotCell.Bbox` EF property + value converter; `ReviewCellItem.Bbox`; `BallotImage` SVG overlay with `<rect>` per cell + active-cell red outline.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-002.md §"CYCLE 002.2" REVIEW checklist + review-checklist.md §UI + §API + bbox null-safety end-to-end + OCR prompt pinned by fixture test + SVG overlay positions scale with intrinsic image size. Anti-hallucination guard: include `head -50 services/ocr/main.py` + `grep -n "bbox\|Bbox" apps/api/UNDI.Api/` + `ls supabase/migrations/` in REVIEW prompt body.

REFACTOR (`sonnet`, in-session): apply review; manual bbox accuracy validation script logged in `docs/cycles/002.2.md` §"Deviations" if architect requires (and run on `b-00001.jpeg`).

Gate: pre-cycle dotnet+pytest+npm baselines + new tests (1 migration, ≥1 API DTO, 1 OCR integration, ≥1 web SVG). All green.

Commit (subject ≤ 50 chars):

```
feat(api,web,ocr): cycle 002.2 — cell bbox
```

Stage: `supabase/migrations/<N>_bbox.sql`, `apps/api/UNDI.Api/Persistence/Entities/BallotCell.cs`, `apps/api/UNDI.Api/DTOs/ReviewCellItem.cs`, `apps/api/UNDI.Api/Services/BallotProcessingService.cs`, `apps/api/UNDI.Api.Tests/...` (new test file(s)), `services/ocr/main.py`, `services/ocr/models.py`, `services/ocr/tests/...`, `apps/web/components/BallotImage.tsx`, `apps/web/__tests__/review.test.tsx` (or wherever the bbox overlay test sits), `docs/progress.md`, `docs/cycles/002.2.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 002.2 commit hash`.

Out of bounds: no `mark_rosak` work (002.3); no storage bucket (002.5); no Dockerfile changes (002.6); no wizard onboarding (plan-003).

STOP conditions: architect NO-GO; 3 REFACTOR passes without APPROVED; OCR prompt v2 cannot produce bbox on `b-00001.jpeg` after 3 prompt iterations; cwd not in expected worktree.

Final report (≤ 200 words): worktree confirmed, files modified, architect agent ID + verdict (1-line), bbox shape locked (normalized vs pixel), gate count (before/after for each stack), two commit hashes, deviations.

END PROMPT

---

## Session B — Cycle 002.4 (xlsx → roster confirmation UI)

BEGIN PROMPT

You are the Cycle 002.4 orchestrator for UNDI. xlsx → roster confirmation UI. New `/import/roster?election_id={uuid}` page reusing the 6.4 import-flow pattern. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify (first action):** `git worktree list` must show cwd = `/Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-002.4` on branch `cycle/002.4`. If not, STOP.

Parallel-safe with 002.2 + 002.6 — disjoint files.

Commit authorization given. Reviewer separation mandatory.

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md`.
2. `CLAUDE.md`.
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md`.
4. `docs/plan-002.md` §"CYCLE 002.4".
5. `docs/progress.md`.
6. `docs/archive/plan-001/cycles/6.1.md` — Python `POST /import/roster` endpoint shape (you call this from the new web page).
7. `docs/archive/plan-001/cycles/6.4.md` — `import-flow.tsx` precedent (the pattern you reuse).
8. `apps/web/app/import/page.tsx` — current file-picker; you'll extend to accept xlsx mime + route to `/import/roster`.
9. `apps/web/lib/api.ts` — current `bulkCreateCategories` etc.; you'll add `bulkCreateCandidates` if architect picks reuse vs new endpoint.
10. `apps/web/components/` — existing TanStack Table v8 usage (likely in `CategoryConfirmTable.tsx`).
11. `services/import/main.py`, `services/import/roster.py` — existing roster extraction logic.

Architecture review: **REQUIRED (opus)** — page surface + bulk-create candidates endpoint reuse vs new + xlsx mime routing decision. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 400 words, `GO`/`NO-GO`. Lock:

- `POST /api/elections/{id}/candidates/bulk` — does it exist? If yes, reuse; if no, add as part of this cycle (extend api scope) OR defer + use loop of single POSTs.
- Roster page route — `/import/roster` vs `/elections/[id]/import/roster`. Architect picks (recommend `/import/roster?election_id=` for consistency with existing `/import?election_id=`).
- xlsx mime extension on `/import` — only routes to `/import/roster`; does NOT also accept categories mimes (that stays on `/import`).
- Confirmation table — reuse existing `CategoryConfirmTable.tsx` primitive or build `RosterConfirmTable.tsx` separately. Architect decides based on column-diff count (rule: extract shared `ConfirmTable` if ≤ 1 column diff).
- Inline-edit + per-row error UI parity with cycle 6.4.

NO-GO → STOP + STATUS.md.

RED (`sonnet`, in-session): tests per plan-002.md §"CYCLE 002.4" RED block + add:
- `test('non-xlsx mime on roster page rejects with friendly error')`.
- `test('successful bulk save routes back to /elections/[id]/candidates')`.
- `test('per-row inline-edit propagates to confirmation state')`.

GREEN (`sonnet`, in-session): new `app/import/roster/page.tsx` + `roster-flow.tsx`; xlsx mime extension on `app/import/page.tsx`; `RosterConfirmTable` (TanStack Table v8); `bulkCreateCandidates` in `lib/api.ts`; route on completion.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-002.md §"CYCLE 002.4" REVIEW checklist + review-checklist.md §UI + xlsx mime only on entry page (not roster page also) + bulk-create reused + per-row edit + error parity with 6.4. Anti-hallucination guard: include `ls apps/web/app/import/` + `head -60 apps/web/components/CategoryConfirmTable.tsx` (if exists) in REVIEW prompt.

REFACTOR (`sonnet`, in-session): apply review; shared `ConfirmTable` extraction if `CategoryConfirmTable` + `RosterConfirmTable` diverge by ≤ 1 column.

Gate: pre-cycle `npm test` baseline + 4–5 new tests (RED tests + REFACTOR pinning). All green.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 002.4 — xlsx roster import UI
```

Stage: `apps/web/app/import/roster/page.tsx` (new), `apps/web/app/import/roster/roster-flow.tsx` (new), `apps/web/components/RosterConfirmTable.tsx` (new), `apps/web/components/ConfirmTable.tsx` (new — only if extracted), `apps/web/app/import/page.tsx`, `apps/web/lib/api.ts`, `apps/web/__tests__/roster-import.test.tsx`, `docs/progress.md`, `docs/cycles/002.4.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 002.4 commit hash`.

Out of bounds: no `apps/api/` beyond existing endpoint reuse (if architect locks reuse) — if NEW bulk endpoint required, architect should escalate as a sub-scope; no `services/`; no other Phase 4 polish; no wizard (plan-003).

STOP conditions: bulk-create endpoint missing AND architect blocks scope extension; xlsx mime routing breaks existing categories flow; cwd not in expected worktree.

Final report (≤ 200 words): worktree confirmed, files modified, architect agent ID + verdict, bulk endpoint reused or extended, gate count, two commit hashes, deviations.

END PROMPT

---

## Session C — Cycle 002.6 (Phase 5 ops hardening sweep)

BEGIN PROMPT

You are the Cycle 002.6 orchestrator for UNDI. Phase 5 ops hardening sweep: SHA-digest base-image pinning, image-registry choice, per-cycle git tags backfill (or defer), healthcheck-cascade tuning. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify (first action):** cwd MUST be `/Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-002.6` on `cycle/002.6`. STOP if not.

Parallel-safe with 002.2 + 002.4 — `infra/` is disjoint from app code.

Commit authorization given. Reviewer separation mandatory.

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md`.
2. `CLAUDE.md`.
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md`.
4. `docs/plan-002.md` §"CYCLE 002.6".
5. `docs/progress.md`.
6. `infra/Dockerfile.api`, `infra/Dockerfile.ocr`, `infra/Dockerfile.import`, `infra/Dockerfile.web` — current FROM lines.
7. `infra/docker-compose.yml` — current healthcheck stanzas + `depends_on.condition`.
8. `infra/DEPLOY.md` — current deploy procedure; document any registry/tag-strategy additions here.
9. `docs/archive/plan-001/cycles/5.md`, `5-prep.md` — original infra cycle notes for context on healthcheck flap if it surfaced.

Architecture review: **REQUIRED (opus)** — registry choice + tag strategy + healthcheck cascade tuning. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 400 words, `GO`/`NO-GO`. Lock:

- Image registry — `ghcr.io` (GitHub Container Registry, free, public/private) vs Hetzner Container Registry (closer to deploy host, paid). Architect picks; document cost + latency reasoning.
- SHA-digest pinning strategy — pin to current latest digest for each base (capture digest in cycle notes); document Renovate/Dependabot opt-in for automated bumps post-MVP.
- Git tag strategy — backfill `cycle-001.*`–`cycle-002.*` retroactively from `docs/progress.md` hashes, OR skip backfill and tag forward only from now on. Architect locks (recommend forward-only; backfill is noise).
- Healthcheck cascade tuning — review prod logs for flap pattern; tune `interval`, `retries`, `start_period` per service; document baseline + new values.
- `tag-cycle.sh` script — placement (`scripts/tag-cycle.sh`), idempotency, integration with hash-fill flow.

NO-GO → STOP + STATUS.md.

RED (`haiku`, in-session): bash test scripts per plan-002.md §"CYCLE 002.6" RED block. Add:
- `infra/__tests__/registry-pull.sh` — dry-run `docker pull` of each tagged image from chosen registry (skips cleanly if registry creds absent).
- `infra/__tests__/tag-cycle-script.sh` — invoke `scripts/tag-cycle.sh --dry-run`; expect idempotent + readable output.
- `infra/__tests__/healthcheck-syntax.sh` — `docker compose -f infra/docker-compose.yml config` is valid + healthchecks declared on every service.

GREEN (`sonnet`, in-session): pin all `FROM` lines to `@sha256:<digest>`; `scripts/tag-cycle.sh` (reads `docs/progress.md`, tags HEAD with `cycle-<X.Y>`); healthcheck stanza tuning per architect-locked values; CI step in `.github/workflows/` if architect picks (else document the manual push procedure in `infra/DEPLOY.md`).

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-002.md §"CYCLE 002.6" REVIEW checklist + review-checklist.md §Dependencies + every Dockerfile pinned + registry creds env-sourced (never committed) + tag script idempotent + healthcheck values backed by deploy log evidence (cite in cycle notes). Anti-hallucination guard: include `grep -E '^FROM ' infra/Dockerfile.*` + `head -20 scripts/tag-cycle.sh` in REVIEW prompt.

REFACTOR (`sonnet`, in-session): apply review; Renovate config skeleton if architect opts in.

Gate: all three test scripts exit 0; `docker compose config` validates; `scripts/tag-cycle.sh --dry-run` is idempotent.

Commit (subject ≤ 50 chars):

```
chore(infra): cycle 002.6 — ops hardening
```

Stage: `infra/Dockerfile.api`, `Dockerfile.ocr`, `Dockerfile.import`, `Dockerfile.web`, `infra/docker-compose.yml` (healthcheck stanzas only), `infra/__tests__/*.sh` (new), `scripts/tag-cycle.sh` (new), `infra/DEPLOY.md` (registry + tag procedure), `.github/workflows/registry-push.yml` (new — only if architect picks CI path), `renovate.json` (optional), `docs/progress.md`, `docs/cycles/002.6.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 002.6 commit hash`.

Out of bounds: no app code (api/web/ocr); no Caddyfile; no schema; no wizard (plan-003).

STOP conditions: registry creds absent AND architect blocks proceeding; 3 REFACTOR passes without APPROVED; cwd not in expected worktree.

Final report (≤ 200 words): worktree confirmed, files modified, architect agent ID + verdict, registry chosen, digest pins captured (count of `FROM` lines pinned), healthcheck deltas applied, gate result, two commit hashes, deviations.

END PROMPT

---

# P2.B03 — two parallel sessions

Entry state: P2.B02 fully merged into `main`. `git log` shows cycles 002.2 + 002.4 + 002.6 (each with hash-fill).

## Session A — Cycle 002.3 (mark_rosak PATCH action)

BEGIN PROMPT

You are the Cycle 002.3 orchestrator for UNDI. New `mark_rosak` PATCH action on `/api/cells/{id}` distinct from `confirm_rosak`. R-hotkey in `ReviewQueue`. Drops 4.5 disabled-card placeholder. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd MUST be `/Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-002.3` on `cycle/002.3`. STOP if not.

Parallel-safe with 002.5 — disjoint files. Both require P2.B02 merged (`ReviewQueue.tsx` post-002.2-bbox).

Commit authorization given. Reviewer separation mandatory.

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md`.
2. `CLAUDE.md`.
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md`.
4. `docs/plan-002.md` §"CYCLE 002.3".
5. `docs/progress.md`.
6. `docs/cycles/002.2.md` — bbox overlay context (002.3 layers on top of post-002.2 `ReviewQueue.tsx`).
7. `apps/api/UNDI.Api/Endpoints/CellEndpoints.cs` — `PATCH /api/cells/{id}` current implementation.
8. `apps/api/UNDI.Api/Persistence/Entities/BallotCell.cs` — `Status`, `RosakReason` fields.
9. `apps/api/UNDI.Api/Persistence/Enums/BallotCellStatus.cs`, `RosakReason.cs`.
10. `apps/api/UNDI.Api/Persistence/AuditLog.cs` (or wherever audit_log lives) — current variants.
11. `apps/web/components/ReviewQueue.tsx` — current handlers + the disabled-card placeholder shipped in plan-001 cycle 4.5.
12. `apps/web/hooks/useKeyboardShortcuts.ts` (or wherever review keymap lives).
13. `supabase/migrations/001_init.sql` — `rosak_reason_matches_status` CHECK constraint.

Architecture review: **REQUIRED (opus)** — audit_log variant choice + `needs_review → rosak` transition contract. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 400 words, `GO`/`NO-GO`. Lock:

- Audit log variant — `RosakMarked` (new variant) vs reuse existing `Rosak` with discriminator. Architect picks (recommend new variant for clarity).
- `rosak_reason` — request body carries reason OR endpoint hardcodes `no_match`. Architect picks (recommend body-supplied with `no_match` default).
- `mark_rosak` distinction from `confirm_rosak` — documented in cycle notes §"Deviations" so future readers don't conflate (`confirm_rosak`: `Accepted → Rosak`; `mark_rosak`: `NeedsReview → Rosak`).
- `R` hotkey — registered in `useKeyboardShortcuts` keymap, NOT just rendered.
- 4.5 disabled-card placeholder — fully removed (no dead-code residue).

NO-GO → STOP + STATUS.md.

RED (`sonnet`, in-session): test per plan-002.md §"CYCLE 002.3" RED block (`PatchCell_MarkRosak_PromotesNeedsReviewToRosak`). Add:
- `[Fact] PatchCell_MarkRosak_NotFromAccepted_Returns409` — illegal transition.
- `[Fact] PatchCell_MarkRosak_WritesAuditLogVariant` — audit row written with actor + cell + reason.
- `test('R hotkey on needs_review cell calls mark_rosak action')` (web).
- `test('disabled-card placeholder absent from ReviewQueue after 002.3')` (web).

GREEN (`sonnet`, in-session): extend `PatchCellRequest.Action` enum; `CellEndpoints.cs` handler arm for `mark_rosak`; audit_log row write; web `ReviewQueue` handler entry + remove disabled card.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-002.md §"CYCLE 002.3" REVIEW checklist + review-checklist.md §API + new action distinct from `confirm_rosak` + `rosak_reason_matches_status` CHECK still satisfied + audit covers actor + cell + reason + hotkey wired in keymap (not just rendered). Anti-hallucination guard: include `grep -n "mark_rosak\|confirm_rosak" apps/api/UNDI.Api/Endpoints/CellEndpoints.cs` + `grep -n "useKeyboardShortcuts\|hotkey" apps/web/components/ReviewQueue.tsx` in REVIEW prompt.

REFACTOR (`sonnet`, in-session): apply review; cycle notes document the `confirm_rosak` vs `mark_rosak` distinction.

Gate: pre-cycle dotnet+npm baselines + 5 new tests. All green.

Commit (subject ≤ 50 chars):

```
feat(api,web): cycle 002.3 — mark_rosak action
```

Stage: `apps/api/UNDI.Api/Endpoints/CellEndpoints.cs`, `apps/api/UNDI.Api/DTOs/PatchCellRequest.cs` (or wherever the action enum lives), `apps/api/UNDI.Api/Services/AuditLogService.cs` (or equivalent), `apps/api/UNDI.Api.Tests/Endpoints/CellEndpointsTests.cs`, `apps/web/components/ReviewQueue.tsx`, `apps/web/hooks/useKeyboardShortcuts.ts` (if updated), `apps/web/__tests__/review.test.tsx`, `docs/progress.md`, `docs/cycles/002.3.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 002.3 commit hash`.

Out of bounds: no schema migration (CHECK is already in 001_init.sql); no storage bucket (002.5); no plan-003 work; no `confirm_rosak` changes.

STOP conditions: audit variant choice fails reviewer rationale; `rosak_reason_matches_status` CHECK violation; 3 REFACTOR passes without APPROVED; cwd not in expected worktree.

Final report (≤ 200 words): worktree confirmed, files modified, architect agent ID + verdict, audit variant chosen, gate count, two commit hashes, deviations.

END PROMPT

---

## Session B — Cycle 002.5 (Supabase Storage bucket policy)

BEGIN PROMPT

You are the Cycle 002.5 orchestrator for UNDI. Supabase Storage bucket — public-vs-private decision + RLS policy + `image_url` template flip. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → SECURITY-REVIEW (fresh `security-reviewer` via `Agent`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd MUST be `/Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-002.5` on `cycle/002.5`. STOP if not.

**SECURITY TIER** — both `code-reviewer` AND `security-reviewer` must return APPROVED before COMMIT. Threat model required in cycle notes §"Threat model" (per `.claude/rules/cycle-orchestration.md` §Security tier).

Parallel-safe with 002.3 — disjoint files. Requires P2.B02 merged (next migration number after 002.2's bbox migration).

Commit authorization given. Reviewer separation mandatory (both reviewers).

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md`.
2. `CLAUDE.md`.
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md` (read §Security tier carefully).
4. `docs/plan-002.md` §"CYCLE 002.5".
5. `docs/progress.md`.
6. `docs/archive/plan-001/cycles/3.10.md` — current `BallotService.UploadAndEnqueueAsync` implementation + `image_url` template; the cycle's §"Open follow-ups" tracks this very item.
7. `supabase/migrations/001_init.sql` — RLS patterns already in use.
8. `supabase/migrations/<post-002.2>_bbox.sql` — next migration number lives after this.
9. `apps/api/UNDI.Api/Services/BallotService.cs` — PUT-with-JWT current behaviour + `image_url` template.
10. Supabase Storage docs (read inline knowledge, do not fetch) for `storage.objects` RLS pattern + signed-URL endpoint shape.

Architecture review: **REQUIRED (opus)** — public-vs-private bucket + RLS policy + `image_url` shape impact. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 500 words, `GO`/`NO-GO`. Lock:

- Bucket visibility — **private** (recommended given the data sensitivity of votes) vs public. Architect locks.
- RLS policy:
  - read scope — election members (joined via `election_members` table) OR owner-only. Architect picks.
  - write scope — authenticated users with the right role (e.g. owner or counter).
- `image_url` shape — switch to `/storage/v1/object/sign/ballots/<path>?token=<jwt>` for private bucket; signed URL expiry (1h default vs longer for review use case).
- Refresh-signed-URL flow if expiry < typical review session (architect picks expiry; if 1h, REFACTOR pass adds refresh logic).
- Legacy ballot rows backfill — none, OR re-sign on read. Architect locks.

Threat model (write into cycle notes §"Threat model"):
- Attacker can: discover bucket path, attempt anonymous read.
- Mitigation blocks: anonymous read returns 401/403 (RLS), signed-URL token unguessable + signature-verified, signed URL expires.
- Residual risk: signed URL leaked while valid; mitigated by short expiry.

NO-GO → STOP + STATUS.md.

RED (`sonnet`, in-session): test per plan-002.md §"CYCLE 002.5" RED block (signed-URL format). Add:
- `[Fact] Anonymous_GetBallotImage_ReturnsForbidden` — RLS denies anon.
- `[Fact] UploadBallot_ReturnsImageUrl_WithSignedToken` — `image_url` regex matches signed-URL shape.
- `[Fact] SignedUrl_PastExpiry_NoLongerWorks` — token signature verifies expiry.
- pgTAP test for the RLS policy itself (if pgTAP harness is available; else dotnet integration covers it).

GREEN (`sonnet`, in-session): new migration `00N_storage_ballots.sql` — create bucket if absent (`supabase.storage.create_bucket('ballots', false)`), grant RLS policies; `BallotService.UploadAndEnqueueAsync` — calls Storage signed-URL endpoint after PUT; `image_url` template flipped.

REVIEW (fresh `code-reviewer` via `Agent`, haiku): plan-002.md §"CYCLE 002.5" REVIEW checklist + review-checklist.md §Security + RLS denies anonymous read + signed URL expiry configured + `image_url` change covered by integration test (not unit-mock) + legacy backfill documented (if any). Anti-hallucination guard: include `cat supabase/migrations/00N_storage_ballots.sql` + `grep -n "image_url" apps/api/UNDI.Api/Services/BallotService.cs` in REVIEW prompt.

SECURITY-REVIEW (fresh `security-reviewer` via `Agent`, haiku — MUST run AFTER code-reviewer APPROVED): RLS policies vet against threat model + token signature algorithm + expiry honoured + no leaked tokens in logs + signed URL pattern matches Supabase contract. Anti-hallucination guard: include the threat model section verbatim + RLS migration content in the security-review prompt.

REFACTOR (`sonnet`, in-session): apply review; refresh-signed-URL flow if architect locks short expiry.

Gate: pre-cycle dotnet baseline + 4 new tests (or 3 dotnet + 1 pgTAP). All green.

Commit (subject ≤ 50 chars):

```
feat(infra,api): cycle 002.5 — storage RLS
```

Stage: `supabase/migrations/00N_storage_ballots.sql`, `supabase/storage/ballots.sql` (or inline in migration — architect picks), `apps/api/UNDI.Api/Services/BallotService.cs`, `apps/api/UNDI.Api.Tests/Services/BallotServiceTests.cs`, `apps/api/UNDI.Api.Tests/Storage/SignedUrlTests.cs` (if separate), `supabase/tests/storage_rls.sql` (if pgTAP used), `docs/progress.md`, `docs/cycles/002.5.md` (with §Threat model). Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 002.5 commit hash`.

Out of bounds: no `mark_rosak` (002.3); no web changes (image consumer already calls `image_url` opaquely); no plan-003 work.

STOP conditions: architect NO-GO; either reviewer (code or security) keeps `NEEDS FIX` after 3 REFACTOR passes; legacy row backfill scope creeps into this cycle (defer per architect); cwd not in expected worktree.

Final report (≤ 200 words): worktree confirmed, files modified, architect agent ID + verdict, both reviewer agent IDs + verdicts, bucket visibility chosen, expiry value, gate count, two commit hashes, deviations, residual risks logged.

END PROMPT

---

# Inter-batch verification

After every batch (run from `main` post-merge):

1. `git log --oneline -15` — confirm expected cycle + hash-fill commits at the top.
2. **Stack-touching tests:**
   - **P2.B01:** `cd apps/web && npm test` should be green (002.1 tests + pre-existing).
   - **P2.B02:** `cd apps/api && dotnet test` + `cd services/ocr && pytest` + `cd apps/web && npm test` — full suites green.
   - **P2.B03:** same as B02; also `cd supabase && pgtap-test` (or equivalent) if 002.5 uses pgTAP.
3. `grep -r "AUTONOMOUS_RUN_STATUS" /Users/zulfahmi/Desktop/rintis-ai/.worktrees --include="*.md" -l` — should be empty mid-run.
4. Confirm `docs/progress.md` rows for the just-shipped cycles are filled with hashes.
5. Confirm any new follow-up rows landed in `docs/plan-002.md` §"Cycle follow-ups" (if NITs deferred).
6. Worktree cleanup per [Worktree convention](#worktree-convention).

---

# Stop conditions (across all batches)

If any of these occurs, STOP and review before continuing:

- Any cycle writes its own `AUTONOMOUS_RUN_STATUS.md` → user reviews that cycle's failure mode before retrying.
- Working tree dirty between batches with uncommitted work from prior cycle → investigate; do not start next batch.
- Architect NO-GO on any cycle → user redesigns before retrying.
- Test gate regression (cycle N reports lower test count than cycle N-1) → investigate before committing.
- Git push or force-push attempted by any cycle → that is a contract violation; user investigates.
- Cycle attempts to delete tracked files outside its declared file-ownership scope.
- Merge from a cycle branch into `main` is NOT fast-forward → file ownership map was violated; investigate.

---

# Final state (after P2.B03)

- `docs/progress.md` shows all 6 cycles (002.1–002.6) green with hashes.
- `git log --oneline -20` shows 12 new commits (6 cycle + 6 hash-fill).
- `cd apps/api && dotnet test` baseline + new tests green.
- `cd apps/web && npm test` baseline + new tests green.
- `cd services/ocr && pytest` baseline + new tests green (002.2 OCR prompt regression).
- `docs/cycles/002.{1,2,3,4,5,6}.md` filed per cycle notes format.
- `infra/Dockerfile.*` SHA-digest pinned (002.6).
- `supabase/migrations/` has new bbox + storage RLS migrations.
- No `AUTONOMOUS_RUN_STATUS.md` in any worktree or main.
- No remote push, no force ops, no destructive history.

Plan-003 (`docs/parallel-batches-003.md`) ready to start from this state.
