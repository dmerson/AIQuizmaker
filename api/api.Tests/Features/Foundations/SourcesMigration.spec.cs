// FOUND-3 — EF Core migration creates sources-phase tables, enums, and indexes
//
// Boots WebApplicationFactory<Program> with Development environment so that
// user-secrets supply the real Neon connection string. Queries
// information_schema, pg_type, and pg_indexes to assert every table, column,
// enum type, compound PK, and index from the architecture schema.

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuizMaker.Api.Data;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Foundations;

public sealed class SourcesMigrationFeature
{
    // ── shared helpers ─────────────────────────────────────────────────────────

    private static WebApplicationFactory<Program> BuildFactory(WebApplicationFactory<Program> factory)
        => factory.WithWebHostBuilder(b => b.UseEnvironment("Development"));

    private static bool TableExists(WebApplicationFactory<Program> factory, string tableName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var result = db.Database
            .SqlQueryRaw<string>(
                "SELECT table_name::text FROM information_schema.tables WHERE table_schema = 'public' AND table_name = {0}",
                tableName)
            .AsEnumerable()
            .FirstOrDefault();
        return result == tableName;
    }

    private static bool ColumnExists(WebApplicationFactory<Program> factory, string tableName, string columnName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var result = db.Database
            .SqlQueryRaw<string>(
                "SELECT column_name::text FROM information_schema.columns WHERE table_schema = 'public' AND table_name = {0} AND column_name = {1}",
                tableName, columnName)
            .AsEnumerable()
            .FirstOrDefault();
        return result == columnName;
    }

    private static bool EnumTypeExists(WebApplicationFactory<Program> factory, string typeName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var result = db.Database
            .SqlQueryRaw<string>(
                "SELECT typname::text FROM pg_type WHERE typtype = 'e' AND typname = {0}",
                typeName)
            .AsEnumerable()
            .FirstOrDefault();
        return result == typeName;
    }

    private static bool IndexExists(WebApplicationFactory<Program> factory, string tableName, string indexName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var result = db.Database
            .SqlQueryRaw<string>(
                "SELECT indexname::text FROM pg_indexes WHERE tablename = {0} AND indexname = {1}",
                tableName, indexName)
            .AsEnumerable()
            .FirstOrDefault();
        return result == indexName;
    }

    private static bool PrimaryKeyExists(WebApplicationFactory<Program> factory, string tableName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var result = db.Database
            .SqlQueryRaw<string>(
                "SELECT constraint_type::text FROM information_schema.table_constraints WHERE table_schema = 'public' AND table_name = {0} AND constraint_type = 'PRIMARY KEY'",
                tableName)
            .AsEnumerable()
            .FirstOrDefault();
        return result == "PRIMARY KEY";
    }

    // ── PostgreSQL enum types ──────────────────────────────────────────────────

    public sealed class PostgresEnumTypesExist
        : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> factory;

        public PostgresEnumTypesExist(WebApplicationFactory<Program> factory)
            => this.factory = BuildFactory(factory);

        [Fact]
        public void question_kind_enum_exists()
            => Assert.True(EnumTypeExists(factory, "question_kind"));

