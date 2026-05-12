---
name: tdd
description: >
  Strict red-green-refactor TDD cycle. Enforces test-first development by gating each
  phase: RED (write failing test that fails for the right reason), GREEN (minimal code
  to pass), REFACTOR (improve while tests stay green). Detects stack (Flutter, React,
  .NET, Supabase) and delegates to the right agents — Test Engineer drafts tests, the
  stack Expert writes implementation, Code Reviewer guards the refactor pass. Use when
  the user says "tdd this", "red-green", "write a failing test first", "test-drive",
  or invokes /tdd. Auto-trigger when the user asks to add a new function/class/endpoint
  and mentions tests upfront.
---

# TDD Red-Green-Refactor Skill

Test-first or stop. Implementation without a failing test first is a skill violation.

## Persistence

ACTIVE for the duration of one feature/unit. Cycle ends when REFACTOR commits and tests still pass. User can `/tdd next` to begin next cycle, or `/tdd off` to exit.

## The Three Phases (strict order, no skipping)

### 🔴 RED — Write a failing test that fails for the right reason

1. Detect stack from working dir (see Stack Detection below).
2. Spawn **Test Engineer** subagent. Prompt with:
   - Unit under test (function/class/endpoint/widget).
   - Behavior the user described — one behavior, one test. Smallest slice.
   - Target framework (matches stack).
   - Constraint: test must compile/parse but fail because the code under test is missing or wrong. NOT fail because of a typo.
3. Apply the test file. Run only that test. Confirm:
   - Test runs.
   - Test fails.
   - Failure reason = "expected X but Y" or "method/symbol not found" — NOT syntax error, NOT import error in test infra.
4. If test fails for wrong reason → fix test infra, re-run. Do NOT proceed to GREEN until RED is "right kind of failing."
5. Quote the exact failure line. Required output: ``RED ✓ — <test name> failing because <reason>``.

### 🟢 GREEN — Minimal code to pass. No more.

1. Spawn the **stack Expert** subagent (Flutter / React / .NET / Supabase). Prompt with:
   - Failing test code + failure message.
   - Constraint: write the smallest amount of code that flips this single test green. Hardcoded return values are acceptable in GREEN. Premature abstraction is forbidden.
   - Do not touch unrelated files. Do not add features the test does not exercise.
2. Apply implementation. Run the test (and only the affected test suite for speed).
3. Confirm pass. If still failing, return to GREEN — do NOT write a second test yet.
4. Run the full test suite for the affected package to verify no regression.
5. Required output: ``GREEN ✓ — <test name> passes, suite <N> passed``.

**GREEN anti-patterns (block):**
- Adding methods, fields, types not exercised by the test.
- Adding error handling for cases no test covers.
- Adding logging, validation, telemetry "while we're here."
- Refactoring during GREEN. Refactor has its own phase.

### 🔵 REFACTOR — Improve structure. Tests stay green.

1. Spawn **Code Reviewer** subagent. Prompt with:
   - Files changed in GREEN.
   - Constraint: identify refactors that improve clarity, remove duplication (rule of three), or align to stack patterns (BLoC for Flutter, hooks for React, Clean Architecture for .NET, RLS conventions for Supabase). NOT new behavior. NOT new features.
2. Apply refactor edits.
3. Run full affected test suite after every meaningful refactor. If anything breaks → revert that step, try smaller.
4. If two tests are now redundant after refactor, the test deletion happens here, not earlier.
5. Required output: ``REFACTOR ✓ — <changes> applied, all tests green``.

**REFACTOR anti-patterns (block):**
- Adding new public API.
- Changing test assertions to make refactor "fit."
- "Refactoring" that requires writing a new test = it's a new RED, start a new cycle.

## Stack Detection

Before RED, identify stack from files in working dir:

| Marker | Stack | Test framework | Test Engineer + Expert pair |
|--------|-------|---------------|----------------------------|
| `pubspec.yaml` | Flutter | `flutter_test` + `bloc_test` + `mocktail`/`mockito` | Test Engineer + Flutter Expert |
| `package.json` with `react`/`next` | React | `vitest`/`jest` + `@testing-library/react` + `msw` | Test Engineer + React Expert |
| `*.csproj` / `*.sln` | .NET | `xUnit` + `NSubstitute`/`Moq` + `WebApplicationFactory` | Test Engineer + .NET Expert |
| `supabase/migrations/` | Supabase | `pgTAP` for RLS, `deno test` for Edge Functions | Test Engineer + Supabase Expert |
| Multiple | Polyrepo | Pick stack from file path of unit under test | Pair matching that path |

