namespace Result.PowerShell;

public sealed record Result<T, E>
{
    private Result() { }
    public bool IsOk => throw new NotImplementedException();
    public T Value => throw new NotImplementedException();
    public E Error => throw new NotImplementedException();
    public static Result<T, E> Ok(T @value) => throw new NotImplementedException();
    public static Result<T, E> Err(E error) => throw new NotImplementedException();
    public Result<U, E> Map<U>(Func<T, U> transform) => throw new NotImplementedException("Not implemented: RESULT:OP-MAP");
}
