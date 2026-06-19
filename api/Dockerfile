# syntax=docker/dockerfile:1
# Multi-stage build for the QuizMaker .NET 10 Web API.
# Build context is the REPOSITORY ROOT (so the api/ folder is reachable):
#   docker build -f api/Dockerfile -t quizmaker-api .
# On Render: set Dockerfile Path = api/Dockerfile, Docker Build Context = . (root).

# ── Build stage ──────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first (cached unless the csproj changes).
COPY api/api.csproj api/
RUN dotnet restore api/api.csproj

# Copy the rest of the api project and publish a framework-dependent build.
# (api/api.Tests is excluded by .dockerignore; UseAppHost=false skips the native
# launcher we don't need since we invoke `dotnet QuizMaker.Api.dll`.)
COPY api/ api/
RUN dotnet publish api/api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ── Runtime stage ────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Render provides $PORT; bind to it (default 8080 for local runs).
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "QuizMaker.Api.dll"]
