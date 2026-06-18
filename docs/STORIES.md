# 📖 User Stories

> **Owned by `/plan`.** Each story is a vertical slice with INVEST-shaped
> acceptance criteria. Each AC maps 1→1 to a Scenario in the spec files,
> each `Then` to one Specification (one assertion).
>
> Format contract for `bdd-specs` downstream:
> Story → Feature, AC → Scenario, Given/When/Then → arrange/act/assert,
> each distinct Then → its own `it` block.
>
> Roles: **learner** (signed-in human user), **visitor** (signed-out).
> Definition of Ready: SPEC requirement(s) referenced. Definition of Done:
> spec(s) green and the deployed entry point produces the documented side
> effect.

---

## Epic A — Foundations *(enablers, not user stories)*

Foundations have no user role; they're prerequisites the planner sequences.
See `docs/PLAN.md` tasks `T01`–`T05`.

---

## Epic B — Auth

### AUTH-1 — Sign in with Google
*Refs SPEC 1, 2, 3.*

As a **visitor**,
I want to sign in with my Google account,
so that the app can remember me and store my learning data against my identity.

**AC1 — First-time sign-in creates an account**
- Given I have never used the app before
- When I complete the Google OAuth flow
- Then a `users` row exists for my Google `sub`, email, and display name

**AC2 — Returning sign-in reuses my account**
- Given a `users` row already exists for my Google `sub`
- When I sign in again
- Then no new `users` row is created
- Then I am signed in as the same account

### AUTH-2 — Stay signed in across sessions
*Refs SPEC 4, 5.*

As a **learner**,
I want the app to keep me signed in for days at a time,
so that I do not re-authenticate every fifteen minutes.

**AC1 — Successful sign-in issues both tokens**
- Given I have completed sign-in
- When the API responds
- Then the body contains an access JWT
- Then an HttpOnly Secure SameSite=Strict refresh cookie is set

**AC2 — Refreshing rotates the refresh token**
- Given I hold a valid refresh cookie
- When I `POST /auth/refresh`
- Then a new access JWT is returned
- Then a new refresh cookie is set
- Then the previously presented refresh token row is marked revoked

**AC3 — Replaying a revoked refresh token is rejected** *(sad path)*
- Given I hold a refresh token that has been revoked
- When I `POST /auth/refresh`
- Then the response is `401`

### AUTH-3 — Sign out
*Refs SPEC 6.*

As a **learner**,
I want to sign out cleanly,
so that no one with this browser can reuse my session.

**AC1 — Sign-out revokes the current refresh token**
- Given I am signed in
- When I `POST /auth/signout`
- Then the refresh-token row is revoked
- Then the refresh cookie is cleared on the response

### AUTH-4 — My data is mine
*Refs SPEC 7.*

As a **learner**,
I want to be sure no other user can ever read or change my data,
so that I trust the system with my study material.

**AC1 — Unauthenticated requests are rejected**
- Given I have no access JWT
- When I call any `/api/*` endpoint except `/auth/*`
- Then the response is `401`

**AC2 — A JWT for user A cannot reach user B's data** *(sad path)*
- Given a `source` row owned by user B exists
- When user A calls `GET /sources/{B's id}`
- Then the response is `404` (do not leak existence)

---

## Epic C — Source creation & AI generation

### SRC-1 — Paste text and save it as a source
*Refs SPEC 8, 9.*

As a **learner**,
I want to paste a passage and save it,
so that I have a stable record of the material I want to learn from.

**AC1 — Valid text is accepted and persisted**
- Given I am signed in
- When I `POST /sources` with body `{ "text": "<≤50,000 chars>" }`
- Then a `sources` row is created owned by me
- Then the response is `201` with the new source id

**AC2 — Over-limit text is rejected** *(sad path)*
- Given I am signed in
- When I `POST /sources` with text longer than 50,000 characters
- Then the response is `413`
- Then the response body echoes the configured limit

