# 🏗️ Architecture

> **Owned by `/design`.** Do not edit outside a `/design` run.
> Last updated: 2026-06-17

Read this with `docs/PROJECT.md` in mind. Every decision is judged against
*"when this changes, how big is the diff?"* — small, local, boring is the goal.

---

## 🧩 Components

```
┌────────────────────────┐        ┌────────────────────────┐
│  web/ (Angular SPA)    │  HTTPS │  api/ (.NET 10 Web API)│
│  - standalone comps    │ ─────► │  - minimal APIs        │
│  - inject()            │  JWT   │  - EF Core + Npgsql    │
│  - HttpClient          │ ◄───── │  - ASP.NET Identity    │
└────────────────────────┘        └───────────┬────────────┘
                                              │
                              ┌───────────────┼──────────────┐
                              ▼               ▼              ▼
                      ┌──────────────┐ ┌────────────┐ ┌──────────────┐
                      │ PostgreSQL   │ │ Google     │ │ Anthropic    │
                      │ (Neon)       │ │ OAuth      │ │ Claude API   │
                      └──────────────┘ └────────────┘ └──────────────┘
```

**Boundaries.** Two deployable units, kept independent on purpose:

- **`web/` (Angular SPA)** — UI only. Holds an access JWT in memory + a
  refresh token in an HttpOnly cookie. No business logic; it consumes a JSON
  API and renders.
- **`api/` (.NET 10 Web API)** — the entire backend. The same JSON endpoints
  serve the Angular SPA today and a future Maui mobile client tomorrow. No
  client-specific code in the API.

**Inside `api/`,** module boundaries (folders under `Endpoints/`, mirrored by
folders under `Models/` and `Services/`):

- `Auth` — Google sign-in callback, JWT issue, refresh-token rotation.
- `Sources` — accept pasted text, kick off generation, list sources.
- `Generation` — Anthropic client, two-step pipeline (concepts → questions),
  persistence. Cleanly isolated so the AI provider is replaceable later.
- `Questions` — read questions, edit, delete.
- `Reviews` — the SM-2 scheduler: what's due, record an answer, advance state.

Each module owns its endpoints, its DTOs, and its service. Cross-module
calls go through services, never directly into another module's endpoints.

## 🔄 Data flow

### A. Generate questions from pasted text

```
[paste text]
   │
   ▼ POST /sources  { text }                   (sync; spinner up)
[api: Sources]
   │  insert source row
   ▼ call Generation.Run(sourceId)
[api: Generation]
   │  pass 1 → Claude: extract concepts        (tool: ReturnConcepts)
   │  pass 2 → Claude: write questions          (tool: ReturnQuestions, tagged
   │                                            with concept_id)
   │  persist concepts + questions in one tx
   ▼
[POST returns 200 with source + concepts + questions]
   │
   ▼ Angular renders coverage map (concepts ✓ tested, ✗ not)
```

Synchronous on purpose for v1 — keeps the topology simple (no job table, no
worker). User-perceived 10–30s wait is covered by a staged progress UI
("extracting concepts… writing questions…").

### B. Review session

```
GET /reviews/due           → questions whose next_review_at ≤ now()
                              ordered by next_review_at asc, capped (e.g. 20)
POST /reviews/answer       → { question_id, grade }   grade ∈ {Again,Hard,Good,Easy}
                              SM-2 plpgsql function updates the user_question row
                              returns next_review_at + the user_question state
```

Scheduling state lives on `user_question` (per-user, per-question), not on
the question itself — so the same question could later be shared between
users without rewriting the schema.

## 💾 Data model

PostgreSQL on Neon. Conventions follow the `postgres-dba` skill: `snake_case`,
`id serial primary key`, `NOT NULL` FKs with explicit `ON DELETE`, enums for
small stable sets, `timestamptz` everywhere, `text` not `varchar(n)`, and
`jsonb` for audit/document payloads.

EF Core is **code-first with `UseNpgsql`** and migrations checked into the
repo. The schema below is the source of truth; EF entities mirror it.

```
users ──┐
        ├── sources ── concepts
        │      └────── questions ── user_questions  (per-user SR state)
        └── refresh_tokens
```

### Enums

```sql
create type question_kind   as enum ('multiple_choice', 'cloze', 'open_recall');
create type review_grade    as enum ('again', 'hard', 'good', 'easy');
```

### Tables (DDL sketch — final migrations live under `api/Data/Migrations`)

