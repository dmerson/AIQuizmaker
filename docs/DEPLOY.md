# 🚀 Deploy — QuizMaker

> **Status: SCAFFOLDING / operator action required.** The artifacts here (API
> `Dockerfile`, `.dockerignore`, this doc, `scripts/probe-render.ps1`) are ready,
> but **tasks T35–T37 are not checked off** because their gates are *live probes
> against public Render/Vercel URLs* — they can only pass after **you** create the
> cloud projects, set the secrets, and deploy. The Dockerfile has **not** been
> built locally yet (Docker daemon was not running in the build session); run the
> verification step below before trusting it.

Everything must deploy on **free tiers**: API on **Render** (Docker), web on
**Vercel**, database on **Neon**.

---

## 🔑 Secrets / environment variables

**Never commit these.** Set them in the Render and Vercel dashboards.

### API (Render) — environment variables

| Variable | Notes |
|---|---|
| `ConnectionStrings__Default` | Neon Postgres connection string (the pooled or direct host). |
| `Jwt__Key` | ≥ 32-byte random signing key. App fails fast at startup if missing/short. |
| `Jwt__Issuer` | e.g. `quizmaker` |
| `Jwt__Audience` | e.g. `quizmaker-spa` |
| `Jwt__AccessTokenMinutes` | e.g. `15` |
| `Google__ClientId` | Google OAuth client id (audience for id-token verification). |
| `Anthropic__ApiKey` | `sk-ant-...` — read lazily on the first `/sources` request. |
| `Anthropic__Model` | optional; defaults to `claude-haiku-4-5-20251001`. |
| `Cors__AllowedOrigins__0` | the deployed Vercel origin, e.g. `https://quizmaker.vercel.app`. (Array form; add `__1` for more.) |
| `ASPNETCORE_ENVIRONMENT` | `Production` (default in the Dockerfile). |

> Note: `.NET` maps `__` (double underscore) in env-var names to the `:` config
> separator, so `ConnectionStrings__Default` ⇒ `ConnectionStrings:Default`.

### Web (Vercel)

The Angular app currently calls **relative `/api/...`** paths. Two production
options — **pick one** (see "Open deploy decisions" below):

- **A — Vercel rewrite (recommended, same-origin, no CORS):** add a rewrite so
  `/api/*` proxies to the Render API. No API URL in the bundle; the SPA stays
  same-origin. Example `web/vercel.json`:
  ```json
  { "rewrites": [{ "source": "/api/:path*", "destination": "https://<render-api-host>/:path*" }] }
  ```
- **B — Absolute API URL + CORS:** wire `API_BASE_URL`
  (`web/src/app/core/api-config.ts`) into the HTTP calls, embed it at build time,
  and rely on the API's `Cors__AllowedOrigins` (configured in T34). This matches
  T36's "API base URL embedded in the bundle" wording but requires a small code
  change (the components hardcode `/api/...` today).

---

## 🐳 API on Render

1. **Verify the image builds** (do this first — not yet done locally):
   ```bash
   docker build -f api/Dockerfile -t quizmaker-api .
   # smoke it: /health needs only Jwt__Key (no DB connection at startup)
   docker run --rm -p 8080:8080 -e Jwt__Key=dev-test-key-at-least-32-bytes-long-xx \
     -e ASPNETCORE_ENVIRONMENT=Production quizmaker-api
   # in another shell: curl http://localhost:8080/health  -> {"status":"ok"}
   ```
2. **Create the Render service:** New → **Web Service** → connect this repo.
   - Runtime: **Docker**
   - Dockerfile Path: `api/Dockerfile`
   - Docker Build Context Directory: `.` (repo root)
   - Instance type: **Free**
   - Add all the API env vars above. Render injects `$PORT`; the app binds
     `http://+:8080` and Render maps it. (If Render's `$PORT` differs, set
     `ASPNETCORE_URLS=http://+:$PORT` — but the Docker `EXPOSE 8080` + Render's
     default works on the free tier.)
3. **Apply EF migrations to Neon** once (the container does not auto-migrate):
   ```bash
   dotnet ef database update --project api/   # against the Neon connection string
   ```
4. **Probe it (DEP-1 gate):**
   ```powershell
   pwsh scripts/probe-render.ps1 -BaseUrl https://<your-api>.onrender.com
   ```
   Exit code 0 ⇒ `GET /health` returned 200.

---

## ▲ Web on Vercel

1. **New Project** → import this repo.
   - **Root Directory: `web`**
   - Framework preset: **Angular** (build `ng build`, output `dist/<app>/browser`).
   - Add the chosen API wiring (rewrite in `web/vercel.json` for option A, or the
     `API_BASE_URL` env/build value for option B).
   - SPA fallback: ensure deep links serve `index.html` (Angular preset handles
     this; otherwise add a catch-all rewrite to `/index.html`).
2. **Probe it (DEP-2 gate):**
   ```powershell
   pwsh scripts/probe-vercel.ps1 -BaseUrl https://<your-app>.vercel.app
   ```

---

## 🔁 End-to-end smoke (DEP-1 + DEP-2, T37)

`scripts/smoke-deployed.ps1` is intended to sign in, create a source, and review
one card against the **deployed** stack. **Blocker:** it relies on stubbed Google
sign-in, but `Auth:StubGoogleVerifier` is gated to the **Development** environment
only (a deliberate security guard — see `api/Program.cs`). To run T37 you must
either (a) deploy a staging instance with `ASPNETCORE_ENVIRONMENT=Development`, or
(b) script the real Google OAuth flow. Decide before wiring T37.

---

## ❓ Open deploy decisions (need the operator)

1. **Web→API wiring:** Vercel rewrite (A) vs absolute `API_BASE_URL` + CORS (B).
   The code currently uses relative `/api/...`, which favours (A).
2. **T37 stubbed sign-in vs Production:** the stub is Development-only by design.
3. **Neon connection mode:** pooled vs direct host for the Render service (free
   tier connection ceilings).

Until these are settled and a deploy exists, **T35–T37 remain unchecked** in
`docs/PLAN.md`.
