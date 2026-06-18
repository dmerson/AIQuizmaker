# Tech Stack Conventions

This file defines the default technology stack and conventions for my projects.
When starting or working on a project, follow these unless the project says otherwise.
These are not suggestions — they are how I work. Stop guessing and follow them.

## How I Work (read this first)

**Architecture priorities — what I actually care about:**
1. The data model is correct and normalized.
2. The project layout is obvious at a glance.
3. Performance is acceptable — no N+1 queries, no slow page loads.

Everything else is the AI's call.

**Project structure:** Keep the monorepo `api/` + `web/` split (it's fixed and
obvious at a glance). *Inside* each tier, follow framework defaults — don't
invent a bespoke internal layout. Keep the repo root clean.

**What I'll sacrifice for shipping speed:** Exhaustive test coverage. Write
meaningful tests (especially around the data model) but don't chase 100% or test
trivial code. I am NOT willing to trade away clean abstractions, documentation,
or code cleanup for speed — only coverage.

**What I will NEVER sacrifice:** Data integrity/correctness, security (auth,
secrets, input validation), design/UI quality, and performance. (UI polish can be
rough on early/internal builds, but never on anything that ships.)

**How I read code:** I read every line. Optimize for human readability — clear
names, straightforward control flow, comments where intent isn't obvious. No
clever one-liners that trade clarity for brevity. Assume I will read and need to
understand everything.

**Decision priorities when things genuinely conflict** (tiebreaker order, highest
first):
1. Code readability
2. Data model correctness
3. Security
4. Performance
5. Ship fast

Note: this is the *conflict-resolution* order, not a license to cut corners.
Performance ranking 4th means it yields to correctness/security in a true
tradeoff — it does NOT override the "never sacrifice performance" rule (no N+1,
no slow loads still hold). Ship-fast is last: under deadline I still won't ship
something I can't read or trust.

## Stack Overview

| Layer      | Technology              | Notes                                         |
|------------|-------------------------|-----------------------------------------------|
| Language   | C# (.NET) + TypeScript  | C# for the API; TS for Angular/tooling. Next.js+TS for the separate JS/business track |
| Frontend   | Angular (latest)        | SPA, standalone components, `inject()` pattern |
| Backend    | .NET 10 Web API         | LTS (to Nov 2028); minimal APIs by default; controllers if asked |
| ORM        | Entity Framework Core   | Code-first, migrations checked into repo       |
| Database   | PostgreSQL              | Via Npgsql provider — **not** SQL Server. Same engine dev & prod (Neon) |
| DB NEVER list | —                    | No Mongo, DynamoDB, or Firebase. No SQL Server except the Azure showcase |
| Container  | Docker                  | Standard multi-stage Dockerfile; deployment only, not dev |
| API host   | Render (or Fly.io)      | Render has a real free tier + Git auto-deploy; Fly is now pay-as-you-go |
| Web host   | Vercel (or Netlify)     | Static Angular build output                    |
| DB host    | Neon                    | Free serverless Postgres                       |
| CI/CD      | Git auto-deploy         | Render auto-deploys api/, Vercel auto-deploys web/; GitHub Action only if gating deploys on tests |
| Auth       | Google OAuth via ASP.NET Core Identity | External Google login; JWT to the SPA |

## Hard Rules

- **Database is always PostgreSQL.** Do not default to SQL Server. Use
  `UseNpgsql(...)` in EF Core, never `UseSqlServer(...)`.
- **Target .NET 10** (LTS, supported to Nov 2028) unless told otherwise. This
  brings C# 14, EF Core 10, and ASP.NET Core 10. Use minimal APIs unless I ask
  for MVC controllers. Prefer .NET 10 over 9 — even-numbered releases are LTS
  (3 yrs), odd-numbered are STS (2 yrs). Target it with Visual Studio 2026
  (Community is fine).
- **Authentication is Google sign-in, handled directly in .NET.** Use ASP.NET
  Core Identity with the Google external-login provider (`AddAuthentication`
  + `.AddGoogle(...)`). Do NOT reach for a third-party auth service (Auth0,
  Clerk, Supabase Auth) — keep it dependency-free and free to run. The API
  issues a JWT the Angular SPA stores and sends as a Bearer token. Google
  client ID/secret are secrets (never committed).
- **Prefer Render for the API host.** I already have a Render account; it has a
  genuine free tier (512MB, 750 instance-hrs/mo, no card, app stays up
  indefinitely) and Git-based auto-deploy like Vercel. Fly.io is now
  pay-as-you-go for new accounts (~$2–5/mo min), so use Fly only if multi-region
  edge is ever actually needed. Free web services on Render spin down after
  15 min idle (~1 min cold start) — fine for portfolio/demos.
- **Do NOT use Render's Postgres.** It's free for only 30 days then $6/mo. Keep
  the database on Neon (free indefinitely). Render hosts the API container only.
- **Everything must deploy free.** No Azure-only services, no paid tiers. If a
  feature would require a paid service, flag it and suggest a free alternative.
- **Connection strings and secrets are never committed.** Use environment
  variables / host secrets (Render env vars, Vercel env vars, GitHub secrets).
- **Angular uses standalone components** and the `inject()` function rather than
  constructor injection where reasonable.
- **Docker is for deployment only, not development.** Dev runs natively:
  `dotnet run` for the API, `ng serve` for Angular, both on localhost, with the
  DB still remote (Neon/Azure SQL via connection string). The Dockerfile is only
  the packaging recipe the host uses on deploy.
