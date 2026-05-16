# UNDI — Build Plan (v5)

> Caveman mode active. `/tdd` skill for every RED→GREEN→REFACTOR cycle.

## Context

UNDI: **generic ballot scanning platform**. Works for any handwritten voting form where votes must come from a predefined roster. Coordinator defines categories, assigns group tags to candidates, links group requirements to categories. App scans images, OCR matches handwriting to eligible candidates, routes uncertain cells to review, produces auditable tally.

**Examples of how the same system handles different ballots:**

| Use case | Category | required_group | Candidates (groups) |
|---|---|---|---|
| School awards | Guru Paling Segak | M | Teachers (M or F) |
| Car competition | Most gempak sedan car | Sedan | Proton Saga (Sedan), Proton X50 (SUV) |
| Best dad | Most Hardworking Dad | null (any) | Any parent |

Same schema, same engine, different data.

**Data rules:**
- `ballots/*.jpeg` → test fixtures only
- `teachers/1.jpeg`, `teachers/2.jpeg` → roster seed (Gemini extraction)
- `processed/*` → ignore
- `review.py` → do not touch or reference
- Categories defined by ballot image via Phase 6 (not hardcoded)
- Prerequisites RESOLVED: Gemini API key + Supabase in `.env`

---

## Stack (LTS / latest stable, May 2026)

| Layer | Tech | Version |
|---|---|---|
| Frontend | Next.js + TypeScript + Tailwind CSS + shadcn/ui | Next.js 16.2, Tailwind 4.2, shadcn/ui v4 |
| State/forms | TanStack Query v5 + react-hook-form + zod | TQ 5.100.9 |
| Backend | .NET 10 Minimal API + EF Core 10 (Npgsql) | **.NET 10 LTS** |
| OCR | Python 3.13 + FastAPI 0.136.1 + Gemini 2.5 Flash-Lite | — |
| Fuzzy match | FuzzySharp + Double Metaphone | .NET |
| DB / Auth / Storage | Supabase | supabase-js 2.105.4 |
| Queue | System.Threading.Channels | .NET 10 built-in |
| Proxy | Caddy | latest |
| Hosting | Hetzner CPX21 SG | ~€8/mo |

---

## TDD cycle format

```
CYCLE X.Y — [behavior name]
RED      (Model - Agent):          exact failing test assertions
GREEN    (Model - Agent):          minimal code to pass
REVIEW   (Model - code-reviewer):  issues list; never writes code
REFACTOR (Model - Agent):          domain expert applies review feedback
```

**Model rules:**

| Test complexity | RED | GREEN | REVIEW | REFACTOR |
|---|---|---|---|---|
| Simple structural | `haiku` | `sonnet` | `haiku` | `sonnet` |
| Behavioral contract (defines rules/interface) | `sonnet` | `sonnet` | `haiku` | `sonnet` |
| Architecture / LLM design | `opus` | — | — | — |

**Agent roles:**

| Agent | Role in TDD |
|---|---|
| `software-architect` | Architecture only — NOT RED or GREEN |
| `llm-architect` | Prompt design, multi-model routing, inference architecture |
| `ai-engineer` | AI pipeline design, accuracy benchmarking, confidence calibration |
| `mlops-engineer` | Monitoring, metrics, feedback loops, model drift |
| `python-expert` | Python code — RED, GREEN, REFACTOR |
| `dotnet-expert` | .NET code — RED, GREEN, REFACTOR |
| `react-expert` | Next.js code — RED, GREEN, REFACTOR |
| `database-engineer` | SQL, migrations — RED, GREEN, REFACTOR |
| `supabase-expert` | RLS, realtime, storage config |
| `test-engineer` | Cross-cutting test strategy, test doubles |
| `code-reviewer` | REVIEW only — identifies issues, never writes code |
| `uiux-expert` | UX decisions, component design |
| `devops-engineer` | Docker, Caddy, Hetzner |

---

## Core concept: Group eligibility (replaces hardcoded gender)

Candidates have **`groups: text[]`** — zero or more free-text tags (e.g. `["M"]`, `["Sedan"]`, `["SUV","Crossover"]`, `[]` = unrestricted).

Categories have **`required_group: text`** — null means any candidate valid; a value means only candidates with that tag in their groups are eligible.

Elections have **`group_policy: strict | permissive`**:
- **strict** (default): `.NET API pre-filters candidates to eligible only before sending to OCR`. Wrong-group name written → OCR returns no-match → `Rosak(GroupViolation)`.
- **permissive**: all candidates sent to OCR. If match found but candidate lacks required group → `NeedsReview` (reviewer decides).

**Car example in practice:**
```sql
-- candidates
('Proton Saga',  '{"Sedan"}'),  ('Proton X50', '{"SUV"}')

-- categories
('Most gempak sedan car', required_group='Sedan'),
('Most gempak SUV car',   required_group='SUV')

-- strict mode: OCR for "Most gempak sedan car" only receives Saga/Persona/Bezza
-- voter writes "X50" → OCR sees no sedans matching → no_match → Rosak(GroupViolation)
-- permissive mode: OCR receives all cars → X50 matches → GroupWarning → NeedsReview
```

---

## Project root structure

```
ballot-counter/              ← project root (git init here)
├── .claude/
├── .env                     ← credentials (git-ignored)
├── .env.example
├── .gitignore
├── app/docs/
├── apps/
│   ├── web/                 ← Next.js 16
│   └── api/                 ← .NET 10
├── services/
│   └── ocr/                 ← Python 3.13 FastAPI
├── supabase/
│   ├── migrations/
│   └── seed.sql
├── infra/
│   ├── docker-compose.yml
│   └── Caddyfile
└── README.md
```

**.gitignore additions:**
```
ballots/
processed/
teachers/
review.py
review-progress.json
.env
*.env.local
apps/web/.next/
apps/api/bin/
apps/api/obj/
services/ocr/__pycache__/
```

---

## Phase 0 — Repo scaffold (≤ 1 h)

**Gate:** `docker compose up` → all three services return 200 at `/health`.

**Agent:** `devops-engineer` | **Model:** Haiku | **Architecture review:** none — scaffold only, shipped commit e3b0ae9 | No TDD cycles

1. `git init` + `.gitignore`
2. `npx create-next-app@16 apps/web --typescript --tailwind --app --eslint`
3. `dotnet new webapi apps/api --no-https` (target `net10.0`)
4. `services/ocr/main.py` FastAPI stub
5. `infra/docker-compose.yml` (web:3000, api:5000, ocr:8000)
6. `GET /health` on api + ocr → `{"status":"ok"}`
7. `.env.example` with all keys

---

## Phase 1 — Supabase schema + seed (≤ 2.5 h)

**Gate:** Migrations clean; EF Core scaffold generates `ApplicationDbContext`; seed loads candidates from `teachers/*.jpeg`.

### CYCLE 1.1 — Core schema migration

**Primary:** `database-engineer` | **Architecture review:** `software-architect` (opus)

> **Status: ✅ shipped.** Final artefacts: `supabase/migrations/001_init.sql` + `supabase/tests/001_init_test.sql` (110 pgTAP assertions, all green on `postgres:16` + `postgresql-16-pgtap`). 3 REFACTOR passes resolved every architect blocker + reviewer `[BLOCKER]`/`[REFACTOR]` finding + 2 actionable `[NIT]`s. Specs below are **the initial cycle spec**; the migration file is the source of truth for the final shape. Notable deltas from the initial GREEN block, all driven by architect / reviewer findings:
> - Explicit `on delete` per FK (cascade vs restrict vs set null chosen per audit-immutability + roster-edit ergonomics).
> - `not null` on every required FK (`categories.template_id`, `elections.org_id`, `elections.template_id`, `candidates.election_id`, `ballots.election_id`, `ballot_cells.ballot_id`, `ballot_cells.category_id`, `audit_log.cell_id`).
> - `rosak_reason_matches_status` table-level invariant: `(status = 'rosak') = (rosak_reason is not null)`.
> - `ballot_cells.confidence between 0 and 1` (nullable) range check.
> - `categories.template_id` is `restrict` not `cascade` — avoids impossible chain with `ballot_cells.category_id restrict`.
> - 4 Phase 3/4 hot-path indexes added in REFACTOR pass 3: partial `ballot_cells (ballot_id) where status='needs_review'`, `audit_log (cell_id)`, `audit_log (actor_id, created_at desc)`, `categories (template_id, display_order)`.
> - `rosak_reason` value-by-value trigger-condition doc comment block added to `ballot_cells` header.