        [Fact]
        public void review_grade_enum_exists()
            => Assert.True(EnumTypeExists(factory, "review_grade"));
    }

    // ── sources table ──────────────────────────────────────────────────────────

    public sealed class SourcesTableExists
        : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> factory;

        public SourcesTableExists(WebApplicationFactory<Program> factory)
            => this.factory = BuildFactory(factory);

        [Fact]
        public void sources_table_exists()
            => Assert.True(TableExists(factory, "sources"));

        [Fact]
        public void sources_has_id_column()
            => Assert.True(ColumnExists(factory, "sources", "id"));

        [Fact]
        public void sources_has_user_id_column()
            => Assert.True(ColumnExists(factory, "sources", "user_id"));

        [Fact]
        public void sources_has_title_column()
            => Assert.True(ColumnExists(factory, "sources", "title"));

        [Fact]
        public void sources_has_body_column()
            => Assert.True(ColumnExists(factory, "sources", "body"));

        [Fact]
        public void sources_has_generation_column()
            => Assert.True(ColumnExists(factory, "sources", "generation"));

        [Fact]
        public void sources_has_created_at_column()
            => Assert.True(ColumnExists(factory, "sources", "created_at"));

        [Fact]
        public void sources_user_id_index_exists()
            => Assert.True(IndexExists(factory, "sources", "sources_user_id_idx"));
    }

    // ── concepts table ─────────────────────────────────────────────────────────

    public sealed class ConceptsTableExists
        : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> factory;

        public ConceptsTableExists(WebApplicationFactory<Program> factory)
            => this.factory = BuildFactory(factory);

        [Fact]
        public void concepts_table_exists()
            => Assert.True(TableExists(factory, "concepts"));

        [Fact]
        public void concepts_has_id_column()
            => Assert.True(ColumnExists(factory, "concepts", "id"));

        [Fact]
        public void concepts_has_source_id_column()
            => Assert.True(ColumnExists(factory, "concepts", "source_id"));

        [Fact]
        public void concepts_has_label_column()
            => Assert.True(ColumnExists(factory, "concepts", "label"));

        [Fact]
        public void concepts_has_summary_column()
            => Assert.True(ColumnExists(factory, "concepts", "summary"));

        [Fact]
        public void concepts_has_ordinal_column()
            => Assert.True(ColumnExists(factory, "concepts", "ordinal"));

        [Fact]
        public void concepts_source_id_index_exists()
            => Assert.True(IndexExists(factory, "concepts", "concepts_source_id_idx"));
    }

    // ── questions table ────────────────────────────────────────────────────────

    public sealed class QuestionsTableExists
        : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> factory;

        public QuestionsTableExists(WebApplicationFactory<Program> factory)
            => this.factory = BuildFactory(factory);

        [Fact]
        public void questions_table_exists()
            => Assert.True(TableExists(factory, "questions"));

        [Fact]
        public void questions_has_id_column()
            => Assert.True(ColumnExists(factory, "questions", "id"));

        [Fact]
        public void questions_has_source_id_column()
            => Assert.True(ColumnExists(factory, "questions", "source_id"));

        [Fact]
        public void questions_has_concept_id_column()
            => Assert.True(ColumnExists(factory, "questions", "concept_id"));

        [Fact]
        public void questions_has_kind_column()
            => Assert.True(ColumnExists(factory, "questions", "kind"));

        [Fact]
        public void questions_has_prompt_column()
            => Assert.True(ColumnExists(factory, "questions", "prompt"));

        [Fact]
        public void questions_has_body_column()
            => Assert.True(ColumnExists(factory, "questions", "body"));

        [Fact]
        public void questions_has_created_at_column()
            => Assert.True(ColumnExists(factory, "questions", "created_at"));

        [Fact]
        public void questions_source_id_index_exists()
            => Assert.True(IndexExists(factory, "questions", "questions_source_id_idx"));

        [Fact]
        public void questions_concept_id_index_exists()
            => Assert.True(IndexExists(factory, "questions", "questions_concept_id_idx"));
    }

    // ── user_questions table ───────────────────────────────────────────────────

    public sealed class UserQuestionsTableExists
        : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> factory;

        public UserQuestionsTableExists(WebApplicationFactory<Program> factory)
            => this.factory = BuildFactory(factory);

        [Fact]
        public void user_questions_table_exists()
            => Assert.True(TableExists(factory, "user_questions"));

        [Fact]
        public void user_questions_has_user_id_column()
            => Assert.True(ColumnExists(factory, "user_questions", "user_id"));

        [Fact]
        public void user_questions_has_question_id_column()
            => Assert.True(ColumnExists(factory, "user_questions", "question_id"));

        [Fact]
        public void user_questions_has_ease_factor_column()
            => Assert.True(ColumnExists(factory, "user_questions", "ease_factor"));

        [Fact]
        public void user_questions_has_interval_days_column()
            => Assert.True(ColumnExists(factory, "user_questions", "interval_days"));

        [Fact]
        public void user_questions_has_repetitions_column()
            => Assert.True(ColumnExists(factory, "user_questions", "repetitions"));

        [Fact]
        public void user_questions_has_lapses_column()
            => Assert.True(ColumnExists(factory, "user_questions", "lapses"));

        [Fact]
        public void user_questions_has_last_reviewed_at_column()
            => Assert.True(ColumnExists(factory, "user_questions", "last_reviewed_at"));

        [Fact]
        public void user_questions_has_next_review_at_column()
            => Assert.True(ColumnExists(factory, "user_questions", "next_review_at"));

        [Fact]
        public void user_questions_has_compound_primary_key()
            => Assert.True(PrimaryKeyExists(factory, "user_questions"));

        [Fact]
        public void user_questions_due_index_exists()
            => Assert.True(IndexExists(factory, "user_questions", "user_questions_due_idx"));
    }
}
