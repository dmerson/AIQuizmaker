# ✅ Build Plan

> **Owned by `/plan`.** Top-to-bottom dependency order. Re-running `/plan`
> refines tasks but never drops `- [x]`. `/build-loop` works this file
> task-by-task.
>
> **First shippable demo target:** the thin end-to-end slice —
> **paste → 1 MC question generated → 1 review through SM-2.**
> Tasks T01–T28 build that. Everything below is layered v1 polish.
>
> **Each task is one reviewable, committable unit.** Each task line carries:
> - `id`
> - `story:` — story IDs from `docs/STORIES.md`
> - `depends-on:` — task IDs that must be `- [x]` first
> - `parallel-group:` — tasks in the same group share no state and may run together
> - `wire-acceptance:` — for tasks touching a deployed entry point, a real
>   request through the production binary producing the spec's side effect
>   (one of the dispatchable specs in `specs/`). A task that names only "unit
>   tests pass" without a wire-acceptance line is not allowed on a production
>   path.
>
> **Test runners.** API: **xUnit + `WebApplicationFactory<Program>`** (the .NET
> analog of "import the production export and inject fake adapters"). Web:
> **Jest + Angular TestBed + `HttpTestingController`**. Both follow the
> `bdd-specs` shape: Feature → Scenario → Specification (one assertion per
> `it`/`Fact`/`Theory`). Happy path exhaustive first, sad paths in their own
> block.

---

## Open behavioral parameters (defaulted here)

| Parameter | Default | Where set | Source |
|---|---|---|---|
| Refresh token lifetime | **14 days** | `Endpoints/Auth` config | SPEC §"Open behavioral details" |
| `GET /reviews/due` page size | **20** | `Endpoints/Reviews` config | SPEC §23 |
| SM-2 ease deltas | **Hard −0.15, Good 0, Easy +0.15** | `record_review` plpgsql | SPEC §25 |
| Source text max length | **50,000 chars** | `Endpoints/Sources` config | SPEC §8 |
| Anthropic default model | **`claude-haiku-4-5-20251001`** | `Endpoints/Generation` config | ARCHITECTURE §AI integration |

---

## Phase 0 — Foundations

- [ ] **T01** — Monorepo skeleton (`api/`, `web/`, root `.gitignore`)
  - story: (enabler)
  - depends-on: —
  - parallel-group: —
  - wire-acceptance: `git status` shows the two empty project folders and a
    populated `.gitignore`. No code yet, no production path.

- [ ] **T02** — .NET 10 Web API skeleton with `/health` endpoint + xUnit project
  - story: (enabler)
  - depends-on: T01
  - parallel-group: G-skeleton
  - wire-acceptance: `dotnet test api/api.Tests` runs a `WebApplicationFactory<Program>`
    spec hitting `GET /health` and getting `200`. The spec file is
    `api/api.Tests/Features/Foundations/Health.spec.cs` — provided in this plan.

- [ ] **T03** — Angular skeleton with Jest test runner + an empty shell route
  - story: (enabler)
  - depends-on: T01
  - parallel-group: G-skeleton
  - wire-acceptance: `cd web && npx jest` runs one Jest smoke spec asserting
    the root component renders, importing the real `AppComponent`. Spec lives
    at `web/src/app/app.spec.ts`.

- [ ] **T04** — EF Core + Npgsql wired; `AppDbContext`; first migration
      creating `users` and `refresh_tokens`
  - story: AUTH-1, AUTH-2
  - depends-on: T02
  - parallel-group: —
  - wire-acceptance: Migration applies cleanly to a fresh local Postgres
    (Neon dev branch). xUnit spec
    `api/api.Tests/Features/Foundations/MigrationApplies.spec.cs` boots the
    factory against a test DB and asserts the two tables exist.

- [ ] **T05** — JWT issuance + validation middleware; `[Authorize]` works on a
      `/whoami` probe endpoint
  - story: AUTH-2, AUTH-4
  - depends-on: T04
  - parallel-group: —
  - wire-acceptance: xUnit spec
    `api/api.Tests/Features/Auth/JwtAuthorization.spec.cs` covers AUTH-4 AC1
    (no JWT → 401) and a happy-path probe (valid JWT → 200) through
    `WebApplicationFactory`.

