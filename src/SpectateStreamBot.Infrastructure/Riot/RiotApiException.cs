using System.Net;

namespace SpectateStreamBot.Infrastructure.Riot;

public class RiotApiException : Exception
{
    public RiotApiException(HttpStatusCode statusCode, string message)
        : base(message)
    {
        StatusCode = statusCode;
    }

    public HttpStatusCode StatusCode { get; }
}

public sealed class RiotRateLimitedException : RiotApiException
{
    public RiotRateLimitedException(TimeSpan? retryAfter)
        : base((HttpStatusCode)429, "Riot API rate limit exceeded.")
    {
        RetryAfter = retryAfter;
    }

    public TimeSpan? RetryAfter { get; }
}
