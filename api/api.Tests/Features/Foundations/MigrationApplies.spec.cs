// FOUND-2 — EF Core migration creates expected tables
//
// Boots WebApplicationFactory<Program> with Development environment so that
// user-secrets supply the real Neon connection string. Queries
// information_schema.tables to assert both `users` and `refresh_tokens` exist.

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuizMaker.Api.Data;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Foundations;

public sealed class MigrationAppliesFeature
{
    public sealed class TablesExistInDatabase
        : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> factory;

        public TablesExistInDatabase(WebApplicationFactory<Program> factory)
        {
            this.factory = factory.WithWebHostBuilder(b =>
                b.UseEnvironment("Development"));
        }

        private string? QueryTableName(string tableName)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return db.Database
                .SqlQueryRaw<string>(
                    "SELECT table_name::text FROM information_schema.tables WHERE table_schema = 'public' AND table_name = {0}",
                    tableName)
                .AsEnumerable()
                .FirstOrDefault();
        }

        [Fact]
        public void users_table_exists()
            => Assert.Equal("users", QueryTableName("users"));

        [Fact]
        public void refresh_tokens_table_exists()
            => Assert.Equal("refresh_tokens", QueryTableName("refresh_tokens"));
    }
}