**AC3 — Empty or whitespace-only text is rejected** *(sad path)*
- Given I am signed in
- When I `POST /sources` with text that is empty or whitespace only
- Then the response is `400`

### SRC-2 — The AI extracts the key concepts from my source
*Refs SPEC 10, 11.*

As a **learner**,
I want the system to identify the key concepts in my passage,
so that the questions test what actually matters, not surface details.

**AC1 — Concepts are returned in order**
- Given my source has been accepted
- When the generation pipeline runs
- Then one or more `concepts` rows exist for the source
- Then the response includes the concepts in `ordinal` order

### SRC-3 — The AI writes questions for each concept
*Refs SPEC 10, 11, 13.*

As a **learner**,
I want each concept to be tested by at least one question of an appropriate kind,
so that no important idea slips through.

**AC1 — Every concept has at least one question**
- Given concept extraction returned N concepts
- When question generation completes (including any auto-retry)
- Then every concept has ≥1 question tagged to it

**AC2 — Question kinds are AI-chosen from the allowed set**
- Given questions have been generated
- When I inspect them
- Then every question's `kind` is one of `multiple_choice | cloze | open_recall`

**AC3 — Concepts, questions, and the source persist atomically**
- Given the pipeline succeeds
- When the API returns
- Then the source, concepts, and questions are all visible in a subsequent read
- Then no partial state exists on a mid-pipeline failure (sad path verified in SRC-5)

### SRC-4 — System auto-retries when concepts are uncovered
*Refs SPEC 12, 31.*

As a **learner**,
I want the system to notice when a concept got no questions and try again,
so that the coverage gap is closed before I see the source.

**AC1 — One automatic fill-the-gap retry runs when concepts are uncovered**
- Given pass 2 returned zero questions for at least one concept
- When the pipeline reaches the coverage check
- Then exactly one additional AI call is made for the uncovered concepts only
- Then any new questions produced are persisted with the same source

**AC2 — Remaining gaps after retry are surfaced, not hidden** *(sad path)*
- Given a gap remains after the retry
- When the API returns the source
- Then the source is still saved
- Then the response includes an `uncovered_concepts` array naming the unhealed concepts

### SRC-5 — AI failures fail loudly without losing data
*Refs SPEC 15, 35.*

As a **learner**,
I want a failed AI call to never leave half-built sources behind,
so that I can retry cleanly without cleanup.

**AC1 — Network/5xx from Anthropic produces a stable error**
- Given Anthropic returns a 5xx or network error
- When I `POST /sources`
- Then the response is `502`
- Then the body contains `{ "code": "ai_unavailable" }`
- Then no `sources` row exists for that request

**AC2 — A malformed tool response is retried once, then surfaced**
- Given Anthropic's first response fails schema validation
- When the pipeline retries
- And the retry also fails schema validation
- Then the response is `502`
- Then the body contains `{ "code": "ai_invalid_response" }`
- Then no `sources` row exists for that request

---

## Epic D — Browse & manage

### MGM-1 — See my sources
*Refs SPEC 16.*

As a **learner**,
I want a list of my sources,
so that I can pick one to study or manage.

**AC1 — Listing returns my sources newest-first**
- Given I own three sources with distinct `created_at` values
- When I `GET /sources`
- Then the response lists exactly those three
- Then they are ordered by `created_at` descending
- Then each item includes id, title, created_at, question count, coverage summary

### MGM-2 — View a source with concepts, questions, and coverage map
*Refs SPEC 17, 30, 31.*

As a **learner**,
I want to open a source and see what's in it,
so that I can review what's covered and what's missing.

**AC1 — Source detail returns the full picture**
- Given I own a source with concepts and questions
- When I `GET /sources/{id}`
- Then the response includes the source, its concepts (ordered), and its questions
- Then the response includes a per-concept question count
- Then any concept with zero questions is listed under `uncovered_concepts`

