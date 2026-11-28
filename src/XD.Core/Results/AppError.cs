namespace XdLauncher.Core;

public enum ErrorCode
{
    None,
    InvalidInput,
    NotFound,
    Unauthorized,
    Cancelled,
    Network,
    Io,
    Integrity,
    Configuration,
    Platform,
    Migration,
    Unknown
}

public sealed record AppError(ErrorCode Code, string Message, Exception? Exception = null)
{
    public static AppError From(ErrorCode code, string message) => new(code, message);

    public static AppError FromException(ErrorCode code, string context, Exception exception)
        => new(code, string.IsNullOrWhiteSpace(context) ? exception.Message : $"{context}: {exception.Message}", exception);

    public override string ToString() => $"[{Code}] {Message}";
}