## Phase 1 — Auth end-to-end

- [ ] **T06** — ASP.NET Core Identity + `AddGoogle()` handshake;
      `/auth/google/callback` mints first access JWT + refresh row
  - story: AUTH-1
  - depends-on: T05
  - parallel-group: —
  - wire-acceptance: Spec
    `api/api.Tests/Features/Auth/SignInWithGoogle.spec.cs` (in this plan):
    given a faked Google id-token, hitting the callback creates a user row
    and returns a JWT + sets the refresh cookie.

- [ ] **T07** — `POST /auth/refresh` with token rotation; `POST /auth/signout`
  - story: AUTH-2, AUTH-3
  - depends-on: T06
  - parallel-group: —
  - wire-acceptance: Spec `api/api.Tests/Features/Auth/RefreshAndSignOut.spec.cs`
    covers AUTH-2 AC2 (rotation), AUTH-2 AC3 (replay→401), AUTH-3 AC1
    (signout revokes + clears cookie) through the real factory.

- [ ] **T08** — Angular auth interceptor + sign-in page + token-in-memory store
      + redirect-after-callback
  - story: AUTH-1, AUTH-2, AUTH-3
  - depends-on: T07, T03
  - parallel-group: —
  - wire-acceptance: Jest spec `web/src/app/features/auth/sign-in.spec.ts`
    drives the sign-in component, asserts the redirect to `/auth/google`
    and that `HttpTestingController` sees the documented refresh call.

## Phase 2 — Source skeleton (no AI yet)

- [ ] **T09** — Migration: `sources`, `concepts`, `questions`, `user_questions`,
      `question_kind` and `review_grade` enums
  - story: SRC-1, SRC-2, SRC-3, REV-2
  - depends-on: T04
  - parallel-group: G-data
  - wire-acceptance: Migration applies; xUnit spec
    `api/api.Tests/Features/Foundations/SourcesMigration.spec.cs` asserts
    every column and constraint named in `docs/ARCHITECTURE.md §Data model`.

- [ ] **T10** — `POST /sources` accepts `{ text }`, validates length, persists
      a `sources` row **only** (no AI yet)
  - story: SRC-1
  - depends-on: T09, T05
  - parallel-group: —
  - wire-acceptance: Spec `api/api.Tests/Features/Sources/CreateSource.spec.cs`
    (in this plan) covers SRC-1 AC1, AC2 (413), AC3 (400) through
    `WebApplicationFactory`.

- [ ] **T11** — `GET /sources` and `GET /sources/{id}` with owned-by-me guard
  - story: MGM-1, MGM-2, AUTH-4
  - depends-on: T10
  - parallel-group: —
  - wire-acceptance: Spec
    `api/api.Tests/Features/Sources/ListAndReadSources.spec.cs` covers MGM-1
    AC1 ordering, MGM-2 AC2 (other-user → 404), and AUTH-4 AC2.

- [ ] **T12** — Angular: paste-and-create page + sources list page
  - story: SRC-1, MGM-1
  - depends-on: T11, T08
  - parallel-group: —
  - wire-acceptance: Jest specs
    `web/src/app/features/sources/create-source.spec.ts` and
    `list-sources.spec.ts` drive the components via TestBed; the create form
    calls `POST /sources` once per submit (verified through
    `HttpTestingController`).

## Phase 3 — AI generation (MC-only first, then full mix)

- [ ] **T13** — `IAnthropicClient` wrapper: config (model, key), tool-use call,
      timeouts, retries on transport
  - story: SRC-2, SRC-3, SRC-5
  - depends-on: T02
  - parallel-group: G-data
  - wire-acceptance: xUnit spec
    `api/api.Tests/Features/Generation/AnthropicClient.spec.cs` runs the
    wrapper against a stub HTTP handler; asserts tool-call request shape and
    response decoding for a canned fixture.

- [ ] **T14** — `ConceptExtractor` (pass 1): `ReturnConcepts` tool, system
      prompt, persistence into `concepts`
  - story: SRC-2
  - depends-on: T13, T09
  - parallel-group: —
  - wire-acceptance: xUnit spec
    `api/api.Tests/Features/Generation/ExtractConcepts.spec.cs` runs the
    service against a faked Anthropic adapter, asserts ordinal order is
    preserved end to end.

