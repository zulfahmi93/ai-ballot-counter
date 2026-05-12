# UNDI — Progress Tracker

**Plan:** [plan-001.md](plan-001.md)

## Status

| Phase | Description | Status |
|---|---|---|
| 0 | Repo scaffold | ✅ Done |
| 1 | Supabase schema + seed | ⬜ Not started |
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
| 1.1 | Core schema migration | ⬜ |
| 1.2 | EF Core DbContext | ⬜ |
| 1.3 | Roster seed from teacher images | ⬜ |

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
