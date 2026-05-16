# Cycle Orchestrator Playbook

Read this BEFORE orchestrating any TDD cycle. Loaded on-demand (not auto-injected) to keep `CLAUDE.md` lean. See `CLAUDE.md` for the project rules + TDD workflow this playbook implements.

## Pre-cycle reads (always)

1. `CLAUDE.md` — project rules, TDD workflow, NO-DEFER policy.
2. This file — orchestration manual.
3. `apps/docs/plan-002.md` §cycle spec.
4. `apps/docs/progress.md` — status table + per-cycle notes index.
5. `apps/docs/cycles/<X.Y>.md` for any prior cycle the current cycle depends on (read only what matters). Plan-001-era notes live at `apps/docs/archive/plan-001/cycles/<X.Y>.md`.
6. Schema / contract / code files the current cycle touches (`supabase/migrations/001_init.sql`, prior test files, etc.).

TaskList: one task per phase (architect-gate if required, RED, GREEN, REVIEW, REFACTOR, progress-update). Mark `in_progress` on start, `completed` on done.

## Architect gate — read from the plan, not from your head

Every cycle in `plan-002.md` carries an `**Architecture review:**` field on its primary line. Three values:

- **`required (<reviewer>, <one-line reason>)`** — opus gate BEFORE RED. Invoke `software-architect` (or named reviewer). Verdict ≤400 words, `GO` / `NO-GO`. Lock decisions into the RED/GREEN spec.
- **`deferred to Cycle <X.Y>`** — sibling cycle inherits the prior verdict. Read the referenced cycle's architect verdict from `apps/docs/cycles/<X.Y>.md` before RED; do not call architect again.
- **`none — <reason>`** — explicitly trivial. Skip the architect call. Reason MUST be in the plan (e.g. "single pure-function regex normalizer").

**If the field is missing → STOP. Ask the user to mark the cycle in `plan-002.md` before proceeding.** No orchestrator-side judgment. No silent skip path.

This rule trades a small one-time plan-editing cost for permanent immunity to "I thought this cycle was trivial" drift.

## Reviewer separation — never self-review

REVIEW must be performed by a fresh `code-reviewer` sub-agent spawned via the `Agent` tool. The cycle orchestrator MUST NOT review its own work — and "the orchestrator's work" includes everything the orchestrator wrote directly AND everything its RED/GREEN/REFACTOR sub-agents wrote on its behalf. Both share the orchestrator's context and blind spots.

Why this matters:

- A reviewer's job is to catch what the implementer missed. An agent that already read the GREEN diff in its own context has the same blind spots as the implementer.
- The `code-reviewer` sub-agent's **fresh context** is what makes BLOCKER / REFACTOR findings load-bearing. Self-review collapses RED → GREEN → REVIEW into "implementer signs off on implementer" — the gate is silently degraded.
- Self-review APPROVED ≠ separate-reviewer APPROVED. They are not interchangeable, even if the orchestrator's reasoning is careful.

If the `Agent` tool is unavailable in the orchestrator's harness — **STOP** and write `AUTONOMOUS_RUN_STATUS.md`. Do NOT substitute orchestrator-side judgment for a separate REVIEW pass. The cycle is incomplete until a separate `code-reviewer` signs off.

Permitted orchestrator-side reads that are NOT REVIEW (do not confuse with self-review):

- **Post-APPROVED sanity check** — orchestrator confirms files exist at expected paths, `dotnet test` / `pytest` gate passes, commit precondition holds. This is commit-precondition verification, not REVIEW.
- **Anti-hallucination guard authoring** — orchestrator drafts the pass-2 REVIEW prompt with verified-existing paths + prior gate quote (see §Reviewer hallucination guard). Orchestrator filters reviewer hallucinations against independently-verified state; it does not author findings of its own.
- **Reviewer-prompt assembly** — orchestrator picks the reviewer model + writes the prompt body. Different from authoring the findings.

If a reviewer's findings appear wrong, the next pass goes to a fresh `code-reviewer` (with the anti-hallucination guard injected) — never to the orchestrator's own judgment.

Cycle notes file (§"Reviewer findings + resolution") records reviewer agent ID per pass. If a cycle's notes show "self-review" anywhere in that table, the cycle is non-compliant; the master must STOP + STATUS.md.

## Subagent prompt skeleton

Every RED / GREEN / REVIEW / REFACTOR prompt MUST include:

1. **Paths to read** — `CLAUDE.md`, `.claude/CYCLE_PLAYBOOK.md`, `apps/docs/plan-002.md §cycle` (or `apps/docs/archive/plan-001/plan-001.md` when referencing historical MVP context), schema / contract / current-state files. Subagent auto-loads CLAUDE.md from working dir — point at it rather than restate.
2. **Locked decisions** — architect verdict (paste verbatim or reference `apps/docs/cycles/<X.Y>.md`), prior GREEN report, prior REVIEW findings.
3. **Gate criteria** — what passes, what fails. Concrete (test count, exit code, file paths).
4. **NO-DEFER reminder** — every `[BLOCKER]`/`[REFACTOR]` resolved this cycle.
5. **Tone boundary** — caveman is chat-only; subagent writes idiomatic code / tests / commits.
6. **Out-of-bounds** — package additions, test edits in GREEN, schema edits in implementation cycles — list explicitly.

Subagent returns a concise report: files touched, gate result (`Passed: N / Failed: 0`), deviations from spec + reason.

**Cost discipline:** don't restate the playbook in subagent prompts. Point at it.

## Reviewer hallucination guard

Reviewers (haiku especially) sometimes fabricate findings — e.g. "tests missing" when files exist in a subdirectory the reviewer skipped, or "import X is unused" when it's transitively required.

Rule: if a reviewer finding contradicts independently-verified state, reject it. The next REVIEW pass prompt MUST inline:

- exact paths the reviewer must verify
- prior gate result quoted (`Passed: N / Failed: 0`)
- pre-emptive `ls <dir>` instruction so the reviewer drills into subdirectories

Reject only when state is independently verified (`ls`, `grep`, `dotnet test`, `pytest`). Genuine findings stand. NO-DEFER still applies.

## Continuing a subagent vs spawning fresh

Prefer `SendMessage` to continue a recent subagent over `Agent` to spawn a fresh one when:

- the same reviewer is doing a second pass on REFACTOR diff
- the same implementer is doing follow-up work on the same files

`SendMessage` reuses the agent's model context + prefix cache → cheaper, lower hallucination risk, and the agent already knows the state.

Spawn a fresh agent when:

- different specialty (RED test author ≠ REVIEW reviewer)
- prior agent ran more than ~30 min ago (cache likely cold)
- prior conversation got long enough that re-reading is cheaper than re-stating

## Progress + cycle-notes format

`apps/docs/progress.md` stays terse: status table + a 1-line "what shipped" summary + a link to the cycle notes file. No multi-paragraph blocks.

Full deltas for each cycle live at `apps/docs/cycles/<X.Y>.md`. Each cycle file covers:

- **Outcome** — one sentence + gate result (test count, command).
- **Architect verdict** (when applicable) — verbatim or summarized, with the decisions that were locked.
- **Reviewer findings + how resolved** — `[BLOCKER]`/`[REFACTOR]`/`[NIT]` table, resolution per row.
- **Deviations from plan sketch** — signature changes, scope adds, with one-line rationale each.
- **Reviewer hallucinations rejected** — paths the reviewer claimed were broken, evidence they weren't, prompt-side mitigation applied to the next pass.
- **Follow-ups** — items deferred to a later cycle (must already be tracked in `plan-002.md` §"Cycle follow-ups" — link).

Commit-cost: one cycle = one commit touches `apps/docs/cycles/<X.Y>.md` + `apps/docs/progress.md` + the cycle's code. Diff is bounded.

## Test harness conventions

Postgres-backed tests:

- Image: `postgres:16-alpine`.
- Harness: Testcontainers (.NET, Python) or docker + `pg_prove` (pgTAP).
- Bootstrap: `CREATE SCHEMA auth; CREATE TABLE auth.users (id uuid primary key);` stub, then `supabase/migrations/001_init.sql` verbatim. Do NOT modify the migration in test setup.
- Reset: Respawn (.NET) or `BEGIN; ... ROLLBACK` (SQL) between tests.
- Reuse the fixture pattern from Cycle 1.1 (pgTAP) + Cycle 1.2 (Testcontainers); do not re-invent.

Gemini-backed tests (Cycle 1.3+, Phase 2):

- Unit: mock the Gemini client (`unittest.mock` or a test double). Zero real API calls in unit suite.
- Integration: `@pytest.mark.integration` test hits real API. MUST skip cleanly when `GEMINI_API_KEY` env var is absent OR when the required fixture file (e.g. `teachers/1.jpeg`) is absent — CI must stay green.
- `.env` Gemini key auto-mounted into docker.

## Commit subject prefix

Conventional Commits. Match the primary domain:

- `feat(db)` — schema, migrations, pgTAP
- `feat(api)` — .NET / DbContext / endpoints
- `feat(ocr)` — Python / Gemini / FastAPI
- `feat(web)` — Next.js / shadcn
- `feat(infra)` — docker / Caddy / Hetzner / scripts
- `docs(plan)` — plan / progress edits without code
- `chore(...)` — tooling, harness, CI, repo hygiene
