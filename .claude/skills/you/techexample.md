# Reference Architecture & Example

A worked example of the standard stack: **.NET 10 Web API + Angular + Neon Postgres**,
deployed free. Use this as the starting template for new projects.

## The Architecture

```
┌─────────────────┐     ┌──────────────────┐     ┌─────────────────┐
│   Angular SPA   │────▶│  .NET 10 Web API │────▶│  Neon Postgres  │
│  (static files) │ HTTP│  (REST/JSON)     │ EF  │  (serverless)   │
└─────────────────┘     └──────────────────┘     └─────────────────┘
   Vercel/Netlify          Render / Fly.io          Neon free tier
   (free static)           (free container)         (free 0.5GB)
```

Three independently deployable pieces:
- The Angular app is static files served from a CDN.
- The API is a container.
- The database is managed Postgres.

Nothing here costs money at portfolio scale.

## Repository Layout

```
my-app/
├── api/                      # .NET 10 Web API
│   ├── MyApp.Api.csproj
│   ├── Program.cs
│   ├── Dockerfile
│   ├── Endpoints/
│   ├── Data/
│   │   ├── AppDbContext.cs
│   │   └── Migrations/
│   └── Models/
├── web/                      # Angular app
│   ├── package.json
│   ├── angular.json
│   └── src/app/
└── .github/workflows/
    └── deploy.yml            # OPTIONAL: only if gating deploys on tests
```

## The .NET 10 API Layer

Modern .NET favors **minimal APIs** — lighter than MVC controllers. Controllers
still work if preferred; minimal APIs are what most new .NET jobs expect you to
recognize.

### Program.cs

```csharp
var builder = WebApplication.CreateBuilder(args);

// Postgres via EF Core (Npgsql provider)
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

// Allow your Angular origin (AllowCredentials needed for the auth handshake;
// requires explicit origins — cannot combine with AllowAnyOrigin)
builder.Services.AddCors(o => o.AddPolicy("spa", p =>
    p.WithOrigins("http://localhost:4200", "https://your-app.vercel.app")
     .AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();
app.UseCors("spa");

// Example endpoints
app.MapGet("/api/items", async (AppDbContext db) =>
    await db.Items.ToListAsync());

app.MapPost("/api/items", async (Item item, AppDbContext db) =>
{
    db.Items.Add(item);
    await db.SaveChangesAsync();
    return Results.Created($"/api/items/{item.Id}", item);
});

app.Run();
```

### Data/AppDbContext.cs

```csharp
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Item> Items => Set<Item>();
}
```

The Npgsql provider is the only real change from SQL Server muscle memory:
`UseNpgsql` instead of `UseSqlServer`, and a different connection-string format.
EF Core migrations, LINQ queries, and everything else carry over unchanged.

## Authentication: Google Sign-In via ASP.NET Core

Auth is handled directly in .NET — no third-party auth service. The API
authenticates users through Google and issues its own JWT, which the Angular SPA
stores and sends as a Bearer token on each request. This is free to run, teaches
the real OAuth/Identity mechanics, and builds on existing ASP.NET knowledge.

### One-time setup in Google Cloud Console
1. Create a project → **APIs & Services → Credentials → Create OAuth client ID**.
2. Application type: **Web application**.
3. Authorized redirect URIs: your API callback, e.g.
   `https://my-app.onrender.com/signin-google` (and `https://localhost:5xxx/signin-google` for dev).
4. Copy the **Client ID** and **Client secret** — these are secrets, never committed.

### Program.cs additions

```csharp
// Authentication: cookie to bridge the Google handshake, then issue a JWT
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = GoogleDefaults.AuthenticationScheme;
})
.AddCookie()
.AddGoogle(options =>
{
    options.ClientId = builder.Configuration["Google:ClientId"]!;
    options.ClientSecret = builder.Configuration["Google:ClientSecret"]!;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
    };
});

builder.Services.AddAuthorization();
```

After `var app = builder.Build();` and `app.UseCors("spa");`:

```csharp
app.UseAuthentication();
app.UseAuthorization();
```

### Login + callback endpoints

