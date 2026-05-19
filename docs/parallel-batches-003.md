# Parallel Batch Orchestration — plan-003 (P3.B01 → P3.B10)

Single canonical source for all plan-003 cycles (003.1 → 003.21). Each batch groups cycles that can run in parallel sessions. User pastes one prompt block per fresh `/clear` session, each inside its own git worktree.

> **Plan-003 starts only after plan-002 fully merged into `main`.** Cycles 003.15 (side-by-side review) + 003.10–13 (counting/upload) depend on plan-002 002.2 (bbox), 002.3 (`mark_rosak`), and 002.5 (storage policy). Plan-003 P3.B01 entry state = post plan-002 P2.B03 final state.

---

## How to use

Same as `docs/parallel-batches-002.md` §"How to use" — fresh worktree per session, paste BEGIN/END PROMPT block, wait for report, verify, merge, clean up. See that file for the canonical procedure.

## Common contract

Same as `docs/parallel-batches-002.md` §"Common contract" — reviewer separation, mandatory reads (path-anchored), architect gate, commit/hash-fill cadence, security-tier rules.

**Plan-003 additions:**

- **Progress tracker:** `docs/plan-003-progress.md` (separate from plan-002's `docs/progress.md`). Each cycle's hash-fill commit updates this file's row for the cycle.
- **Security-tier cycles:** 003.8, 003.9, 003.13, 003.21. All four require `security-reviewer` second pass AFTER `code-reviewer` APPROVED. Threat model required in cycle notes.

## Worktree convention

Same as plan-002 doc; per cycle:

- Path: `/Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-003.<N>/`
- Branch: `cycle/003.<N>`

Setup + cleanup commands identical (swap `002.X` → `003.X`).

## Merge protocol

Same as plan-002 doc. Within a batch the file-ownership map guarantees no overlap, so merges should be fast-forward. Across batches, merge in dependency order (within a batch, order is cosmetic).

---

## Batch summary

| Batch | Sessions | Wall-time hint | Notes |
|---|---|---|---|
| **P3.B01** | 003.1 ‖ 003.2 | 60–120 min | Roots. Landing page + wizard shell. Both opus architect. |
| **P3.B02** | 003.3 ‖ 003.4 ‖ 003.8 | 90–180 min | Post-shell. Mode picker (trivial) + candidates manual (haiku) + register/login modal (**security tier**). |
| **P3.B03** | 003.5 | 90–180 min | Solo. Doc-upload + LLM extract; depends on 003.4 (UI) + 003.8 (modal). Opus architect. |
| **P3.B04** | 003.6 ‖ 003.10 ‖ 003.17 | 60–150 min | Grouping (opus) + count mode picker (trivial) + camera scaffold (opus). All depend only on 003.2 or 003.5. |
| **P3.B05** | 003.7 ‖ 003.11 | 60–120 min | Categories (opus) + bulk preflight (haiku). Both depend on B04 outputs. |
| **P3.B06** | 003.9 ‖ 003.12 | 90–180 min | LLM abuse mitigation (**security**) + bulk upload + retry (opus). Both depend on B05 outputs. |
| **P3.B07** | 003.13 ‖ 003.18 | 90–180 min | Counting progress + resume URL (**security**) + capture pipeline (haiku). Both depend on B06's 003.12. |
| **P3.B08** | 003.14 ‖ 003.19 ‖ 003.21 | 60–120 min | Results summary (haiku) + capture loop (trivial) + telegram notify (**security**). All depend on B07 outputs. |
| **P3.B09** | 003.15 ‖ 003.20 | 90–180 min | Side-by-side review (opus, needs **plan-002 002.2 + 002.3**) + jobs dashboard (haiku). |
| **P3.B10** | 003.16 | 60–120 min | Solo. Confirm + final result dashboard (haiku). |

Critical path = 10 batches (003.2 → 003.4 → 003.5 → 003.6 → 003.7 → 003.11 → 003.12 → 003.13 → 003.14 → 003.15 → 003.16 = 11 cycles serial). Total = 21 cycles. ~50% wall-time saved.

---

## File ownership map (conflict avoidance)

| Cycle | Primary directories | New top-level files |
|---|---|---|
| 003.1 | `apps/web/app/page.tsx`, `apps/web/components/` | `LandingHero.tsx` |
| 003.2 | `apps/web/app/setup/`, `apps/web/lib/wizard/` | `wizard-state.schema.ts`, `useWizardState.ts`, `setup/layout.tsx` |
| 003.3 | `apps/web/app/setup/mode/` | `ModePicker.tsx`, `BallotThumbnailSingle.tsx`, `BallotThumbnailMulti.tsx` |
| 003.4 | `apps/web/app/setup/candidates/`, `apps/web/components/wizard/` | `CandidatesStep.tsx` |
| 003.5 | `services/ocr/` (extend `/import/roster`), `apps/web/app/setup/candidates/`, `apps/web/components/wizard/` | `DocUploadModal.tsx`, format extractors in Python |
| 003.6 | `apps/web/app/setup/grouping/`, `services/ocr/` (new endpoint) | `GroupingStep.tsx`, `services/ocr/group_suggest.py` |
| 003.7 | `apps/web/app/setup/categories/`, `services/ocr/` (new endpoint) | `CategoriesStep.tsx`, `services/ocr/categories_extract.py` |
| 003.8 | `apps/web/components/auth/`, `apps/api/UNDI.Api/Endpoints/SetupEndpoints.cs` (new) | `RegisterModal.tsx`, `LoginModal.tsx`, `/api/setups` endpoint |
| 003.9 | `apps/api/UNDI.Api/Middleware/`, `apps/web/components/turnstile/`, `services/ocr/` (rate-limit hooks) | `RateLimitMiddleware.cs`, `TurnstileWidget.tsx` |
| 003.10 | `apps/web/app/setup/count/` | `CountModePicker.tsx` |
| 003.11 | `apps/web/components/upload/` | `UploadPreflight.tsx`, `image-preflight.ts` |
| 003.12 | `apps/web/app/elections/[id]/upload/`, `apps/api/UNDI.Api/Endpoints/BallotEndpoints.cs` | `BulkUploadProgress.tsx`, `/api/ballots/bulk` |
| 003.13 | `apps/web/app/elections/[id]/counting/`, `apps/api/UNDI.Api/Endpoints/`, `apps/api/UNDI.Api/Auth/` | `CountingProgress.tsx`, `ResumeTokenService.cs`, `/counting-status` endpoint |
| 003.14 | `apps/web/app/elections/[id]/results-preview/`, `apps/api/UNDI.Api/Endpoints/` | `ResultsSummary.tsx`, `/tally-by-confidence` endpoint |
| 003.15 | `apps/web/app/elections/[id]/review/`, `apps/web/components/review/` | extends existing review.tsx; `VoteRow.tsx`, `useReviewFilter.ts` |
| 003.16 | `apps/web/app/elections/[id]/dashboard/`, `apps/api/UNDI.Api/Endpoints/` | `FinalDashboard.tsx`, `/finalise` endpoint |
| 003.17 | `apps/web/app/elections/[id]/capture/`, `apps/web/components/capture/` | `BallotCamera.tsx`, jscanify wrapper |
| 003.18 | `apps/web/components/capture/`, `apps/web/lib/capture/` | `CapturePipeline.tsx`, `crop-resize.ts` |
| 003.19 | `apps/web/app/elections/[id]/capture/`, `apps/web/lib/wizard/` | session counter wiring |
| 003.20 | `apps/web/app/elections/page.tsx`, `apps/web/components/jobs/` | `JobsList.tsx`, pagination helpers |
| 003.21 | `apps/api/UNDI.Api/Telegram/`, `supabase/migrations/` | `TelegramBindingService.cs`, `user_telegram_bindings` table |

P3.B01 conflict check: 003.1 owns root `page.tsx`; 003.2 owns `app/setup/*` — disjoint.

P3.B02 conflict check: 003.3 owns `app/setup/mode/`; 003.4 owns `app/setup/candidates/`; 003.8 owns `components/auth/` + new `/api/setups`. Disjoint.

P3.B04 conflict check: 003.6 owns `app/setup/grouping/` + a Python endpoint; 003.10 owns `app/setup/count/`; 003.17 owns `app/elections/[id]/capture/`. Disjoint.

P3.B05 conflict check: 003.7 owns `app/setup/categories/` + Python endpoint; 003.11 owns `components/upload/`. Disjoint.

P3.B06 conflict check: 003.9 owns middleware/Turnstile (additive in api + new component in web); 003.12 owns `app/elections/[id]/upload/` + new `/api/ballots/bulk`. Disjoint.

P3.B07 conflict check: 003.13 owns `app/elections/[id]/counting/` + auth-token service; 003.18 owns `components/capture/`. Disjoint.

P3.B08 conflict check: 003.14 owns `app/elections/[id]/results-preview/`; 003.19 owns `app/elections/[id]/capture/` (session counter, additive); 003.21 owns `apps/api/UNDI.Api/Telegram/` + new migration. Disjoint.

P3.B09 conflict check: 003.15 owns `app/elections/[id]/review/` (extends post-002.2 + 002.3 file); 003.20 owns `app/elections/page.tsx` (replaces plan-001 list view). Disjoint.

---

# P3.B01 — two parallel sessions

Entry state: plan-002 P2.B03 merged. `git log --oneline` shows all 12 plan-002 commits. `docs/plan-003-progress.md` exists with all rows "Not started".

## Session A — Cycle 003.1 (Landing page + CTA routing)

BEGIN PROMPT

You are the Cycle 003.1 orchestrator for UNDI. Landing page that replaces the plan-002 002.1 root-redirect. Hero + "Start Counting" + "Log in" CTAs. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** `git worktree list` must show cwd = `/Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-003.1` on branch `cycle/003.1`. If not, STOP.

Commit authorization given. Reviewer separation mandatory. If `Agent` unavailable → STOP + `AUTONOMOUS_RUN_STATUS.md`.

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md`.
2. `CLAUDE.md` (worktree root).
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md`.
4. `docs/plan-003.md` §Context + §"CYCLE 003.1".
5. `docs/plan-003-progress.md`.
6. `apps/web/app/page.tsx` — post-002.1 root-redirect implementation; this cycle replaces it.
7. `apps/web/middleware.ts` — current auth-bounce; document where it moves to (middleware-level for `/elections/*` only).
8. `apps/web/components/` — existing shadcn primitives + tailwind tokens.

Architecture review: **REQUIRED (opus)** — copy + visual hierarchy + nav-from-landing routing. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 400 words, `GO`/`NO-GO`. Lock:

- Hero copy + secondary subhead (final wording for primary "Start Counting" + secondary "Log in"); architect approves brand voice match.
- Where the existing auth-bounce relocates (middleware matcher pattern — `/elections/*` only).
- Component hierarchy — single `<LandingHero>` vs split into `<Hero>` + `<CtaPair>`.
- Tailwind + shadcn primitives only; no new deps.
- Behaviour for authed user who lands on `/` — still see landing (and click "Start Counting" → wizard), OR auto-redirect to `/elections`. Recommend show landing (clean shortcut to "+ New Count").

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.1". Anti-hallucination guard: include `cat apps/web/app/page.tsx` + `cat apps/web/middleware.ts` in REVIEW prompt body.

Gate: pre-cycle `npm test` baseline + 1–2 new tests passing.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 003.1 — landing page
```

Stage: `apps/web/app/page.tsx`, `apps/web/components/LandingHero.tsx`, `apps/web/middleware.ts` (if matcher updated), `apps/web/app/__tests__/landing.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.1.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.1 commit hash`.

Out of bounds: no wizard scaffolding (003.2); no register modal (003.8); no `apps/api/`; no `services/`; no plan-002 work.

STOP conditions: architect NO-GO; 3 REFACTOR passes without APPROVED; `npm test` fails for non-RED reason; cwd not in expected worktree.

Final report (≤ 200 words): worktree confirmed, files modified, architect agent ID + verdict (1-line), gate count, two commit hashes, deviations.

END PROMPT

---

## Session B — Cycle 003.2 (Setup wizard shell + URL-driven state machine)

BEGIN PROMPT

You are the Cycle 003.2 orchestrator for UNDI. Wizard scaffolding: `/setup/{mode,candidates,grouping,categories,count}` routes + sessionStorage state machine + step guard. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `/Users/zulfahmi/Desktop/rintis-ai/.worktrees/ballot-counter-003.2` on `cycle/003.2`. STOP if not.

Parallel-safe with 003.1 (disjoint files).

Commit authorization given. Reviewer separation mandatory.

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md`.
2. `CLAUDE.md`.
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md`.
4. `docs/plan-003.md` §Context + §"CYCLE 003.2".
5. `docs/plan-003-progress.md`.
6. `apps/web/app/` directory layout (Next.js 16 routing).
7. `apps/web/lib/` — current hooks + utility layout pattern.
8. `apps/web/package.json` — confirm zod (or pick a validation lib).

Architecture review: **REQUIRED (opus)** — state-machine shape, persistence layer choice, step-guard semantics. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 400 words, `GO`/`NO-GO`. Lock:

- Routes — `/setup/{mode,candidates,grouping,categories,count}/page.tsx` (named routes — recommended) vs `/setup/[step]/page.tsx` (dynamic with internal switch). Architect picks.
- Persistence — `sessionStorage` (recommended; preserves on refresh, clears on tab close) vs `localStorage` (persists across sessions, riskier for stale state) vs server-side draft (overkill at wizard stage).
- State schema — zod-typed; versioned key (`undi_wizard_state_v1`); migration on schema change.
- Step guard — server component vs client component in `app/setup/layout.tsx`; redirect logic (out-of-order → earliest unfilled).
- Back/forward browser nav — preserve state; do NOT clear on back-button to previous step.
- SSR safety — sessionStorage read only inside `useEffect` or client component.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.2". Anti-hallucination guard: include `ls apps/web/app/setup/` (if exists) + `cat apps/web/lib/wizard-state.schema.ts` (if created) in REVIEW prompt body.

Gate: pre-cycle `npm test` baseline + 2 new tests (step guard + sessionStorage roundtrip).

Commit (subject ≤ 50 chars):

```
feat(web): cycle 003.2 — wizard shell
```

Stage: `apps/web/app/setup/layout.tsx` (new), `apps/web/app/setup/{mode,candidates,grouping,categories,count}/page.tsx` (placeholders), `apps/web/lib/wizard/wizard-state.schema.ts`, `apps/web/lib/wizard/useWizardState.ts`, `apps/web/__tests__/wizard-state.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.2.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.2 commit hash`.

Out of bounds: no actual step UI bodies (those land 003.3–003.10); no auth (003.8); no `apps/api/`; no `services/`.

STOP conditions: architect NO-GO; sessionStorage SSR boundary not solvable in 3 REFACTOR passes; cwd not in expected worktree.

Final report (≤ 200 words): worktree confirmed, route layout chosen, persistence layer locked, gate count, two commit hashes, deviations.

END PROMPT

---

# P3.B02 — three parallel sessions

Entry state: P3.B01 merged. `docs/plan-003-progress.md` shows 003.1 + 003.2 with hashes.

## Session A — Cycle 003.3 (Single vs multi mode picker)

BEGIN PROMPT

You are the Cycle 003.3 orchestrator for UNDI. Visual tile picker for single-vs-multi-category mode. Fresh context. Worktree-isolated. Run RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.3` on `cycle/003.3`. STOP if not.

Parallel-safe with 003.4 + 003.8.

**Architecture review: none** per `docs/plan-003.md` §"CYCLE 003.3" (locked schema `mode: 'single' | 'multi'`). Skip architect call.

Commit authorization given. Reviewer separation mandatory.

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md`.
2. `CLAUDE.md`.
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md`.
4. `docs/plan-003.md` §"CYCLE 003.3".
5. `docs/cycles/003.2.md` — `useWizardState` hook contract.
6. `apps/web/app/setup/mode/page.tsx` (placeholder from 003.2).
7. `apps/web/lib/wizard/` — wizard state schema.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.3". Anti-hallucination guard: include `cat apps/web/lib/wizard/wizard-state.schema.ts` in REVIEW prompt.

Gate: pre-cycle `npm test` + 2 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 003.3 — mode picker
```

Stage: `apps/web/app/setup/mode/page.tsx`, `apps/web/components/wizard/ModePicker.tsx`, `apps/web/components/wizard/BallotThumbnailSingle.tsx`, `apps/web/components/wizard/BallotThumbnailMulti.tsx`, `apps/web/lib/wizard/messages.ts` (if extracted), `apps/web/__tests__/setup-mode.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.3.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.3 commit hash`.

Out of bounds: no candidates step (003.4); no auth (003.8); no `apps/api/`.

STOP conditions: 3 REFACTOR passes without APPROVED; cwd not in expected worktree.

Final report (≤ 200 words): files modified, gate count, two commit hashes, deviations.

END PROMPT

---

## Session B — Cycle 003.4 (Candidates manual entry)

BEGIN PROMPT

You are the Cycle 003.4 orchestrator for UNDI. Candidates manual-entry step with add/edit/delete + free-text groups chip-input. Fresh context. Worktree-isolated. Run ARCHITECT (required, haiku) → RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.4` on `cycle/003.4`. STOP if not.

Parallel-safe with 003.3 + 003.8.

Commit authorization given. Reviewer separation mandatory.

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md`.
2. `CLAUDE.md`.
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md`.
4. `docs/plan-003.md` §"CYCLE 003.4".
5. `docs/cycles/003.2.md` — wizard state schema.
6. `apps/web/app/elections/[id]/candidates/` — existing plan-001 candidates UI (reuse primitives where possible).
7. `apps/web/components/` — existing `CandidateRow` / `CandidatesTable` primitives if they exist.
8. `apps/web/lib/wizard/wizard-state.schema.ts` — `Candidate` shape; extend if architect approves.

Architecture review: **REQUIRED (haiku)** — candidate-row shape + edit/delete pattern + free-text groups chip-input shape. Spawn `software-architect` (haiku) BEFORE RED. Verdict ≤ 300 words, `GO`/`NO-GO`. Lock:

- Reuse existing `CandidateRow`/`CandidatesTable` vs new `CandidatesStep` (recommend reuse primitives, new step container).
- Inline-edit pattern — input swap in place vs modal dialog (recommend in-place).
- `groups` chip input — comma-typed string parsed on blur vs explicit add-chip UI (recommend explicit add-chip for clarity).
- Duplicate detection — case-insensitive normalised-name match.
- "Upload document instead" link target — routes to 003.5 entry (which doesn't exist yet); use placeholder route + TODO link for now, wired in 003.5.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.4". Anti-hallucination guard: include `ls apps/web/app/elections/[id]/candidates/` + `cat apps/web/lib/wizard/wizard-state.schema.ts` in REVIEW prompt.

Gate: pre-cycle `npm test` + 3 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 003.4 — candidates step
```

Stage: `apps/web/app/setup/candidates/page.tsx`, `apps/web/components/wizard/CandidatesStep.tsx`, `apps/web/components/wizard/GroupsChipInput.tsx` (if extracted), `apps/web/lib/wizard/wizard-state.schema.ts` (extend if needed), `apps/web/__tests__/setup-candidates.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.4.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.4 commit hash`.

Out of bounds: no doc-upload (003.5); no grouping LLM (003.6); no `apps/api/`; no `services/`.

STOP conditions: architect NO-GO; 3 REFACTOR passes without APPROVED; cwd not in expected worktree.

Final report (≤ 200 words): files modified, architect verdict, gate count, two commit hashes, deviations.

END PROMPT

---

## Session C — Cycle 003.8 (Register/login modal + anon→authed state transition)

BEGIN PROMPT

You are the Cycle 003.8 orchestrator for UNDI. Modal-driven register/login + anon-to-authed state transfer via `/api/setups` endpoint. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → SECURITY-REVIEW (fresh `security-reviewer` via `Agent`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.8` on `cycle/003.8`. STOP if not.

**SECURITY TIER** — `code-reviewer` AND `security-reviewer` BOTH must APPROVE. Threat model required in cycle notes §"Threat model" per `.claude/rules/cycle-orchestration.md` §Security tier.

Parallel-safe with 003.3 + 003.4 (disjoint files).

Commit authorization given. Reviewer separation mandatory (both reviewers).

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md`.
2. `CLAUDE.md`.
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md`.
4. `docs/plan-003.md` §"CYCLE 003.8".
5. `docs/archive/plan-001/cycles/4.1.md` — Supabase auth current implementation (login page, middleware, `useSession`).
6. `apps/web/lib/supabase/{server,client}.ts`.
7. `apps/web/app/login/page.tsx`, `apps/web/app/auth/callback/route.ts`.
8. `apps/api/UNDI.Api/Endpoints/` — current endpoint patterns + DI conventions; identify where `/api/setups` lives.
9. `apps/api/UNDI.Api/Persistence/Entities/` — `Election`, `Candidate`, `Category`, `Template`, `Membership` entities for transactional insert.
10. `apps/web/lib/wizard/useWizardState.ts` — sessionStorage hook (003.2 output).

Architecture review: **REQUIRED (opus)** — anon-to-authed state transfer mechanism + draft-Setup payload schema + idempotency + Supabase social provider config. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 500 words, `GO`/`NO-GO`. Lock:

- Modal vs full-page register — modal overlay on wizard step (recommended; avoids navigating away).
- Social providers — Google OAuth (Supabase built-in) baseline; defer GitHub/etc. to follow-up.
- `/api/setups` POST shape — single transactional payload `{mode, candidates, categories, groups, client_token}`; returns `{election_id}`.
- Idempotency — `client_token` (UUID generated client-side, persisted in sessionStorage) ensures re-POST returns same election.
- Re-auth in same session (token expiry) — modal re-prompts; on success, NEW POST with same client_token is idempotent.
- Anon state → authed payload — wizard reads sessionStorage on modal-close-success, serialises, POSTs.
- Cookie strategy — Supabase `@supabase/ssr` standard; HttpOnly + Secure + SameSite=Lax.
- OAuth callback URL — already wired in 4.1; reuse.

Threat model (write into cycle notes §"Threat model"):
- Attacker can: spoof `client_token`, attempt session fixation, replay POST.
- Mitigation blocks: server-side rate-limit on `/api/setups`; `client_token` scoped to authed user; transactional insert rolls back on partial failure.
- Residual risk: race between two browser tabs with same `client_token`.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.8" (`SetupRequest` + idempotency facts inline). Anti-hallucination guard: include `cat apps/web/lib/supabase/server.ts` + `grep -rn "supabase" apps/api/UNDI.Api/` in REVIEW prompt.

SECURITY-REVIEW (after code-reviewer APPROVED): threat model vs cycle code; CSRF on `/api/setups`; token cookie flags; OAuth callback URL pinned; idempotency-key not spoofable.

Gate: pre-cycle `dotnet test` + `npm test` baselines + 4 new tests (2 dotnet idempotency/transactional + 2 web modal behaviour).

Commit (subject ≤ 50 chars):

```
feat(web,api): cycle 003.8 — auth gate
```

Stage: `apps/web/components/auth/RegisterModal.tsx`, `apps/web/components/auth/LoginModal.tsx`, `apps/web/lib/wizard/setup-payload.ts`, `apps/web/lib/wizard/useWizardState.ts` (if extended), `apps/api/UNDI.Api/Endpoints/SetupEndpoints.cs`, `apps/api/UNDI.Api/DTOs/SetupRequest.cs`, `apps/api/UNDI.Api/Services/SetupService.cs`, `apps/api/UNDI.Api/Persistence/Configurations/...`, `apps/api/UNDI.Api.Tests/Endpoints/SetupEndpointsTests.cs`, `apps/web/__tests__/auth-modal.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.8.md` (with §Threat model). Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.8 commit hash`.

Out of bounds: no LLM endpoints (003.5/6/7/9); no wizard step bodies (those are 003.3/4/6/7/10); no plan-002 work.

STOP conditions: architect NO-GO; either reviewer keeps `NEEDS FIX` after 3 REFACTOR passes; idempotency cannot be proved by integration test; cwd not in expected worktree.

Final report (≤ 200 words): files modified, architect verdict, both reviewer verdicts, social providers wired, gate count, two commit hashes, deviations, residual risks logged.

END PROMPT

---

# P3.B03 — solo session

Entry state: P3.B02 merged. `docs/plan-003-progress.md` shows 003.1–003.4 + 003.8 with hashes.

## Session A — Cycle 003.5 (Candidates doc-upload + LLM extract)

BEGIN PROMPT

You are the Cycle 003.5 orchestrator for UNDI. Extend Python `/import/roster` to multi-format (pdf/doc/ppt/xls/img/heic); wire wizard's "Upload document" → 003.8 register modal → file upload → preview → confirm. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW (fresh `code-reviewer` via `Agent`) → (REFACTOR → REVIEW)* → APPROVED → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.5` on `cycle/003.5`. STOP if not.

Solo session. Depends on 003.4 + 003.8.

Commit authorization given. Reviewer separation mandatory.

Mandatory reads:

1. `/Users/zulfahmi/Desktop/rintis-ai/CLAUDE.md`.
2. `CLAUDE.md`.
3. `/Users/zulfahmi/Desktop/rintis-ai/.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md`.
4. `docs/plan-003.md` §"CYCLE 003.5".
5. `docs/archive/plan-001/cycles/6.1.md` — existing `/import/roster` Python endpoint (xlsx baseline).
6. `docs/cycles/002.4.md` — `/import/roster` web page from plan-002 (standalone version; this cycle generalises into wizard).
7. `docs/cycles/003.4.md` — `CandidatesStep` UI.
8. `docs/cycles/003.8.md` — register/login modal API.
9. `services/ocr/main.py`, `services/ocr/roster.py`, `services/ocr/gemini_client.py`.
10. `services/ocr/requirements.txt` (or `pyproject.toml`).
11. `apps/web/components/wizard/CandidatesStep.tsx` (003.4 output).
12. `apps/web/components/auth/RegisterModal.tsx` (003.8 output).

Architecture review: **REQUIRED (opus)** — file-format extraction library choice + LLM prompt v2 + auth-gate transition + endpoint contract. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 500 words, `GO`/`NO-GO`. Lock:

- Extraction library — `unstructured` Python all-in-one (recommended for breadth: pdf/doc/ppt/xls/img all handled) vs per-format libs (`pdf-parse` Node, `mammoth` Node, `python-docx`/`python-pptx` Python). Architect picks (recommend `unstructured` for single dep, single prompt path).
- Endpoint contract — extend `POST /import/roster` (file → `RosterImportResult`) to accept the new mime types OR add `POST /import/roster/extract` as a separate format-detect endpoint. Architect picks (recommend extending — same shape).
- Gemini prompt v2 — multi-format-aware structured-output prompt; locks JSON schema.
- HEIC/HEIF handling — Pillow + pillow-heif preprocessor (architect approves; document install in service Dockerfile).
- Auth gate transition — wizard's "Upload document" button checks `useSession` → if no session, open 003.8 RegisterModal → onAuthSuccess → re-open file picker. Architect locks UX state machine.
- Result preview table — TanStack Table v8 (already in deps); inline-edit + per-row error UI; confirm pushes candidates into wizard state.
- File size cap — 5MB pre-server (matches 003.9 future enforcement; defense-in-depth even before 003.9).

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.5" (Python integration tests per format + web modal flow tests). Anti-hallucination guard: include `head -60 services/ocr/main.py` + `grep -n "RegisterModal\|useSession" apps/web/components/wizard/CandidatesStep.tsx` in REVIEW prompt.

Gate: pre-cycle `pytest` (services/ocr) + `npm test` baselines + ≥ 4 new tests (1 pdf, 1 docx or xlsx new format, 1 image, 1 web modal flow). Network tests marked `@pytest.mark.real_gemini`; skip cleanly when `GEMINI_API_KEY` absent.

Commit (subject ≤ 50 chars):

```
feat(web,ocr): cycle 003.5 — doc upload
```

Stage: `services/ocr/main.py`, `services/ocr/roster.py`, `services/ocr/extractors/` (new dir if architect picks unstructured wrapper), `services/ocr/requirements.txt` (or `pyproject.toml`), `services/ocr/tests/test_roster_multiformat.py`, `apps/web/components/wizard/CandidatesStep.tsx` (wire upload button), `apps/web/components/wizard/DocUploadModal.tsx` (new), `apps/web/lib/api.ts` (extend with `extractRoster` call), `apps/web/__tests__/doc-upload.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.5.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.5 commit hash`.

Out of bounds: no abuse mitigation (003.9 — rate-limit/Turnstile); no grouping LLM (003.6); no categories upload (003.7 mirrors this); no `apps/api/`.

STOP conditions: architect NO-GO; `unstructured` (or chosen lib) install fails in service Dockerfile; Gemini prompt cannot produce valid JSON after 3 prompt iterations; cwd not in expected worktree.

Final report (≤ 200 words): files modified, architect verdict, extraction lib chosen, formats validated by integration tests, gate count, two commit hashes, deviations.

END PROMPT

---

# P3.B04 — three parallel sessions

Entry state: P3.B03 merged. 003.5 hash visible.

## Session A — Cycle 003.6 (Grouping UI + auto-grouping LLM call)

BEGIN PROMPT

You are the Cycle 003.6 orchestrator for UNDI. Grouping step UI + new Python `/import/group-suggest` endpoint. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.6` on `cycle/003.6`. STOP if not.

Parallel-safe with 003.10 + 003.17 (disjoint files).

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.6", `docs/cycles/003.4.md` (candidates), `docs/cycles/003.5.md` (DocUploadModal pattern for auth-gated LLM call), `services/ocr/{main,roster,gemini_client}.py`, `apps/web/lib/wizard/wizard-state.schema.ts`.

Architecture review: **REQUIRED (opus)** — group-tag shape + auto-suggest LLM API + skip path. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 400 words. Lock:

- Group-tag UI — chips with type-ahead suggestions from existing tag set.
- `/import/group-suggest` — POST `{candidates: [{name, current_groups?}]}` → returns `{suggestions: [{name, groups: [...]}]}`; LLM prompt locked.
- Skip path — "Skip grouping" sets all `groups: []` and advances.
- Auth gate — reuses 003.5 `DocUploadModal` infrastructure (same modal, different action). Architect confirms reuse.
- Max group count per candidate — soft cap (10); UI warns at 5.
- Tag-name validation — no special chars that break `required_group` schema match in plan-001.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.6". Anti-hallucination guard: include `head -40 services/ocr/main.py` + `cat apps/web/components/wizard/DocUploadModal.tsx` in REVIEW prompt.

Gate: pre-cycle baselines + 3 new tests (1 Python prompt-pinning, 1 skip path web, 1 add-tag web).

Commit (subject ≤ 50 chars):

```
feat(web,ocr): cycle 003.6 — grouping
```

Stage: `apps/web/app/setup/grouping/page.tsx`, `apps/web/components/wizard/GroupingStep.tsx`, `apps/web/lib/api.ts` (extend), `services/ocr/main.py`, `services/ocr/group_suggest.py` (new), `services/ocr/tests/test_group_suggest.py`, `apps/web/__tests__/setup-grouping.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.6.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.6 commit hash`.

Out of bounds: no categories step (003.7); no count mode picker (003.10); no `apps/api/`.

STOP conditions: architect NO-GO; LLM prompt produces invalid JSON after 3 iterations; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, gate count, two commit hashes, deviations.

END PROMPT

---

## Session B — Cycle 003.10 (Counting mode picker)

BEGIN PROMPT

You are the Cycle 003.10 orchestrator for UNDI. `/setup/count` two-tile picker (upload existing photos vs camera capture). Fresh context. Worktree-isolated. Run RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.10` on `cycle/003.10`. STOP if not.

Parallel-safe with 003.6 + 003.17.

**Architecture review: none** per `docs/plan-003.md` §"CYCLE 003.10" (mirrors 003.3 tile primitive). Skip architect call.

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.10", `docs/cycles/003.3.md` (tile primitive), `apps/web/components/wizard/ModePicker.tsx` (reuse pattern).

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.10". Anti-hallucination guard: include `cat apps/web/components/wizard/ModePicker.tsx` in REVIEW prompt.

Gate: pre-cycle `npm test` + 2 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 003.10 — count picker
```

Stage: `apps/web/app/setup/count/page.tsx`, `apps/web/components/wizard/CountModePicker.tsx`, `apps/web/__tests__/setup-count.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.10.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.10 commit hash`.

Out of bounds: no upload/capture impl (003.11/003.17); no `apps/api/`.

STOP conditions: 3 REFACTOR passes; cwd not in expected worktree.

Final report (≤ 200 words): files, gate count, two commit hashes, deviations.

END PROMPT

---

## Session C — Cycle 003.17 (Camera + auto-edge detection via jscanify)

BEGIN PROMPT

You are the Cycle 003.17 orchestrator for UNDI. Camera capture screen with jscanify auto-edge-detect + permission fallback. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.17` on `cycle/003.17`. STOP if not.

Parallel-safe with 003.6 + 003.10 (disjoint files). 003.18 depends on this output.

Commit authorization given. Reviewer separation mandatory.

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.17", `docs/plan-003.md` §Stack (jscanify dep), `apps/web/app/elections/[id]/` (sibling routes), `apps/web/package.json`.

Architecture review: **REQUIRED (opus)** — jscanify integration + camera permission UX + iOS Safari quirks + fallback path. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 400 words. Lock:

- jscanify version + import path — pin to latest stable; lazy-load via `dynamic(() => import('jscanify'), { ssr: false })`.
- Permission flow — `navigator.mediaDevices.getUserMedia({video: {facingMode: 'environment'}})`; on denial → friendly fallback + link to 003.11 upload path.
- iOS Safari autoplay — `<video playsInline muted>` + user-gesture-triggered start.
- 4-corner stability threshold — 500ms hold OR stable-frames count (architect picks).
- Capture trigger — auto on stability OR user-confirmed tap (recommend auto, with manual override button).
- SSR safety — full client component; no SSR render.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.17". Anti-hallucination guard: include `cat apps/web/package.json | grep jscanify` + `head -50 apps/web/components/capture/BallotCamera.tsx` (if created) in REVIEW prompt.

Gate: pre-cycle `npm test` + 3 new tests (mocked jscanify event, permission denied fallback, no-camera fallback).

Commit (subject ≤ 50 chars):

```
feat(web): cycle 003.17 — camera capture
```

Stage: `apps/web/app/elections/[id]/capture/page.tsx`, `apps/web/components/capture/BallotCamera.tsx`, `apps/web/components/capture/CameraFallback.tsx`, `apps/web/lib/capture/jscanify-wrapper.ts`, `apps/web/package.json`, `apps/web/package-lock.json` (or pnpm-lock.yaml), `apps/web/__tests__/camera.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.17.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.17 commit hash`.

Out of bounds: no crop/resize/upload pipeline (003.18); no `apps/api/`.

STOP conditions: architect NO-GO; jscanify install fails OR is incompatible with Next.js 16 + SSR; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, jscanify version pinned, gate count, two commit hashes, deviations.

END PROMPT

---

# P3.B05 — two parallel sessions

Entry state: P3.B04 merged. 003.6 + 003.10 + 003.17 hashes visible.

## Session A — Cycle 003.7 (Categories entry)

BEGIN PROMPT

You are the Cycle 003.7 orchestrator for UNDI. Categories entry step (manual + doc-upload mirror of 003.4/003.5); auto-skip if mode=single. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.7` on `cycle/003.7`. STOP if not.

Parallel-safe with 003.11.

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.7", `docs/cycles/003.4.md`, `docs/cycles/003.5.md`, `docs/cycles/003.6.md` (groups list), `services/ocr/`, `apps/web/components/wizard/`.

Architecture review: **REQUIRED (opus)** — category shape + `required_group` UI + endpoint reuse. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 400 words. Lock:

- Category row — `{name, required_group?}`; `required_group` dropdown sourced from 003.6 groups.
- Doc-upload — new Python `/import/categories` endpoint OR mode flag on `/import/roster`? Architect picks (recommend separate endpoint for clarity).
- Auto-skip — if `state.mode === 'single'`, layout-level guard redirects past this step; creates default category `{name: 'Vote', required_group: null}` in state.
- Reuse 003.5 `DocUploadModal` infra (different action).
- Categories prompt variant — Gemini prompt v2 distinct from roster prompt.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.7". Anti-hallucination guard: include `cat apps/web/lib/wizard/wizard-state.schema.ts` + `head -40 services/ocr/main.py` in REVIEW prompt.

Gate: pre-cycle baselines + 4 new tests (auto-skip + manual add + dropdown sourced from groups + doc-upload mirror).

Commit (subject ≤ 50 chars):

```
feat(web,ocr): cycle 003.7 — categories
```

Stage: `apps/web/app/setup/categories/page.tsx`, `apps/web/components/wizard/CategoriesStep.tsx`, `apps/web/app/setup/layout.tsx` (auto-skip guard), `apps/web/lib/api.ts`, `services/ocr/main.py`, `services/ocr/categories_extract.py` (new), `services/ocr/tests/test_categories_extract.py`, `apps/web/__tests__/setup-categories.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.7.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.7 commit hash`.

Out of bounds: no abuse mitigation (003.9); no `apps/api/` beyond reuse.

STOP conditions: architect NO-GO; auto-skip breaks back-button nav; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, endpoint shape, gate count, two commit hashes, deviations.

END PROMPT

---

## Session B — Cycle 003.11 (Bulk upload preflight)

BEGIN PROMPT

You are the Cycle 003.11 orchestrator for UNDI. Client-side preflight: size + resolution checks with per-file violation reasons. Fresh context. Worktree-isolated. Run ARCHITECT (required, haiku) → RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.11` on `cycle/003.11`. STOP if not.

Parallel-safe with 003.7.

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.11", `docs/cycles/003.10.md`, `apps/web/components/`.

Architecture review: **REQUIRED (haiku)** — violation taxonomy + auto-fix vs strict reject. Spawn `software-architect` (haiku) BEFORE RED. Verdict ≤ 300 words. Lock:

- Violation reason copy — final wording for size, resolution, both.
- Strict reject (recommended default) vs "Auto-fix" button (in-browser canvas downsample).
- Image-decode mechanism — `createImageBitmap` (preferred; fast) vs `<img>` natural-dimensions fallback.
- Size threshold — 1MB (matches plan-002 002.5 storage policy); resolution threshold — 1536px any side.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.11". Anti-hallucination guard: include `cat apps/web/components/upload/UploadPreflight.tsx` (if created) in REVIEW prompt.

Gate: pre-cycle `npm test` + 3 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 003.11 — upload preflight
```

Stage: `apps/web/components/upload/UploadPreflight.tsx`, `apps/web/lib/upload/image-preflight.ts`, `apps/web/app/elections/[id]/upload/page.tsx` (entry-point), `apps/web/__tests__/upload-preflight.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.11.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.11 commit hash`.

Out of bounds: no actual upload + retry (003.12); no `apps/api/`.

STOP conditions: architect NO-GO; 3 REFACTOR passes; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, gate count, two commit hashes, deviations.

END PROMPT

---

# P3.B06 — two parallel sessions

Entry state: P3.B05 merged. 003.7 + 003.11 hashes visible.

## Session A — Cycle 003.9 (LLM abuse mitigation)

BEGIN PROMPT

You are the Cycle 003.9 orchestrator for UNDI. Rate-limit + size cap + Cloudflare Turnstile on LLM-extract endpoints. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW → SECURITY-REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.9` on `cycle/003.9`. STOP if not.

**SECURITY TIER** — both reviewers must APPROVE. Threat model required.

Parallel-safe with 003.12.

Commit authorization given. Reviewer separation mandatory (both reviewers).

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/{cycle-orchestration,tdd,commit,review-checklist}.md` (esp. §Security tier), `docs/plan-003.md` §"CYCLE 003.9", `docs/cycles/003.5.md`, `docs/cycles/003.6.md`, `docs/cycles/003.7.md`, `apps/api/UNDI.Api/Middleware/` (current middleware patterns), `services/ocr/main.py`.

Architecture review: **REQUIRED (opus)** — rate-limit storage choice + key derivation + Turnstile placement + tier cliff. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 500 words. Lock:

- Rate-limit storage — Redis (precise, distributed) vs in-process LRU (simpler at MVP scale; recommended). Architect picks.
- Tier cliff — anon (n/a, not gated to anon endpoints) vs authed-free (5/hour) vs authed-pro (50/hour, future).
- Key derivation — `(user_id, ip)` tuple; `X-Forwarded-For` parsed via trusted-proxy list only (Caddy is trusted).
- Turnstile placement — web form mandatory; server validates `cf-turnstile-response` before LLM call.
- Pre-decompression size cap — 5MB raw, 25MB decompressed (zip bomb defense).
- Audit-log every extract — actor, IP, mime, size, success/fail, retry-after.

Threat model (cycle notes §"Threat model"):
- Attacker can: spin valid auth tokens, mass-extract for $$ DOS, file-bomb (zip), spoof IP via XFF, Turnstile bypass via headless.
- Mitigation blocks: rate-limit per (user, IP); size cap pre + post decompress; trusted-proxy parser for XFF; Turnstile server-validated.
- Residual risk: distributed botnet across many users — bounded by total auth-tier cap; alert at threshold.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.9". Anti-hallucination guard: include `head -40 apps/api/UNDI.Api/Middleware/RateLimitMiddleware.cs` (if created) + `grep -n "Turnstile\|cf-turnstile" apps/api/UNDI.Api/` in REVIEW prompt.

Gate: pre-cycle `dotnet test` + 4–5 new tests (429, 413, 400 missing-token, audit-log write, XFF spoof rejection).

Commit (subject ≤ 50 chars):

```
feat(api,web): cycle 003.9 — extract limits
```

Stage: `apps/api/UNDI.Api/Middleware/RateLimitMiddleware.cs`, `apps/api/UNDI.Api/Services/TurnstileVerifier.cs`, `apps/api/UNDI.Api/Auth/RateLimitKey.cs`, `apps/api/UNDI.Api/Program.cs` (DI + middleware order), `apps/api/UNDI.Api.Tests/Middleware/RateLimitMiddlewareTests.cs`, `services/ocr/main.py` (size cap pre-decompress + audit hook), `apps/web/components/turnstile/TurnstileWidget.tsx`, `apps/web/components/wizard/DocUploadModal.tsx` (Turnstile integration), `apps/web/__tests__/turnstile.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.9.md` (with §Threat model). Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.9 commit hash`.

Out of bounds: no new LLM endpoints (003.5/6/7 already shipped); no bulk-upload work (003.12).

STOP conditions: architect NO-GO; either reviewer NEEDS FIX after 3 REFACTOR; Turnstile site key absent from `.env`; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, both reviewer verdicts, rate-limit storage chosen, gate count, two commit hashes, deviations, residual risks.

END PROMPT

---

## Session B — Cycle 003.12 (Bulk upload + per-image retry/replace)

BEGIN PROMPT

You are the Cycle 003.12 orchestrator for UNDI. Bulk upload, parallel progress, per-image retry/replace, idempotency. Extends `/api/ballots/bulk`. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.12` on `cycle/003.12`. STOP if not.

Parallel-safe with 003.9.

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.12", `docs/cycles/003.11.md`, `apps/api/UNDI.Api/Endpoints/BallotEndpoints.cs` (or wherever `/api/ballots` lives), `apps/web/app/elections/[id]/upload/`, `apps/api/UNDI.Api/Services/BallotService.cs` (post-002.5).

Architecture review: **REQUIRED (opus)** — partial-failure semantics + retry idempotency + concurrency budget. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 500 words. Lock:

- Endpoint shape — `POST /api/ballots/bulk` (single multipart, multiple file fields with client-generated UUIDs) vs N parallel POSTs to existing `/api/ballots`. Recommend bulk for atomicity + observability.
- Idempotency key — client-generated UUID per ballot; server stores + dedupes on retry.
- Concurrency budget — max 4 parallel uploads from client (configurable).
- Partial-failure response — `{success: [...], failed: [{id, reason}]}` with HTTP 207 or 200 + body.
- Cancellation — AbortController on page unload.
- Optimistic UI — progress bar updates on byte-level (XHR + `progress` event).

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.12". Anti-hallucination guard: include `grep -n "BallotEndpoints\|/api/ballots" apps/api/UNDI.Api/` + `head -50 apps/web/app/elections/[id]/upload/page.tsx` in REVIEW prompt.

Gate: pre-cycle `dotnet test` + `npm test` baselines + 4 new tests.

Commit (subject ≤ 50 chars):

```
feat(api,web): cycle 003.12 — bulk upload
```

Stage: `apps/api/UNDI.Api/Endpoints/BallotEndpoints.cs`, `apps/api/UNDI.Api/Services/BallotService.cs`, `apps/api/UNDI.Api/DTOs/BulkUploadRequest.cs`, `apps/api/UNDI.Api.Tests/Endpoints/BulkUploadTests.cs`, `apps/web/components/upload/BulkUploadProgress.tsx`, `apps/web/app/elections/[id]/upload/page.tsx`, `apps/web/lib/api.ts` (extend), `apps/web/__tests__/bulk-upload.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.12.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.12 commit hash`.

Out of bounds: no counting status (003.13); no capture pipeline (003.18); no `services/`.

STOP conditions: architect NO-GO; idempotency cannot be proved by integration test; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, concurrency cap, gate count, two commit hashes, deviations.

END PROMPT

---

# P3.B07 — two parallel sessions

Entry state: P3.B06 merged. 003.9 + 003.12 hashes visible.

## Session A — Cycle 003.13 (Counting progress + shareable resume URL)

BEGIN PROMPT

You are the Cycle 003.13 orchestrator for UNDI. Counting progress page with polling + JWT-signed resume token. **Security tier.** Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW → SECURITY-REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.13` on `cycle/003.13`. STOP if not.

**SECURITY TIER** — both reviewers must APPROVE. Threat model required.

Parallel-safe with 003.18.

Commit authorization given. Reviewer separation mandatory (both reviewers).

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*` (esp. §Security tier), `docs/plan-003.md` §"CYCLE 003.13", `docs/cycles/003.12.md`, `apps/api/UNDI.Api/Auth/` (existing JWT pattern), `apps/api/UNDI.Api/Endpoints/`.

Architecture review: **REQUIRED (opus)** — resume-token shape + polling vs SSE + expiry policy. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 500 words. Lock:

- Polling interval (recommend 2s) vs SSE (single connection, less polling overhead at scale; architect picks).
- Resume-token format — JWT with `{sub: user_id, election_id, exp, jti}` payload; HMAC-SHA256 with server secret.
- Expiry — default 30 days; refresh on each access (extends sliding window) vs static.
- Single-use vs multi-use — single-use risks losing access if user refreshes; multi-use within expiry recommended.
- URL shape — `/elections/{id}/counting?resume=<jwt>`; token in URL OK because election_id binding + expiry.
- Replay protection — `jti` claim + audit log on each use; flag duplicate jti within short window.

Threat model:
- Attacker can: forge token, replay leaked token, horizontal escalate via election_id swap.
- Mitigation: HMAC signature, expiry, election_id pinned in JWT (server checks vs URL).
- Residual: leaked URL stays valid until expiry — mitigate with short rotation if user reports loss.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.13". Anti-hallucination guard: include `grep -n "jwt\|JWT" apps/api/UNDI.Api/` + `cat apps/api/UNDI.Api/Auth/JwtConfig.cs` (or equivalent) in REVIEW prompt.

Gate: pre-cycle baselines + 4 new tests (polling, user-binding 403, expired 401, signature tamper rejection).

Commit (subject ≤ 50 chars):

```
feat(api,web): cycle 003.13 — counting progress
```

Stage: `apps/api/UNDI.Api/Endpoints/CountingEndpoints.cs`, `apps/api/UNDI.Api/Services/ResumeTokenService.cs`, `apps/api/UNDI.Api/Services/CountingStatusService.cs`, `apps/api/UNDI.Api.Tests/Auth/ResumeTokenTests.cs`, `apps/web/app/elections/[id]/counting/page.tsx`, `apps/web/components/counting/CountingProgress.tsx`, `apps/web/lib/api.ts` (extend), `apps/web/__tests__/counting-progress.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.13.md` (with §Threat model). Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.13 commit hash`.

Out of bounds: no telegram notify (003.21); no results screen (003.14); no capture pipeline (003.18).

STOP conditions: architect NO-GO; either reviewer NEEDS FIX after 3 REFACTOR; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, both reviewer verdicts, polling vs SSE, expiry chosen, gate count, two commit hashes, deviations, residual risks.

END PROMPT

---

## Session B — Cycle 003.18 (Auto-crop + resize + upload + preloader for capture)

BEGIN PROMPT

You are the Cycle 003.18 orchestrator for UNDI. Post-capture pipeline: crop (jscanify transform) → resize (canvas) → upload (uses 003.12 endpoint) → preloader stages. Fresh context. Worktree-isolated. Run ARCHITECT (required, haiku) → RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.18` on `cycle/003.18`. STOP if not.

Parallel-safe with 003.13. Requires 003.17 + 003.12 outputs (already merged from prior batches).

Commit authorization given. Reviewer separation mandatory.

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.18", `docs/cycles/003.17.md` (jscanify wrapper + 4-corner data), `docs/cycles/003.12.md` (bulk upload endpoint contract).

Architecture review: **REQUIRED (haiku)** — pipeline order + preloader copy + side-by-side render contract. Spawn `software-architect` (haiku) BEFORE RED. Verdict ≤ 300 words. Lock:

- Pipeline stages — crop → resize → upload → ocr-poll; stage labels copy.
- Crop implementation — jscanify perspective transform → canvas.
- Resize — `createImageBitmap` + canvas downsample; quality JPEG 0.85.
- Upload — POST to `/api/ballots/bulk` (single ballot per call, reuses bulk for idempotency).
- Preloader — stage label + sub-progress (e.g. 60% upload).
- Failure surface — per-stage error UI + retry button.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.18". Anti-hallucination guard: include `cat apps/web/lib/capture/jscanify-wrapper.ts` + `head -40 apps/web/components/upload/BulkUploadProgress.tsx` in REVIEW prompt.

Gate: pre-cycle `npm test` + 3 new tests (pipeline-order, resize-skip when small, preloader copy).

Commit (subject ≤ 50 chars):

```
feat(web): cycle 003.18 — capture pipeline
```

Stage: `apps/web/components/capture/CapturePipeline.tsx`, `apps/web/lib/capture/crop-resize.ts`, `apps/web/lib/wizard/messages.ts` (extend with stage labels), `apps/web/app/elections/[id]/capture/page.tsx` (wire pipeline), `apps/web/__tests__/capture-pipeline.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.18.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.18 commit hash`.

Out of bounds: no capture loop / finish CTAs (003.19); no `apps/api/`.

STOP conditions: architect NO-GO; jscanify transform fails on capture sample; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, gate count, two commit hashes, deviations.

END PROMPT

---

# P3.B08 — three parallel sessions

Entry state: P3.B07 merged. 003.13 + 003.18 hashes visible.

## Session A — Cycle 003.14 (Results summary screen)

BEGIN PROMPT

You are the Cycle 003.14 orchestrator for UNDI. Three-section results summary (≥70% / Ambiguous / Needs attention). Fresh context. Worktree-isolated. Run ARCHITECT (required, haiku) → RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.14` on `cycle/003.14`. STOP if not.

Parallel-safe with 003.19 + 003.21.

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.14", `docs/cycles/003.13.md`, `apps/api/UNDI.Api/Endpoints/TallyEndpoints.cs` (or wherever current tally lives), `apps/web/app/elections/[id]/tally/` (existing plan-001 tally page; reuse data hook).

Architecture review: **REQUIRED (haiku)** — section grouping + per-category breakdown + filter routing to 003.15. Spawn `software-architect` (haiku) BEFORE RED. Verdict ≤ 300 words. Lock:

- New endpoint `/api/elections/{id}/tally-by-confidence` OR derive client-side from existing tally? Recommend new endpoint for clean separation.
- Section thresholds — `>=70%` green, ambiguous = matchType `Ambiguous`, unconfirmed = status `NeedsReview`.
- Filter link to 003.15 review screen — `?filter=needs_attention` query param.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.14". Anti-hallucination guard: include `grep -n "TallyEndpoints\|tally" apps/api/UNDI.Api/Endpoints/` in REVIEW prompt.

Gate: pre-cycle baselines + 3 new tests.

Commit (subject ≤ 50 chars):

```
feat(api,web): cycle 003.14 — results summary
```

Stage: `apps/api/UNDI.Api/Endpoints/TallyEndpoints.cs` (extend), `apps/api/UNDI.Api.Tests/Endpoints/TallyEndpointsTests.cs`, `apps/web/app/elections/[id]/results-preview/page.tsx`, `apps/web/components/results/ResultsSummary.tsx`, `apps/web/lib/api.ts` (extend), `apps/web/__tests__/results-summary.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.14.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.14 commit hash`.

Out of bounds: no review screen changes (003.15); no final dashboard (003.16).

STOP conditions: architect NO-GO; 3 REFACTOR passes; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, endpoint shape, gate count, two commit hashes, deviations.

END PROMPT

---

## Session B — Cycle 003.19 (Capture loop + finish handoff)

BEGIN PROMPT

You are the Cycle 003.19 orchestrator for UNDI. Continue/finish wiring after capture pipeline; session counter. Fresh context. Worktree-isolated. Run RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.19` on `cycle/003.19`. STOP if not.

Parallel-safe with 003.14 + 003.21.

**Architecture review: none** per `docs/plan-003.md` §"CYCLE 003.19". Skip architect call.

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.19", `docs/cycles/003.18.md`, `apps/web/lib/wizard/`.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.19". Anti-hallucination guard: include `cat apps/web/components/capture/CapturePipeline.tsx` in REVIEW prompt.

Gate: pre-cycle `npm test` + 3 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 003.19 — capture loop
```

Stage: `apps/web/app/elections/[id]/capture/page.tsx`, `apps/web/components/capture/CaptureSessionCounter.tsx`, `apps/web/lib/wizard/useWizardState.ts` (extend with session counter), `apps/web/__tests__/capture-loop.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.19.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.19 commit hash`.

Out of bounds: no results summary (003.14); no `apps/api/`.

STOP conditions: 3 REFACTOR passes; cwd not in expected worktree.

Final report (≤ 200 words): files, gate count, two commit hashes, deviations.

END PROMPT

---

## Session C — Cycle 003.21 (Telegram notify, opt-in)

BEGIN PROMPT

You are the Cycle 003.21 orchestrator for UNDI. Per-user Telegram bot binding + opt-in notify on counting-done. **Security tier.** Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW → SECURITY-REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.21` on `cycle/003.21`. STOP if not.

**SECURITY TIER** — both reviewers must APPROVE. Threat model required.

Parallel-safe with 003.14 + 003.19.

Commit authorization given. Reviewer separation mandatory (both reviewers).

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*` (esp. §Security tier), `docs/plan-003.md` §"CYCLE 003.21", `docs/cycles/003.13.md` (counting-done event hook), `apps/api/UNDI.Api/Persistence/` (entities + migrations).

Architecture review: **REQUIRED (opus)** — bot token storage + binding flow + outbound message contract. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 500 words. Lock:

- Bot token storage — environment variable only (never in code or DB).
- Binding flow — `t.me/<bot>?start=<binding_token>` (signed JWT with `user_id` + `exp`); user replies → server verifies signature → stores `chat_id`.
- `user_telegram_bindings` schema — `(user_id PK, chat_id, opt_in bool, created_at, last_used_at)`.
- Outbound message — templated text only; NO PII (no candidate names, no ballot details); links to UNDI URL.
- Rate-limit outbound — max 1 message/minute/user.
- Webhook verification — Telegram signs payloads with `X-Telegram-Bot-Api-Secret-Token`; server validates.

Threat model:
- Attacker can: register own chat_id as victim's binding, spoof webhook, replay binding_token.
- Mitigations: binding_token signed + single-use (server marks used after first chat_id capture); webhook secret token validation; rate-limit.
- Residual: user accidentally pastes binding URL publicly — mitigate by short binding_token expiry (5 min).

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.21". Anti-hallucination guard: include `ls supabase/migrations/` + `grep -n "Telegram\|telegram" apps/api/UNDI.Api/` in REVIEW prompt.

Gate: pre-cycle `dotnet test` baseline + 4 new tests (binding stores chat_id, opt-in posts, opt-out doesn't post, invalid signature 401).

Commit (subject ≤ 50 chars):

```
feat(api): cycle 003.21 — telegram notify
```

Stage: `apps/api/UNDI.Api/Telegram/TelegramBindingService.cs`, `apps/api/UNDI.Api/Telegram/TelegramWebhookEndpoints.cs`, `apps/api/UNDI.Api/Telegram/TelegramNotifier.cs`, `apps/api/UNDI.Api/Auth/BindingTokenService.cs`, `apps/api/UNDI.Api.Tests/Telegram/TelegramBindingTests.cs`, `supabase/migrations/00N_telegram_bindings.sql`, `apps/web/components/counting/TelegramOptIn.tsx`, `apps/web/__tests__/telegram-opt-in.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.21.md` (with §Threat model). Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.21 commit hash`.

Out of bounds: no other notification channels; no other endpoints.

STOP conditions: architect NO-GO; either reviewer NEEDS FIX after 3 REFACTOR; `TELEGRAM_BOT_TOKEN` absent from `.env`; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, both reviewer verdicts, gate count, two commit hashes, deviations, residual risks.

END PROMPT

---

# P3.B09 — two parallel sessions

Entry state: P3.B08 merged. 003.14 + 003.19 + 003.21 hashes visible.

## Session A — Cycle 003.15 (Side-by-side review + colour coding + reassign)

BEGIN PROMPT

You are the Cycle 003.15 orchestrator for UNDI. Extends `/elections/[id]/review`. Bbox overlay (from plan-002 002.2), `mark_rosak` action (from plan-002 002.3), colour-coding + click-to-reassign + filter. Fresh context. Worktree-isolated. Run ARCHITECT (required, opus) → RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.15` on `cycle/003.15`. STOP if not.

**Prerequisite check:** confirm `git log --oneline | grep -E '002\.2|002\.3'` shows both plan-002 cycles 002.2 (bbox) and 002.3 (mark_rosak) merged. If either is missing, STOP — plan-002 prerequisite violated.

Parallel-safe with 003.20.

Commit authorization given. Reviewer separation mandatory.

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.15", `docs/cycles/002.2.md` (bbox shape), `docs/cycles/002.3.md` (mark_rosak action), `docs/cycles/003.14.md` (results summary filter routing), `apps/web/app/elections/[id]/review/page.tsx`, `apps/web/components/ReviewQueue.tsx`, `apps/web/components/BallotImage.tsx` (post-002.2 bbox overlay).

Architecture review: **REQUIRED (opus)** — click-to-reassign UX + colour-coding accessibility + filter state machine + bbox interaction. Spawn `software-architect` (opus) BEFORE RED. Verdict ≤ 500 words. Lock:

- Colour palette — green/yellow/red WITH icon redundancy (✓ / ? / !) for colour-blind safe.
- Click-to-reassign — dropdown anchored to vote row; optimistic UI; rollback on PATCH failure.
- Filter — `useReviewFilter` hook; persisted in URL (`?filter=needs_attention`).
- Keyboard nav — arrow keys (next vote / next ballot), R for mark_rosak (already wired 002.3).
- Bbox highlight sync — selected vote row → corresponding bbox red outline on left pane.
- Concurrent edit handling — conflict detection by row version.

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.15". Anti-hallucination guard: include `head -80 apps/web/app/elections/[id]/review/page.tsx` + `grep -n "bbox\|mark_rosak" apps/web/components/ReviewQueue.tsx` in REVIEW prompt.

Gate: pre-cycle `npm test` + 5 new tests.

Commit (subject ≤ 50 chars):

```
feat(web): cycle 003.15 — side-by-side review
```

Stage: `apps/web/app/elections/[id]/review/page.tsx`, `apps/web/components/ReviewQueue.tsx`, `apps/web/components/review/VoteRow.tsx`, `apps/web/components/review/ConfidenceBadge.tsx`, `apps/web/hooks/useReviewFilter.ts`, `apps/web/lib/api.ts` (extend reassign), `apps/web/__tests__/review-side-by-side.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.15.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.15 commit hash`.

Out of bounds: no jobs dashboard (003.20); no final dashboard (003.16).

STOP conditions: architect NO-GO; plan-002 prereq missing; 3 REFACTOR passes; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, plan-002 prereq verified, colour palette + icon redundancy, gate count, two commit hashes, deviations.

END PROMPT

---

## Session B — Cycle 003.20 (Registered jobs dashboard)

BEGIN PROMPT

You are the Cycle 003.20 orchestrator for UNDI. Reshapes `/elections` into paginated jobs dashboard (replaces plan-001 list view). Fresh context. Worktree-isolated. Run ARCHITECT (required, haiku) → RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.20` on `cycle/003.20`. STOP if not.

Parallel-safe with 003.15.

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.20", `docs/cycles/003.13.md` (resume URL system), `apps/web/app/elections/page.tsx` (current plan-001 list).

Architecture review: **REQUIRED (haiku)** — pagination contract + status taxonomy + click-target. Spawn `software-architect` (haiku) BEFORE RED. Verdict ≤ 300 words. Lock:

- Status taxonomy — `not_started | setup | counting | done | failed`.
- Pagination — offset-based (10/page; cursor optional later).
- Row click target — resume URL from 003.13 (status-aware).
- "+ New Count" button — routes to `/setup/mode`.
- Empty state — friendly CTA pointing at "+ New Count".

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.20". Anti-hallucination guard: include `cat apps/web/app/elections/page.tsx` + `grep -n "ResumeToken\|/elections/" apps/api/UNDI.Api/Endpoints/` in REVIEW prompt.

Gate: pre-cycle baselines + 4 new tests.

Commit (subject ≤ 50 chars):

```
feat(web,api): cycle 003.20 — jobs dashboard
```

Stage: `apps/web/app/elections/page.tsx`, `apps/web/components/jobs/JobsList.tsx`, `apps/web/components/jobs/StatusBadge.tsx`, `apps/web/lib/api.ts` (extend with paginated `getElections`), `apps/api/UNDI.Api/Endpoints/ElectionsEndpoints.cs` (pagination + status derivation), `apps/api/UNDI.Api.Tests/Endpoints/ElectionsListTests.cs`, `apps/web/__tests__/jobs-dashboard.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.20.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.20 commit hash`.

Out of bounds: no final dashboard (003.16); no review changes.

STOP conditions: architect NO-GO; 3 REFACTOR passes; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, status taxonomy locked, gate count, two commit hashes, deviations.

END PROMPT

---

# P3.B10 — solo session

Entry state: P3.B09 merged. 003.15 + 003.20 hashes visible. All cycles except 003.16 done.

## Session A — Cycle 003.16 (Confirm + final result dashboard)

BEGIN PROMPT

You are the Cycle 003.16 orchestrator for UNDI. Finalise action + final result dashboard (per-category winner, bar chart, totals, CSV export, share link, audit drill-down). Closes plan-003. Fresh context. Worktree-isolated. Run ARCHITECT (required, haiku) → RED → GREEN → REVIEW → REFACTOR → COMMIT → HASH-FILL. Report back ≤ 200 words.

**Worktree verify:** cwd = `.worktrees/ballot-counter-003.16` on `cycle/003.16`. STOP if not.

Solo session.

Commit authorization given. Reviewer separation mandatory.

Mandatory reads: monorepo + project CLAUDE.md, `.claude/rules/*`, `docs/plan-003.md` §"CYCLE 003.16", `docs/cycles/003.15.md`, `docs/cycles/003.14.md`, `docs/archive/plan-001/cycles/4.6.md` (existing tally chart for reuse), `apps/api/UNDI.Api/Endpoints/`, `apps/web/app/elections/[id]/tally/`.

Architecture review: **REQUIRED (haiku)** — finalise lock semantics + irreversibility messaging + dashboard layout. Spawn `software-architect` (haiku) BEFORE RED. Verdict ≤ 300 words. Lock:

- `/api/elections/{id}/finalise` PATCH — status `Finalised`; subsequent writes return 409; audit-log writes finalise event.
- Irreversibility UI — destructive-action red button + confirm modal with "Type 'FINALISE' to confirm" (architect picks strength).
- Dashboard layout — header (title, status, counted-on), totals strip, per-category section, share link.
- CSV export — single button; columns: `category, candidate, votes, percent, group, status_breakdown`.
- Share link — same resume URL system as 003.13 but pinned to dashboard view (`/elections/{id}/dashboard?share=<token>`).

NO-GO → STOP + STATUS.md.

RED + GREEN + REVIEW + REFACTOR: per `docs/plan-003.md` §"CYCLE 003.16". Anti-hallucination guard: include `grep -n "Finalise\|finalised" apps/api/UNDI.Api/` + `head -40 apps/web/app/elections/[id]/tally/page.tsx` in REVIEW prompt.

Gate: pre-cycle baselines + 4 new tests (finalise 409 on second call, audit-log event, CSV MIME + filename, confirm modal copy).

Commit (subject ≤ 50 chars):

```
feat(api,web): cycle 003.16 — final dashboard
```

Stage: `apps/api/UNDI.Api/Endpoints/ElectionsEndpoints.cs` (extend with finalise), `apps/api/UNDI.Api/Services/FinaliseService.cs`, `apps/api/UNDI.Api.Tests/Endpoints/FinaliseTests.cs`, `apps/web/app/elections/[id]/dashboard/page.tsx`, `apps/web/components/dashboard/FinalDashboard.tsx`, `apps/web/components/dashboard/CategoryWinner.tsx`, `apps/web/components/dashboard/CsvExportButton.tsx`, `apps/web/components/dashboard/FinaliseModal.tsx`, `apps/web/lib/api.ts` (extend), `apps/web/__tests__/final-dashboard.test.tsx`, `docs/plan-003-progress.md`, `docs/cycles/003.16.md`. Drop unchanged files.

Hash-fill commit: `docs(progress): fill cycle 003.16 commit hash`.

Out of bounds: nothing (plan-003 final cycle).

STOP conditions: architect NO-GO; 3 REFACTOR passes; cwd not in expected worktree.

Final report (≤ 200 words): files, architect verdict, gate count, two commit hashes, deviations. **Also confirm:** plan-003 fully shipped — all 21 rows in `docs/plan-003-progress.md` have hashes.

END PROMPT

---

# Inter-batch verification

After every batch (run from `main` post-merge):

1. `git log --oneline -20` — confirm expected cycle + hash-fill commits at the top.
2. **Stack-touching tests:**
   - **P3.B01** (003.1, 003.2): `cd apps/web && npm test`.
   - **P3.B02** (003.3, 003.4, 003.8): `cd apps/web && npm test` + `cd apps/api && dotnet test` (003.8).
   - **P3.B03** (003.5): `cd services/ocr && pytest` + `cd apps/web && npm test`.
   - **P3.B04** (003.6, 003.10, 003.17): all three stacks.
   - **P3.B05** (003.7, 003.11): web + ocr.
   - **P3.B06** (003.9, 003.12): api + web.
   - **P3.B07** (003.13, 003.18): api + web.
   - **P3.B08** (003.14, 003.19, 003.21): all three stacks.
   - **P3.B09** (003.15, 003.20): web + api.
   - **P3.B10** (003.16): api + web.
3. `grep -r "AUTONOMOUS_RUN_STATUS" /Users/zulfahmi/Desktop/rintis-ai/.worktrees --include="*.md" -l` — should be empty mid-run.
4. Confirm `docs/plan-003-progress.md` rows for the just-shipped cycles are filled with hashes.
5. Worktree cleanup per [Worktree convention](../parallel-batches-002.md#worktree-convention) (link only — convention identical).

---

# Stop conditions (across all batches)

Same as `docs/parallel-batches-002.md` §"Stop conditions". Plus:

- **Plan-002 prereq missing for 003.15:** if `git log` doesn't show plan-002 002.2 + 002.3 commits merged before P3.B09 starts, STOP.

---

# Final state (after P3.B10)

- `docs/plan-003-progress.md` shows all 21 cycles (003.1–003.21) green with hashes.
- `git log --oneline -50` shows ~42 new plan-003 commits (21 cycle + 21 hash-fill) on top of plan-002.
- `dotnet test`, `npm test`, `pytest` all green.
- `docs/cycles/003.{1..21}.md` filed.
- Wizard flow at `/`, `/setup/{mode,candidates,grouping,categories,count}`, counting at `/elections/[id]/{counting,review,results-preview,dashboard}`, capture at `/elections/[id]/capture`.
- Registered users see jobs dashboard at `/elections` (replaces plan-001 list).
- Security tier cycles (003.8, 003.9, 003.13, 003.21) shipped with threat models + security-reviewer APPROVED.
- No `AUTONOMOUS_RUN_STATUS.md` anywhere.
- No remote push, no force ops, no destructive history.

Plan-003 done. Future work tracks in plan-004 (TBD).
