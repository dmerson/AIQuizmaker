// GEN-1 — POST /sources runs two-pass generation in a single transaction
//
// Drives the full request path through WebApplicationFactory with a faked
// Anthropic adapter. Asserts that the source, concepts, and questions are all
// committed atomically and returned in the 201 response body.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuizMaker.Api.Data;
using QuizMaker.Api.Models;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Sources;

public sealed class CreateSourceWithGeneration : IClassFixture<QuizMakerFactory>
{
    private readonly QuizMakerFactory _factory;
    private readonly HttpResponseMessage _response;
    private readonly JsonElement _body;

    public CreateSourceWithGeneration(QuizMakerFactory baseFactory)
    {
        _factory = baseFactory.WithFakeAnthropic(
            FakeAnthropic.WithConcepts(("Alpha", "First"), ("Beta", "Second"))
                         .AndMcQuestions(
                             ("Alpha", "Q-alpha?", new[] { "a", "b", "c", "d" }, 0),
                             ("Beta",  "Q-beta?",  new[] { "w", "x", "y", "z" }, 1)));

        var client = _factory.CreateAuthenticatedClient(_factory.SeedUser());

        _response = client.PostAsJsonAsync("/sources",
            new { text = "Alpha and Beta are two key concepts that every learner must understand thoroughly." })
            .GetAwaiter().GetResult();

        var raw = _response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        using var doc = JsonDocument.Parse(raw);
        _body = doc.RootElement.Clone();
    }

    // ── HTTP contract ────────────────────────────────────────────────────────────

    [Fact]
    public void responds_201_created()
        => Assert.Equal(HttpStatusCode.Created, _response.StatusCode);

    // ── Concepts in response body ────────────────────────────────────────────────

    [Fact]
    public void response_includes_two_concepts()
    {
        var concepts = _body.GetProperty("concepts");
        Assert.Equal(2, concepts.GetArrayLength());
    }

    // ── Questions in response body ───────────────────────────────────────────────

    [Fact]
    public void response_includes_two_questions()
    {
        var questions = _body.GetProperty("questions");
        Assert.Equal(2, questions.GetArrayLength());
    }

    [Fact]
    public void every_question_kind_is_multiple_choice()
    {
        foreach (var q in _body.GetProperty("questions").EnumerateArray())
            Assert.Equal("multiple_choice", q.GetProperty("kind").GetString());
    }

    // ── DB persistence (transaction must have committed) ─────────────────────────

    [Fact]
    public void persists_concepts_to_the_db()
    {
        var sourceId = _body.GetProperty("id").GetInt32();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var count = db.Concepts.Count(c => c.SourceId == sourceId);
        Assert.Equal(2, count);
    }

    [Fact]
    public void persists_questions_to_the_db()
    {
        var sourceId = _body.GetProperty("id").GetInt32();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var count = db.Questions.Count(q => q.SourceId == sourceId);
        Assert.Equal(2, count);
    }

    [Fact]
    public void questions_are_tagged_to_persisted_concepts()
    {
        var sourceId = _body.GetProperty("id").GetInt32();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var persistedConceptIds = db.Concepts
            .Where(c => c.SourceId == sourceId)
            .Select(c => c.Id)
            .ToHashSet();

        var persistedQuestions = db.Questions
            .Where(q => q.SourceId == sourceId)
            .ToList();

        Assert.All(persistedQuestions, q =>
            Assert.Contains(q.ConceptId, persistedConceptIds));
    }
}
