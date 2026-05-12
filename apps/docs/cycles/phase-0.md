# Phase 0 — Repo scaffold

**Shipped:** commit `e3b0ae9` — `git init`, Next.js 16 + .NET 10 + FastAPI scaffolds, docker-compose with web:3000 / api:5050 / ocr:8000.

## Notes

- Host port 5000 conflicts with macOS AirPlay Receiver → API mapped to `5050:5000` (container still 5000).
- All three services pass `/health` via `docker compose up` (gate met).
- Local Python is 3.9; OCR service runs Python 3.13 inside Docker per plan.
- Phase 0 is non-TDD scaffolding; no architect gate, no RED/GREEN. `plan-001.md` §Phase 0 marks `Architecture review: none — scaffold only`.