**AC2 — Another user's source returns 404** *(sad path)*
- Given a source owned by another user exists
- When I `GET /sources/{id}` for that id
- Then the response is `404`

### MGM-3 — Edit a source's title and body
*Refs SPEC 18.*

As a **learner**,
I want to fix typos and rename a source,
so that my library stays tidy.

**AC1 — PATCH updates editable fields**
- Given I own a source
- When I `PATCH /sources/{id}` with a new title and body
- Then the row reflects the new values
- Then no regeneration runs (concepts and questions are unchanged)

### MGM-4 — Delete a source
*Refs SPEC 19.*

As a **learner**,
I want to delete a source entirely,
so that obsolete material does not clutter reviews.

**AC1 — Deleting a source cascades**
- Given I own a source with concepts, questions, and review state
- When I `DELETE /sources/{id}`
- Then the source row is gone
- Then its concepts are gone
- Then its questions are gone
- Then any `user_questions` rows for those questions are gone

### MGM-5 — Edit a question
*Refs SPEC 20.*

As a **learner**,
I want to correct or improve a generated question,
so that the question stays a useful test of the concept.

**AC1 — PATCH updates prompt and/or body**
- Given I own a question of a known kind
- When I `PATCH /questions/{id}` with a new prompt or body
- Then the row reflects the new values
- Then the new body validates against the schema for the question's kind

### MGM-6 — Delete a question
*Refs SPEC 21.*

As a **learner**,
I want to drop a bad question,
so that I am not forced to keep reviewing it.

**AC1 — Deleting a question cleans up review state**
- Given I have a question with `user_questions` review state
- When I `DELETE /questions/{id}`
- Then the question row is gone
- Then any `user_questions` row for that question is gone

---

## Epic E — Review (SM-2)

### REV-1 — See what's due to review
*Refs SPEC 22, 23.*

As a **learner**,
I want to see exactly what is due right now,
so that I can study without spinning up my own scheduler.

**AC1 — Due endpoint returns due cards in order**
- Given I have due, future, and overdue questions
- When I `GET /reviews/due`
- Then only questions whose `next_review_at ≤ now()` are returned
- Then they are ordered by `next_review_at` ascending
- Then the response is capped at the configured page size (default 20)
- Then each item includes prompt, kind, and body

**AC2 — A brand-new question is due immediately**
- Given a question was just created
- When I `GET /reviews/due`
- Then the new question appears in the response

### REV-2 — Record my answer (SM-2 advancement)
*Refs SPEC 24, 25.*

As a **learner**,
I want my grade to actually move the schedule,
so that the next review respects how well I knew the answer.

**AC1 — Grade `again` resets repetitions and increments lapses**
- Given a question I have reviewed `r` times with ease `e`
- When I `POST /reviews/answer` with grade `again`
- Then `repetitions` is `0`
- Then `lapses` is `prev + 1`
- Then `ease_factor` is decremented per SM-2 and floored at `1.3`

**AC2 — Grades hard/good/easy advance per SM-2 formula**
- Given `repetitions == 0`
- When I `POST /reviews/answer` with grade `good`
- Then `interval_days` is `1`
- Then `repetitions` is `1`

**AC3 — Repetitions ≥ 2 multiply the prior interval by ease**
- Given `repetitions == 2`, `interval_days == 6`, `ease_factor == 2.5`
- When I `POST /reviews/answer` with grade `good`
- Then `interval_days` is `15` (`round(6 * 2.5)`)
- Then `repetitions` is `3`

**AC4 — `next_review_at` reflects the new interval**
- Given any successful review
- When I read the row afterwards
- Then `next_review_at` equals `last_reviewed_at + interval_days`

**AC5 — Answering for another user's question is rejected** *(sad path)*
- Given a question owned by user B
- When user A `POST /reviews/answer` for that question id
- Then the response is `404`
- Then no row in `user_questions` is created or updated

### REV-3 — Review a multiple-choice card
*Refs SPEC 27.*