```csharp
// Kick off the Google login; returnUrl is where the SPA wants to land
app.MapGet("/api/auth/login", (string? returnUrl) =>
    Results.Challenge(
        new AuthenticationProperties { RedirectUri = returnUrl ?? "/api/auth/callback" },
        new[] { GoogleDefaults.AuthenticationScheme }));

// Google redirects back here; mint a JWT and hand it to the SPA
app.MapGet("/api/auth/callback", async (HttpContext ctx, IConfiguration cfg) =>
{
    var result = await ctx.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    if (!result.Succeeded) return Results.Unauthorized();

    var email = result.Principal.FindFirstValue(ClaimTypes.Email);
    var name  = result.Principal.FindFirstValue(ClaimTypes.Name);

    var claims = new[]
    {
        new Claim(ClaimTypes.Email, email ?? ""),
        new Claim(ClaimTypes.Name, name ?? "")
    };
    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!));
    var token = new JwtSecurityToken(
        issuer: cfg["Jwt:Issuer"],
        audience: cfg["Jwt:Audience"],
        claims: claims,
        expires: DateTime.UtcNow.AddHours(8),
        signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

    var jwt = new JwtSecurityTokenHandler().WriteToken(token);
    // Redirect back to the SPA with the token (or set an httpOnly cookie)
    return Results.Redirect($"https://your-app.vercel.app/auth/complete#token={jwt}");
});
```

### Protecting endpoints

```csharp
app.MapGet("/api/items", async (AppDbContext db) =>
    await db.Items.ToListAsync())
   .RequireAuthorization();   // now needs a valid Bearer token
```

### Angular side

```typescript
// Send the user to the API's login endpoint
login() {
  window.location.href = `${environment.apiUrl}/api/auth/login?returnUrl=/dashboard`;
}

// An HTTP interceptor attaches the stored JWT to every API call
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const token = localStorage.getItem('token');
  return next(token
    ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : req);
};
```

### Secrets to set (never commit)
- `Google:ClientId`, `Google:ClientSecret` — from Google Cloud Console.
- `Jwt:Key` (a long random string), `Jwt:Issuer`, `Jwt:Audience`.
- In production: set these as env vars in the Render dashboard (or `render env set`):
  `Google__ClientId`, `Google__ClientSecret`, `Jwt__Key`, etc.
  (note the double underscore `__` maps to the `:` config nesting).

### Required packages
```bash
dotnet add package Microsoft.AspNetCore.Authentication.Google
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer
```

## The Dockerfile

This is what makes the API portable and free to host — a standard container runs
on Render, Fly.io, or Railway with no Azure-specific anything.

```dockerfile
# Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish -c Release -o /app

# Run
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "MyApp.Api.dll"]
```

## The Angular Layer

Service talking to the API over HTTP:

```typescript
@Injectable({ providedIn: 'root' })
export class ItemService {
  private http = inject(HttpClient);
  private base = environment.apiUrl;  // localhost in dev, Render URL in prod

  getItems() { return this.http.get<Item[]>(`${this.base}/api/items`); }
  addItem(item: Item) { return this.http.post<Item>(`${this.base}/api/items`, item); }
}
```

Use `environment.ts` / `environment.prod.ts` to swap the API URL between local
and deployed. The build output (`ng build`) is static files for Vercel/Netlify.

## Local Development (debug loop)

**Docker is NOT used during development — it's only for deployment.** In debug you
run the three tiers natively, exactly like plain .NET + Angular development. The
container is just the recipe the host uses to package the API on deploy; it never
has to run on your machine for normal work.

The debug loop:

```bash
# Terminal 1 — the API (debugger, hot reload, breakpoints all work)
cd api
dotnet run            # or F5 in Visual Studio / VS Code

# Terminal 2 — the Angular app (live reload on save)
cd web
ng serve              # serves http://localhost:4200
```

- **API** runs on the local `dotnet` SDK at `https://localhost:5xxx`. Full
  debugging — this is the normal .NET inner loop, no container involved.
- **Angular** runs on its dev server at `http://localhost:4200` with live reload.
  Its `environment.ts` points `apiUrl` at the local API URL in dev (and at the
  Render URL in `environment.prod.ts` for builds).
- **Database is still remote even in dev** — the API connects to Neon (or Azure
  SQL) over the network via the connection string. That's fine; it's just a
  string pointed at the cloud DB. (Optional: run a local Postgres in Docker for
  offline dev — a separate, optional choice from the deployment container.)

So: `dotnet run` + `ng serve` talk to each other on localhost while the API talks
to the cloud DB. You can develop for weeks without Docker ever running locally.