- [ ] **T15** — `QuestionGenerator` (pass 2) MC-only: `ReturnQuestions` tool
      restricted to `multiple_choice`, persistence + concept tagging
  - story: SRC-3
  - depends-on: T14
  - parallel-group: —
  - wire-acceptance: xUnit spec
    `api/api.Tests/Features/Generation/GenerateMcQuestions.spec.cs` covers
    SRC-3 AC1, AC2 (kind in allowed set), AC3 (atomic persistence) through
    the orchestrator.

- [ ] **T16** — Two-pass orchestrator + transactional persistence; wired into
      `POST /sources`; response shape adds concepts and questions
  - story: SRC-1, SRC-2, SRC-3
  - depends-on: T15, T10
  - parallel-group: —
  - wire-acceptance: The end-to-end spec
    `api/api.Tests/Features/Sources/CreateSourceWithGeneration.spec.cs`
    (provided in this plan as the headline spec) drives `POST /sources` with
    a faked Anthropic adapter and asserts a single transaction produced
    source + concepts + MC questions.

- [ ] **T17** — Coverage gap auto-retry: detect uncovered concepts, one
      additional Anthropic call for those concepts only
  - story: SRC-4
  - depends-on: T16
  - parallel-group: —
  - wire-acceptance: Spec
    `api/api.Tests/Features/Sources/SourceCoverage.spec.cs` (in this plan)
    covers SRC-4 AC1 (retry fires exactly once) and AC2 (`uncovered_concepts`
    surfaced after a stubborn gap).

- [ ] **T18** — AI failure handling: `ai_unavailable` (502) on transport/5xx,
      `ai_invalid_response` (502) after one schema retry
  - story: SRC-5, CC-1
  - depends-on: T17
  - parallel-group: —
  - wire-acceptance: Spec
    `api/api.Tests/Features/Sources/AiFailureHandling.spec.cs` covers SRC-5
    AC1 and AC2 through the orchestrator with a misbehaving fake adapter;
    asserts no `sources` row is created on either failure path.

- [ ] **T19** — Add `cloze` and `open_recall` to `QuestionGenerator`'s allowed
      kinds; the prompt picks per concept
  - story: SRC-3
  - depends-on: T18
  - parallel-group: —
  - wire-acceptance: Spec
    `api/api.Tests/Features/Generation/GenerateMixedQuestions.spec.cs`
    asserts at least one of each kind across a fixture passage.

- [ ] **T20** — Angular: staged progress UI for generation (`extracting
      concepts…` → `writing questions…` → done)
  - story: SRC-1, SRC-2, SRC-3
  - depends-on: T16, T12
  - parallel-group: —
  - wire-acceptance: Jest spec
    `web/src/app/features/sources/create-source-progress.spec.ts` asserts
    the staged labels render during the synchronous request and the result
    renders on success.

## Phase 4 — Review (SM-2)

- [ ] **T21** — Migration: `record_review` plpgsql function (4-grade SM-2)
  - story: REV-2
  - depends-on: T09
  - parallel-group: G-data
  - wire-acceptance: xUnit spec
    `api/api.Tests/Features/Reviews/RecordReview.spec.cs` (in this plan)
    calls the function directly via the same `AppDbContext` connection used
    in production, covering REV-2 AC1 (again), AC2 (good from 0), AC3
    (multiply by ease), AC4 (`next_review_at`).

- [ ] **T22** — `GET /reviews/due` endpoint (default cap 20, oldest-due first,
      owned-by-me)
  - story: REV-1, AUTH-4
  - depends-on: T21, T16
  - parallel-group: —
  - wire-acceptance: Spec
    `api/api.Tests/Features/Reviews/DueQuestions.spec.cs` covers REV-1 AC1
    (ordering + cap) and AC2 (new question due immediately).

- [ ] **T23** — `POST /reviews/answer` endpoint calls `record_review`; rejects
      another-user question with 404
  - story: REV-2, AUTH-4
  - depends-on: T22
  - parallel-group: —
  - wire-acceptance: Spec
    `api/api.Tests/Features/Reviews/AnswerEndpoint.spec.cs` asserts the
    endpoint returns the row from `record_review` and covers REV-2 AC5
    (other-user → 404, no row mutated).

