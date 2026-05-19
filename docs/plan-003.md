# UNDI — Build Plan (plan-003)

> Caveman mode active. `/tdd` skill for every RED→GREEN→REFACTOR cycle.

## Context

Plan-003 is a product rewrite of the UX layer. plan-001 shipped a working election-management app (dashboard-style: registered users create elections, manage candidates, upload ballots, run OCR, review, tally). plan-002 is post-MVP polish on that same shape. plan-003 reshapes the front door into an onboarding-driven wizard so first-time users can start counting ballots in ~60 seconds without reading a manual.

**Top-level flow:**

- **Unregistered (front door):** landing → "Start Counting" CTA → setup wizard (mode → candidates → grouping → categories) → register/login (gated on doc-upload OR at counting start) → counting (bulk upload **or** 1-by-1 camera capture) → progress → review (side-by-side, colour-coded confidences, click-to-reassign) → confirm → result dashboard.
- **Registered (shortcut):** landing → "Log in" → jobs dashboard → "New Count" → enters wizard at the mode step (register modal auto-skipped because already authed).

**Existing URL strategy:** `/elections` list (plan-001) becomes the registered-user jobs dashboard (cycle 003.20). `/elections/[id]/{candidates,upload,review,tally}` get reskinned and reused inside the wizard / counting flow where overlap exists. The wizard itself lives at `/setup/{mode,candidates,grouping,categories,count}` (anon-friendly). One canonical URL per concept.

**Cross-plan dependencies (plan-002 → plan-003):**

| plan-002 cycle | Used by plan-003 | What |
|---|---|---|
| 002.2 (bbox overlay) | 003.15 | side-by-side review needs bbox JSON shape |
| 002.3 (`mark_rosak`) | 003.15 | review screen "mark as spoiled" action |
| 002.4 (xlsx → roster confirmation) | 003.5 | reused / generalised — wizard's doc-upload step extends `/import/roster` to handle more formats |
| 002.5 (Supabase Storage bucket policy) | 003.12, 003.18 | bulk-upload + capture upload both write to the bucket |

Plan-002 must complete before any plan-003 cycle starts.

**Auth model — hybrid:** steps 003.3–003.7 (mode → candidates → grouping → categories) are anonymous; document upload (the only LLM-cost operation) triggers a register/login modal first. State preserved via `sessionStorage` across the anon-to-authed transition. Cycle 003.9 hardens the LLM-extract endpoint with IP rate-limit + Cloudflare Turnstile + file-size cap (security tier — second-pass `security-reviewer` mandatory).

**New runtime dependencies (declared per cycle):**

- `jscanify` (MIT, ~300KB, OpenCV.js wrapper) — camera auto-edge detection (003.17).
- `@marsidev/react-turnstile` (or equivalent) — Cloudflare Turnstile widget (003.9).
- pdf / doc / ppt extraction library (architect locks per cycle 003.5 — candidates: `unstructured` Python all-in-one, OR per-format libs `pdf-parse` + `mammoth` + `node-pptx`).

---

## Stack

Unchanged from `docs/archive/plan-001/plan-001.md` §"Stack" (May 2026 LTS/latest stable table) plus the per-cycle dep additions listed above. No new layers introduced.

---

## TDD cycle format

See `.claude/rules/cycle-orchestration.md` (paired with `.claude/rules/tdd.md` + `.claude/rules/commit.md`). Reviewer separation, architect gate, NO-DEFER, subagent prompt skeleton, reviewer hallucination guard — all unchanged. Architect-review value on every cycle is mandatory (missing field → STOP per the cycle-orchestration rule).

Per-cycle model + agent rows below follow the `docs/archive/plan-001/plan-001.md` §"Model rules" + §"Agent roles" tables.

---

### CYCLE 003.1 — Landing page + CTA routing

**Primary:** `react-expert` | **Architecture review:** required (opus, copy + visual hierarchy + nav-from-landing routing — front door for the rewrite) | **Closes:** new — front-door entry for plan-003 wizard.

Scope: new `/` page (replaces the 002.1 root-redirect). Hero with product summary, primary CTA "Start Counting" (→ `/setup/mode`), secondary CTA "Log in" (→ `/login`). Responsive (mobile-first). Existing auth-bounce moves to a middleware-level redirect for routes under `/elections/*` (unchanged behaviour for registered-user paths).

RED (`sonnet` - `react-expert`):
```tsx
test('landing page renders both CTAs with correct hrefs', () => {
  render(<LandingPage />);
  expect(screen.getByRole('link', { name: /start counting/i }))
    .toHaveAttribute('href', '/setup/mode');
  expect(screen.getByRole('link', { name: /log in/i }))
    .toHaveAttribute('href', '/login');
});
```

