namespace CueBridge.Domain.Common;

public sealed class AppException(string code, string message, bool retryable = false, TimeSpan? retryAfter = null) : Exception(message)
{
    public string Code { get; } = code;
    public bool Retryable { get; } = retryable;
    public TimeSpan? RetryAfter { get; } = retryAfter;
}

public static class Errors
{
    public static AppException Selection(string message) => new("NeedsSelection", message);
    public static string Safe(Exception ex) => ex is AppException a ? $"{a.Code}: {a.Message}" :
        ex is OperationCanceledException ? "Cancelled: 작업이 취소되었다." :
        ex is IOException ? "FileError: 파일 접근·디스크 공간·권한을 확인해야 한다." : "Unexpected: 처리하지 못했다. 도구 진단과 설정을 확인해야 한다.";
}
