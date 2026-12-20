using Result.PowerShell;

namespace Builder.PowerShell;

public interface IBuilder<TResult, TError> : IBuilder where TResult : notnull where TError : Exception
{
    Task<Result<TResult, TError>> BuildAsync(CancellationToken cancellationToken = default);
    Reference<Result<TResult, TError>> Reference();
}