GREEN (`sonnet` - `react-expert`): `app/page.tsx` server-component landing; `LandingHero` component; tailwind + shadcn primitives only (no new deps).

REVIEW (`sonnet` - `code-reviewer`): semantic HTML (`<main>`, `<section>`), aria, contrast ratios, mobile breakpoint render, no broken images, copy reviewed against brand voice.

REFACTOR (`sonnet` - `react-expert`): apply review; extract `LandingHero` if reused later (e.g. marketing variants).

---

### CYCLE 003.2 — Setup wizard shell + URL-driven state machine

**Primary:** `react-expert` | **Architecture review:** required (opus, state-machine shape + persistence layer choice: `sessionStorage` vs server-side draft vs URL-encoded; step-guard semantics; back/forward browser nav contract) | **Closes:** new — scaffolding for steps 003.3–003.10.

Scope: route group `/setup/{mode,candidates,grouping,categories,count}/page.tsx` (or `/setup/[step]/page.tsx` with internal switch — architect locks). Wizard state held in a typed schema (`mode: 'single' | 'multi'`, `candidates: Candidate[]`, `categories: Category[]`, `groups: GroupTag[]`) persisted to `sessionStorage` with versioned key. URL drives current step; out-of-order navigation auto-redirects to the earliest unfilled step. State serialises to a draft `Setup` payload that the register step (003.8) POSTs to materialise the election server-side.

RED (`sonnet` - `react-expert`):
```tsx
test('wizard redirects out-of-order navigation to earliest unfilled step', async () => {
  // visit /setup/categories with empty candidates state
  // → 307 to /setup/candidates
});

test('wizard state survives page refresh via sessionStorage', () => {
  setWizardState({ mode: 'multi', candidates: [{ name: 'Alice' }] });
  window.location.reload();
  expect(getWizardState().mode).toBe('multi');
});
```

GREEN (`sonnet` - `react-expert`): wizard routes; `useWizardState` hook; `wizard-state.schema.ts` (zod); step guard in shared `setup/layout.tsx`.

REVIEW (`sonnet` - `code-reviewer`): state schema versioning (migration on shape change); XSS sanitisation on stored strings; sessionStorage SSR-safety (only read in client component); empty-state handling.

REFACTOR (`sonnet` - `react-expert`): apply review; extract `WizardStateProvider` context if used by ≥ 3 step components.

---

### CYCLE 003.3 — Step: single vs multi mode picker (visual tiles)

**Primary:** `react-expert` | **Architecture review:** none — trivial UI step with locked schema (`mode: 'single' | 'multi'`); no architecturally-load-bearing decisions surface.

Scope: `/setup/mode/page.tsx`. Two clickable tiles side-by-side with ballot-paper thumbnail illustrations (SVG inline) and friendly copy ("One choice per ballot" / "Multiple choices per ballot"). Click writes `mode` to wizard state → routes to `/setup/candidates`. Tooltip on each tile with an example ("e.g. President + VP + Secretary all on the same paper").

RED (`sonnet` - `react-expert`):
```tsx
test('selecting "Multiple choices" tile writes mode=multi and routes', async () => {
  render(<ModePicker />);
  await userEvent.click(screen.getByRole('radio', { name: /multiple choices/i }));
  expect(getWizardState().mode).toBe('multi');
  expect(mockRouter.push).toHaveBeenCalledWith('/setup/candidates');
});
```

GREEN (`sonnet` - `react-expert`): `ModePicker` component; `BallotThumbnailSingle` + `BallotThumbnailMulti` inline SVG; copy in `messages.ts`.

REVIEW (`sonnet` - `code-reviewer`): radio-group semantics on tiles; aria-label per tile; keyboard nav (arrow keys + enter); focus ring visible.

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.4 — Step: candidates manual entry

**Primary:** `react-expert` | **Architecture review:** required (opus, candidate-row shape + edit/delete pattern + free-text `groups` field — small surface but locked into plan-001 `groups text[]` schema) | **Closes:** new wizard step.

Scope: `/setup/candidates/page.tsx`. Free-form add-candidate input ("Type a candidate name…") with `+ Add` button. List below with inline edit + row-icon delete. Each row also exposes optional free-text `groups` chip-input (used in 003.6 for `required_group` mapping). Stays anonymous. "Upload document instead" entry-point routes to 003.5 (which triggers auth modal).

