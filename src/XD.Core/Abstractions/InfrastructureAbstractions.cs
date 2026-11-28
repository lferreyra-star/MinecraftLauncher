namespace XdLauncher.Core;

public interface ISecureStore
{
    byte[] Protect(byte[] plaintext);
    byte[] Unprotect(byte[] protectedData);

    string ProtectText(string plaintext);
    string? UnprotectText(string? protectedText);
}

public interface IClock
{
    DateTimeOffset UtcNow { get; }
    DateTimeOffset LocalNow { get; }
}

public interface IOperationContext
{
    CancellationToken Token { get; }
    bool IsCancellationRequested { get; }
    void ThrowIfCancellationRequested();
}
