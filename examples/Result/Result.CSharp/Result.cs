namespace Result.CSharp;

public sealed record Result<T, E>
{
    private readonly T? value;
    private readonly E? error;

    private Result(bool isOk, T? value, E? error) =>
        (IsOk, this.value, this.error) = (isOk, value, error);

    public bool IsOk { get; }
    public T Value => IsOk ? value! : throw new InvalidOperationException("An error has no value.");
    public E Error => !IsOk ? error! : throw new InvalidOperationException("A success has no error.");

    public static Result<T, E> Ok(T value) => new(true, value, default);
    public static Result<T, E> Err(E error) => new(false, default, error);

    public Result<U, E> Map<U>(Func<T, U> transform) =>
        IsOk ? Result<U, E>.Ok(transform(Value)) : Result<U, E>.Err(Error);
}