RED (`sonnet` - `react-expert`):
```tsx
test('add candidate appends to wizard state list', async () => {
  render(<CandidatesStep />);
  await userEvent.type(screen.getByLabelText(/candidate name/i), 'Ahmad bin Ali');
  await userEvent.click(screen.getByRole('button', { name: /add/i }));
  expect(getWizardState().candidates).toContainEqual(
    expect.objectContaining({ name: 'Ahmad bin Ali' }),
  );
});

test('Next button disabled when candidate list empty', () => {
  render(<CandidatesStep />);
  expect(screen.getByRole('button', { name: /next/i })).toBeDisabled();
});

test('duplicate candidate name shows inline validation error', async () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): `CandidatesStep` component; reuse existing `/elections/[id]/candidates` table primitives where possible (`CandidateRow`, `CandidatesTable`).

REVIEW (`sonnet` - `code-reviewer`): inline-edit accessibility; max-length per name; duplicate detection; empty-list state.

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.5 — Step: candidates doc-upload + LLM extract

**Primary:** `python-expert` (cross-cuts react for the upload modal + auth-gate transition) | **Architecture review:** required (opus, file-format extraction library choice + LLM prompt v2 + new endpoint shape + auth gate transition) | **Closes:** new — supersedes plan-002 002.4 once 002.4 ships as standalone.

Scope: extend Python `/import/roster` (from plan-001 cycle 6.1 + plan-002 002.4) to accept additional file formats: txt, doc, docx, xls, xlsx, pdf, ppt, pptx, jpg, png, webp, heic, heif. Returns a structured `RosterImportResult` (candidate list + optional auto-grouping). Wizard `/setup/candidates` exposes "Upload document" button → if anonymous, register/login modal pops first (003.8 wired) → after auth, file picker → POST to `/import/roster` → result preview table → "Confirm + add to wizard state".

**Auth gate triggers HERE** — the LLM call requires an authenticated session.

RED (`sonnet` - `python-expert`):
```python
# services/ocr/__tests__/test_import_roster_pdf.py
@pytest.mark.integration
def test_pdf_roster_returns_candidate_list(authed_client, sample_pdf):
    resp = authed_client.post("/import/roster", files={"file": sample_pdf})
    assert resp.status_code == 200
    body = resp.json()
    assert "candidates" in body
    assert len(body["candidates"]) > 0
```
```tsx
test('upload-document button shows auth modal when anonymous', async () => { /* ... */ });
test('after auth, file upload posts to /import/roster and prefills wizard state', async () => { /* ... */ });
```

GREEN (`sonnet` - `python-expert`): extract-library wiring (architect's pick); Gemini prompt v2 for multi-format structured output; web upload modal + auth-gate transition (depends on 003.8 modal primitives); result preview table.

REVIEW (`sonnet` - `code-reviewer`): prompt versioned + pinned by integration tests per format; result shape stable; auth gate not bypassable via direct API call; file-size enforced server-side; format detection by content-sniff, not just MIME header.

REFACTOR (`sonnet` - `python-expert`): apply review; collapse duplicated upload-flow logic with the standalone /import/roster page from 002.4.

---

### CYCLE 003.6 — Step: grouping UI + auto-grouping LLM call

**Primary:** `react-expert` (cross-cuts python) | **Architecture review:** required (opus, group-tag shape + auto-suggest LLM API design + skip path for "no grouping needed") | **Closes:** new wizard step.

Scope: `/setup/grouping/page.tsx`. Per-candidate group-tag editor (each candidate row + chip-style tags input). "Auto-group" button (auth-gated; reuses 003.5 modal flow) → POSTs candidates to a new `/import/group-suggest` Python endpoint → returns suggested tags per candidate → user reviews + confirms. "Skip grouping" routes onward with all groups set to `{}` (unrestricted). Mode-aware: optional regardless of `state.mode`.

RED (`sonnet` - `react-expert`):
```tsx
test('add tag chip to candidate persists to wizard state', async () => { /* ... */ });
test('auto-group button shows auth modal when anonymous', async () => { /* ... */ });
test('skip grouping routes to next step with empty groups[]', async () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): `GroupingStep` component; new Python `/import/group-suggest` endpoint w/ Gemini prompt.

REVIEW (`sonnet` - `code-reviewer`): UX (tag colour-coding; max group count per candidate); LLM prompt pinned by fixture test; tag-name validation (no special chars that break `required_group` matching in plan-001 schema).

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.7 — Step: categories entry (manual + doc-upload)

**Primary:** `react-expert` (cross-cuts python) | **Architecture review:** required (sonnet, category shape + `required_group` UI + reuse vs new extract endpoint) | **Closes:** new wizard step.

Scope: `/setup/categories/page.tsx`. Mirrors 003.4 + 003.5 but for categories. Each row: category name + optional `required_group` (dropdown populated from groups defined in 003.6). Doc-upload reuses 003.5 infrastructure with a different prompt variant (`/import/categories`). **Skip step entirely if `state.mode === 'single'`** — auto-creates a single default category named "Vote" with `required_group = null`.