**The one gotcha** of dev-native / prod-container: occasionally something works
locally but not in the deployed container — usually a file the Dockerfile didn't
copy, or an env var set locally but not in the Render dashboard. Rare for a simple API.
To rule it out before deploying, optionally `docker build` + `docker run` locally
to test the container — but that's a deliberate debugging step, not the normal loop.

## Free Deployment, Step by Step

### Database (Neon)
1. Create a Neon project → it gives you a Postgres connection string.
2. Put it in the API config as a secret (not committed).
3. Run `dotnet ef database update` to apply migrations.

### API (Render — real free tier + Git auto-deploy)

Render has a genuine free tier (512MB, 750 instance-hrs/month, no credit card,
stays deployed indefinitely) and deploys straight from your Git repo. Two ways:

**Option 1 — Git auto-deploy (simplest, mirrors how Vercel handles `web/`):**
1. New Web Service → connect the repo → **set Root Directory to `api/`**.
2. Render detects the Dockerfile and builds the container automatically.
3. Add env vars in the dashboard: `ConnectionStrings__Default` (the Neon string),
   plus the Google/JWT secrets. (`__` maps to the `:` config nesting.)
4. Every push that touches `api/` auto-deploys. No GitHub Action needed for the API.

**Option 2 — deploy from the GitHub Action** if you want tests to gate the deploy
(build → test → deploy via Render's deploy hook or CLI).

Render gives a public URL like `https://my-app.onrender.com`.

> Note: free web services spin down after 15 min idle (~1 min cold start). Fine
> for portfolio/demos — warm the URL before a live demo. And do NOT use Render's
> Postgres (free only 30 days); the DB stays on Neon.

### Angular (Vercel)
1. Point Vercel at the repo and **set Root Directory to `web/`** — this is the
   critical monorepo setting. From then on Vercel treats `web/` as the whole app:
   it finds the `package.json` there, runs the build, and ignores `api/` and
   `.github/`. Without it, Vercel looks at the repo root, finds no `package.json`,
   and the build fails.
2. Build command `ng build`, output dir `dist/web/browser`.
3. Set `apiUrl` to the Render URL.
4. **Set Ignored Build Step** to `git diff --quiet HEAD^ HEAD -- web/` so a commit
   that only touches `api/` doesn't trigger a needless frontend rebuild. (The
   build would succeed anyway since it only builds `web/`, but this saves build
   minutes and avoids redeploying the frontend for backend-only changes.)

Total cost: $0.

## Deployment Topology: Two Independent Paths

This is a monorepo, but it is **not** deployed as one unit. Vercel and Render
each own one tier and watch one folder:

```
        git push
           │
   ┌───────┴────────┐
   ▼                ▼
Vercel           Render
(watches web/)   (watches api/)
   │                │
   ▼                ▼
Angular SPA      .NET API
(static CDN)     (container)
```

- **Vercel** auto-deploys `web/` on push via its native GitHub integration
  (Root Directory = `web/`).
- **Render** auto-deploys `api/` on push the same way (Root Directory = `api/`,
  builds the Dockerfile). No GitHub Action required for either tier.

Both hosts watch their own folder, so the two tiers deploy independently — the
more realistic architecture and a good thing to explain in interviews.

Optional GitHub Action: only add one if you want **tests to gate a deploy** (e.g.
run the .NET test suite, and only trigger Render's deploy hook if it passes). For
a portfolio project, the built-in Git auto-deploy on both hosts is enough — no
workflow file needed.

## Gotcha: Cold Starts

Free-tier containers (Render, Fly) **spin down when idle** and take a few seconds
to wake on the first request. Neon similarly sleeps and wakes. Fine for a
portfolio — just hit the URL once a minute before a live demo to keep it warm.

## What This Teaches (resume-relevant skills)

- .NET 10 minimal APIs (C# 14, EF Core 10, ASP.NET Core 10)
- EF Core with Postgres
- Google OAuth + JWT auth with ASP.NET Core Identity
- Containerization with Docker
- Angular with a real API (HTTP interceptor for Bearer tokens)
- Git-based continuous deployment: Render (API) + Vercel (frontend), each tier deployed independently from its own folder

The Docker + Postgres + Render combination also transfers directly to a Next.js
business track later — same database, same container concepts.

## Good First Build

Something CRUD-shaped with one interesting twist — e.g. a survey maker, which has
real relationships (surveys → questions → responses) that exercise EF Core
properly without being huge.
