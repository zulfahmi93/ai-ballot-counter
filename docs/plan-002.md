# UNDI — Build Plan (plan-002)

> Caveman mode active. `/tdd` skill for every RED→GREEN→REFACTOR cycle.

## Context

Plan-002 covers post-MVP follow-ups deferred from plan-001 plus the navigation glue plan-001 never specced. Six cycles total. Order is intentional: §002.1 lands first because without nav glue the rest of plan-002 ships into a UI users can't reach (chicken-and-egg: `/elections` is a stub, `/elections/new` requires `?template_id=`, `/import` requires `?election_id=` — no surface today threads a user through). §§002.2–002.4 close OPEN rows from `docs/archive/plan-001/plan-001.md` §"Cycle follow-ups" (4.5 bbox overlay, 4.5 `mark_rosak`, 6.4 xlsx roster confirmation). §002.5 closes the Phase 5 deploy follow-up from cycle 3.10 §"Open follow-ups" (Supabase Storage bucket policy + `image_url` template). §002.6 is the Phase 5 ops hardening sweep — image-registry pinning, per-cycle git tags, healthcheck-cascade tuning — surfaced post-MVP.

---

## Stack

Unchanged from `docs/archive/plan-001/plan-001.md` §"Stack" (May 2026 LTS/latest stable table). No new layers introduced by plan-002 cycles. New runtime additions (e.g. `@tanstack/react-table` precedent from 6.4) declared per-cycle in the GREEN hint.

---

## TDD cycle format

See `.claude/rules/cycle-orchestration.md` (paired with `.claude/rules/tdd.md` + `.claude/rules/commit.md`). Reviewer separation, architect gate, NO-DEFER, subagent prompt skeleton, reviewer hallucination guard — all unchanged. Architect-review value on every cycle is mandatory (missing field → STOP per the cycle-orchestration rule).

Per-cycle model + agent rows below follow the `docs/archive/plan-001/plan-001.md` §"Model rules" + §"Agent roles" tables.

---

### CYCLE 002.1 — Navigation + onboarding flow

**Primary:** `react-expert` | **Architecture review:** required (opus, onboarding-flow scope + nav surface design) | **Closes:** new gap surfaced post-MVP (no `docs/archive/plan-001/plan-001.md` row).

**Scope TBD — owner will expand onboarding flow detail in a later iteration before RED.** Skeleton covers: root `/` redirect (unauth → `/login`, auth → `/elections`), `/elections` list page (template picker + "New election" CTA threading `?template_id=`), cross-links between `/elections/[id]/{candidates,upload,review,tally}` (sidebar or header tabs — UX decision deferred to architect pass), `/import` reachable from elections list with `?election_id=` pre-filled.

RED (`haiku` - `react-expert`):
```tsx
// app/__tests__/root-redirect.test.tsx — placeholder
test('unauthenticated / redirects to /login', async () => {
  const res = await fetch('http://localhost:3000/', { redirect: 'manual' });
  expect(res.status).toBe(307);
  expect(res.headers.get('location')).toMatch(/\/login$/);
});
```

GREEN (`sonnet` - `react-expert`): root `page.tsx` server-side auth check → `redirect('/login' | '/elections')`; `/elections/page.tsx` list query + template picker; cross-link nav surface per architect §.

REVIEW (`haiku` - `code-reviewer`): root redirect status code; list page loading + empty states; cross-link active-route highlighting; no broken `?param=` threading between routes.

REFACTOR (`sonnet` - `react-expert`): apply review; nav surface extracted to shared component if used by ≥ 3 routes.

---

### CYCLE 002.2 — Ballot-cell bbox image overlay

**Primary:** `dotnet-expert` | **Architecture review:** required (opus, cross-cuts schema → OCR prompt → processor → DTO → web; locks bbox JSON shape) | **Closes:** `docs/archive/plan-001/plan-001.md` §"Cycle follow-ups" row 4.5 OPEN (line 1112).

Cross-cycle vertical slice: `ballot_cells.bbox jsonb` migration; Gemini OCR prompt extended to emit `{x,y,w,h}` per cell (normalized 0–1 or pixel ints — architect locks); `BallotProcessingService` writes bbox alongside `raw_ocr_text`; `ReviewCellItem` DTO gains `bbox` field; `BallotImage` renders an SVG overlay with one `<rect>` per cell + active-cell red outline.

RED (`sonnet` - `react-expert`):
```tsx
// review.test.tsx — active cell overlay
test('active cell renders <rect> at bbox coords', () => {
  render(<ReviewQueue items={[CELL_WITH_BBOX]} />);
  const rect = screen.getByTestId('active-cell-rect');
  expect(rect).toHaveAttribute('x', '120');
  expect(rect).toHaveAttribute('y', '340');
});
```