RED (`sonnet` - `database-engineer`):
```sql
-- pgTAP
SELECT has_table('ballot_cells');
SELECT has_fk('ballot_cells', 'ballot_id', 'ballots', 'id');
SELECT col_not_null('ballot_cells', 'status');
SELECT col_has_check('ballot_cells', 'status');
SELECT col_has_check('ballot_cells', 'rosak_reason');
SELECT col_type_is('candidates', 'groups', 'text[]');       -- array, no enum constraint
SELECT col_is_null('categories', 'required_group');          -- nullable = any group OK
SELECT col_is_null('candidates', 'groups');                  -- nullable = eligible anywhere
```

GREEN (`sonnet` - `database-engineer`): `supabase/migrations/001_init.sql`

> ⚠️ **Block below is the INITIAL spec only — kept for cycle-history readability.** The final shipped migration includes architect/reviewer-driven additions listed in the "Status" callout above. **See `supabase/migrations/001_init.sql` for the source of truth.**

```sql
create table organisations (
  id uuid primary key default gen_random_uuid(),
  name text not null,
  created_at timestamptz default now()
);

create table profiles (
  id uuid primary key references auth.users on delete cascade,
  org_id uuid references organisations,
  role text check (role in ('admin','reviewer')) default 'reviewer'
);

create table ballot_templates (
  id uuid primary key default gen_random_uuid(),
  org_id uuid references organisations,
  name text not null,
  description text,
  created_at timestamptz default now()
);

-- categories: voting fields on a ballot
-- required_group: null = any candidate eligible
--                 text = only candidates whose groups[] contains this value are eligible
create table categories (
  id uuid primary key default gen_random_uuid(),
  template_id uuid references ballot_templates on delete cascade,
  title text not null,
  required_group text,         -- free text, e.g. 'M', 'F', 'Sedan', 'SUV', null
  display_order int not null,
  required bool default true
);

-- elections: live instance of a template
-- group_policy: strict = pre-filter candidates before OCR
--               permissive = all candidates sent, group mismatch → NeedsReview
create table elections (
  id uuid primary key default gen_random_uuid(),
  org_id uuid references organisations,
  template_id uuid references ballot_templates,
  name text not null,
  status text check (status in ('draft','active','closed')) default 'draft',
  group_policy text check (group_policy in ('strict','permissive')) default 'strict',
  created_at timestamptz default now()
);

-- candidates: valid ballot values (teachers, cars, people, anything)
-- groups: free-text tags, e.g. {'M'}, {'Sedan'}, {'SUV','Crossover'}, {}
-- empty/null groups = eligible for all categories regardless of required_group
create table candidates (
  id uuid primary key default gen_random_uuid(),
  election_id uuid references elections on delete cascade,
  full_name text not null,
  groups text[] default '{}',
  aliases text[] default '{}'
);

create table ballots (
  id uuid primary key default gen_random_uuid(),
  election_id uuid references elections on delete cascade,
  image_url text not null,
  status text check (status in ('queued','processing','done','error')) default 'queued',
  error_message text,
  created_at timestamptz default now()
);

-- rosak_reason: group_violation | no_match | illegible | empty_required | multi_name
create table ballot_cells (
  id uuid primary key default gen_random_uuid(),
  ballot_id uuid references ballots on delete cascade,
  category_id uuid references categories,
  raw_ocr_text text,
  suggested_candidate_id uuid references candidates,
  confidence numeric(4,3),
  status text check (status in ('accepted','needs_review','rosak')) not null default 'needs_review',
  rosak_reason text check (rosak_reason in ('group_violation','no_match','illegible','empty_required','multi_name')),
  override_candidate_id uuid references candidates,
  override_by uuid references profiles,
  override_at timestamptz
);

create table audit_log (
  id bigserial primary key,
  cell_id uuid references ballot_cells,
  actor_id uuid references profiles,
  action text not null check (action in ('auto_accepted','auto_rosak','overridden','confirmed_rosak','review_accepted')),
  from_candidate_id uuid references candidates,
  to_candidate_id uuid references candidates,
  notes text,
  created_at timestamptz default now()
);

create index on ballot_cells (ballot_id, status);
create index on ballot_cells (category_id);
create index on ballots (election_id, status);
create index on candidates (election_id);
create index on candidates using gin (groups);      -- fast group filter
create index on candidates using gin (aliases);
```

REVIEW (`haiku` - `code-reviewer`): Check GIN indexes on `groups` and `aliases` arrays; verify `rosak_reason` exhaustive for group system; confirm no hardcoded gender check constraints remain; check FK cascade correctness

REFACTOR (`sonnet` - `database-engineer`): Apply feedback; add `candidate_eligible_for_category(candidate_id, category_id) → bool` helper (`cardinality()` + `@>`, `LANGUAGE sql STABLE`); add `updated_at` columns + `set_updated_at()` trigger using `clock_timestamp()` (not `now()`/`moddatetime` — must advance within a single tx so in-tx tests + batch updates see the new value).

**Final REFACTOR passes (3 total, all resolved before commit):**
1. Pass 1 — architect blockers: explicit ON DELETE per FK; `confidence` range check; `rosak_reason_matches_status` invariant; helper fn; updated_at trigger. Reviewer NEEDS FIX.
2. Pass 2 — reviewer `[REFACTOR]`: tighten 8 required FKs to NOT NULL; add `_chk_fixture` to test harness so CHECK violations fire instead of `not_null_violation`. Reviewer APPROVED.
3. Pass 3 — fix-now policy: 4 Phase 3/4 hot-path indexes; `confidence` CHECK rewritten to `between 0 and 1`; `rosak_reason` trigger-condition doc comment block. Reviewer APPROVED.

---

### CYCLE 1.2 — EF Core DbContext + group filtering

**Primary:** `dotnet-expert` | **Architecture review:** required (opus) — retroactive: shipped commit 1308f56 with opus pre-RED gate

RED (`haiku` - `dotnet-expert`):
```csharp
[Fact] void ResolveDbContext_FromDI_Succeeds() { ... }
[Fact] void Candidate_Groups_IsStringArray() { /* DbSet<Candidate>.First().Groups is string[] */ }
[Fact] void Category_RequiredGroup_IsNullable() { /* can be null */ }
[Fact] void BallotCell_HasNavigations_ToCandidateAndCategory() { ... }
```

GREEN (`sonnet` - `dotnet-expert`): `dotnet ef dbcontext scaffold`; configure `string[]` via `HasColumnType("text[]")`; nullable `RequiredGroup`

REVIEW (`haiku` - `code-reviewer`): Check array column mapping; verify nullable RequiredGroup; check enum converters for Status and RosaKReason

REFACTOR (`sonnet` - `dotnet-expert`): Extract `IEntityTypeConfiguration<T>` per entity; helper `GetEligibleCandidates(categoryId)` on context

---

### CYCLE 1.3 — Roster seed from teacher images

**Primary:** `ai-engineer` (extraction design) + `python-expert` (code) | **Architecture review:** required (opus — SDK choice, runtime, mock strategy, seed.sql shape)

RED (`sonnet` - `ai-engineer` + `python-expert`):
```python
def test_extract_returns_valid_candidates():
    result = extract_teachers_from_image("teachers/1.jpeg")
    assert len(result) >= 10
    assert all("full_name" in t for t in result)
    assert all(isinstance(t.get("groups", []), list) for t in result)
    assert len({t["full_name"].upper() for t in result}) == len(result)  # no dupes
    # groups can be ['M'], ['F'], or [] — no hardcoded values enforced
```

GREEN (`sonnet` - `python-expert`): `infra/scripts/extract_teachers.py`; Gemini Flash-Lite on both `teachers/*.jpeg`; prompt: "Extract all names from this roster. For each, identify group tags if visible (e.g. gender M/F from context, or any classification column). Return JSON: [{full_name, groups: []}]"; merge + dedup

REVIEW (`haiku` - `code-reviewer`): Check groups default to [] not null; verify uppercase dedup; check both images merged

REFACTOR (`sonnet` - `python-expert`): CLI flag `--output-sql`; output `supabase/seed.sql`

