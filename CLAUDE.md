# UNDI — Project Instructions

Generic handwritten ballot scanning platform. Replaces legacy `review.py` CLI. Works for any handwritten voting form where votes come from a predefined roster.

## Authoritative docs

- **Plan:** `apps/docs/plan-002.md` — always read the relevant cycle before starting
- **Progress tracker:** `apps/docs/progress.md` — update at end of each cycle
- **Archive:** `apps/docs/archive/plan-001/` — frozen MVP plan + cycle notes (read only for historical context)
- **Research:** `apps/docs/research-report.md`

## Data rules

- `ballots/*.jpeg` — test fixtures only, never modify, never commit
- `processed/*.md` — ignore entirely (legacy ChatGPT output, unreliable)
- `teachers/*.jpeg` — roster seed source (Gemini extraction in Cycle 1.3)
- `review.py`, `review-progress.json` — legacy CLI, do not touch or reference for any logic
- Everything above is git-ignored

## Core domain concept: group eligibility (no hardcoded gender)

- Candidates have `groups text[]` — free-text tags (e.g. `{M}`, `{Sedan}`, `{}` = unrestricted)
- Categories have `required_group text` — null = any candidate valid; value = candidate must have that tag
- Elections have `group_policy: strict | permissive`
  - **strict:** API pre-filters candidates to eligible only before sending to OCR
  - **permissive:** all sent to OCR; group mismatch → `NeedsReview`
- See `apps/docs/archive/plan-001/plan-001.md` §"Core concept: Group eligibility" for the full rule set

## Tech stack (May 2026 — LTS / latest stable)

| Layer | Tech |
|---|---|
| Frontend | Next.js 16.2 + Tailwind 4.2 + shadcn/ui v4 + TanStack Query v5 |
| Backend | .NET 10 LTS + EF Core 10 + Npgsql Minimal API |
| OCR | Python 3.13 + FastAPI 0.136.1 + Gemini 2.5 Flash-Lite (`gemini-3.1-flash-lite`) |
| Fuzzy match | FuzzySharp + Double Metaphone |
| DB / Auth / Storage | Supabase |
| Proxy / Hosting | Caddy + Hetzner CPX21 SG |

## Project layout

```
apps/web/       Next.js 16
apps/api/       .NET 10
apps/docs/      plan-002.md, progress.md, research-report.md, archive/plan-001/
services/ocr/   Python 3.13 FastAPI
infra/          docker-compose.yml, Caddyfile (later)
supabase/       migrations/, seed.sql (created in Phase 1)
.env            git-ignored, holds Gemini + Supabase creds
```

## Local dev

```bash
cd infra && docker compose up -d
# web:3000  api:5050 (host)  ocr:8000
```

- API host port is **5050** because macOS AirPlay Receiver squats 5000. Container port is still 5000.
- Local Python is 3.9; only Docker runs 3.13.
- `.env` at project root is auto-mounted into api + ocr containers.

## TDD workflow

Every cycle: `RED → GREEN → REVIEW → (REFACTOR → REVIEW)* → COMMIT`.

```
                        ┌───────────────────────┐
                        │                       ▼    ALL GOOD
                        │  RED ──► GREEN ──► REVIEW ─────────► COMMIT
                        │                       │
                        │            ISSUES     │
                        │                       │
                        │                       ▼
                        └────────────────── REFACTOR
```

REVIEW is the gate. If reviewer returns `APPROVED` (no BLOCKERs, no REFACTOR items), cycle goes straight to COMMIT. If reviewer returns `NEEDS FIX`, run REFACTOR then loop back to REVIEW. Repeat until APPROVED.

| Phase | Who | What |
|---|---|---|
| RED | test author per cycle | failing test that fails for the right reason |
| GREEN | implementer per cycle | minimal code to pass |
| REVIEW | `code-reviewer` agent | identifies issues only; never writes code; emits `APPROVED` or `NEEDS FIX` |
| REFACTOR | implementer per cycle | applies review; tests stay green; loops back to REVIEW |

Reviewer issue tags:
- `[BLOCKER]` — must fix in next REFACTOR pass; blocks COMMIT
- `[REFACTOR]` — must fix in next REFACTOR pass; blocks COMMIT
- `[NIT]` — style/optional; reviewer may mark `APPROVED` even if present

**Deferral policy — fix now, don't pile up:**

- `[BLOCKER]` and `[REFACTOR]` items are resolved in this cycle's REFACTOR pass, full stop. No silent deferral.
- `[NIT]` items: fix if cost is trivial (< 5 min). Otherwise log under `plan-002.md` §"Open questions" as a tracked follow-up — never silently skip.
- Genuine deferral (item requires its own RED/GREEN — e.g. RLS policies, indexes that need access patterns from a later phase) requires:
  1. Explicit user approval in the current session, AND
  2. A new cycle entry added to `plan-002.md` with a clear gate.
- "Scope discipline" is NOT a valid reason to defer an in-scope review finding. The cost of touching one more file now is almost always lower than the cost of finding the same issue six cycles later when seed data, EF migrations, or live tests depend on the current shape.
- When in doubt, fix now. Cycle wall-time is a soft target, not a gate.

Agent + model assignments for each cycle are listed in `apps/docs/plan-002.md` ("TDD cycle format" + each `CYCLE X.Y` block). Use the matching `subagent_type` via the `Agent` tool. Agents live under `.claude/agents/`.

The `/tdd` skill is available when the user invokes it.

## Session protocol (per cycle)

1. User pastes a cycle prompt (e.g. "Begin Cycle 002.1").
2. Claude reads `apps/docs/plan-002.md` cycle spec; orchestrates RED → GREEN → REVIEW → (REFACTOR → REVIEW)* via the right agents until reviewer returns `APPROVED`.
3. Claude updates `apps/docs/progress.md` when the cycle gate is met. Stops.
4. User reviews diffs.
5. User says "commit" → Claude runs the commit protocol (one cycle = one commit).
6. Claude writes the next-cycle prompt; user clears context and pastes it to restart.

## Cycle orchestration

Running a TDD cycle? **Read `.claude/CYCLE_PLAYBOOK.md` first.** Playbook covers: subagent prompt skeleton, reviewer hallucination guard, `SendMessage` vs `Agent` choice, progress + cycle-notes format, test harness conventions, commit prefix rules.

**Architecture gate (must not be silently skipped):** every cycle in `apps/docs/plan-002.md` carries an `**Architecture review:**` field — one of `required (<reviewer>, <reason>)`, `deferred to Cycle <X.Y>`, or `none — <reason>`. Orchestrator reads the field and follows it. **Missing field → STOP, ask user.** No orchestrator-side judgment.

Cycle notes live one-file-per-cycle at `apps/docs/cycles/<X.Y>.md`. `apps/docs/progress.md` stays as a status table + 1-line summary per cycle, no inline notes.

## Commit policy

- Never auto-commit. Only on explicit "commit" / "let's commit".
- One commit per completed TDD cycle.
- Conventional Commits style; subject ≤ 50 chars; body explains the "why".
- `Co-Authored-By` trailer required.
- `.claude/settings.local.json` stays untracked (user-specific).

## Open questions

See `apps/docs/plan-002.md` §"Open questions". Resolve before any cycle that depends on them.