RED (`sonnet` - `react-expert`):
```tsx
test('mode=single auto-skips categories step and creates default "Vote" category', async () => { /* ... */ });
test('required_group dropdown lists exactly the groups defined in 003.6 step', () => { /* ... */ });
test('upload-document button reuses 003.5 modal infrastructure', async () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): `CategoriesStep`; new `/import/categories` Python endpoint variant; auto-skip logic in `setup/layout.tsx` step guard.

REVIEW (`sonnet` - `code-reviewer`): validation (required_group must exist in `state.groups`); doc-upload reuse hygiene (no parallel implementation of upload modal); auto-skip never re-creates duplicate default category.

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.8 — Register/login modal + anon→authed state transition

**Primary:** `supabase-expert` | **Architecture review:** required (opus, anon-to-authed state transfer mechanism + draft-Setup payload schema + idempotency on re-auth + Supabase social provider config) | **Closes:** new — auth gate for the wizard.

**Security tier.** Second-pass `security-reviewer` mandatory. Threat model required in cycle notes §"Threat model".

Scope: modal-driven register/login UI (overlay over wizard step; doesn't navigate away). On successful auth, the wizard's `sessionStorage` state is preserved AND a draft `Setup` payload is POSTed to a new `/api/setups` endpoint that materialises the election server-side in one transaction (template + candidates + categories + groups + memberships). Modal supports email/password + Google OAuth (Supabase social provider). Re-auth in the same session (after token expiry) is idempotent — no duplicate elections.

RED (`sonnet` - `dotnet-expert` for backend + `react-expert` for modal):
```csharp
[Fact]
public async Task PostSetup_CreatesElectionWithAllAssociations()
{
    var payload = new SetupRequest {
        Mode = "multi",
        Candidates = new[] { new CandidateInput("Alice", new[] {"F"}) },
        Categories = new[] { new CategoryInput("President", "F") },
    };
    var resp = await AuthedClient.PostAsJsonAsync("/api/setups", payload);
    resp.StatusCode.Should().Be(HttpStatusCode.Created);
    var id = (await resp.Content.ReadFromJsonAsync<SetupResponse>())!.ElectionId;
    var election = await Db.Elections.Include(e => e.Categories).FirstAsync(e => e.Id == id);
    election.Categories.Should().HaveCount(1);
}

[Fact]
public async Task PostSetup_IsIdempotentByClientToken()
{
    var token = Guid.NewGuid().ToString();
    var resp1 = await AuthedClient.PostAsJsonAsync("/api/setups",
        new SetupRequest { /* ... */, ClientToken = token });
    var resp2 = await AuthedClient.PostAsJsonAsync("/api/setups",
        new SetupRequest { /* ... */, ClientToken = token });
    var id1 = (await resp1.Content.ReadFromJsonAsync<SetupResponse>())!.ElectionId;
    var id2 = (await resp2.Content.ReadFromJsonAsync<SetupResponse>())!.ElectionId;
    id1.Should().Be(id2);
}
```

GREEN: `RegisterModal`, `LoginModal`; `/api/setups` POST endpoint w/ transactional insert + idempotency key; Supabase social provider config.

REVIEW + SECURITY-REVIEW (`sonnet` - `code-reviewer`, `opus` - `security-reviewer`): auth gate enforced server-side; CSRF on /api/setups; token storage (httpOnly cookie); OAuth callback URL validated; idempotency key not spoofable.

REFACTOR (`sonnet` - `supabase-expert`): apply review.

---

### CYCLE 003.9 — LLM-extract abuse mitigation (rate-limit, size cap, Turnstile)

**Primary:** `dotnet-expert` (cross-cuts python extract service + react Turnstile widget) | **Architecture review:** required (opus, rate-limit storage choice + key derivation + Turnstile placement + auth-tier rate-limit cliff) | **Closes:** post-MVP security follow-up for 003.5 + 003.6 + 003.7.

**Security tier.** Threat model required.

Scope: defense-in-depth on the LLM-extract endpoints (`/import/roster`, `/import/group-suggest`, `/import/categories`). IP-based rate-limit: 5 extracts/IP/hour for authed users (sliding window — architect picks Redis vs in-process LRU); file-size cap server-enforced at 5MB (post the 20MB body limit from plan-001 cycle 2.4); Cloudflare Turnstile widget on the upload form, validated server-side before forwarding to Gemini. Authed users get a higher rate-limit tier (e.g. 50/hour) but still capped.

Threat model: bot abuse via valid auth tokens, mass-extract for $$ DOS, file-bomb (decompression attack), Turnstile bypass via headless browser. Mitigations: rate-limit, size cap pre-decompression, Turnstile, audit-log every extract.

RED (`sonnet` - `dotnet-expert`):
```csharp
[Fact]
public async Task ImportRoster_RateLimitExceeded_Returns429()
{
    for (int i = 0; i < 5; i++)
        await AuthedClient.PostAsync("/import/roster", SmallPdfContent());
    var resp = await AuthedClient.PostAsync("/import/roster", SmallPdfContent());
    resp.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    resp.Headers.Should().ContainKey("Retry-After");
}