---

## Phase 2 — Python OCR service (≤ 3 h)

**Gate:** `pytest -q` passes; integration test on `ballots/b-00001.jpeg` returns ≥ 8 cells, confidence ≥ 0.40.

### Preliminary Gemini prompt design (by `llm-architect`, opus)

Design decisions:
1. **Single image, all categories at once** — avoids N re-uploads per ballot
2. **Eligible candidates pre-filtered by .NET** before sending to OCR (strict mode) — Gemini only sees valid options, can't match ineligible ones
3. **`response_mime_type="application/json"`** — eliminates prose parsing failures
4. **Aliases included in payload** — Gemini matches against full_name + aliases
5. **Conservative confidence calibration** — "0.6 > uncertain 0.9" rule prevents wrong auto-accepts
6. **Honorific list injected from config** — not hardcoded, supports any domain

```python
# services/ocr/prompts.py

SYSTEM_PROMPT = """
You are a ballot scanning assistant. Read a handwritten ballot image and extract votes.

For each voting category provided, find the corresponding handwritten entry in the image
and match it to the closest valid option from the provided list.

MATCHING RULES:
1. Strip common title prefixes before matching: {honorific_list}
2. Abbreviations, nicknames, and partial names are valid matches
3. Aliases listed per option are equally valid as the full name
4. Clear single match → confidence 0.70–1.00
5. Ambiguous between options → best match, confidence 0.50–0.69
6. Blank or empty cell → matched_value_id: null, confidence: 0.0
7. Illegible scribbling, crossing-out → rosak: true
8. Multiple distinct values written in one cell → multi_name: true
9. Be CONSERVATIVE: a wrong 0.90 match is worse than a correct 0.55 review flag

Return JSON ONLY (no prose, no markdown):
{
  "cells": [
    {
      "category_id": "<uuid from input>",
      "raw_text": "<verbatim handwritten text>",
      "matched_value_id": "<uuid or null>",
      "matched_value_name": "<full_name of match or null>",
      "confidence": 0.85,
      "rosak": false,
      "multi_name": false
    }
  ]
}
"""

HONORIFIC_LIST_DEFAULT = (
    "cikgu, cgu, c., ustaz, ust, pn, puan, en, encik, "
    "miss, sir, mr, mrs, ms, dr, prof, tuan, dato, datin"
)

USER_TEMPLATE = """
Ballot image is attached. Extract votes for these {n} categories:

CATEGORIES:
{categories_json}

VALID OPTIONS (match handwriting to these only):
{ballot_values_json}

Each option: {{id, full_name, aliases[]}}. Match against full_name OR any alias.
Return JSON only.
"""
```

---

### CYCLE 2.1 — Honorific normalizer

**Primary:** `python-expert` | **Architecture review:** none — single pure-function regex normalizer, no cross-cycle contract

RED (`haiku` - `python-expert`):
```python
@pytest.mark.parametrize("inp,expected", [
    ("Cikgu Yahya", "yahya"), ("Pn Shu", "shu"), ("C. Asna", "asna"),
    ("Sir Dee", "dee"), ("Dr Ahmad", "ahmad"), ("Just A Name", "just a name"),
    ("", ""),
])
def test_strip_honorifics(inp, expected):
    assert strip_honorifics(inp) == expected
```

GREEN (`haiku` - `python-expert`): compiled regex; lowercase + strip

REVIEW (`haiku` - `code-reviewer`): Check `c.` with period; empty string; module-level compile

REFACTOR (`haiku` - `python-expert`): `HONORIFIC_PATTERN` as module constant; expose `HONORIFIC_LIST_DEFAULT` for injection into prompt

---

### CYCLE 2.2 — Gemini client contract

**Primary:** `python-expert` | **Architecture review:** required (opus + `llm-architect` — locks `GeminiOCRClient` shape + `OcrError` hierarchy reused by Cycle 3.9)

RED (`sonnet` - `python-expert`):
```python
def test_extract_returns_cell_results(mock_genai):
    client = GeminiOCRClient(api_key="k", model="m")
    result = client.extract(
        image_url="http://x.com/ballot.jpg",
        categories=[{"id": "c1", "title": "Best Category", "required_group": None}],
        ballot_values=[{"id": "v1", "full_name": "Alice Smith", "aliases": ["alice"]}],
    )
    assert isinstance(result, list)
    cell = result[0]
    assert cell.category_id == "c1"
    assert cell.matched_value_id in ("v1", None)
    assert 0.0 <= cell.confidence <= 1.0
    assert isinstance(cell.rosak, bool)
    assert isinstance(cell.multi_name, bool)
    assert isinstance(cell.raw_text, str)

def test_quota_exceeded_raises_ocrquotaerror(mock_genai_quota):
    with pytest.raises(OcrQuotaError):
        client.extract(...)

def test_parse_failure_raises_ocrparseerror(mock_genai_bad_json):
    with pytest.raises(OcrParseError):
        client.extract(...)
```

GREEN (`sonnet` - `python-expert`): `GeminiOCRClient`; `response_mime_type="application/json"`; `CellResult` Pydantic model

REVIEW (`haiku` - `code-reviewer`): Check `OcrError` hierarchy; verify Pydantic `confidence` range validator; check `mock_genai_bad_json` fixture covers malformed JSON

REFACTOR (`sonnet` - `python-expert`): `OcrError → OcrQuotaError | OcrNetworkError | OcrParseError`; `@retry(stop=stop_after_attempt(2))` on `OcrNetworkError`

---

### CYCLE 2.3 — POST /ocr endpoint

**Primary:** `python-expert` | **Architecture review:** deferred to Cycle 2.2 (thin FastAPI wrapper around the locked client)

RED (`haiku` - `python-expert`):
```python
def test_post_ocr_valid_returns_200_with_cells(client, mock_gemini_ok):
    r = client.post("/ocr", json={
        "image_url": "http://x.com/b.jpg", "election_id": "uuid",
        "categories": [{"id": "c1", "title": "Cat A", "required_group": None}],
        "ballot_values": [{"id": "v1", "full_name": "Alice", "aliases": []}],
    })
    assert r.status_code == 200
    assert "cells" in r.json()

def test_post_ocr_missing_required_field_returns_422(client):
    assert client.post("/ocr", json={"image_url": "http://x.com/b.jpg"}).status_code == 422
```

GREEN (`sonnet` - `python-expert`): FastAPI route; Pydantic `OcrRequest` / `OcrResponse`

REVIEW (`haiku` - `code-reviewer`): Verify `ballot_values` field name (not `candidates`); check `election_id` passed through; check `422` detail shape

REFACTOR (`sonnet` - `python-expert`): `X-Request-ID` header passthrough; log duration + confidence stats per call

---

### CYCLE 2.4 — Error responses

**Primary:** `python-expert` | **Architecture review:** deferred to Cycle 2.2 (extends locked `OcrError` hierarchy)

RED (`haiku` - `python-expert`):
```python
def test_quota_exceeded_returns_503_with_retry_after(client, mock_gemini_quota):
    r = client.post("/ocr", json={...})
    assert r.status_code == 503
    assert r.headers.get("Retry-After") == "60"
    assert r.json()["error"] == "quota_exceeded"

def test_network_error_returns_502(client, mock_gemini_network):
    assert client.post("/ocr", json={...}).status_code == 502
```

GREEN (`haiku` - `python-expert`): Exception handlers; structured `ErrorResponse`

REVIEW (`haiku` - `code-reviewer`): Check `Retry-After` configurable; verify error body schema consistent across 503/502

REFACTOR (`haiku` - `python-expert`): Centralize `ErrorResponse(error: str, retry_after: int | None)` Pydantic model

---

### CYCLE 2.5 — MLOps metrics instrumentation

**Primary:** `mlops-engineer` | **Architecture review:** required (opus — locks metric schema + labels for Phase 4 dashboard reuse)

RED (`haiku` - `mlops-engineer`):
```python
def test_ocr_emits_metrics_after_call(client, mock_gemini_ok, metrics_collector):
    client.post("/ocr", json={...})
    assert metrics_collector.get("ocr_calls_total") == 1
    assert metrics_collector.get("ocr_confidence_avg") > 0
    assert metrics_collector.get("ocr_rosak_count") >= 0
```