- [ ] **T24** — Angular: review session loop (fetch due, present cards, capture
      grade, advance)
  - story: REV-1, REV-2
  - depends-on: T23, T20
  - parallel-group: —
  - wire-acceptance: Jest spec
    `web/src/app/features/reviews/review-session.spec.ts` drives the loop:
    asserts due fetch on entry, one answer call per submit, advance to next
    card.

- [ ] **T25** — MC card UI component (auto-check + four grade buttons)
  - story: REV-3
  - depends-on: T24
  - parallel-group: G-cards
  - wire-acceptance: Jest spec
    `web/src/app/features/reviews/cards/mc-card.spec.ts` covers REV-3
    AC1, AC2 (auto-check unlocks buttons), AC3 (one POST per grade).

- [ ] **T26** — Cloze card UI component (hide blanks, reveal unlocks grading)
  - story: REV-4
  - depends-on: T24
  - parallel-group: G-cards
  - wire-acceptance: Jest spec
    `web/src/app/features/reviews/cards/cloze-card.spec.ts` covers REV-4 AC1, AC2.

- [ ] **T27** — Open-recall card UI component (hide answer, reveal unlocks
      grading)
  - story: REV-5
  - depends-on: T24
  - parallel-group: G-cards
  - wire-acceptance: Jest spec
    `web/src/app/features/reviews/cards/open-recall-card.spec.ts` covers
    REV-5 AC1, AC2.

- [ ] **T28** — Wire MC reviews end-to-end through the deployed local stack
      (first-demo milestone)
  - story: SRC-1, SRC-3, REV-1, REV-2, REV-3
  - depends-on: T25
  - parallel-group: —
  - wire-acceptance: A scripted end-to-end run (`scripts/demo.ps1`) starts
    the API and the SPA locally, signs in via stubbed Google, pastes a fixed
    passage, generates, reviews one MC card with `good`, and asserts the
    server-rendered `next_review_at` shifted by one day. The script's exit
    code is the gate. **This is the first shippable slice.**

## Phase 5 — Browse polish & coverage map

- [ ] **T29** — Backend: per-concept question counts + `uncovered_concepts`
      computed live on `GET /sources` and `GET /sources/{id}`
  - story: MGM-1, MGM-2
  - depends-on: T16, T11
  - parallel-group: —
  - wire-acceptance: Spec
    `api/api.Tests/Features/Sources/CoverageMap.spec.cs` asserts the array
    is empty when every concept has a question and non-empty otherwise.

- [ ] **T30** — Angular: source detail page renders concepts and ✓/✗ coverage
      map
  - story: MGM-2
  - depends-on: T29, T20
  - parallel-group: —
  - wire-acceptance: Jest spec
    `web/src/app/features/sources/source-detail.spec.ts` asserts the
    coverage list reflects the response and uncovered concepts visibly differ.

## Phase 6 — Edit & delete

- [ ] **T31** — `PATCH /sources/{id}` + `DELETE /sources/{id}` (cascade verified)
  - story: MGM-3, MGM-4
  - depends-on: T11
  - parallel-group: G-edit
  - wire-acceptance: Spec
    `api/api.Tests/Features/Sources/EditAndDeleteSource.spec.cs` covers
    MGM-3 AC1 (no regeneration) and MGM-4 AC1 (full cascade including
    `user_questions`).

- [ ] **T32** — `PATCH /questions/{id}` + `DELETE /questions/{id}` (review
      state cleaned up)
  - story: MGM-5, MGM-6
  - depends-on: T11, T21
  - parallel-group: G-edit
  - wire-acceptance: Spec
    `api/api.Tests/Features/Questions/EditAndDeleteQuestion.spec.cs` covers
    MGM-5 AC1 (kind-validated body) and MGM-6 AC1 (`user_questions` removed).

- [ ] **T33** — Angular: edit/delete affordances on source detail and question
      cards with confirmation
  - story: MGM-3, MGM-4, MGM-5, MGM-6
  - depends-on: T31, T32, T30
  - parallel-group: —
  - wire-acceptance: Jest spec
    `web/src/app/features/sources/source-detail-edit.spec.ts` exercises the
    edit and delete flows against `HttpTestingController`.

