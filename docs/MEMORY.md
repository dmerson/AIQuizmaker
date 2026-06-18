# 🧠 Memory

The project's decision log. Append a dated entry whenever a decision is made.
Curated by `/document`. Distinct from the `~/.claude` memory system.

## Phase entries

### [2026-06-17] /explore — Project is QuizMaker, an AI spaced-repetition quiz maker
- **Decision:** Build a tool that turns pasted text into AI-generated knowledge
  questions, served back on an adaptive spaced-repetition schedule.
- **Why:** Solves the real problem of retaining a lot of material from text;
  passive reading doesn't stick.

### [2026-06-17] /explore — Multi-user-ready from day one, single user in v1
- **Why:** You're the only v1 user, but a user/account-based data model keeps it
  a credible multi-user product later and makes a stronger interview showcase.
- **Reconsider when:** Never planning to open it to other users.

### [2026-06-17] /explore — Equal weight: real learning value and interview showcase
- **Why:** It must genuinely improve your retention AND stand up as a polished,
  deployed portfolio piece for .NET 10 / Angular / Postgres / AI / auth.

### [2026-06-17] /explore — MVP line: paste text → AI questions → adaptive scheduling
- **Why:** Spaced repetition is the core pitch, so adaptive scheduling is in v1.
  Document upload is deferred to keep the first build focused.

### [2026-06-17] /explore — Question types are an AI-chosen mix (MC, cloze, open recall)
- **Why:** Richest learning value. Tradeoff: raises the AI-quality bar since
  "good coverage" must hold across all three formats. Quality is the top risk to
  validate first.

### [2026-06-17] /explore — Scheduling is adaptive (SM-2 / Anki style), not a fixed ladder
- **Why:** Performance-responsive intervals are what actually drive
  spaced-repetition gains. Exact algorithm parameters deferred to /design.

### [2026-06-17] /explore — "Good question quality" defined as good coverage of the material
- **Why:** Gives an observable bar for the top risk: generated questions should
  test the important concepts in a passage, not just surface-level ones.

### [2026-06-17] /explore — Out of scope for v1: doc upload, shared decks, public library, native mobile
- **Why:** Keeps the first build focused. Native mobile (a Maui client) is a
  future maybe, so the API should stay a clean client-agnostic JSON API that a
  later mobile app can share. Deferred, not rejected.

### [2026-06-17] /design — AI provider is Anthropic Claude API; default model claude-haiku-4-5
- **Why:** Cheap, fast, well-supported tool-use API. Matches the toolkit.
  Model is a config value so it can be swapped to Sonnet without code change.
- **Rejected:** OpenAI (no persistent free tier); local Ollama (can't host
  free on Render); pluggable provider interface (YAGNI for v1 — isolated in
  one folder is enough).

### [2026-06-17] /design — AI contract is structured tool use with JSON schemas
- **Why:** Reliable parsing, strong C# typing, testable. The model is forced
  into a typed shape.
- **Rejected:** Freeform "return JSON" prompts (fragile); markdown
  post-processing (worst of both worlds).

### [2026-06-17] /design — Two-pass generation: extract concepts, then write questions tagged with concept
- **Why:** Gives an observable, server-side coverage check (the v1 quality
  bar). Splitting the prompt forces the model to commit to a concept list
  before writing questions; missing concepts get one automatic "fill the
  gap" retry. Costs one extra small call.
- **Rejected:** Single-pass generate-and-tag (model skips concepts);
  user-thumbs-up only (no observable bar); defer (leaves top risk
  unvalidated).

### [2026-06-17] /design — Spaced repetition is classic SM-2 with four-button input
- **Why:** Battle-tested, the recognizable "real spaced repetition" story
  for interviews, easy to express as one plpgsql function.
- **Rejected:** Two-button simplified SM-2 (loses ease-factor signal);
  FSRS (bigger lift, less name recognition).

### [2026-06-17] /design — Scheduling state lives on user_questions (per-user, per-question), not on questions
- **Why:** Keeps the door open to shared questions later without a schema
  rewrite. Matches the "multi-user-ready from day one" stance.
- **Rejected:** Putting SR state on the question itself (precludes sharing).

### [2026-06-17] /design — Organization is source → concepts → questions, no decks in v1
- **Why:** YAGNI for single-user v1 with no sharing. Decks can be added
  later as a parent of sources without disturbing the rest of the schema.
- **Rejected:** User-defined decks (extra plumbing for no v1 user need);
  tags (tag-soup risk).

### [2026-06-17] /design — Generation is synchronous in v1 (POST waits, UI shows staged spinner)
- **Why:** No job table, no worker, one moving part. Promotion to async
  later only touches Endpoints/Generation/ — the DB schema doesn't change.
