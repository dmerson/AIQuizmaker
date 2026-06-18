# 📋 Behavioral Spec

> **Owned by `/design`.** Do not edit outside a `/design` run.
> Last updated: 2026-06-17
>
> Read with `docs/ARCHITECTURE.md`. This file is **what the system does,
> observably**. `/plan` slices these behaviors into user stories and tasks.

---

## 🔐 Auth & identity

1. **Sign in with Google.** A signed-out visitor lands on a single sign-in
   screen with a Google button. Clicking it starts the Google OAuth flow.
2. **First-time sign-in creates an account.** On a successful callback, if no
   `users` row exists for the Google `sub`, one is created (email, display
   name copied from the Google profile). The user is then signed in.
3. **Returning sign-in reuses the account.** Same `sub` → same `users` row.
4. **Signed-in session = access JWT (15 min) + rotated refresh token.** The
   access JWT lives in browser memory; the refresh token lives in an HttpOnly,
   Secure, SameSite=Strict cookie.
5. **`POST /auth/refresh` rotates.** It validates the cookie, marks the
   presented token revoked, issues a new refresh token (cookie) and a new
   access JWT (response body). A revoked or unknown token returns 401.
6. **`POST /auth/signout`** revokes the current refresh token and clears the
   cookie.
7. **All `/api/*` endpoints except `/auth/*` require a valid access JWT.**
   Missing/invalid → 401. A valid JWT for a different user must never read or
   write another user's data (verified by per-row `user_id` checks in every
   query).

## 📥 Creating a source (paste → generate)

8. **`POST /sources` with `{ text }`** accepts pasted text up to a configured
   max length (default 50,000 characters). Over the limit → 413 with the
   limit echoed.
9. **Empty or whitespace-only text → 400.**
10. **On accept, the API runs the two-step generation pipeline synchronously.**
    Pass 1: extract concepts. Pass 2: generate questions tagged with concepts.
    Both are persisted in a single transaction with the new source row.
11. **The response is the full picture:** the source, its concepts (with
    ordinal order), and its questions (each linked to its concept). Status
    201.
12. **Every concept must be tested by at least one question.** If pass 2
    returns a concept with zero questions, the API performs one automatic
    "fill the gap" retry call for the missing concepts only. If a gap
    remains after the retry, the source is still saved, the response
    includes an `uncovered_concepts` array, and the UI shows the miss.
13. **Question kinds are AI-chosen per concept** from
    `{multiple_choice, cloze, open_recall}`. The model picks what best tests
    the concept.
14. **The generation audit (model id, token counts, raw model output) is
    stored on `sources.generation` (JSONB).** Not exposed via the public API
    in v1; available for offline debugging.
15. **AI failures degrade gracefully.** Network/5xx from Anthropic → 502 with
    a stable error code (`ai_unavailable`); the source row is NOT created.
    A malformed tool response (schema validation fail) → one retry; if it
    fails again, 502 with `ai_invalid_response`.

## 📚 Browsing sources and questions

16. **`GET /sources`** returns the signed-in user's sources (id, title,
    created_at, question count, coverage summary), newest first.
17. **`GET /sources/{id}`** returns one source with its concepts and
    questions, owned-by-me guard enforced.
18. **`PATCH /sources/{id}`** edits title and/or body. Editing the body does
    NOT re-run generation in v1 (call out clearly in the UI).
19. **`DELETE /sources/{id}`** cascades to its concepts, questions, and the
    per-user review state for those questions.
20. **`PATCH /questions/{id}`** edits prompt and/or body. Owned-by-me guard;
    schema-validated by question kind.
21. **`DELETE /questions/{id}`** removes the question and the per-user review
    state for it.

## 🧠 Review session (the SM-2 loop)

22. **A new question is `due now`** the moment it's created (no warm-up
    delay). Its initial SM-2 state is `interval_days=0`, `ease_factor=2.5`,
    `repetitions=0`.