```sql
create table users (
  id           serial primary key,
  google_sub   text not null unique,            -- Google subject id
  email        text not null unique,
  display_name text not null,
  created_at   timestamptz not null default now()
);

create table refresh_tokens (
  id          serial primary key,
  user_id     int  not null references users(id) on delete cascade,
  token_hash  text not null unique,             -- store hash, not the token
  issued_at   timestamptz not null default now(),
  expires_at  timestamptz not null,
  revoked_at  timestamptz                       -- nullable-fk: rotation, not deletion
);

create table sources (
  id          serial primary key,
  user_id     int  not null references users(id) on delete cascade,
  title       text not null,                    -- AI-suggested, user-editable
  body        text not null,                    -- the raw pasted passage
  generation  jsonb not null default '{}'::jsonb, -- audit: prompt, raw response, model, tokens
  created_at  timestamptz not null default now()
);
create index sources_user_id_idx on sources(user_id);

create table concepts (
  id         serial primary key,
  source_id  int  not null references sources(id) on delete cascade,
  label      text not null,                     -- short concept name from pass 1
  summary    text not null,                     -- one-sentence description
  ordinal    int  not null                      -- display order from the AI
);
create index concepts_source_id_idx on concepts(source_id);

create table questions (
  id          serial primary key,
  source_id   int           not null references sources(id)  on delete cascade,
  concept_id  int           not null references concepts(id) on delete cascade,
  kind        question_kind not null,
  prompt      text          not null,
  -- kind-specific payload: choices+answer for MC, cloze segments, expected answer for open recall
  body        jsonb         not null,
  created_at  timestamptz   not null default now()
);
create index questions_source_id_idx  on questions(source_id);
create index questions_concept_id_idx on questions(concept_id);

-- Per-user SM-2 state. One row per (user, question).
create table user_questions (
  user_id          int not null references users(id)     on delete cascade,
  question_id      int not null references questions(id) on delete cascade,
  ease_factor      real not null default 2.5             -- SM-2 EF
    check (ease_factor >= 1.3),
  interval_days    int  not null default 0,
  repetitions      int  not null default 0,
  lapses           int  not null default 0,
  last_reviewed_at timestamptz,                          -- nullable-fk: null = never reviewed
  next_review_at   timestamptz not null default now(),
  primary key (user_id, question_id)
);
create index user_questions_due_idx on user_questions(user_id, next_review_at);
```

### JSONB shapes (validated by `CHECK` constraints in migrations)

```jsonc
// questions.body  — discriminated by questions.kind
// multiple_choice
{ "choices": ["...","...","...","..."], "answer_index": 2 }
// cloze
{ "segments": [ {"text":"The "}, {"blank":"mitochondria"}, {"text":" is the powerhouse..."} ] }
// open_recall
{ "expected_answer": "…", "grading_notes": "…" }

// sources.generation — audit record
{ "model": "claude-haiku-4-5-20251001",
  "concepts_call":  { "input_tokens": 412, "output_tokens": 188 },
  "questions_call": { "input_tokens": 612, "output_tokens": 940 },
  "raw_concepts":  [ /* model output */ ],
  "raw_questions": [ /* model output */ ] }
```

### plpgsql: the SM-2 step

Per the `postgres-dba` skill, multi-row/multi-table business rules live in
functions. Scheduling fits exactly: the math is set-based, integrity-critical,
and must be identical regardless of which endpoint calls it.

```sql
-- Apply one SM-2 grade to (user_id, question_id), return new state.
create or replace function record_review(
  p_user_id     int,
  p_question_id int,
  p_grade       review_grade
) returns user_questions
language plpgsql as $$ /* … SM-2 update, returns the new row … */ $$;
```

The endpoint is then a thin pass-through: validate the JWT, call the function,
return the row.

## 🤖 AI integration

**Provider:** Anthropic Claude API. Model is a config value, defaulting to
`claude-haiku-4-5-20251001` for cost; switch to `claude-sonnet-4-6` if quality
demands it. Key lives in env var `ANTHROPIC_API_KEY`; never committed.

**Contract:** structured tool use, not freeform parsing. The API defines two
tools the model is required to call.

```
Tool 1 — ReturnConcepts(concepts: { label: str, summary: str }[])
   • Input: the source text.
   • System prompt: "Identify the key concepts a learner must understand
     from this passage. Cover the whole passage; do not skip surface concepts."

Tool 2 — ReturnQuestions(questions: {
           concept_label: str,
           kind: 'multiple_choice'|'cloze'|'open_recall',
           prompt: str,
           body: <discriminated by kind, matching schema above>
         }[])
   • Input: the source text + the concepts from pass 1.
   • System prompt: "Write one question per concept by default; pick the
     question kind that best tests that concept. Cover every concept."
```

Two passes give us the **coverage map** the brief calls for: every concept
from pass 1 must be referenced by at least one question in pass 2, and the
UI surfaces any miss.

