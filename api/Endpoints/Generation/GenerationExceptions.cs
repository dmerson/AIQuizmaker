namespace QuizMaker.Api.Endpoints.Generation;

/// <summary>The AI provider was unreachable or returned a non-success status after retries.</summary>
public sealed class AiUnavailableException : Exception
{
    public AiUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>The AI returned a response that did not match the expected tool schema, even after one retry.</summary>
public sealed class AiInvalidResponseException : Exception
{
    public AiInvalidResponseException(string message) : base(message) { }
}