- **Rejected:** Job + polling (overkill for v1); SignalR/SSE push (Render
  free tier is flaky with WebSockets).

### [2026-06-17] /design — Sources store the raw body plus a JSONB generation audit
- **Why:** Regeneration, "show me the source," and quality debugging all
  need the original text and the AI exchange. Fits the postgres-dba JSONB
  document-store pattern.
- **Rejected:** Hash-and-discard (breaks regeneration and audit).

### [2026-06-17] /design — Auth is 15-min access JWT + rotated refresh token in HttpOnly cookie
- **Why:** Secure default, the better interview story. Access JWT in
  memory, refresh token cookie is HttpOnly+Secure+SameSite=Strict.
- **Rejected:** Long-lived JWT with no refresh (weaker on token leak);
  defer (small-but-pervasive auth decisions should be made up front).

### [2026-06-17] /design — Two deployable units (web/ SPA + api/ JSON API), API is client-agnostic
- **Why:** The roadmap note in PROJECT.md: a future Maui client must be able
  to use the same endpoints with the same JWT auth. Forces clean boundaries
  now even though only Angular consumes them in v1.

### [2026-06-17] /plan — First shippable slice: T01–T28 (paste → MC question → one review)
- **Why:** Smallest demoable thing that proves the whole stack end to end —
  auth + persistence + AI integration + SM-2 + UI. Cloze, open-recall,
  edit/delete, coverage UI, and deploy are all post-demo polish, pushed
  below T28 so the demo gate is unambiguous.

### [2026-06-17] /plan — MC-only generation first (T15), full kind mix later (T19)
- **Why:** Validating the AI quality bar on one kind is cheap; expanding to
  three kinds once one works is a small diff in QuestionGenerator and its
  spec. Doing all three at once couples prompt-iteration cycles together.

### [2026-06-17] /plan — Gap-retry (T17) blocks AI failure handling (T18)
- **Why:** Both paths use the same orchestrator retry hooks. Building T18
  first would force throwing the retry plumbing away when T17 lands.

### [2026-06-17] /plan — Deploy phase (G-deploy: T35, T36) runs last on purpose
- **Why:** Render cold starts and Neon connection ceilings are easier to
  debug once the spec suite already proves the binary works locally. Avoids
  conflating "code is wrong" with "free tier is being weird."

### [2026-06-17] /plan — bdd-specs skill translated, not skipped: xUnit for API, Jest for web
- **Why:** The bdd-specs skill emits TypeScript only (Bun:test or Jest).
  The project is .NET 10 + Angular, so the skill's Feature/Scenario/
  Specification shape is preserved but the API specs use xUnit with
  WebApplicationFactory<Program> — the .NET analog of "drive the production
  export, inject fake adapters at the boundary." Skipping the skill would
  lose the structural discipline (one assertion per spec, happy first,
  sad segregated) that matters more than the runner.

### [2026-06-17] /plan — Defaulted open behavioral parameters
- **Decision:** Refresh-token lifetime = 14 days; reviews-due page size = 20;
  SM-2 ease deltas = Hard −0.15, Good 0, Easy +0.15; source max length =
  50,000 chars; default Anthropic model = claude-haiku-4-5-20251001.
- **Why:** All five were marked "decide in /plan" by SPEC. Picked the
  middle-of-the-band SPEC suggestions to keep the build moving; revisit if
  real use argues for a tweak.

---

## 🔖 Build-loop resume state (read this first after a restart)

### [2026-06-17] /build-loop — PAUSED at T01, pending .NET 10 SDK install
- **Where we are:** git initialized (branch `main`, commit `653d697` =
  scaffold + docs + 6 red specs). Working tree clean. No PLAN.md task built
  yet; all `- [ ]`.
- **Why paused:** Toolchain check found .NET **9** only (9.0.313); tech.md
  hard-rule requires .NET **10**. User is installing the .NET 10 SDK and
  will restart the machine.
- **Toolchain confirmed present:** Node v24.16.0, npm 11.16.0, Angular CLI
  21.2.13, EF tools 9.x (will need 10.x with the SDK). psql client absent
  (fine — Neon is remote, EF connects via Npgsql).
- **Neon DB string:** stored locally in the gitignored `.env` at repo root
  (verified ignored via `git check-ignore`). Direct (non-pooled) host. NOT
  committed. At T04 it moves into `dotnet user-secrets` as
  `ConnectionStrings:Default` and `.env` can be deleted.
- **To resume:** open a fresh terminal, run `dotnet --list-sdks`, confirm a
  `10.x` line, then re-run `/build-loop docs/PLAN.md`. It starts at T01
  (no DB needed for T01–T03); pause at T04 to load the connection string
  from `.env` into user-secrets.
