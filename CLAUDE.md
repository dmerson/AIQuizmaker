# 🧠 QuizMaker

AI-powered spaced-repetition quiz maker. Paste text, get AI-generated questions,
review them on an adaptive schedule (SM-2 style) so the material actually sticks.
Multi-user-ready from day one. Built as a real learning tool and a portfolio
showcase for .NET 10 + Angular + PostgreSQL + Google auth.

## 📐 Stack

| Layer     | Technology                                           |
|-----------|------------------------------------------------------|
| API       | .NET 10 Web API — minimal APIs, C# 14               |
| Frontend  | Angular (latest) — standalone components, `inject()` |
| ORM       | Entity Framework Core — code-first, Npgsql           |
| Database  | PostgreSQL via Neon (free serverless)                |
| Auth      | Google OAuth → ASP.NET Core Identity → JWT to SPA   |
| API host  | Render (free tier)                                   |
| Web host  | Vercel                                               |

## 📁 Layout

```
project-root/
├── api/            # .NET 10 Web API
│   ├── Program.cs
│   ├── Dockerfile
│   ├── Endpoints/
│   ├── Data/       # AppDbContext + Migrations/
│   └── Models/
├── web/            # Angular app
│   └── src/app/
├── docs/           # phase docs (see below)
└── CLAUDE.md
```

## ⚙️ Commands

```bash
# API
dotnet run --project api/

# Angular
cd web && ng serve

# EF migrations
dotnet ef migrations add <Name> --project api/
dotnet ef database update --project api/
```

Tests: TODO (pin in /design)

## 📋 Phase docs — one owner each

| File                   | Owner      | Contains                        |
|------------------------|------------|---------------------------------|
| `docs/PROJECT.md`      | /explore   | Problem, who, goals, scope      |
| `docs/ARCHITECTURE.md` | /design    | Components, data model, schema  |
| `docs/SPEC.md`         | /design    | Behavioral requirements         |
| `docs/STORIES.md`      | /plan      | User stories + acceptance criteria |
| `docs/PLAN.md`         | /plan      | Ordered task checklist          |
| `docs/MEMORY.md`       | /document  | Decision log (all phases append)|

## 🔒 Rules

- DO NOT REPORT SOMETHING IS FIXED IF YOU HAVEN'T COMPILED THE APP
- DO NOT SEARCH node_modules for answers. GO ONLINE.
- Use emoji for markdown documents for readability.
- Get to the point, be terse, do not over explain. Tokens are water, we're in the desert. Use emoji instead of prose if you can.
- Never install a package by editing the manifest, always use a package install tool, such as `npm install`, `bun install`, etc.
- **Database is always PostgreSQL.** Never `UseSqlServer` — always `UseNpgsql`.
- **Never commit secrets.** Connection strings, Google client ID/secret, JWT keys go in env vars only.
- **Docker is for deployment only.** Dev runs natively: `dotnet run` + `ng serve`.
- **Everything must deploy free.** Flag anything that would require a paid tier.
