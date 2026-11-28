namespace XdLauncher.Tests;

public static class Check
{
    public static void True(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void False(bool condition, string message) => True(!condition, message);

    public static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{message}: esperado '{expected}', obtenido '{actual}'.");
    }

    public static void Contains(string text, string fragment, string message)
    {
        if (!text.Contains(fragment, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"{message}: '{text}' no contiene '{fragment}'.");
    }

    public static TException Throws<TException>(Action action, string message) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException exception)
        {
            return exception;
        }
        throw new InvalidOperationException($"{message}: no se lanzó {typeof(TException).Name}.");
    }
}