[Fact]
public async Task ImportRoster_FileOver5MB_Returns413()
{
    var resp = await AuthedClient.PostAsync("/import/roster", SixMbPdfContent());
    resp.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
}

[Fact]
public async Task ImportRoster_MissingTurnstileToken_Returns400()
{
    var resp = await AuthedClient.PostAsync("/import/roster", SmallPdfContent() /* no token */);
    resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
}
```

GREEN (`sonnet` - `dotnet-expert`): rate-limit middleware (per-IP + per-user); Turnstile server-side verify; size pre-check; audit-log row per extract.

REVIEW + SECURITY-REVIEW (`sonnet` - `code-reviewer`, `opus` - `security-reviewer`): rate-limit key not spoofable via `X-Forwarded-For` injection; Turnstile secret server-only; no internal error leakage; rate-limit applies before LLM call (not after — saves $).

REFACTOR (`sonnet` - `dotnet-expert`): apply review.

---

### CYCLE 003.10 — Counting mode picker (upload vs capture)

**Primary:** `react-expert` | **Architecture review:** none — trivial 2-tile picker (mirrors 003.3 pattern; no architecturally-load-bearing decisions).

Scope: `/setup/count/page.tsx` (last wizard step before counting begins). Two tiles: "Upload existing photos" (routes to 003.11 flow) and "Capture with camera" (routes to 003.17 flow). Click writes choice → routes accordingly.

RED (`sonnet` - `react-expert`):
```tsx
test('upload tile routes to /elections/[id]/upload', async () => { /* ... */ });
test('capture tile routes to /elections/[id]/capture', async () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): `CountModePicker` component (reuses 003.3 tile primitive).

REVIEW (`sonnet` - `code-reviewer`): aria, keyboard nav.

REFACTOR (`haiku` - `react-expert`): minimal expected.

---

### CYCLE 003.11 — Bulk upload preflight (size + resolution checks)

**Primary:** `react-expert` | **Architecture review:** required (opus, per-file violation taxonomy + "Auto-fix" decision — strict reject vs in-browser resize) | **Closes:** new.

Scope: file-picker accepts multiple ballot photos. Before upload, each file checked client-side: size ≤ 1MB AND every-side resolution ≤ 1536px. Failures rendered in a list: filename + reason ("Size 4.2 MB — over 1 MB limit", "Resolution 2400×3200 — over 1536 px on both sides", or both). User must address (drop or replace) before "Start Upload" enables. Architect locks: strict-reject default (user controls); "Auto-fix" optional button can be added if architect picks in-browser resize/compress path.

RED (`sonnet` - `react-expert`):
```tsx
test('oversized file flagged with size reason', () => { /* ... */ });
test('over-resolution file flagged with resolution reason', () => { /* ... */ });
test('mixed valid + invalid files disables Start Upload until invalids resolved', () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): `<UploadPreflight>` component; per-file row + reason; gating logic for `Start Upload`; image-decode via `<img>` natural-dimensions or `createImageBitmap`.

REVIEW (`sonnet` - `code-reviewer`): client-side size check evaded → server still enforces (re-test edge); image-decode is async — UI handles loading state.

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.12 — Bulk upload + per-image retry / replace

**Primary:** `react-expert` (cross-cuts dotnet) | **Architecture review:** required (opus, partial-failure semantics + retry idempotency + how to surface per-image error post-upload + concurrency budget) | **Closes:** new (extends `/elections/[id]/upload`).

Scope: parallel upload of preflight-passed files. Per-image progress bar. Failures render in the same UI shape as 003.11 (filename + reason from server, e.g. "415 unsupported format", "500 server error"). User can drop or replace each failed image; "Retry" resumes upload of remaining/replaced files. Loop until 100% success → routes to `/elections/[id]/counting` (003.13). Idempotency key per ballot (client-generated UUID) prevents duplicates on retry.

RED (`sonnet` - `react-expert`):
```tsx
test('5-file upload where 2 fail → user sees 2 failures with reasons + retry option', async () => { /* ... */ });
test('replace failed file + retry → only the replaced files re-upload', async () => { /* ... */ });
test('cancel mid-upload + retry → no duplicate ballots server-side (idempotency)', async () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): `<BulkUploadProgress>`; `/api/ballots/bulk` endpoint (or extend existing `/upload` to accept multiple); idempotency key per ballot.

REVIEW (`sonnet` - `code-reviewer`): retry idempotency (no duplicate ballot rows); concurrency budget honored (max parallel = N from architect lock); cancellation on page leave; partial-success ordering deterministic.

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.13 — Counting progress page + shareable resume URL