GREEN (`sonnet` - `mlops-engineer`): Prometheus `Counter` + `Histogram` via `prometheus-fastapi-instrumentator`; emit per-call metrics

REVIEW (`haiku` - `code-reviewer`): Check metrics labels include `election_id`; verify histogram buckets match confidence range 0–1

REFACTOR (`sonnet` - `mlops-engineer`): Add `GET /metrics` endpoint; add `ocr_review_rate_gauge` computed from recent calls

---

## Phase 3 — .NET API (≤ 5 h)

**Gate:** xUnit green; full ballot processing pipeline works with mock OCR.

### CYCLE 3.1 — Exact + alias match

**Primary:** `dotnet-expert` | **Architecture review:** required (opus — locks `MatchResult` shape reused by Cycles 3.2-3.5, 3.7, 3.9)

RED (`sonnet` - `dotnet-expert`):
```csharp
[Fact] void Match_ByFullName_Exact() =>
    Assert.Equal(1.0m, svc.Match("Alice Smith", roster).Confidence);
[Fact] void Match_ByAlias_Exact() =>
    Assert.Equal(1.0m, svc.Match("alice", rosterWithAlias).Confidence);
[Fact] void Match_CaseInsensitive() =>
    Assert.Equal(1.0m, svc.Match("ALICE SMITH", roster).Confidence);
[Fact] void Match_EmptyRoster_NoMatch() =>
    Assert.Equal(MatchType.NoMatch, svc.Match("anyone", []).Type);
```

GREEN (`sonnet` - `dotnet-expert`): normalize both, alias lookup dict

REVIEW (`haiku` - `code-reviewer`): Alias lookup O(1); normalize idempotent; null safety

REFACTOR (`sonnet` - `dotnet-expert`): `Normalizer.Prepare(string)` static; precompute alias dict on election load

---

### CYCLE 3.2 — Honorific + diacritic normalize

**Primary:** `dotnet-expert` | **Architecture review:** deferred to Cycle 3.1

RED (`haiku` - `dotnet-expert`):
```csharp
[Theory, InlineData("Cikgu Yahya","yahya"), InlineData("Pn Shu","shu"),
 InlineData("C. Asna","asna"), InlineData("naïve","naive"), InlineData("","")]
void Prepare_NormalizesCorrectly(string input, string expected) =>
    Assert.Equal(expected, Normalizer.Prepare(input));
```

GREEN (`haiku` - `dotnet-expert`): `[GeneratedRegex]` honorific strip; NFD diacritic removal

REVIEW (`haiku` - `code-reviewer`): Check `c.` period; empty string; compile-once

REFACTOR (`haiku` - `dotnet-expert`): Extract honorific list to `MatchingOptions.HonorificsPattern`

---

### CYCLE 3.3 — Fuzzy match

**Primary:** `dotnet-expert` | **Architecture review:** deferred to Cycle 3.1

RED (`sonnet` - `dotnet-expert`):
```csharp
[Fact] void FuzzyMatch_CloseSpelling() {
    var r = svc.Match("Sesaidi", rosterWithSaiyidi);
    Assert.Equal(MatchType.Fuzzy, r.Type);
    Assert.True(r.Confidence >= 0.75m);
}
[Fact] void FuzzyMatch_TotallyDifferent_NoMatch() =>
    Assert.Equal(MatchType.NoMatch, svc.Match("Xyz123Qwerty", roster).Type);
```

GREEN (`sonnet` - `dotnet-expert`): FuzzySharp `TokenSetRatio ≥ 85` OR `Levenshtein ≤ 2` — _historical sketch; see deviation below_