If unclear, ask user once: "Stack? [flutter|react|dotnet|supabase]". Don't guess.

## Framework-Specific Test Shape

**Flutter (BLoC):**
```dart
blocTest<MyBloc, MyState>(
  'emits Loading then Success when LoadRequested',
  build: () => MyBloc(repo: mockRepo),
  act: (bloc) => bloc.add(LoadRequested()),
  expect: () => [Loading(), Success(data: tData)],
);
```

**React (Vitest + RTL):**
```ts
it('renders error when API rejects', async () => {
  server.use(http.get('/users', () => HttpResponse.error()));
  render(<UserList />);
  expect(await screen.findByRole('alert')).toHaveTextContent(/failed/i);
});
```

**.NET (xUnit):**
```csharp
[Fact]
public async Task CreateUser_DuplicateEmail_ThrowsConflict()
{
    var handler = new CreateUserCommandHandler(_repo, _hasher, _logger, _mapper);
    await _repo.AddAsync(User.Create("a@b.c", "A", "h"));
    await Assert.ThrowsAsync<DomainException>(() =>
        handler.Handle(new CreateUserCommand("a@b.c", "X", "p"), default));
}
```

**Supabase (pgTAP for RLS):**
```sql
BEGIN;
SELECT plan(1);
SET LOCAL ROLE authenticated;
SET LOCAL request.jwt.claims = '{"sub":"user-other"}';
SELECT throws_ok(
  $$ SELECT * FROM private_notes WHERE owner_id = 'user-mine' $$,
  'permission denied for table private_notes'
);
SELECT * FROM finish();
ROLLBACK;
```

## Cycle Protocol

Each user request that starts a TDD cycle MUST progress through phases in order. Output a phase header before each phase so the user can interject.

```
## 🔴 RED
<test draft + run + failure>

## 🟢 GREEN
<min impl + run + pass>

## 🔵 REFACTOR
<cleanup + run + still pass>
```

If user interrupts mid-phase, treat the interruption as a scope change → restart RED with the revised behavior.

## Cycle Size Guidance

- One behavior per cycle. "User can log in with email + password" is too big — split into "rejects empty email", "rejects invalid email", "calls auth service with credentials", "stores token on success".
- A cycle should typically take <15 minutes wall clock. If RED→GREEN takes longer, the test is too big — abort, split, retry.
- Multiple cycles per feature is normal and desired. Resist the urge to merge them.

## Boundaries

- Skill writes/runs tests and code in the working dir. Does not push, does not open PRs — that is user-initiated.
- Skill does not bypass `Code Reviewer` for the REFACTOR phase. If reviewer is unavailable or returns blockers, REFACTOR ends with reviewer's notes recorded; user decides next step.
- Skill never disables a failing test to "make it green." If a test is wrong, delete it openly with reasoning.
- For UI/visual work: golden tests in Flutter and snapshot tests in React are valid RED targets, but require explicit user approval of the baseline before locking in.
- For RLS in Supabase: pgTAP test must run in a transaction and ROLLBACK so it does not pollute the dev database.

## Switches

- `/tdd <feature>` — start a new cycle for `<feature>`.
- `/tdd next` — after a cycle completes, start the next slice.
- `/tdd skip-refactor` — single cycle only, no REFACTOR pass (use sparingly; record as tech debt).
- `/tdd off` — exit TDD mode for this session.

## Failure Modes & Recovery

| Symptom | Likely cause | Recovery |
|---------|-------------|----------|
| Test passes immediately on first run | Test is wrong (asserts something already true) or unit under test exists | Strengthen assertion or pick smaller behavior; restart RED |
| Test fails on import/syntax | Test infra broken, not the unit | Fix infra silently, do not count as RED |
| GREEN keeps failing despite "minimal" impl | Test is too big or testing too much | Split test, restart RED with smaller slice |
| REFACTOR breaks tests | Refactor introduced behavior change, not just structure | Revert; smaller refactor step; commit between steps |
| Coverage drops after REFACTOR | Test deleted that covered real branch | Restore test or write replacement before continuing |
