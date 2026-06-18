// FOUND-1 — Health check endpoint
//
// Verifies the GET /health endpoint returns HTTP 200. Uses
// WebApplicationFactory<Program> to boot the real application in-process.

using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace QuizMaker.Api.Tests.Features.Foundations;

public sealed class HealthFeature
{
    public sealed class HealthEndpointIsReachable
        : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly HttpResponseMessage response;

        public HealthEndpointIsReachable(WebApplicationFactory<Program> factory)
        {
            var client = factory.CreateClient();
            response = client.GetAsync("/health").GetAwaiter().GetResult();
        }

        [Fact]
        public void responds_with_200_ok()
            => Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