GREEN (`sonnet` - `dotnet-expert`): migration `ALTER TABLE ballot_cells ADD COLUMN bbox jsonb`; OCR prompt v2; `BallotCell.Bbox` EF property + value converter; `ReviewCellItem.Bbox`; `BallotImage` SVG overlay.

REVIEW (`haiku` - `code-reviewer`): bbox null-safety end-to-end (legacy rows have no bbox); OCR prompt change pinned by integration test against `b-00001.jpeg`; DTO snake_case + nullability; SVG overlay positions scale with intrinsic image size.

REFACTOR (`sonnet` - `dotnet-expert`): apply review; bbox accuracy validation script logged in `docs/cycles/002.2.md` if architect requires manual check before merge.

---

### CYCLE 002.3 — `mark_rosak` PATCH action (3.10 amendment)

**Primary:** `dotnet-expert` | **Architecture review:** required (opus, audit_log variant choice + `status: needs_review → rosak` transition contract) | **Closes:** `docs/archive/plan-001/plan-001.md` §"Cycle follow-ups" row 4.5 OPEN (line 1113).

Adds a new `mark_rosak` action to `PATCH /api/cells/{id}` distinct from existing `confirm_rosak`. Semantics: promote `status: needs_review → rosak` with a reviewer-supplied `rosak_reason` (default `no_match`; architect locks whether the request body carries the reason or the endpoint hardcodes `no_match`). New audit_log variant (e.g. `RosakMarked` — architect locks naming). Web wires `R` keyboard hotkey in `ReviewQueue.handlers` and drops the disabled-card placeholder shipped in 4.5.

RED (`sonnet` - `dotnet-expert`):
```csharp
[Fact]
public async Task PatchCell_MarkRosak_PromotesNeedsReviewToRosak()
{
    var cellId = await SeedNeedsReviewCell();
    var resp = await Client.PatchAsync($"/api/cells/{cellId}",
        JsonContent.Create(new { action = "mark_rosak", rosak_reason = "no_match" }));
    resp.StatusCode.Should().Be(HttpStatusCode.NoContent);
    var cell = await Db.BallotCells.FindAsync(cellId);
    cell!.Status.Should().Be(BallotCellStatus.Rosak);
    cell.RosakReason.Should().Be(RosakReason.NoMatch);
}
```

GREEN (`sonnet` - `dotnet-expert`): extend `PatchCellRequest.Action` enum; `CellEndpoints.cs` handler arm; audit_log row write; web `ReviewQueue` handler entry + remove disabled card.

REVIEW (`haiku` - `code-reviewer`): new action distinct from `confirm_rosak` semantics; `rosak_reason_matches_status` CHECK still satisfied; audit variant covers actor_id + cell_id + reason; web hotkey wired in keyboard map (not just rendered).

REFACTOR (`sonnet` - `dotnet-expert`): apply review; cycle notes document the `confirm_rosak` vs `mark_rosak` distinction (different transitions) so future readers don't conflate them.

---

### CYCLE 002.4 — xlsx → roster confirmation UI

**Primary:** `react-expert` | **Architecture review:** required (opus, page surface + bulk-create candidates endpoint reuse vs new) | **Closes:** `docs/archive/plan-001/plan-001.md` §"Cycle follow-ups" row 6.4 OPEN (line 1108).

New `/import/roster?election_id={uuid}` page. File picker on existing `/import` page extended to also accept xlsx mime (`application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`) and route there. Page reuses the 6.4 `import-flow` pattern: upload → call Python `POST /import/roster` (Cycle 6.1) → render confirmation table over `RosterImportResult.candidates[]` → save via .NET bulk-create candidates endpoint (reuse existing or add per architect).

RED (`sonnet` - `react-expert`):
```tsx
test('xlsx upload renders roster confirmation table', async () => {
  render(<RosterImportPage searchParams={{ election_id: 'el-1' }} />);
  await userEvent.upload(screen.getByLabelText(/file/i), xlsxFile);
  expect(await screen.findByRole('table')).toBeInTheDocument();
  expect(screen.getByText(/Ahmad bin Ali/)).toBeInTheDocument();
});
```

GREEN (`sonnet` - `react-expert`): new `/import/roster/page.tsx` + `roster-flow.tsx`; `import-flow.tsx` xlsx mime extension; `RosterConfirmTable` (TanStack Table v8 — already present); `bulkCreateCandidates` in `lib/api.ts`.

REVIEW (`haiku` - `code-reviewer`): xlsx mime added only to the entry page; roster page does NOT also accept categories mimes; bulk-create candidates endpoint reused (no parallel implementation); confirmation table inline-edit + per-row error UI parity with 6.4.

