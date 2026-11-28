namespace XdLauncher.Core;

public enum AppLogLevel
{
    Debug,
    Info,
    Warning,
    Error
}

public interface IAppLogger
{
    void Log(AppLogLevel level, string eventName, IReadOnlyDictionary<string, object?>? fields = null, Exception? exception = null);
}

public static class AppLoggerExtensions
{
    public static void Debug(this IAppLogger logger, string eventName, IReadOnlyDictionary<string, object?>? fields = null)
        => logger.Log(AppLogLevel.Debug, eventName, fields);

    public static void Info(this IAppLogger logger, string eventName, IReadOnlyDictionary<string, object?>? fields = null)
        => logger.Log(AppLogLevel.Info, eventName, fields);

    public static void Warn(this IAppLogger logger, string eventName, IReadOnlyDictionary<string, object?>? fields = null)
        => logger.Log(AppLogLevel.Warning, eventName, fields);

    public static void Error(this IAppLogger logger, string eventName, Exception? exception = null, IReadOnlyDictionary<string, object?>? fields = null)
        => logger.Log(AppLogLevel.Error, eventName, fields, exception);
}
