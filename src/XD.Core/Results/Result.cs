namespace XdLauncher.Core;

public readonly struct Result
{
    private readonly AppError? _error;

    private Result(bool isSuccess, AppError? error)
    {
        IsSuccess = isSuccess;
        _error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public AppError Error => ErrorOrThrow();

    public static Result Success() => new(true, null);
    public static Result Failure(AppError error) => new(false, error ?? throw new ArgumentNullException(nameof(error)));
    public static Result Failure(ErrorCode code, string message) => Failure(AppError.From(code, message));

    public static implicit operator Result(AppError error) => Failure(error);

    private AppError ErrorOrThrow()
        => _error ?? throw new InvalidOperationException("El resultado no contiene un error.");
}

public readonly struct Result<T>
{
    private readonly AppError? _error;

    private Result(bool isSuccess, T? value, AppError? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        _error = error;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public T? Value { get; }
    public AppError Error => ErrorOrThrow();

    public static Result<T> Success(T value) => new(true, value, null);
    public static Result<T> Failure(AppError error) => new(false, default, error ?? throw new ArgumentNullException(nameof(error)));
    public static Result<T> Failure(ErrorCode code, string message) => Failure(AppError.From(code, message));

    public static implicit operator Result<T>(T value) => Success(value);
    public static implicit operator Result<T>(AppError error) => Failure(error);

    public TResult Match<TResult>(Func<T, TResult> onSuccess, Func<AppError, TResult> onFailure)
        => IsSuccess ? onSuccess(Value!) : onFailure(Error);

    public Result<TResult> Map<TResult>(Func<T, TResult> mapper)
        => IsSuccess ? Result<TResult>.Success(mapper(Value!)) : Result<TResult>.Failure(Error);

    public T ValueOr(T fallback) => IsSuccess ? Value! : fallback;

    private AppError ErrorOrThrow()
        => _error ?? throw new InvalidOperationException("El resultado no contiene un error.");
}
