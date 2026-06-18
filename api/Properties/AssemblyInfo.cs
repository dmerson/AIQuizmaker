using System.Runtime.CompilerServices;

// Allow the test project to access internal types (e.g. AnthropicHttpClient
// for unit-level spec testing via stub HttpMessageHandler).
[assembly: InternalsVisibleTo("QuizMaker.Api.Tests")]
