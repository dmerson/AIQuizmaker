# 📋 Project Brief — QuizMaker (working title)

> Owned by `/explore`. This is the **problem space**: what we're building and
> why, including what we don't know yet. Architecture, schema, and tech
> choices belong to `/design`, not here.
>
> Last updated: 2026-06-17

## Problem

Learning a lot of material from text is hard to make stick. You read something,
feel like you understand it, and then lose most of it within a few days. Passive
reading gives the *feeling* of knowing without the retention. Today there's no
system that turns what you read into durable memory, so the same material has to
be re-read again and again instead of being learned once and reinforced on a
schedule.

## Who it's for

You first, as a real daily-use learner who needs to absorb a steady stream of
text. The application is built multi-user from day one (accounts, per-user
content and review history), so it's a credible product for other learners
later, even though you are the only user in v1.

It is **not** for collaborative teams or the general public yet. No shared
decks, no public library.

## Goals

Take a chunk of text, use AI to generate knowledge questions from it, and serve
those questions back on an adaptive spaced-repetition schedule so the material
actually lands.

Two goals carry equal weight:

1. **Real learning value.** You use it for genuine studying and your retention
   improves.
2. **Interview showcase.** It stands up as a polished portfolio piece that
   demonstrates .NET 10 minimal APIs, Angular, PostgreSQL, AI integration, and
   Google auth, all deployed live on free tiers.

## Success

- You reach for it regularly to study real material, and questions you've
  reviewed come back correctly over time (review accuracy trends up).
- Generated questions show **good coverage of the source material**: the
  important concepts in a passage are actually tested, not just the easy or
  surface-level ones. This is the concrete bar for "good question quality," and
  since quality is the top risk, it's the thing to validate first.
- The project is deployed, the code is clean and readable, and there's a clear
  architecture story to walk an interviewer through.

## Scope

### In (v1)

- Paste raw text as the source material.
- AI generates a **mix** of question types chosen to fit the content:
  multiple choice, cloze (fill-in-the-blank), and open recall.
- Take quizzes against the generated questions.
- **Adaptive spaced repetition**: a correct answer pushes the next review
  further out; a wrong answer brings it back soon (SM-2 / Anki style). This is
  the behavioral heart of "maximum learning."
- Multi-user-ready foundation: accounts, per-user question sets, per-user
  review history and scheduling state.

### Out (deferred, not rejected)

- **Document upload** (PDF / Word). v1 is paste-text only.
- **Shared or collaborative decks.** No sharing question sets between users.
- **Public deck library / marketplace.** No browsing or importing others'
  published sets.
- **Native mobile app.** Web only for v1. A Maui mobile client is a *future
  maybe* (see roadmap note below), not a v1 deliverable.

## Constraints

- **Learning-paced, no hard deadline.** The real point is mastering the stack,
  so doing it properly beats shipping fast. (This is a tradeoff order, not a
  license to cut corners.)
- **Everything deploys free** per `you/tech.md`: .NET 10 Web API on Render,
  Angular on Vercel, PostgreSQL on Neon, Google OAuth via ASP.NET Core Identity
  issuing a JWT to the SPA.

## Roadmap note (informs /design)

Because a Maui mobile client is a plausible future, the API should be a clean,
client-agnostic JSON API that both the Angular SPA and a later mobile app can
consume off the same endpoints and the same JWT auth. Worth keeping in mind when
the boundaries get drawn in `/design`, even though no mobile work happens in v1.

## Open questions

*All three opened here were resolved in `/design` on 2026-06-17. See
`docs/ARCHITECTURE.md` and `docs/MEMORY.md` for details.*

- ~~**AI provider and integration shape.**~~ → Anthropic Claude API, structured
  tool use with JSON schemas.
- ~~**How coverage is measured in practice.**~~ → Two-pass generation: AI
  extracts concepts first, then writes questions tagged with concept; server
  validates every concept has ≥1 question and the UI surfaces any miss.
- ~~**Spaced-repetition algorithm specifics.**~~ → Classic SM-2 with four
  grades (Again / Hard / Good / Easy), implemented as a `plpgsql` function.

## Riskiest unknowns

1. **AI question quality (top risk).** Whether the AI reliably produces
   accurate, non-trivial questions with good coverage from arbitrary pasted
   text. If this is weak, nothing else matters. The choice to generate a *mix*
   of formats (multiple choice, cloze, open recall) is the richest option and
   also raises the bar, since quality now has to hold across all three formats.
   Validate this early, before building out scheduling and polish.
2. **Adaptive scheduling correctness.** Getting the interval logic right so
   review timing genuinely aids retention rather than just feeling busy.

---

*Next: `/design` to decide how to build it (data model, AI integration,
scheduling algorithm). Re-run `/explore` first if any open question above needs
closing before design.*
