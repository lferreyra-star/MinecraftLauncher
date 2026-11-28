using XdLauncher.Core;

namespace XdLauncher.Infrastructure;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    public DateTimeOffset LocalNow => DateTimeOffset.Now;
}

public sealed class OperationContext : IOperationContext
{
    private readonly CancellationTokenSource _source;

    public OperationContext(CancellationToken token = default) => _source = CancellationTokenSource.CreateLinkedTokenSource(token);

    public OperationContext(TimeSpan timeout, CancellationToken token = default)
        : this(token) => _source.CancelAfter(timeout);

    public CancellationToken Token => _source.Token;
    public bool IsCancellationRequested => _source.IsCancellationRequested;

    public void ThrowIfCancellationRequested() => _source.Token.ThrowIfCancellationRequested();

    public void Cancel() => _source.Cancel();

    public void Dispose() => _source.Dispose();
}