## Phase 7 — Cross-cutting hardening

- [ ] **T34** — Centralized error middleware mapping known exceptions to the
      stable `{ code, message }` shape; CORS named policy
  - story: CC-1
  - depends-on: T18
  - parallel-group: —
  - wire-acceptance: Spec
    `api/api.Tests/Features/CrossCutting/ErrorShape.spec.cs` asserts every
    documented `code` is produced on its canonical failure and that the
    CORS preflight succeeds from the local Angular origin only.

## Phase 8 — Deploy

- [ ] **T35** — Multi-stage `api/Dockerfile`; Render service config; env vars
      documented in `docs/DEPLOY.md`
  - story: DEP-1
  - depends-on: T28, T34
  - parallel-group: G-deploy
  - wire-acceptance: A scripted post-deploy probe
    (`scripts/probe-render.ps1`) hits the public `GET /health` and asserts
    `200`. Exit code is the gate (DEP-1 AC1).

- [ ] **T36** — Vercel project for `web/` (root dir, output, ignored build
      step), env var for API base URL
  - story: DEP-2
  - depends-on: T28, T34
  - parallel-group: G-deploy
  - wire-acceptance: A scripted post-deploy probe
    (`scripts/probe-vercel.ps1`) loads the public sign-in page and asserts
    a 200 with the API base URL embedded in the bundle (DEP-2 AC1
    automated portion).

- [ ] **T37** — End-to-end smoke against deployed URLs
  - story: DEP-1, DEP-2, AUTH-1, SRC-1, REV-1, REV-2
  - depends-on: T35, T36
  - parallel-group: —
  - wire-acceptance: `scripts/smoke-deployed.ps1` signs in (stubbed Google),
    creates a source, reviews one card on the deployed stack; exit code is
    the gate.

---

## Parallel groups

| Group | Tasks | Notes |
|---|---|---|
| `G-skeleton` | T02, T03 | API and SPA skeletons share no state once T01 lands |
| `G-data` | T09, T13 | Schema migration and the Anthropic wrapper don't touch each other |
| `G-cards` | T25, T26, T27 | The three card components are independent under one parent loop (T24) |
| `G-edit` | T31, T32 | Source-edit and question-edit endpoints share no code path |
| `G-deploy` | T35, T36 | Render and Vercel deployments are independent |

## Sequencing decisions worth recording

- **T17 (gap retry) blocks T18 (failure handling).** The auto-retry path uses
  the same orchestrator hooks as the schema-retry path; building T18 first
  would require throwing the retry plumbing away.
- **T19 (cloze + open_recall generation) follows the MC-only path, T15.**
  Validating the AI quality bar on one kind first keeps the prompt iteration
  cheap; expanding to three kinds once one works is a small diff.
- **T28 is the gate for the v1 demo.** Phases 5–8 are all post-demo polish.
  Anything that can't ship in the first slice has been pushed below T28.
- **`G-deploy` runs last on purpose.** Free-tier Render cold starts and
  Neon connection ceilings are easier to debug once the spec suite already
  proves the binary works locally.

---

## Specs index (those generated in this `/plan` run)

The headline spec per epic is created as part of this plan. The rest are
authored per-task during `/build-loop` (each task's `wire-acceptance` line
names the spec file it expects).

| Spec file | Story | Phase |
|---|---|---|
| `api/api.Tests/Features/Auth/SignInWithGoogle.spec.cs` | AUTH-1 | 1 |
| `api/api.Tests/Features/Sources/CreateSource.spec.cs` | SRC-1 | 2 |
| `api/api.Tests/Features/Sources/SourceCoverage.spec.cs` | SRC-4 | 3 |
| `api/api.Tests/Features/Reviews/RecordReview.spec.cs` | REV-2 | 4 |
| `web/src/app/features/sources/create-source.spec.ts` | SRC-1 | 2 |
| `web/src/app/features/reviews/cards/mc-card.spec.ts` | REV-3 | 4 |

These six are red by construction (no project, no code yet) and will be
green at the gate of their owning task.

---

*Suggested next: `/build-loop docs/PLAN.md` — specs are in place and red.*