As a **learner**,
I want a multiple-choice card to auto-check my pick but still ask how hard it was,
so that I get an instant correctness signal and still drive SM-2 honestly.

**AC1 — MC card renders choices**
- Given a due MC question
- When the review screen renders it
- Then all choices from `body.choices` are shown
- Then no choice is pre-selected

**AC2 — Auto-check reveals correctness when I pick**
- Given the MC card is rendered
- When I select a choice
- Then the UI marks my pick correct or wrong based on `body.answer_index`
- Then the four SM-2 grade buttons become enabled

**AC3 — Submitting a grade calls `POST /reviews/answer`**
- Given the grade buttons are enabled
- When I click `Good`
- Then exactly one `POST /reviews/answer` is made with `{ question_id, grade: "good" }`

### REV-4 — Review a cloze card
*Refs SPEC 28.*

As a **learner**,
I want a cloze card to hide the blank until I'm ready,
so that I actively recall before peeking.

**AC1 — Cloze hides the blanked segments by default**
- Given a due cloze question
- When the card renders
- Then non-blank segments are visible as text
- Then blanks render as placeholders, hiding the answer text

**AC2 — Reveal shows the answers and unlocks grading**
- Given the cloze card is rendered
- When I click `Reveal`
- Then each blank shows its answer text
- Then the four SM-2 grade buttons become enabled

### REV-5 — Review an open-recall card
*Refs SPEC 26.*

As a **learner**,
I want an open-recall card that lets me think first and grade myself honestly,
so that I exercise actual recall, not recognition.

**AC1 — Open-recall hides the expected answer by default**
- Given a due open-recall question
- When the card renders
- Then the prompt is visible
- Then the `expected_answer` is not shown

**AC2 — Reveal shows the expected answer and unlocks grading**
- Given the card is rendered
- When I click `Reveal`
- Then `body.expected_answer` is visible
- Then the four SM-2 grade buttons become enabled

---

## Epic F — Cross-cutting & deploy

### CC-1 — Stable error shape across the API
*Refs SPEC 35.*

As a **frontend developer** (Angular SPA today, Maui tomorrow),
I want every error to follow one shape with a stable `code`,
so that the client can switch on errors without parsing prose.

**AC1 — Every error response has `code` and `message`**
- Given any error path in any endpoint
- When the API returns a non-2xx
- Then the body parses as `{ "code": string, "message": string }`
- Then `code` is from the documented enum, not free-form

### DEP-1 — Deploy the API to Render
*Refs PROJECT/tech: Render free tier, Neon DB.*

As **don-E (operator)**,
I want the API to live on a public URL backed by Neon,
so that the SPA and future Maui client can reach a real server.

**AC1 — A request to the deployed URL hits the production code path**
- Given the API is deployed to Render with env vars set
- When I hit `GET /health` on the public URL
- Then the response is `200 OK`
- Then the response is served by the same `Program.cs` covered by the spec suite

### DEP-2 — Deploy the web app to Vercel
*Refs PROJECT/tech: Vercel, monorepo `web/` root.*

As **don-E (operator)**,
I want the SPA to live on a Vercel URL pointed at the Render API,
so that the demo is reachable end-to-end.

**AC1 — The deployed SPA can sign in and view sources end-to-end**
- Given the SPA is deployed with the API URL configured
- When I sign in via Google on the public URL
- Then I land on the sources page authenticated against the deployed API

---

## Story map summary

| Epic | Stories | Notes |
|---|---|---|
| A Foundations | (enablers) | T01–T05 in PLAN |
| B Auth | AUTH-1..4 | 4 stories |
| C Source + AI | SRC-1..5 | 5 stories |
| D Browse & manage | MGM-1..6 | 6 stories |
| E Review (SM-2) | REV-1..5 | 5 stories |
| F Cross-cutting | CC-1, DEP-1..2 | 3 stories |
| **Total** | **23** | |

*Ready for `bdd-specs`. Story IDs are stable; do not renumber.*