**Primary:** `dotnet-expert` (cross-cuts react) | **Architecture review:** required (opus, resume-token shape + URL routing + job-status polling vs SSE choice + expiry policy) | **Closes:** new.

**Security tier** (resume token signing).

Scope: after upload completes, route to `/elections/[id]/counting`. Page polls (or SSE — architect picks) `/api/elections/{id}/counting-status` showing per-image counted/total + ETA. Page includes a copyable shareable URL with an embedded `resume_token` that lets the user (or the same browser session) come back later and resume from this page or downstream pages. Token is JWT signed server-side, scoped to election + user, with default 30-day expiry. UI copy: "You can leave this page. We'll keep counting. Bookmark or share this URL: ___".

Threat model: resume token MUST be tied to user (no horizontal escalation); replay protection (single-use? OR multi-use within expiry — architect locks); token never leaked in server logs.

RED (`sonnet` - `dotnet-expert`):
```csharp
[Fact]
public async Task CountingStatus_Polls_ReturnsCurrentProgress() { /* ... */ }

[Fact]
public async Task ResumeToken_BoundToUser_OtherUserGets403() { /* ... */ }

[Fact]
public async Task ResumeToken_ExpiredJwt_Returns401() { /* ... */ }
```

GREEN (`sonnet` - `dotnet-expert`): `/counting` page; `/api/elections/{id}/counting-status` endpoint; resume-token issue/verify helpers.

REVIEW + SECURITY-REVIEW (`sonnet` - `code-reviewer`, `sonnet` - `security-reviewer`): token signature algorithm; expiry honored; user binding enforced; no token in server logs.

REFACTOR (`sonnet` - `dotnet-expert`): apply review.

---

### CYCLE 003.14 — Results summary screen (post-count)

**Primary:** `react-expert` | **Architecture review:** required (opus, group-by-confidence section shape + per-category breakdown + filter-link routing into 003.15) | **Closes:** new.

Scope: after counting completes, `/elections/[id]/results-preview` renders the user's-sketch three-section view:

- **≥70% confidence** — per category, vote count, candidate breakdown
- **Ambiguous** — per category, vote count
- **Needs attention / unconfirmed** — per category, ballot count

Plus a primary CTA "Review in detail" → 003.15.

RED (`sonnet` - `react-expert`):
```tsx
test('three sections render with correct grouping and counts', () => { /* ... */ });
test('"Review in detail" CTA routes to /review with filter applied', async () => { /* ... */ });
test('section rows are clickable and pre-filter review screen', async () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): `<ResultsSummary>` component; new `/api/elections/{id}/tally-by-confidence` endpoint OR derive client-side from existing tally.

REVIEW (`sonnet` - `code-reviewer`): empty-state per section; total-vote sanity check (sum ≤ total ballots × categories); accessibility on bar/breakdown indicators.

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.15 — Side-by-side review w/ colour coding + click-to-reassign

**Primary:** `react-expert` (cross-cuts dotnet) | **Architecture review:** required (opus, click-to-reassign UX + colour-coding accessibility + filter-by-confidence state machine + bbox interaction with 002.2 overlay) | **Depends on:** **plan-002 002.2 (bbox overlay) + 002.3 (mark_rosak) — both MUST have shipped first.** | **Closes:** new (extends `/elections/[id]/review`).

Scope: extends `/elections/[id]/review` from plan-001 cycle 4.5. Left pane = ballot image with bbox overlay (from 002.2). Right pane = vote list per current ballot, each colour-coded: **green ≥ 70%**, **yellow ambiguous**, **red unconfirmed**. Click any vote → dropdown of candidates → reassign (PATCH `/api/cells/{id}` w/ `action: 'reassign'`). Mark vote spoiled via `mark_rosak` action (from 002.3). Filter toggle: "All ballots" / "Needs attention only" (default). Keyboard nav: arrow keys advance to next vote / next ballot. Bbox highlight syncs with selected vote row.

RED (`sonnet` - `react-expert`):
```tsx
test('clicking red vote → dropdown opens → selecting candidate PATCHes cell + flips colour to green', async () => { /* ... */ });
test('filter "Needs attention only" hides green votes', async () => { /* ... */ });
test('arrow-right key advances to next vote in current ballot', async () => { /* ... */ });
test('mark-spoiled keyboard shortcut sends mark_rosak action', async () => { /* ... */ });
test('bbox overlay highlights the box for the currently-selected vote', async () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): extends existing review.tsx; colour-coding utility (uses shape/icon redundancy for colour-blind safety); filter state hook; bbox-sync logic.

REVIEW (`sonnet` - `code-reviewer`): colour-blind safe palette; keyboard accessibility; reassign optimistic UI (rollback on PATCH failure); concurrent edits handled gracefully.

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.16 — Confirm + final result dashboard