**Why two passes, not one.** A single prompt that says "extract concepts and
write questions and tag them" routinely skips concepts. Splitting forces the
model to commit to a concept list before writing questions, and the API can
validate coverage server-side after pass 2 (fail loudly if a concept has zero
questions; offer a "fill the gap" retry).

**Module isolation.** All Anthropic specifics — the SDK calls, tool
definitions, retries, token accounting — live in `Endpoints/Generation/`.
The rest of the API knows only about `IQuestionGenerator.GenerateAsync(source)`
returning a typed result. Swapping providers later is one folder.

## 🔐 Auth & trust boundaries

- **Sign-in:** ASP.NET Core Identity + `AddGoogle(...)`. The browser hits
  `/auth/google` → Google → callback `/auth/google/callback` → API mints an
  access JWT (15 min) and an opaque refresh token (rotated on every use).
- **Storage on the client:** access JWT in memory; refresh token in an
  HttpOnly, Secure, SameSite=Strict cookie. Never in `localStorage`.
- **Refresh:** `POST /auth/refresh` reads the cookie, rotates the token
  (revokes the old row, issues a new one), returns a new access JWT.
- **All `/api/*` endpoints except `/auth/*` require a valid JWT.**
- **Trust boundary:** Anthropic and Google are external; the Postgres DB is
  trusted. Source text is user-supplied and must be length-checked (sane upper
  bound, e.g. 50KB) before being sent to Claude.

## ⚡ Sync vs async

- Generation is **synchronous** in v1 (the POST waits 10–30s). Angular shows a
  staged spinner. No job table, no worker.
- Reviews are trivially synchronous (single DB call).
- If generation latency becomes a problem (or Render's request timeout bites),
  promote to a job table + background hosted service. The DB schema doesn't
  change; only `Endpoints/Generation/` does. That's the "small diff" target.

## 🌐 Non-functionals

- **Scale (v1).** Single user; up to maybe a thousand questions and a few
  hundred reviews a day. Indexes on `(user_id, next_review_at)` and
  `(source_id)` are enough. Premature partitioning is YAGNI.
- **Latency.** Reviews must feel instant (<100ms server time). Generation is
  AI-bound and gated by spinner; just don't add gratuitous DB roundtrips.
- **Cost ceiling.** Free tiers across the board: Render (api), Vercel (web),
  Neon (db). Anthropic is pay-per-token; budget by capping input length and
  defaulting to Haiku. Flag any feature that would break the free deploy.
- **Cold starts.** Render free spins down after 15min idle; first request
  takes ~1min to wake. Acceptable for a personal/demo app; document it.

## 🛑 Out of scope (mirrors PROJECT.md, repeated so /plan sees it)

- Document upload (PDF / Word)
- Shared / collaborative decks (no deck entity in v1)
- Public deck library
- Native mobile (Maui) — API kept client-agnostic for it; no client built

## 🧭 Key decisions (with rejected alternatives)

| Decision | Chose | Rejected | Why |
|---|---|---|---|
| Question organization | **Source → concepts → questions, no decks** | User-defined decks; tags | YAGNI for single-user v1. Decks can be added later as a parent of `sources`. |
| Question generation flow | **Synchronous + spinner** | Async w/ polling; SignalR push | No job infra in v1; one moving part is enough. Promote later if needed. |
| Source storage | **Store raw `body` + `jsonb` `generation` audit** | Hash-and-discard | Regeneration, audit, and "show me the source" all need the original. JSONB audit makes quality debugging cheap. |
| AI provider | **Anthropic Claude (Haiku default)** | OpenAI; local Ollama; pluggable | Matches the toolkit; cheap and fast for this workload. Single-provider for v1, isolated in one folder so swap is local. |
| AI contract | **Structured tool use w/ JSON schemas** | Freeform JSON in a prompt; markdown parsing | Reliability. Strong typing into C# DTOs. Testable. |
| Coverage measurement | **Two-pass: extract concepts, then questions tagged with concept** | One-pass generate+tag; user thumbs-up only; defer | Gives an observable, falsifiable coverage map server-side. Costs one extra small call. |
| Scheduling algorithm | **Classic SM-2 with 4-grade input** | Two-button; FSRS | Battle-tested, well-known in interviews, easy to express as one plpgsql function. |
| Scheduling state location | **`user_questions` (per-user, per-question)** | On `questions` itself | Keeps the door open to shared questions without a schema rewrite. |
| Auth lifecycle | **15-min access JWT + rotated refresh token** | Long-lived JWT; defer | Secure default; the better interview story; modest extra build. |
| Sync seams | **All sync; one DB; one external AI call** | Eventing/queues | Single user, single dyno, no events worth subscribing to. |

---

*Suggested next: `/plan` to slice this into stories and tasks.*
