# Ballot Counter (UNDI) — Project Rules

Project-specific operational rules for the handwritten ballot scanning platform.

- **Repo-level rules + wiki schema:** `/CLAUDE.md`
- **Shared operational rules:** `/.claude/rules/`
- **Business + plan summary:** `/wiki/projects/ballot-counter.md`
- **Domain concept:** `/wiki/concepts/group-eligibility.md`

## Authoritative project docs

- **Plans (YAML single-source):** `docs/plan-002.yaml` … `docs/plan-005.yaml` — each is one validated file holding the cycle spec, status, and session prompts; read the relevant cycle before starting. Status lives in each cycle's `status:` field (no separate `progress.md`). The 4 MD-triad files per plan were retired. HTML regenerates via `tools/docs-gen` (`npm run build -- ballot-counter [00N]`). Schema + workflow: `.claude/rules/docs-site.md`.
- **Archive:** `docs/archive/plan-001/` — frozen MVP plan + cycle notes (read only for historical context)
- **Research:** `docs/research-report.md`

## Data rules (project-specific)

- `ballots/*.jpeg` — test fixtures only, never modify, never commit
- `processed/*.md` — ignore entirely (legacy ChatGPT output, unreliable)
- `teachers/*.jpeg` — roster seed source (Gemini extraction in Cycle 1.3)
- `review.py`, `review-progress.json` — legacy CLI, do not touch or reference for any logic
- Everything above is git-ignored

## Local dev

```bash
cd infra && docker compose up -d
# web:3000  api:5050 (host)  ocr:8000
```

- API host port is **5050** because macOS AirPlay Receiver squats 5000. Container port is still 5000.
- Local Python is 3.9; only Docker runs 3.13.
- `.env` at project root is auto-mounted into api + ocr containers.

## Operational rules — shared

- TDD workflow + generic test harness: `/.claude/rules/tdd.md`
- Commit policy: `/.claude/rules/commit.md`
- Cycle orchestration (architecture gate, reviewer separation, subagent prompt skeleton, hallucination guard, cycle notes format, session protocol): `/.claude/rules/cycle-orchestration.md`

## Test harness — project-specific

Postgres-backed:

- Image: `postgres:16-alpine`.
- Bootstrap: `CREATE SCHEMA auth; CREATE TABLE auth.users (id uuid primary key);` stub, then `supabase/migrations/001_init.sql` verbatim. Do NOT modify the migration in test setup.
- Reuse the fixture pattern from plan-001 Cycle 1.1 (pgTAP) + Cycle 1.2 (Testcontainers); do not re-invent. See `docs/archive/plan-001/cycles/1.1.md`, `cycles/1.2.md`.

Gemini-backed (Cycle 1.3+, Phase 2):

- Integration tests skip cleanly when `GEMINI_API_KEY` env var is absent OR when the required fixture file (e.g. `teachers/1.jpeg`) is absent.
- `.env` Gemini key auto-mounted into docker.

## Open questions

See `docs/plan-002.yaml` `open-questions:` (and each plan's own source). Resolve before any cycle that depends on them.
