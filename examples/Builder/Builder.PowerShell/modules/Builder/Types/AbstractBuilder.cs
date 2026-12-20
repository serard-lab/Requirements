using Result.PowerShell;
using DataAnnotationsValidationResult = System.ComponentModel.DataAnnotations.ValidationResult;

namespace Builder.PowerShell;

/// <summary>
/// Builds an object once: it validates, then instantiates, and resolves its reference to the object. A subclass writes
/// the hooks ValidateAsync, Instantiate and BuildException. A PowerShell class can: it overrides protected members.
/// </summary>
public abstract class AbstractBuilder<TClass> : IBuilder<TClass> where TClass : notnull
{
    private readonly Reference<TClass> _reference = new();
    private readonly SemaphoreSlim _buildLock = new(1, 1);

    // BUILDER:OP-REFERENCE
    public Reference<TClass> Reference() => _reference;

    // BUILDER:OP-BUILD
    public virtual async Task<Result<Reference<TClass>>> BuildAsync(VisitedObjects? visitedObjects = null, CancellationToken cancellationToken = default)
    {
        visitedObjects ??= new VisitedObjects();

        if (visitedObjects.IsVisited(this, this))
            return Result<Reference<TClass>>.Success(_reference);

        if (_reference.IsResolved)
            return Result<Reference<TClass>>.Success(_reference);

        return await BuildAsyncLocked(visitedObjects, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Reference<TClass>>> BuildAsyncLocked(VisitedObjects visitedObjects, CancellationToken cancellationToken)
    {
        await _buildLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (_reference.IsResolved)
                return Result<Reference<TClass>>.Success(_reference);

            var validationResult = await ValidateAsync(cancellationToken).ConfigureAwait(false);

            if (HasValidationErrors(validationResult))
                return Result<Reference<TClass>>.Failure(ToFailureValidationResult(validationResult));

            return await InstantiateAndResolve(visitedObjects, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _buildLock.Release();
        }
    }

    private async Task<Result<Reference<TClass>>> InstantiateAndResolve(VisitedObjects visitedObjects, CancellationToken cancellationToken)
    {
        var instantiateResult = await Instantiate(_reference, visitedObjects, cancellationToken).ConfigureAwait(false);

        if (!instantiateResult.IsSuccess)
            return instantiateResult;

        var builtReference = instantiateResult.ValueOrThrow();

        if (ReferenceEquals(builtReference, _reference))
            return instantiateResult;

        if (!builtReference.TryResolved(out var referenced))
        {
            return Result<Reference<TClass>>.Failure(
                new DataAnnotationsValidationResult("Instantiate must return the provided reference or a resolved reference."));
        }

        _reference.Resolve(referenced);
        return Result<Reference<TClass>>.Success(_reference);
    }

    protected static bool HasValidationErrors(Result<ValidationResult> validationResult)
    {
        if (!validationResult.IsSuccess)
        {
            return true;
        }

        return !validationResult.ValueOrThrow().IsSuccess;
    }

    protected static DataAnnotationsValidationResult ToFailureValidationResult(Result<ValidationResult> validationResult)
    {
        if (!validationResult.IsSuccess)
        {
            return validationResult.ValidationResult!;
        }

        return validationResult.ValueOrThrow().ToDataAnnotationsValidationResult();
    }

    protected abstract Exception BuildException(Result<ValidationResult> validationResult);

    protected abstract Task<Result<Reference<TClass>>> Instantiate(
        Reference<TClass> reference,
        VisitedObjects visitedObjects,
        CancellationToken cancellationToken = default);

    protected abstract Task<Result<ValidationResult>> ValidateAsync(CancellationToken cancellationToken = default);
}