23. **`GET /reviews/due`** returns up to N questions (default 20) whose
    `next_review_at ≤ now()` for the signed-in user, ordered by
    `next_review_at` ascending. Each item includes everything needed to
    render: prompt, kind, body.
24. **`POST /reviews/answer` with `{ question_id, grade }`** where grade is
    `again | hard | good | easy` (the SM-2 four-button input). The API:
    a. Verifies the question belongs to the signed-in user.
    b. Calls the `record_review` plpgsql function which applies the SM-2
       update **atomically** and returns the new `user_questions` row.
    c. Returns the new `next_review_at` plus the row state.
25. **SM-2 update rules** (implemented in `record_review`):
    - On grade `again`: `repetitions = 0`, `interval_days = 0`,
      `lapses += 1`, `ease_factor` decremented per SM-2 formula, floored at
      1.3. Next review is the same day (or +1 day, configurable).
    - On grade `hard | good | easy`:
      - If `repetitions == 0`: `interval_days = 1`.
      - Elif `repetitions == 1`: `interval_days = 6`.
      - Else: `interval_days = round(prev_interval * ease_factor)`.
      - `repetitions += 1`. `ease_factor` adjusted per SM-2 (down for hard,
        unchanged for good, up for easy), floored at 1.3.
    - `last_reviewed_at = now()`, `next_review_at = now() + interval_days`.
26. **Grading is honor-system for `open_recall`.** The UI reveals the
    expected answer, then the user picks a grade. No AI grading in v1.
27. **`multiple_choice`** is auto-checkable in the UI (the correct
    `answer_index` is known); the UI still asks for an SM-2 grade so the user
    can express "I knew it instantly" (Easy) vs "I had to think hard"
    (Hard).
28. **`cloze`** displays the segments with blanks; the UI reveals on demand,
    user grades themselves. (No string-match grading in v1 — too unreliable
    for partial credit.)
29. **A review session ends** when the user runs out of due cards or
    chooses to stop. There is no streak, no XP, no gamification in v1.

## 📊 Coverage map

30. **`GET /sources/{id}` returns coverage info per concept:** for each
    concept, the count of questions tagged to it. The UI displays a small
    list with ✓ / ✗ markers (concepts with zero questions are flagged).
31. **The `uncovered_concepts` array on a source is computed live** from
    the schema, not stored, so it stays correct as questions are added or
    deleted.

## 🛡️ Cross-cutting

32. **CORS:** the API allows a named policy with the local Angular origin
    (`http://localhost:4200`) and the prod Vercel origin. No wildcards.
33. **All timestamps in DB and API responses are UTC (`timestamptz` in
    Postgres, ISO 8601 with `Z` in JSON).** Conversion to local time is the
    UI's job.
34. **Secrets via env vars only:** `ANTHROPIC_API_KEY`,
    `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET`, `JWT_SIGNING_KEY`,
    `CONNECTIONSTRINGS__DEFAULT`. The repo and Docker image contain none.
35. **Errors use a stable JSON shape:**
    `{ "code": "ai_unavailable", "message": "Question generation failed." }`
    with HTTP status set appropriately. The UI keys off `code`, not
    `message`.

## ❓ Open behavioral details (decided in `/plan` or first task)

- **Refresh-token lifetime within the 7–30 day window.** Default to 14 days
  unless `/plan` says otherwise.
- **Daily review cap N.** Default 20; revisit if a session feels too short or
  too long in real use.
- **"Hard" / "Easy" exact ease-factor deltas.** Use the standard SM-2
  numbers (Hard: -0.15, Good: 0, Easy: +0.15) unless real-use data argues
  for a tweak.

## 🛑 Out of scope for v1

Repeated for the planner:

- PDF / Word document upload
- Shared / collaborative decks
- Public deck library
- Native mobile (Maui)
- AI-graded free-text answers
- Streaks, XP, gamification

---

*Suggested next: `/plan` to slice this into stories and an ordered task DAG.*
