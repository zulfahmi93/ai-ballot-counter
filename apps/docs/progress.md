# UNDI — Progress Tracker

**Plan:** [plan-001.md](plan-001.md) • **Playbook:** [../../.claude/CYCLE_PLAYBOOK.md](../../.claude/CYCLE_PLAYBOOK.md) • **Cycle notes:** [cycles/](cycles/)

## Status

| Phase | Description | Status |
|---|---|---|
| 0 | Repo scaffold | ✅ Done |
| 1 | Supabase schema + seed | 🟨 In progress |
| 2 | Python OCR service | ⬜ Not started |
| 3 | .NET API | ✅ Done |
| 4 | Next.js frontend | 🟨 In progress |
| 5 | Docker + deploy | ⬜ Not started |
| 6 | Smart onboarding import | ⬜ Not started |

## Phase 0

| Cycle | Description | Status | Shipped | Notes |
|---|---|---|---|---|
| — | Repo scaffold | ✅ | `e3b0ae9` | [phase-0.md](cycles/phase-0.md) |

## Phase 1

| Cycle | Description | Status | Shipped | Notes |
|---|---|---|---|---|
| 1.1 | Core schema migration | ✅ | `49a20ea` | [1.1.md](cycles/1.1.md) |
| 1.2 | EF Core DbContext + group filtering | ✅ | `1308f56` | [1.2.md](cycles/1.2.md) |
| 1.3 | Roster seed from teacher images | ✅ | `b16b54e` | [1.3.md](cycles/1.3.md) |

## Phase 2

| Cycle | Description | Status | Shipped | Notes |
|---|---|---|---|---|
| 2.1 | Honorific normalizer | ✅ | `bf5e452` | [2.1.md](cycles/2.1.md) |
| 2.2 | Gemini client contract | ✅ | `acc50ba` | [2.2.md](cycles/2.2.md) |
| 2.3 | POST /ocr endpoint | ✅ | `aa0fc76` | [2.3.md](cycles/2.3.md) |
| 2.4 | Error responses | ✅ | `b079d34` | [2.4.md](cycles/2.4.md) |
| 2.5 | MLOps metrics | ✅ | `c7e57e8` | [2.5.md](cycles/2.5.md) |

## Phase 3

| Cycle | Description | Status | Shipped | Notes |
|---|---|---|---|---|
| 3.1 | Exact + alias match | ✅ | `1677d93` | [3.1.md](cycles/3.1.md) |
| 3.2 | Honorific + diacritic normalize | ✅ | `ee7865d` | [3.2.md](cycles/3.2.md) |
| 3.3 | Fuzzy match | ✅ | `d6c3fdb` | [3.3.md](cycles/3.3.md) |
| 3.4 | Phonetic match | ✅ | `1570828` | [3.4.md](cycles/3.4.md) |
| 3.5 | Multi-match ambiguity | ✅ | `75f1029` | [3.5.md](cycles/3.5.md) |
| 3.6 | Group eligibility pre-filter | ✅ | `5d78279` | [3.6.md](cycles/3.6.md) |
| 3.7 | Confidence routing | ✅ | `99f9cac` | [3.7.md](cycles/3.7.md) |
| 3.8 | Group violation routing | ✅ | `6dc777f` | [3.8.md](cycles/3.8.md) |
| 3.9 | Job queue + ballot processor | ✅ | `3aa2dae` | [3.9.md](cycles/3.9.md) |
| 3.10 | REST endpoints | ✅ | `34a6154` | [3.10.md](cycles/3.10.md) |

## Phase 4

| Cycle | Description | Status | Shipped | Notes |
|---|---|---|---|---|
| 4.1 | Auth | ✅ | `5a1b322` | [4.1.md](cycles/4.1.md) |
| 4.2 | Election setup | ✅ | `b49120b` | [4.2.md](cycles/4.2.md) |
| 4.3 | Candidate management | ✅ | `c6af6e4` | [4.3.md](cycles/4.3.md) |
| 4.4 | Ballot upload | ✅ | `ccb21f1` | [4.4.md](cycles/4.4.md) |
| 4.5 | Review queue | ✅ | `3983cc9` | [4.5.md](cycles/4.5.md) |
| 4.6 | Tally dashboard | ✅ | `25879ee` | [4.6.md](cycles/4.6.md) |

## Phase 5

| Cycle | Description | Status | Shipped | Notes |
|---|---|---|---|---|
| 5-prep | Dockerfile drafts (api/ocr/import/web) | ✅ | `ceb51e9` | [5-prep.md](cycles/5-prep.md) |
| 5 | Compose prod + Caddy + DEPLOY runbook (Hetzner deploy itself: operator-manual) | ✅ | `24891e4` | [5.md](cycles/5.md) |

## Phase 6

| Cycle | Description | Status | Shipped | Notes |
|---|---|---|---|---|
| 6.1 | Excel/CSV roster import | ✅ | `bd53e77` | [6.1.md](cycles/6.1.md) |
| 6.2 | Word/PDF template import | ✅ | `065cb88` | [6.2.md](cycles/6.2.md) |
| 6.3 | Image → VLM extraction | ✅ | `dee3dd0` | [6.3.md](cycles/6.3.md) |
| 6.4 | Confirmation UI | ✅ | `86c0917` | [6.4.md](cycles/6.4.md) |

## Fix-now sweep

One-session sweep closing all open follow-ups in [plan-001.md §Cycle follow-ups](plan-001.md#cycle-follow-ups-nits-logged-wont-fix-or-deferred-structural).

| Item | Description | Shipped |
|---|---|---|
| 1 | 4.3 NIT — Delete-failure error banner | `175c0be` |
| 2 | 4.4 follow-up — Kestrel 20MB body cap + 413 RED | `<hash-2>` |