- **Monorepo, but two independent deploy paths.** Vercel deploys only `web/`
  (set its **Root Directory** to `web/`); the API deploys separately to Render
  (point its root at `api/` for Git auto-deploy, or use the GitHub Action). Do
  NOT have the frontend and API share one deploy path. Set Vercel's **Ignored
  Build Step** to `git diff --quiet HEAD^ HEAD -- web/` so backend-only commits
  don't trigger needless frontend rebuilds.

## Repository Layout

```
project-root/
├── api/                      # .NET 10 Web API
│   ├── Program.cs
│   ├── Dockerfile
│   ├── Endpoints/
│   ├── Data/                 # AppDbContext + Migrations/
│   └── Models/
├── web/                      # Angular app
│   └── src/app/
└── .github/workflows/
    └── deploy.yml
```

## Conventions

### Backend
- Group endpoints by feature under `Endpoints/`.
- Use `DbContext` with primary-constructor syntax.
- Return `Results.*` helpers (`Results.Ok`, `Results.Created`, `Results.NotFound`).
- Configure CORS with a named policy listing the Angular origins (local + prod).

### Frontend
- Services use `inject(HttpClient)` and read the API base URL from
  `environment.ts` / `environment.prod.ts`.
- Build output for Vercel: command `ng build`, output `dist/<app>/browser`.

### Database
- Postgres connection string key is `ConnectionStrings:Default`.
- Always create an EF migration for schema changes; never edit the DB by hand.
- Apply with `dotnet ef database update`.

## Deployment Notes
- Free-tier API hosts (Render/Fly) and Neon **sleep when idle** → expect a
  cold-start delay on first request. Warm the URL before live demos.
- Local dev: API on `http://localhost:5xxx`, Angular on `http://localhost:4200`.

## Azure Track (showcase projects only)

Default stack stays Render/Neon/Vercel for most projects. Azure is a **deliberate
skill-building track** used on one or two designated showcase projects to earn
Azure resume keywords without cold-start friction or quota-watching everywhere.

When I say a project is the **Azure showcase**, override the default hosts with:

| Layer     | Azure service          | Free-tier notes                              |
|-----------|------------------------|----------------------------------------------|
| API host  | Azure App Service      | Free tier covers up to 10 web/mobile apps    |
| Database  | Azure SQL Database     | Up to 10 General Purpose DBs/subscription, 32GB each, free for LIFETIME of subscription |
| Serverless| Azure Functions        | 1M requests + 400K GB-s per month, always free |
| Web host  | Azure Static Web Apps  | Always-free tier for the Angular front end   |
| CI/CD     | GitHub Actions → Azure | Deploy to Azure; Azure DevOps also free (5 users, 1,800 min/mo) |

### Azure-specific rules
- **This is the one place SQL Server is allowed.** On the Azure showcase, use
  Azure SQL Database (`UseSqlServer(...)`) to exercise existing SQL Server skills
  on Azure. All other projects stay PostgreSQL per the Hard Rules.
- **Use the current "Azure SQL Database free offer," not the old 250GB one.**
  The newer offer gives up to 10 General Purpose serverless databases per
  subscription, each with 100,000 vCore-seconds + 32GB data + 32GB backup per
  month, free for the lifetime of the subscription (no 12-month expiry, works on
  any subscription type). The old S0/250GB offer is a single DB, 12 months only,
  and is being phased out — avoid it.
- **Create free DBs via aka.ms/azuresqlhub → "Start free"** so the free offer is
  pre-applied; confirm the cost summary shows $0 before creating.
- **Set free-limit behavior to "Auto-pause until next month"** on each DB so it
  pauses (never bills) when limits are hit. Avoid "Continue using for additional
  charges" — converting to paid can't be reverted.
- DBs auto-pause when idle → expect cold starts, same as Render/Neon. Close SSMS /
  query-tool connections when done; open connections prevent auto-pause and burn
  vCore seconds.
- **Always provision from the portal's "Free services" page** and explicitly
  select the free tier — free tiers are NOT selected by default otherwise.
- **Set a spending limit** on the subscription so it disables rather than bills.
- Free monthly quantities **do not roll over**; the one-time $200 credit expires
  after 30 days and cannot be extended.

### Free Azure access (my situation)
- I am university **staff — not a student or faculty**, so Azure for Students and
  Azure Dev Tools for Teaching do NOT apply to me.
- I do **not** have a Visual Studio subscription (Community Edition only), so no
  recurring VS Azure credit.
- Therefore: **rely on the always-free tier + the lifetime SQL DB free offer.**
  Assume no paid credits. Don't suggest paid VS subscriptions or student offers
  as the path; flag any feature that would require leaving the free tier.

### Azure learning sequence (resume-oriented)
1. Microsoft Learn AZ-900 path (free, conceptual, resume line item).
2. Deploy the existing .NET 10 API to App Service (free tier).
3. Put this project's DB on Azure SQL Database (current free offer, auto-pause).
4. Rebuild one piece as an Azure Function (serverless C#).
5. Wire CI/CD to deploy to Azure (GitHub Actions or Azure DevOps).

## My Background (context for explanations)
- Strong ASP.NET MVC + SQL Server foundation; treat the move to .NET 10 minimal
  APIs and Postgres as an *update* to existing knowledge, not a from-scratch teach.
- Prefer learn-by-doing and Socratic/quiz-style prompts that surface gaps over
  being handed finished solutions.
