# 🎬 Teaching Notes

Internal-only outline for the companion video series. Maps each video to the
specific piece of the toolkit it demos, what to show on screen, and the
"aha" the viewer should leave with. Not shipped to viewers — delete this
file from any public clone.

---

## Series arc

The viewer goes from "Claude Code is a chat box" to "Claude Code is a
disciplined dev pipeline I personally configured." Every video adds *one*
concrete piece they can copy.

---

## Video 1 — Why a personal toolkit at all?

- **Setup:** show vanilla Claude Code on a real task. Watch it guess at
  conventions, invent file layouts, ask too many questions.
- **Pivot:** open `.claude/skills/you/tech.md`. Same task, same model, with
  strong rules. Show the diff in behavior.
- **Aha:** "the slash commands aren't the magic — the *rules in markdown*
  are."
- **Show:** the `out/` template directory tour. 90 seconds tops.

## Video 2 — The phase pipeline

- **Demo:** `/init my-thing` → `/explore` → `/design` → `/plan` on a tiny
  but real idea (a CLI? a webhook? pick something with 3 stories).
- **Highlight:** one owner per doc. Re-run `/plan` and show it preserves
  `- [x]`.
- **Aha:** "the AI doesn't drift because every doc has a single owner."
- **Land on:** `docs/PLAN.md` full of `- [ ]` tasks, ready for the loop.

## Video 3 — Specs before code

- **Demo:** `/spec` on the PLAN from video 2.
- **Show:** the generated Feature > Scenario > Specification structure.
  Run `bun test` — they're pending.
- **Aha:** "tests-first is free when the AI writes the tests."

## Video 4 — The build loop

- **Demo:** `/build-loop docs/PLAN.md`. Let it run on a real task or two.
- **Pause on:** the moment the reviewer FAILs the builder. Walk through
  the feedback loop. Don't cut.
- **Aha:** "the reviewer has no edit tools — a gate that can fix itself
  isn't a gate."

## Video 5 — Personalizing `you/`

- **Demo:** open `you/background.md`, `you/tech.md`, `you/writing.md`.
  Write them live for a fictional persona (or the viewer's own profile).
- **Re-run** a task from video 1 — show how output changes.
- **Aha:** "two paragraphs of opinion beat two thousand lines of generic
  best-practice."

## Video 6 — Picking horizontal skills

- **Tour:** the 11 horizontal skills. What each does, when it auto-loads.
- **Demo:** prune two you won't use. Show the AI stops surfacing them.
- **Aha:** "skills you don't use are noise; delete them."

## Video 7 — Adding your own skill

- **Demo:** copy `lang-template/` to `python-best-practices/`. Fill in
  three sections. Show it auto-surfacing on the next Python file edit.
- **Aha:** "a skill is just a markdown file with a good `description`."

## Video 8 — Adding your own slash command

- **Demo:** write a new `/changelog` command that diffs `git log` since
  the last tag and updates `CHANGELOG.md`. Live, ~10 minutes.
- **Aha:** "slash commands are templated prompts — that's the whole trick."

## Video 9 — Hooks & guardrails

- **Demo:** copy `.claude/settings.example.json` → `settings.json`.
  Enable the prettier hook. Enable the `.env` block. Trigger both.
- **Aha:** "hooks are how you enforce rules without trusting the model
  to follow them."

## Video 10 — Sharing the toolkit

- **Demo:** `git init`, commit `.claude/`, push, clone in a fresh project,
  watch the same commands work.
- **Aha:** "your `.claude/` is portable — one git repo can serve every
  project you start this year."

---

## Recurring beats to hit

- ✅ Every video should END with the viewer's own homework — one specific
  rule to write in `you/tech.md`, one skill to prune, one command to add.
- ✅ Always show the *before* (vanilla output) before the *after*. The
  contrast is the whole point.
- ❌ Don't demo features Anthropic might rename or remove next month.
  Keep examples in the markdown-and-prompts layer where they're stable.

---

## Cut-list (things NOT to teach in this series)

- MCP servers — different series.
- Multi-agent teams beyond what `/build-loop` does — different series.
- The `~/.claude` memory system — confusing overlap with `docs/MEMORY.md`.
- Anthropic API directly — out of scope; this is about the CLI.