**Primary:** `react-expert` (cross-cuts dotnet) | **Architecture review:** required (opus, finalise lock semantics + irreversibility messaging + dashboard layout) | **Closes:** new (final wizard step).

Scope: when no unconfirmed/ambiguous votes remain (per 003.15 filter empty), user returns to 003.14 results summary (now all green). Click "Finalise" → confirm modal (irreversible) → PATCH `/api/elections/{id}/finalise` (status → `Finalised`; future writes 409) → routes to `/elections/[id]/dashboard`. Dashboard renders:

- per-category winner + horizontal bar chart
- total votes + total ballots + spoiled count
- CSV export + share link + per-ballot drill-down
- audit log link (already in plan-001 schema)

RED (`sonnet` - `react-expert` + `dotnet-expert`):
```csharp
[Fact]
public async Task FinaliseElection_WhenAlreadyFinalised_Returns409() { /* ... */ }

[Fact]
public async Task FinaliseElection_WritesAuditLogEvent() { /* ... */ }
```
```tsx
test('finalise click shows irreversibility confirm modal', async () => { /* ... */ });
test('CSV export downloads with correct headers', async () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): `/api/elections/{id}/finalise` PATCH endpoint; `<FinalDashboard>` component; CSV export logic; share-link routing.

REVIEW (`sonnet` - `code-reviewer`): irreversibility UI (red destructive-action button styling); audit log writes the finalise event with actor + timestamp; CSV columns match expected schema for downstream tools.

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.17 — Camera + auto-edge detection (jscanify)

**Primary:** `react-expert` | **Architecture review:** required (opus, jscanify integration + camera permission UX + fallback when no camera + browser quirks) | **Closes:** new.

Scope: `/elections/[id]/capture/page.tsx`. Uses `jscanify` (MIT, ~300KB, OpenCV.js wrapper) to detect ballot-paper 4-corner outline in live camera feed. Visual outline overlay (SVG over `<video>`) while detecting. Auto-trigger capture when 4 corners stable for ~500ms. Camera permission flow with friendly fallback ("Camera not available — use upload instead" → routes to 003.11 path).

RED (`sonnet` - `react-expert`):
```tsx
test('mocked jscanify 4-corner-detect event → auto-capture fires', async () => { /* ... */ });
test('permission-denied → fallback CTA visible, primary CTA disabled', () => { /* ... */ });
test('no-camera environment (mock empty MediaDevices) → fallback CTA visible', () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): `<BallotCamera>` component; jscanify wrapped in client-only dynamic import; permission flow.

REVIEW (`sonnet` - `code-reviewer`): iOS Safari quirks (camera autoplay needs user gesture); SSR-safe (jscanify is window-only — lazy-load); permission re-request hygiene; cleanup on unmount (stop tracks).

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.18 — Auto-crop + resize + upload + preloader for capture

**Primary:** `react-expert` (cross-cuts dotnet) | **Architecture review:** required (opus, crop-pipeline order + preloader copy variants + side-by-side render contract) | **Closes:** new.

Scope: post-capture, ballot image runs through pipeline: crop using 4 vertices (jscanify perspective transform → canvas) → resize if >1MB or any side >1536px (canvas downsample) → upload to `/api/ballots/bulk` (single ballot at a time; reuses 003.12 idempotency) → trigger OCR → display in side-by-side (left = cropped image, right = pending count). Preloader shows current pipeline stage friendly-labelled:

- "Squaring up your ballot…"
- "Resizing for upload…"
- "Sending to count…"
- "Counting votes…"

RED (`sonnet` - `react-expert`):
```tsx
test('pipeline runs all 4 stages in order on captured image', async () => { /* ... */ });
test('resize stage skipped when image already ≤ 1MB and ≤ 1536px', async () => { /* ... */ });
test('preloader copy reflects current stage', async () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): `CapturePipeline` orchestrator; preloader copy in `messages.ts`; canvas-based crop + downsample helpers.

REVIEW (`sonnet` - `code-reviewer`): stage labels reviewed for user-facing tone; pipeline failure surfaces clearly per stage; canvas-resize quality acceptable (no aliasing artifacts on typical ballot paper).

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.19 — Capture loop + finish handoff

**Primary:** `react-expert` | **Architecture review:** none — trivial loop wiring (continue / finish buttons; capture history tracked server-side already).

Scope: after each captured ballot is counted (003.18), user sees the side-by-side. Two CTAs: "Continue" (→ back to 003.17 camera screen) and "Finish" (→ 003.14 results summary). Lightweight per-session counter ("Ballot 7 of session" in header).

RED (`sonnet` - `react-expert`):
```tsx
test('continue button routes back to /capture', async () => { /* ... */ });
test('finish button routes to /results-preview', async () => { /* ... */ });
test('session counter increments on each capture', () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): CTA wiring; session counter via wizard state extension.

