using Result.PowerShell;

namespace Builder.PowerShell;

/// <summary>
/// A builder in typed mode: its build gives the object, or the exception that TypedBuildException makes from the
/// validation. A subclass makes the object in InstantiateAsync.
/// </summary>
public abstract class AbstractBuilder<TClass, TException> :
    AbstractBuilder<TClass>,
    IBuilder<TClass, TException>
    where TClass : notnull
    where TException : Exception
{
    // BUILDER:OP-BUILD-TYPED
    public virtual async Task<Result<TClass, TException>> BuildAsync(CancellationToken cancellationToken = default)
    {
        var validationResult = await ValidateAsync(cancellationToken).ConfigureAwait(false);

        if (HasValidationErrors(validationResult))
        {
            return Result<TClass, TException>.Failure(TypedBuildException(validationResult));
        }

        return await InstantiateAsync(cancellationToken).ConfigureAwait(false);
    }

    protected sealed override Exception BuildException(Result<ValidationResult> validationResult) => TypedBuildException(validationResult);

    protected abstract TException TypedBuildException(Result<ValidationResult> validationResult);

    protected abstract Task<Result<TClass, TException>> InstantiateAsync(CancellationToken cancellationToken = default);

    Reference<Result<TClass, TException>> IBuilder<TClass, TException>.Reference()
    {
        throw new NotImplementedException();
    }
}
