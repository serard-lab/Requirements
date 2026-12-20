using Result.PowerShell;

namespace Builder.PowerShell;

public interface IBuilder<TClass> : IBuilder where TClass : notnull
{
    Task<Result<Reference<TClass>>> BuildAsync(VisitedObjects? visitedObjects = null, CancellationToken cancellationToken = default);
    Reference<TClass> Reference();
}
