using CueBridge.Domain.Common;
namespace CueBridge.Application.Queue;
public static class RetryPolicy
{
    public static TimeSpan? Delay(Exception exception, int completedAttempts)
    {
        if (completedAttempts >= 4 || exception is not AppException { Retryable:true } error || error.Code != "RateLimited") return null;
        return error.RetryAfter ?? TimeSpan.FromSeconds(Math.Pow(2,completedAttempts) + Random.Shared.NextDouble());
    }
}