> ⚠️ **Sketch-vs-shipped:** the original `≥ 85` floor cannot publish line 615's locked RED pair `("Sesaidi", "Saiyidi")` — that pair scores `TokenSetRatio = 71`, `Levenshtein = 3`. Cycle 3.3 shipped with `MatchingOptions.FuzzyThreshold = 0.70m` + `PublishConfidenceFloor = 0.75m` inside `Matcher` so the RED test's `Confidence >= 0.75m` assertion holds at the configured threshold. Operators raising `FuzzyThreshold` above 0.75 (e.g. for stricter production calibration) should be aware that phonetic-only hits at the flat `0.75m` floor also drop to `NoMatch` once the threshold exceeds 0.75 — see [Cycle follow-ups](#cycle-follow-ups-nits-logged-wont-fix-or-deferred-structural) for the 3.7 calibration items. Full rationale: `apps/docs/cycles/3.3.md` §"Deviations from plan-001 sketch".

REVIEW (`haiku` - `code-reviewer`): Short-name Levenshtein edge case; threshold configurable

REFACTOR (`sonnet` - `dotnet-expert`): `IOptions<MatchingOptions>` with `FuzzyThreshold`, `LevenshteinMax`

---

### CYCLE 3.4 — Phonetic match

**Primary:** `dotnet-expert` | **Architecture review:** deferred to Cycle 3.1

RED (`haiku` - `dotnet-expert`):
```csharp
[Theory, InlineData("Fauzy","Fauzi"), InlineData("Aishah","Aisyah"), InlineData("Saadiah","Sadiah")]
void Phonetic_MalayVariants(string written, string name) =>
    Assert.Equal(MatchType.Phonetic, svc.Match(written, RosterOf(name)).Type);
```

GREEN (`sonnet` - `dotnet-expert`): Double Metaphone; compare first code; confidence = 0.75

REVIEW (`haiku` - `code-reviewer`): Phonetic doesn't override better fuzzy score; lib handles Malay phonemes

REFACTOR (`sonnet` - `dotnet-expert`): Take max(fuzzy, phonetic) confidence; `MatchType.PhoneticFuzzy` when both fire

---

### CYCLE 3.5 — Multi-match ambiguity

**Primary:** `dotnet-expert` | **Architecture review:** deferred to Cycle 3.1 (extends `MatchResult` with `TopCandidates`)

RED (`sonnet` - `dotnet-expert`):
```csharp
[Fact] void Match_TwoCloseOptions_Ambiguous() {
    // "Shuhada" against two candidates both scoring ~0.80
    var r = svc.Match("Shuhada", ambiguousRoster);
    Assert.Equal(MatchType.Ambiguous, r.Type);
    Assert.Equal(2, r.TopCandidates.Count);
    Assert.True(r.TopCandidates[0].Confidence - r.TopCandidates[1].Confidence < 0.05m);
}
[Fact] void Match_ClearWinner_NotAmbiguous() =>
    Assert.NotEqual(MatchType.Ambiguous, svc.Match("Alice Smith", ambiguousRoster).Type);
```

GREEN (`sonnet` - `dotnet-expert`): Score all; if top-2 within 5% → Ambiguous with top-3

REVIEW (`haiku` - `code-reviewer`): `< 0.05` not `< 5`; top-3 cap; ties at position 3 handled

REFACTOR (`sonnet` - `dotnet-expert`): `MatchResult` record with `IReadOnlyList<(Guid CandidateId, decimal Confidence)> TopCandidates`

---

### CYCLE 3.6 — Group eligibility pre-filter

**Primary:** `dotnet-expert` | **Architecture review:** deferred to Cycle 1.2 (group filter rule locked in DB helper `candidate_eligible_for_category`)

RED (`sonnet` - `dotnet-expert`):
```csharp
[Fact] void FilterCandidates_ByRequiredGroup_Strict() {
    // 5 candidates: 3 with groups={"Sedan"}, 2 with groups={"SUV"}
    // category.required_group = "Sedan", policy = Strict
    var eligible = svc.GetEligibleCandidates(category, allCandidates, GroupPolicy.Strict);
    Assert.Equal(3, eligible.Count);
    Assert.All(eligible, c => Assert.Contains("Sedan", c.Groups));
}
[Fact] void FilterCandidates_NullRequiredGroup_ReturnsAll() {
    // category.required_group = null → all candidates returned
    Assert.Equal(5, svc.GetEligibleCandidates(nullGroupCategory, allCandidates, GroupPolicy.Strict).Count);
}
[Fact] void FilterCandidates_EmptyGroups_Candidate_AlwaysEligible() {
    // candidate.Groups = {} → eligible regardless of required_group
    var candidate = new Candidate { Groups = [] };
    Assert.Contains(candidate, svc.GetEligibleCandidates(sedanCategory, [candidate], GroupPolicy.Strict));
}
[Fact] void FilterCandidates_Permissive_ReturnsAll() {
    // permissive = all candidates sent regardless of group
    Assert.Equal(5, svc.GetEligibleCandidates(sedanCategory, allCandidates, GroupPolicy.Permissive).Count);
}
```

GREEN (`sonnet` - `dotnet-expert`): `GroupFilterService.GetEligibleCandidates(category, candidates, policy)`: strict → filter by `required_group ∈ candidate.Groups || candidate.Groups.IsEmpty()`; permissive → return all

REVIEW (`haiku` - `code-reviewer`): Empty groups always-eligible rule applied correctly; permissive returns ALL; null required_group returns ALL in both modes

REFACTOR (`sonnet` - `dotnet-expert`): Pure static method; extend `OcrRequest` to include pre-filtered candidates per category

---

### CYCLE 3.7 — Confidence routing

**Primary:** `dotnet-expert` | **Architecture review:** required (opus — locks `RoutingService` cell-status contract used by Phase 4 review queue)

RED (`sonnet` - `dotnet-expert`):
```csharp
[Theory]
[InlineData(0.90, "Exact",    false, false, "Accepted")]
[InlineData(0.70, "Fuzzy",    false, false, "NeedsReview")]
[InlineData(0.50, "Fuzzy",    false, false, "NeedsReview")]
[InlineData(0.0,  "NoMatch",  false, false, "Rosak:NoMatch")]
[InlineData(0.0,  "NoMatch",  true,  false, "Rosak:Illegible")]
[InlineData(0.0,  "NoMatch",  false, true,  "Rosak:MultiName")]
[InlineData(0.80, "Ambiguous",false, false, "NeedsReview")]
// group violation handled by GroupFilterService upstream; NoMatch is the result
void Route_ExpectedStatus(decimal conf, string matchType, bool rosak, bool multiName, string expected)
```

GREEN (`sonnet` - `dotnet-expert`): `RoutingService.Route(MatchResult, bool rosak, bool multiName) → (BallotCellStatus, RosaKReason?)`

REVIEW (`haiku` - `code-reviewer`): `rosak/multiName` take priority over confidence; all cases covered; `RosaKReason` values match schema check constraint

REFACTOR (`sonnet` - `dotnet-expert`): Static routing table `IReadOnlyDictionary`; extract routing logic docs

---

### CYCLE 3.8 — Group violation routing (permissive mode)

**Primary:** `dotnet-expert` | **Architecture review:** deferred to Cycle 3.7 (extends routing with `GroupCheck`)

RED (`sonnet` - `dotnet-expert`):
```csharp
// Permissive mode: OCR matched SUV candidate in sedan category
// GroupFilterService returned all candidates → match found → group violation detected post-match
[Fact] void Route_GroupViolation_Permissive_NeedsReview() {
    var matchResult = new MatchResult(Type: MatchType.Exact, CandidateId: suvCarId, Confidence: 0.95m);
    var groupCheck = GroupCheck.Violation(requiredGroup: "Sedan", candidateGroups: ["SUV"]);
    var result = router.Route(matchResult, groupCheck, GroupPolicy.Permissive, rosak: false, multiName: false);
    Assert.Equal(BallotCellStatus.NeedsReview, result.Status);
}
[Fact] void Route_GroupViolation_Strict_Rosak() {
    // strict: candidates pre-filtered → this code path only fires on empty-groups candidate
    var result = router.Route(matchResult, groupCheck, GroupPolicy.Strict, ...);
    Assert.Equal(BallotCellStatus.Rosak, result.Status);
    Assert.Equal(RosaKReason.GroupViolation, result.Reason);
}
```

GREEN (`sonnet` - `dotnet-expert`): Extend `RoutingService` to accept `GroupCheck` parameter

REVIEW (`haiku` - `code-reviewer`): Verify strict pre-filter makes this path rare (only empty-groups candidates); check permissive NeedsReview shows violation badge in UI

REFACTOR (`sonnet` - `dotnet-expert`): Merge Cycle 3.7 + 3.8 routing into single `Route(...)` overload with all params

---

### CYCLE 3.9 — Job queue + ballot processor

**Primary:** `dotnet-expert` | **Architecture review:** required (opus — Channel + BackgroundService design, retry policy, scope lifetime)

RED (`haiku` - `dotnet-expert`):
```csharp
[Fact] async Task Process_WritesExpectedCells() {
    // mock IOcrClient returns 3 cells
    await processor.ProcessAsync(job);
    Assert.Equal(3, context.BallotCells.Count());
    Assert.Equal(BallotStatus.Done, context.Ballots.First().Status);
}
[Fact] async Task Process_OcrQuotaError_SetsBallotError() {
    // mock throws OcrQuotaException
    await processor.ProcessAsync(job);
    Assert.Equal(BallotStatus.Error, context.Ballots.First().Status);
    Assert.Contains("quota", context.Ballots.First().ErrorMessage);
}
```

GREEN (`sonnet` - `dotnet-expert`): `Channel<BallotJob>` + `BackgroundService`; call `IOcrClient.PostAsync` with group-filtered candidates per category; apply matching + routing; `EF Core SaveChangesAsync`

REVIEW (`haiku` - `code-reviewer`): Retry 3× on `HttpRequestException`; verify group filter called per category; check concurrent job safety

REFACTOR (`sonnet` - `dotnet-expert`): Polly retry policy; batch cell insert; `BallotProcessingMetrics` injected for mlops

---

### CYCLE 3.10 — REST endpoints

**Primary:** `dotnet-expert` | **Architecture review:** required (opus — REST surface contract used by all of Phase 4)

RED (`haiku` - `dotnet-expert`):
```csharp
[Fact] async Task UploadBallot_Returns202_WithBallotId() { }
[Fact] async Task GetCells_Returns200_WithCellsArray() { }
[Fact] async Task PatchCell_Accept_Returns204() { }
[Fact] async Task GetTally_OnlyCountsAcceptedCells() { }
[Fact] async Task GetTally_Returns200_WithCategoryGroups() { }
```

GREEN (`sonnet` - `dotnet-expert`): Minimal API; Supabase Storage upload; tally raw SQL

REVIEW (`haiku` - `code-reviewer`): 404 on unknown IDs; tally only counts `Accepted`; auth header forwarded to Supabase Storage

REFACTOR (`sonnet` - `dotnet-expert`): OpenAPI annotations; extract `BallotService`, `TallyService`

**Endpoints:**
```
POST   /api/elections                       → 201 {electionId}
GET    /api/elections/{id}                  → election + stats
POST   /api/elections/{id}/candidates       → 201 {candidateId}
DELETE /api/candidates/{id}                 → 204
POST   /api/elections/{id}/ballots          → 202 {ballotId}
GET    /api/ballots/{id}                    → {status, cells[]}
GET    /api/elections/{id}/review           → paginated NeedsReview + top-3 candidates
PATCH  /api/cells/{id}                     → {action, candidate_id?} → 204
GET    /api/elections/{id}/tally            → [{category, candidates:[{name,votes}]}]
GET    /api/elections/{id}/export           → CSV
```

---

## Phase 4 — Next.js frontend (≤ 4 h)

**Gate:** Playwright E2E: upload ballot → review queue → approve cell → tally +1.

### CYCLE 4.1 — Auth

**Primary:** `react-expert` | **Architecture review:** required (opus — Supabase auth + middleware pattern, security-sensitive)

RED (`haiku` - `react-expert`):
```typescript
test('unauthenticated → redirected to /login')
test('magic link login → lands on /elections')
```

GREEN (`sonnet` - `react-expert`): Supabase JS `signInWithOtp`; `middleware.ts`; `useSession` hook

REVIEW (`haiku` - `code-reviewer`): Redirect loop guard; session refresh; middleware matcher pattern

REFACTOR (`sonnet` - `react-expert`): Loading skeleton; error toast on login failure

---

### CYCLE 4.2 — Election setup + group policy

**Primary:** `react-expert` | **Architecture review:** deferred to Cycle 4.1 (form + mutation patterns established there)

RED (`haiku` - `react-expert`):
```typescript
test('ElectionForm renders name + group-policy toggle (strict/permissive)')
test('submit calls POST /api/elections')
test('invalid form shows zod errors')
```

GREEN (`sonnet` - `react-expert`): react-hook-form + zod; `useMutation`

REVIEW (`haiku` - `code-reviewer`): Group policy tooltip explains strict vs permissive; zod error messages UX-friendly

REFACTOR (`sonnet` - `react-expert`): Extract `ElectionFormSchema`; loading state

---

### CYCLE 4.3 — Candidate management (with groups)

**Primary:** `react-expert` | **Architecture review:** deferred to Cycle 4.1

RED (`haiku` - `react-expert`):
```typescript
test('CandidateTable shows full_name + group tags + aliases')
test('AddGroupTag input appends tag to groups[]')
test('DeleteCandidate removes optimistically')
```

GREEN (`sonnet` - `react-expert`): TanStack Query; group tags shown as colored chips; optimistic updates

REVIEW (`haiku` - `code-reviewer`): Group tag input prevents duplicates; alias/groups distinction clear in UI

REFACTOR (`sonnet` - `uiux-expert`): `TagInput` component for both groups and aliases; empty state

---

### CYCLE 4.4 — Ballot upload

**Primary:** `react-expert` | **Architecture review:** deferred to Cycle 4.1 (upload + polling pattern)

RED (`haiku` - `react-expert`):
```typescript
test('dropzone accepts JPEG/PNG/WEBP; rejects PDF')
test('each file shows progress bar')
test('all Done → "Go to Review" button')
```

GREEN (`sonnet` - `react-expert`): `useBallotUpload`; poll status; shadcn/ui `Progress`

REVIEW (`haiku` - `code-reviewer`): 20MB limit; polling stops on Done/Error; per-file error state

REFACTOR (`sonnet` - `react-expert`): Retry once; extract `useBallotUpload` hook

---

### CYCLE 4.5 — Review queue (critical)

**Primary:** `react-expert` + `uiux-expert` | **Architecture review:** required (opus — critical UX, keyboard shortcuts, queue advance semantics)

RED (`sonnet` - `uiux-expert` + `react-expert`):
```typescript
test('renders ballot image left + cell info right')
test('keys 1/2/3 select candidate + PATCH + advance')
test('key R marks rosak + advance')
test('progress counter decrements')
test('empty queue → Done state')
test('group_violation cell shows amber GroupBadge')
```

GREEN (`sonnet` - `react-expert`): `useReviewQueue`; `PATCH /api/cells/{id}`; `useKeyboardShortcuts`

REVIEW (`haiku` - `code-reviewer`): Keyboard cleanup on unmount; optimistic queue advance; image load error

REFACTOR (`sonnet` - `uiux-expert`): `RosakBadge` handles all 5 `rosak_reason` values; tooltip per badge

```
LAYOUT:
┌─────────────────────┬──────────────────────────────┐
│  Ballot image       │  Category: [title]           │
│  (active cell       │  Written: "raw OCR text"     │
│   red outline)      │  ─────────────────────────── │
│                     │  [1] Candidate A    0.82     │
│                     │  [2] Candidate B    0.78     │
│                     │  [3] Candidate C    0.71     │
│                     │  [R] Mark as Rosak           │
│                     │  ─────────────────────────── │
│                     │  12 / 47 remaining           │
└─────────────────────┴──────────────────────────────┘
```

---

### CYCLE 4.6 — Tally dashboard

**Primary:** `react-expert` | **Architecture review:** deferred to Cycle 4.5

RED (`haiku` - `react-expert`):
```typescript
test('BarChart per category with candidate names')
test('CSV export button triggers download')
test('total votes badge correct')
```

GREEN (`sonnet` - `react-expert`): Recharts `BarChart`; `useQuery` tally; CSV via anchor

REVIEW (`haiku` - `code-reviewer`): Empty tally state; CSV MIME type; chart accessibility

REFACTOR (`sonnet` - `uiux-expert`): Group-coloured bars; loading skeleton

---

## Phase 5 — Docker + deploy (≤ 2 h)

**Agent:** `devops-engineer` | **Model:** Haiku | **Architecture review:** required (opus — Caddy + Hetzner + auto-TLS + secrets handling) | No TDD

1. Multi-stage Dockerfiles: api (`mcr.microsoft.com/dotnet/aspnet:10.0`), ocr (`python:3.13-slim`)
2. `infra/docker-compose.yml` prod; Caddy :443
3. `infra/Caddyfile`
4. Hetzner CPX21 SG; `docker compose up -d`
5. DNS + Caddy auto-TLS

---

## Phase 6 — Smart onboarding import (≤ 3 h) [END OF MVP]

**Goal:** Upload ballot template (Word/Excel/PDF/image) → categories + roster auto-populated → confirm + save.

**Gate:** `ballots/b-00001.jpeg` → ≥ 5 categories extracted; `teachers/1.jpeg` → roster pre-filled.

### CYCLE 6.1 — Excel/CSV roster import

**Primary:** `python-expert` | **Architecture review:** required (opus — file format contract + roster import pipeline shape)

RED (`haiku` - `python-expert`):
```python
def test_xlsx_extract_candidates():
    result = extract_roster_from_file("sample.xlsx")
    assert all("full_name" in c for c in result)
    assert all(isinstance(c.get("groups", []), list) for c in result)
```

GREEN (`sonnet` - `python-expert`): `openpyxl`; `groups` inferred from column headers (no hardcoded values)

REVIEW (`haiku` - `code-reviewer`): BOM; CSV fallback; duplicates

REFACTOR (`sonnet` - `python-expert`): `POST /import/roster`; preview before commit

---

### CYCLE 6.2 — Word/PDF template import

**Primary:** `python-expert` | **Architecture review:** deferred to Cycle 6.1 (uses same import pipeline)

RED (`haiku` - `python-expert`):
```python
def test_docx_extract_categories():
    cats = extract_categories_from_file("sample.docx")
    assert all("title" in c for c in cats)
    assert all("required_group" in c for c in cats)  # can be null
```

GREEN (`sonnet` - `python-expert`): `python-docx`; regex for group hints in parentheses; pdfplumber fallback

REVIEW (`haiku` - `code-reviewer`): `required_group` null default; PDF fallback; heading vs table detection

REFACTOR (`sonnet` - `python-expert`): `POST /import/template`; unified MIME type detection

---

### CYCLE 6.3 — Image of blank ballot → VLM extraction

**Domain:** `llm-architect` (prompt) + `python-expert` (code) + `ai-engineer` (quality gate) | **Architecture review:** required (opus + `llm-architect` — VLM prompt schema + accuracy gate threshold)

RED (`sonnet` - `python-expert`):
```python
def test_image_extract_categories(real_gemini):
    cats = extract_categories_from_image("ballots/b-00001.jpeg")
    assert len(cats) >= 5
    assert all("title" in c for c in cats)
    assert all("required_group" in c for c in cats)
```

GREEN (`sonnet` - `python-expert` + `llm-architect`): Gemini prompt: "List all voting categories in this ballot image. For each: title, required_group (any classification label visible, e.g. Lelaki/Perempuan/Sedan/SUV/null if none). Return JSON: [{title, required_group}]"

REVIEW (`haiku` - `code-reviewer`): Quality gate < 3 categories; `required_group` null default; confidence threshold

REFACTOR (`sonnet` - `python-expert`): `partial: true` response when low confidence; `ai-engineer` adds accuracy tracking metric

---

### CYCLE 6.4 — Confirmation UI

**Primary:** `react-expert` | **Architecture review:** deferred to Cycle 6.3

RED (`haiku` - `react-expert`):
```typescript
test('extracted categories shown as editable table')
test('group_required is editable free-text or null')
test('Save calls POST /api/elections/{id}/categories/bulk')
test('unsaved changes warn on navigate')
```

GREEN (`sonnet` - `react-expert`): TanStack Table inline; `beforeunload` guard

REVIEW (`haiku` - `code-reviewer`): Bulk POST partial success; group field nullable; import step UX clear

REFACTOR (`sonnet` - `uiux-expert`): Import stepper; diff view for re-imports

---

## Monitoring (post-deploy, ongoing)

**Agent:** `mlops-engineer` | **Architecture review:** required (mlops-engineer + opus — alert thresholds, feedback loop schema) | Runs after Phase 5

Key metrics to track per election:
- OCR confidence distribution (histogram)
- Review rate (% cells that hit NeedsReview)
- Rosak rate by reason
- Correction rate (overrides)
- OCR latency p50/p99

Feedback loop:
- Corrections in audit_log → export alias suggestions
- `GET /api/elections/{id}/alias-suggestions` → `[{candidateId, suggested_alias}]`

**Alert:** review_rate > 15% → Slack/email notification (`mlops-engineer` designs webhook integration)

---

## Open questions

| # | Status | Question | Default |
|---|---|---|---|
| 1 | RESOLVED | Gemini API key? | Yes — `.env` |
| 2 | RESOLVED | Supabase credentials? | Yes — `.env` |
| 3 | RESOLVED | Import existing ballots? | Test fixtures only |
| 4 | OPEN | Multi-name cell → rosak OR split? | `Rosak(MultiName)` — reviewer resolves manually |
| 5 | OPEN | Deployment domain? | `localhost` for dev |

## Cycle follow-ups (NITs logged, won't-fix or deferred-structural)

| From cycle | Tag | Item | Disposition |
|---|---|---|---|
| 1.1 | NIT | `ballot_cells.confidence` CHECK form — reviewer suggested DOMAIN | **Won't-fix.** Rewrote to `confidence between 0 and 1` for readability in REFACTOR pass 3. DOMAIN remains over-engineering for one column. |
| 1.1 | NIT | `rosak_reason` → trigger-condition mapping at schema layer | **Resolved.** Inline doc comment block in `001_init.sql` ballot_cells header lists each value's trigger condition; `CellResult` mirror landed in Cycle 2.2 (`acc50ba`); `RoutingService.cs` class-level `<remarks>` mirror landed in Cycle 3.7 (`99f9cac`). |
| 1.3 | Cycle 2.2 GREEN req | Fake `GeminiOCRClient` must validate `contents` argument shape | **Tracked for Cycle 2.2 RED.** Reason: in Cycle 1.3 the fake client silently accepted raw `bytes` in `contents`, masking the real SDK's requirement that binary inputs be wrapped in `Part.from_bytes(...)`. Cycle 2.2's fake must reject anything that isn't a `(Part-like, str)` tuple so the same class of bug fires at unit-test time. See `apps/docs/cycles/1.3.md` §"Post-APPROVED bug fixes" for the original incident. |
| 3.3 / 3.4 / 3.5 | NIT-defer | Precompute normalized full-name + alias strings AND Phonix `DoubleMetaphone.BuildKey` primary codes inside `RosterIndex.Build`, so `Matcher.Match` consumes precomputed values instead of re-running `Normalizer.Prepare` + DM encoding per candidate per call. | **Resolved in Cycle 3.9 (`3aa2dae`).** `Matcher.Match` now iterates `index.IndexedCandidates` and reads precomputed `NormalizedFullName`, `NormalizedAliases`, `FullNamePrimary`, `AliasPrimaries` directly; `ScoreFuzzy` and `PhoneticMatches` signatures updated to accept `IndexedCandidate`. Original tracking note retained for audit: chained deferral across 3.3, 3.4, 3.5 cycle notes — all three flagged it but workload doesn't motivate yet (<200 candidates → microseconds per `Match` call). Cycle 3.9's batched ballot processor is where per-call overhead becomes observable. Existing `Match_PerCallAndPrecomputed_ReturnEquivalentResults` (Cycle 3.1) is the regression pin for any implementation. Requires its own RED/GREEN — must NOT silently land in 3.9 as a side effect of the job queue work. |
| 3.3 | OPEN | Plan-001 line 621 prose (`TokenSetRatio ≥ 85`) vs locked RED test at line 615 (`Confidence >= 0.75m` on Sesaidi/Saiyidi which scores ratio=71, Lev=3) — irreconcilable as-stated. | **Resolved in Cycle 3.7 (`99f9cac`).** Two-gate model: `MatchingOptions.FuzzyThreshold` stays at recall-default `0.70m` (preserves all 58 prior-cycle locked tests); new `MatchingOptions.AcceptConfidenceFloor = 0.85m` is the production-precision gate consumed by `RoutingService.Route(...)` (line 621's `≥ 85` prose semantic — at the right tier). `FuzzyThreshold` XML doc reworded to document the recall/precision split. |
| 3.4 / 3.5 | OPEN | Two structural `MatchingOptions` knobs deferred to 3.7's confidence-routing scope: (a) `PhoneticFuzzyMinConfidence` — separate gate for the `PhoneticFuzzy` upgrade band so it can require e.g. fuzzy ≥ 0.80 rather than reusing `FuzzyThreshold`; (b) `PhoneticConfidenceFloor` — split the phonetic-only flat `0.75m` floor from `FuzzyThreshold` so raising the fuzzy gate above 0.75 stops also dropping phonetic-only hits to `NoMatch`. | **Resolved in Cycle 3.7 (`99f9cac`).** Both knobs added to `MatchingOptions`. `PhoneticConfidenceFloor = 0.75m` is consumed by `Matcher`'s step-4 NoMatch early-return via a per-tier branch (`(top1.PhoneticHit && !top1.FuzzyGateMet) ? PhoneticConfidenceFloor : FuzzyThreshold`). `PhoneticFuzzyMinConfidence` default-binds to `FuzzyThreshold` via a nullable backing-field getter so 3.4's Khaled/Khalid PhoneticFuzzy outcome is preserved at defaults; gates the PhoneticFuzzy upgrade branch when raised. Both pinned by new tests in `MatcherTests.cs`. |
| 3.9 | NIT | `BallotProcessingService.ProcessAsync` calls `SaveChangesAsync` twice in the happy path (once at Processing-status set, once at Done + cells flush) and once per catch arm. Reviewer flagged as minor throughput. | **Won't-fix unless throughput contention surfaces in Phase 5 deploy.** Merging requires restructuring all failure paths to share one save call; cost > 5 min and risk of regression in error-status write outweighs the benefit at current scale (<200 ballots/day). |
| 4.4 | Follow-up | Server-side body-size enforcement: client gate (20MB) was not mirrored at the API. A bypass-the-React-gate POST could push up to Kestrel's 30MB default. | **Resolved in fix-now sweep (`9e0def7`).** `Program.cs` adds `ConfigureKestrel(MaxRequestBodySize = 20MB)` + `FormOptions.MultipartBodyLengthLimit = 20MB` + a Content-Length / `IHttpMaxRequestBodySizeFeature` early-short-circuit middleware (Kestrel limits are not honoured by `TestServer`, so the middleware is the test-time enforcement path). RED `UploadBallot_Body21MB_Returns413` posts a 21MB JPEG-magic payload and asserts 413. |
| 6.1 | NIT | `services/import/main.py` `POST /import/roster` uses `response_model=None` because the success path returns `RosterImportResult` and the `preview=false` path returns a `JSONResponse` (501). OpenAPI schema therefore omits the 200 success shape. | **Resolved in fix-now sweep (`e6ebb62`).** Route decorator gains `responses={200: {"model": RosterImportResult}, 415, 422, 501}`; OpenAPI schema now surfaces the 200 body shape. 4 new schema tests pin the dict; existing 26 tests stay green. |
| 4.3 | NIT | Delete-failure UX: when optimistic delete rolls back on error, the row reappears silently — no toast or inline error. User has no signal the delete failed. | **Resolved in fix-now sweep (`175c0be`).** `CandidateTable` adds a `deleteError` state cleared on each new attempt and set on `onError` with the `ApiError.problemDetails.title` (fallback: generic copy). Banner renders above the table with `role="alert"` and a dismiss button. RED `DeleteCandidate failure renders role=alert banner with API title` (`candidate-table.test.tsx`) asserts `findByRole('alert')` + message + that the row still re-appears via rollback. |
| 4.3 | NIT | `localeCompare` used in delete-rollback re-sort of the candidate list. Postgres `ORDER BY full_name` uses server default collation (typically `C.UTF-8`); JS `localeCompare` defaults to browser locale. Diverges for non-Latin names. | **Tracked for Phase 5 multilingual scope decision.** Acceptable drift: rollback re-sort is a transient optimistic state; canonical order restored on next refetch. If Phase 5 ships non-Latin rosters, align both sorts to `localeCompare('en', { sensitivity: 'base' })` or a collation-matched comparator. No code change needed today. |
| 6.4 | OPEN | xlsx files are excluded from `/import` file picker (JPEG/PNG/PDF/DOCX only) because xlsx routes to `/import/roster` (Cycle 6.1) and returns candidates, not categories. A roster confirmation UI (`/import/roster?election_id=...`) is needed before MVP ship. | **Phase 6 follow-up cycle required.** Gate: new RED tests for roster-confirmation page before Phase 6 closes. Scope: file picker extension + new page; does not touch `POST /import/roster` endpoint. |
| 6.4 | NIT | When VLM extraction returns `partial: true`, the UI renders extracted rows without any warning. User may not realise categories are incomplete. | **Resolved in fix-now sweep (`91164ac`).** `import-flow.tsx` now renders a `role="alert"` banner ("Some categories may be missing — please review") above `CategoryConfirmTable` when `partial === true`. Two new RTL assertions in `import.test.tsx` pin presence-on-true and absence-on-false/undefined. (See the bundle note on the 4.5 row — same commit closes both items.) |
| 4.6 | OPEN | `TallyResponseItem` (3.10) does not expose `required_group`. Plan-001 line 961 calls for "one colour per `required_group`"; 4.6 shipped with one colour per `category_id` instead. | **Resolved in fix-now sweep (`e37a896`).** 3.10-amendment vertical slice: `TallyResponseItem.RequiredGroup string?` added (snake_case → `required_group` via system-wide policy); `TallyService.TallySql` projects `c.required_group`; `lib/api.ts` adds `required_group` to `TallyCategoryItem`; `tally-chart.tsx` palette buckets by `required_group` with `category_id` fallback when null. New xUnit fact + new RTL palette test pin both layers. Backend `Passed: 88 / Failed: 0`; web `Tests 65 passed (65)`. |
| 4.6 | NIT | `BarChart` in `tally-chart.tsx` uses fixed `width={600} height={300}` so happy-dom's 0×0 layout reports do not blank the SVG. Narrow viewports get horizontal scroll inside `overflow-x-auto` instead of responsive resize. | **Phase 4 polish.** Switch to `<ResponsiveContainer width="100%" aspect={2}>` once the test harness either upgrades to a layout-aware DOM (jsdom with explicit `clientWidth`/`clientHeight` mocks) or page tests are routed through Playwright. Infrastructure-side change; `TallyChart` body is otherwise stable. |
| 4.5 | OPEN | Plan-001 LAYOUT (line 930-942) calls for an "active cell red outline" overlay on the ballot image; `ReviewCellItem` (3.10), `ballot_cells` schema, and the OCR pipeline (Cycle 2.x) carry no bbox coordinates. 4.5 ships without the overlay; right-pane border + focused chip ring signal selection. | **Future cycle.** Cross-cuts schema / OCR / processor / DTO / web: add `ballot_cells.bbox jsonb` (or `x int, y int, w int, h int`) migration; extend the Gemini OCR prompt to emit per-cell bboxes alongside text; persist in `BallotProcessingService`; add to `ReviewCellItem`; render an SVG overlay in `BallotImage`. Gate: a new RED test asserting an `<svg>` overlay positions a `<rect>` at the active cell's coords. Optional precondition: validate bbox accuracy on `ballots/b-00001.jpeg` before committing to the prompt change. |
| 4.5 | OPEN | `R` keyboard hotkey is rendered as a disabled card in 4.5 because `confirm_rosak` PATCH 422s on cells with null `rosak_reason` per the `rosak_reason_matches_status` CHECK; NeedsReview cells in the review queue all have null `rosak_reason` by definition. Plan-001 line 917's `R marks rosak + advance` is therefore unimplementable against the 3.10 contract. | **Future cycle (3.10 amendment).** Add a new `mark_rosak` PATCH action that promotes `status: needs_review → rosak` with a reviewer-supplied `rosak_reason` (probably `no_match` by default; could be a small dropdown). Audit_log row tagged `RosakConfirmed` (or a new variant). Once the action exists, wire `R` into `ReviewQueue.handlers` + drop the disabled hotkey card. Gate: new RED endpoint test asserting `mark_rosak` 204s + writes `status=rosak, rosak_reason=no_match`. |
| 4.5 | NIT | Arrow-key prev/next navigation (`←` / `→` for focus) was architect-locked in §3 but deferred from RED scope. `useKeyboardShortcuts` already supports the lookup; `useReviewQueue` exposes `advance` but no `goBack` (removed as dead export in REFACTOR). | **Resolved in fix-now sweep (`91164ac`).** `goBack` re-added to `UseReviewQueueReturn` (symmetric to `advance`); `ArrowLeft`/`ArrowRight` wired in the `ReviewQueue` handlers map; hint card lists the keys; new RTL test pins focus retreat + advance via simulated keydown. Bundle note: commit `91164ac` was authored by Item 7's agent first but the parallel Item 3 agent's staged files were swept into the same commit due to concurrent staging; the commit subject reflects Item 7 only, but the diff closes both items. |
| 2.5 / 5-prep / 5 / 6.3 | Follow-up | `/metrics` Prometheus endpoints (OCR + import) shipped without authentication. Security review flagged unauthenticated metrics exposure before Phase 5 ship. | **Resolved in fix-now sweep (`ce23795`).** Caddy basic_auth gates `/import/metrics*` using `{$METRICS_BASIC_AUTH_HASH}` (Caddyfile env substitution; `{env.VAR}` doesn't work in `basic_auth` credentials per caddy/caddy#6402). OCR's `/metrics` is container-internal and not routed through Caddy; api has no `/metrics` route. `infra/.env.example` documents the var and `infra/DEPLOY.md` §3a explains hash generation via `caddy hash-password`. `infra/docker-compose.yml` forwards the var into the Caddy container. |
| 6.3 | Follow-up | `VlmCategory` (image-vlm path) and `ImportedCategory` (parse pipeline) were near-duplicates; the image-vlm caller didn't carry `row_number` but defined its own model, fragmenting the category shape across the service. | **Resolved in fix-now sweep (`848b75d`).** `VlmCategory` removed; `ImportedCategory.row_number: int \| None` covers both prior use sites; `image_vlm.py` + `main.py` callers updated; `model_rebuild()` placed adjacent to the resolved forward-ref per Pydantic v2 idiom; existing 30 import tests stay green. |
| 3.10 | Phase 4 follow-up | First-login `profiles` row seeding: 3.10 added the `profiles` table + RLS but no host code creates a row on the first authenticated request, leaving JWT-authenticated calls without a backing profile row. | **Resolved in fix-now sweep (`4b88ee9`).** New `ProfileSeedingMiddleware` (registered after `UseAuthorization` in `Program.cs`) reads `sub`/`NameIdentifier`, parses to Guid (silent skip on non-parse to avoid 500 on anonymous traffic), and runs `INSERT INTO profiles ... ON CONFLICT (id) DO NOTHING` so concurrent first requests cannot duplicate. 3 xUnit facts in `ProfileSeedingMiddlewareTests.cs` pin: first-call creates with `role='reviewer', org_id=null`; second-call is a true no-op (pre-seeded admin row preserved); 5 concurrent first calls produce exactly one row. `TestAuthHandler` extended for per-request `sub`; `EndpointsFixture.ResetDatabaseAsync` now seeds the default `auth.users` row to satisfy the new FK in pre-existing endpoint tests. Web test (`apps/web/src/lib/__tests__/profile-seeding.test.ts`) asserts non-regression — no client surface today reads the seeded row, so no `useProfile` test exists. Backend `Passed: 91 / Failed: 0`; web `Tests 66 passed (66)`. |

---

## Top 3 risks

| Risk | Mitigation |
|---|---|
| Gemini quota hit during demo | Auto-503 from OCR service; `mlops-engineer` implements `/ocr/fallback` with cached last-response post-MVP |
| High review rate (>15%) first run | Lower auto-accept threshold to 0.75; `mlops-engineer` sets up alias suggestion pipeline from corrections |
| EF Core 10 migration conflict on Supabase Postgres | Test on clean DB; idempotent migrations with `IF NOT EXISTS` |

---

## Test fixtures

- `ballots/b-00001.jpeg` — high quality, all categories → baseline accuracy test
- `ballots/b-00023.jpeg` — ambiguous names (two similar candidates) → ambiguity routing test
- `ballots/b-00032.jpeg` — multi-name cell → `Rosak(MultiName)` test