REVIEW (`sonnet` - `code-reviewer`): loop UX edge-cases (continue then refresh — counter resets gracefully).

REFACTOR (`haiku` - `react-expert`): minimal expected.

---

### CYCLE 003.20 — Registered-user dashboard (jobs list)

**Primary:** `react-expert` (cross-cuts dotnet) | **Architecture review:** required (opus, pagination contract + status taxonomy + click-target = resume URL system from 003.13) | **Closes:** new — replaces `/elections` list with jobs-dashboard view.

Scope: existing `/elections` page (from plan-001) reshaped into a paginated jobs list. Columns: title, status badge (Not started / Setup / Counting / Done / Failed — colour-coded with icon redundancy), counted-on date, row-click action. Row click → routes to the resume URL from 003.13 (which knows where each user left off). New-count CTA "+ New Count" → routes to `/setup/mode` (authed users skip the auth modal in 003.5/6/7 automatically because session already has token).

RED (`sonnet` - `react-expert`):
```tsx
test('paginated list renders 10 per page with prev/next', async () => { /* ... */ });
test('row click routes to resume URL appropriate to job status', async () => { /* ... */ });
test('status badge accessibility — colour + icon + sr-only text', () => { /* ... */ });
test('empty-state copy + CTA when user has no jobs', () => { /* ... */ });
```

GREEN (`sonnet` - `react-expert`): extends existing `/elections` page; new `<JobsList>` component; server-side status derivation (`counting_status` + `finalised` columns).

REVIEW (`sonnet` - `code-reviewer`): pagination edge-cases (empty, single page, large counts); status badge accessibility; empty-state CTA links correctly.

REFACTOR (`sonnet` - `react-expert`): apply review.

---

### CYCLE 003.21 — Telegram notify (opt-in, deferred follow-up)

**Primary:** `dotnet-expert` | **Architecture review:** required (opus, bot token storage + opt-in binding flow + per-user binding model + outbound message content) | **Closes:** user-requested deferred enhancement to 003.13.

**Security tier.** Threat model required: bot token leak, chat_id forgery, message spoofing.

Scope: per-user Telegram bot binding. On counting page (003.13), user clicks "Notify me when done" → deep-link to `t.me/<bot>?start=<binding_token>` → user replies to bot → server captures `chat_id` + binds to user (verified by signed `binding_token`). When counting completes (or fails), server posts a templated message to the bound `chat_id`. Opt-in only; per-job toggle.

RED (`sonnet` - `dotnet-expert`):
```csharp
[Fact]
public async Task BindingFlow_StoresChatIdAgainstUser() { /* ... */ }

[Fact]
public async Task CountingComplete_PostsNotificationWhenOptedIn() { /* ... */ }

[Fact]
public async Task CountingComplete_DoesNotPostWhenNotOptedIn() { /* ... */ }

[Fact]
public async Task BindingToken_InvalidSignature_Rejected() { /* ... */ }
```

GREEN (`sonnet` - `dotnet-expert`): bot webhook receiver; `user_telegram_bindings` table; outbound message on counting-completion event hook; opt-in flag on `elections` table.

REVIEW + SECURITY-REVIEW (`sonnet` - `code-reviewer`, `opus` - `security-reviewer`): bot token only server-side (never returned to client); binding token signed + single-use; no PII in message body; rate-limit outbound notifications.

REFACTOR (`sonnet` - `dotnet-expert`): apply review.

---

## Open questions

| # | Status | Question | Default |
|---|---|---|---|
| Q1 | Open | 003.5 file-format extraction lib — `unstructured` (Python all-in-one) OR per-format libs? | architect (`opus`) locks at cycle start |
| Q2 | Open | 003.11 preflight — strict reject OR "Auto-fix" (in-browser resize/compress)? | strict reject — user controls |
| Q3 | Open | 003.13 counting status — polling OR SSE? | polling (simpler at MVP scale) |
| Q4 | Open | 003.13 resume token — single-use OR multi-use within expiry? | architect locks (security-tier) |
| Q5 | Open | 003.20 pagination — offset OR cursor? | offset (simpler at MVP scale) |
| Q6 | Open | 003.9 rate-limit storage — Redis OR in-process LRU? | in-process LRU (no new infra at MVP scale) |
| Q7 | Open | 003.5 LLM provider — stay on Gemini OR add a fallback (Claude/GPT) for format edge cases? | Gemini only at MVP |

---

## Cycle follow-ups (NITs logged, won't-fix or deferred-structural)

| From cycle | Tag | Item | Disposition |
|---|---|---|---|

(empty placeholder — same shape as `docs/archive/plan-001/plan-001.md` §"Cycle follow-ups"; populated post-REVIEW per cycle)

---