REFACTOR (`sonnet` - `react-expert`): apply review; shared `ConfirmTable` extraction if `CategoryConfirmTable` + `RosterConfirmTable` diverge by ≤ 1 column.

---

### CYCLE 002.5 — Supabase Storage bucket policy

**Primary:** `supabase-expert` | **Architecture review:** required (opus, public-vs-private bucket decision + RLS policy + `image_url` shape impact) | **Closes:** cycle 3.10 §"Open follow-ups" — Public-vs-private Supabase Storage bucket (no `docs/archive/plan-001/plan-001.md` §"Cycle follow-ups" row; tracked in `docs/archive/plan-001/cycles/3.10.md`).

Decides public-vs-private for the `ballots` bucket; creates the bucket via SQL or supabase-cli script; writes RLS policy (read scoped to election members, write scoped to authenticated users with the right role); flips the `image_url` template in `BallotService.UploadAndEnqueueAsync` to signed-URL form if architect picks private. Existing 3.10 code already PUTs with the user JWT, so private + signed-URL is the low-friction path.

RED (`sonnet` - `dotnet-expert`):
```csharp
[Fact]
public async Task UploadBallot_PrivateBucket_ImageUrlIsSignedUrl()
{
    var resp = await UploadJpeg();
    var ballot = await Db.Ballots.SingleAsync();
    ballot.ImageUrl.Should().Contain("/storage/v1/object/sign/ballots/");
    ballot.ImageUrl.Should().MatchRegex(@"token=[A-Za-z0-9._-]+");
}
```

GREEN (`sonnet` - `supabase-expert`): bucket creation script `supabase/storage/ballots.sql` + RLS policy migration; `BallotService` calls Storage signed-URL endpoint after PUT; `image_url` template flipped.

REVIEW (`haiku` - `code-reviewer`): RLS policy denies anonymous read; signed URL expiry configured (default 1h vs longer for review use case — architect locks); `image_url` shape change covered by an integration test, not just unit-level mock; legacy ballot rows backfill plan documented if any exist.

REFACTOR (`sonnet` - `supabase-expert`): apply review; refresh-signed-URL flow if architect chooses an expiry shorter than typical review session length.

---

### CYCLE 002.6 — Phase 5 ops hardening sweep

**Primary:** `devops-engineer` | **Architecture review:** required (opus, registry choice + tag-strategy lock + healthcheck cascade) | **Closes:** new gap surfaced post-MVP (no `docs/archive/plan-001/plan-001.md` row; Phase 5 cycle notes captured the operational debt in `docs/archive/plan-001/cycles/`).

Sweep covers: SHA-digest base-image pinning across `Dockerfile.*` (replace `:latest` / floating tags); image registry choice (ghcr.io vs Hetzner CR) + push/pull wiring; per-cycle `cycle-N` git tags backfilled (or skipped — architect locks); healthcheck-cascade tuning if production logs show flapping (`depends_on.condition: service_healthy` + healthcheck interval/retries calibration). Each sub-item is a small RED test (digest grep, registry pull dry-run, tag presence) so the sweep is one cycle, not five.

RED (`haiku` - `devops-engineer`):
```bash
# infra/__tests__/dockerfile-pinning.sh
for dockerfile in $(git ls-files 'Dockerfile*' '**/Dockerfile*'); do
  grep -E '^FROM .+@sha256:[a-f0-9]{64}$' "$dockerfile" \
    || { echo "FAIL: $dockerfile uses floating tag"; exit 1; }
done
```

GREEN (`sonnet` - `devops-engineer`): pin all `FROM` lines to `@sha256:...`; CI step pushes to chosen registry; git tag script `scripts/tag-cycle.sh`; healthcheck stanza tuning per observed flap pattern.

REVIEW (`haiku` - `code-reviewer`): every Dockerfile pinned (no `:latest` survivors); registry credentials sourced from env, not committed; tag script idempotent; healthcheck changes pinned by a smoke test, not just config.

REFACTOR (`sonnet` - `devops-engineer`): apply review; Renovate / Dependabot config opt-in if architect wants automated SHA-digest bumps post-MVP.

---

## Open questions

| # | Status | Question | Default |
|---|---|---|---|

(empty placeholder — fill as cycles expand and surface open decisions)

---

## Cycle follow-ups (NITs logged, won't-fix or deferred-structural)

| From cycle | Tag | Item | Disposition |
|---|---|---|---|

(empty placeholder — same shape as `docs/archive/plan-001/plan-001.md` §"Cycle follow-ups"; populated post-REVIEW per cycle)

---
