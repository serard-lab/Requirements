using System.Collections.Concurrent;
using DataAnnotationsValidationResult = System.ComponentModel.DataAnnotations.ValidationResult;

namespace Builder.PowerShell;

/// <summary>The errors of a validation, by member. Threads may add errors at once.</summary>
public sealed class ValidationResult
{
    private readonly ConcurrentDictionary<MemberName, ConcurrentQueue<Exception>> _errors = new();

    public bool IsSuccess => _errors.IsEmpty;

    // BUILDER:OP-ADD-ERROR
    public void AddError(MemberName memberName, Exception exception)
    {
        if (exception is null) throw new ArgumentNullException(nameof(exception));

        var exceptions = _errors.GetOrAdd(memberName, static _ => new ConcurrentQueue<Exception>());
        exceptions.Enqueue(exception);
    }

    // BUILDER:OP-ADD-ERRORS
    public void AddErrors(MemberName memberName, IEnumerable<Exception> exceptions)
    {
        if (exceptions is null) throw new ArgumentNullException(nameof(exceptions));

        var queuedExceptions = _errors.GetOrAdd(memberName, static _ => new ConcurrentQueue<Exception>());

        foreach (var exception in exceptions)
        {
            if (exception is null)
            {
                continue;
            }

            queuedExceptions.Enqueue(exception);
        }
    }

    // BUILDER:OP-ADD-ERROR-PAIRS
    public void AddErrors(IEnumerable<(MemberName memberName, Exception exception)> errors)
    {
        if (errors is null) throw new ArgumentNullException(nameof(errors));

        foreach (var (memberName, exception) in errors)
        {
            AddError(memberName, exception);
        }
    }

    // BUILDER:OP-TO-VALIDATION-ERROR
    public DataAnnotationsValidationResult ToDataAnnotationsValidationResult()
    {
        if (IsSuccess)
        {
            return new DataAnnotationsValidationResult("Validation failed.");
        }

        var memberNames = new HashSet<string>(StringComparer.Ordinal);
        var messages = new List<string>();

        foreach (var entry in _errors)
        {
            memberNames.Add($"{entry.Key.DeclaringType.FullName}.{entry.Key.Name}");

            foreach (var exception in entry.Value)
            {
                messages.Add(exception.Message);
            }
        }

        var message = messages.Count == 0 ? "Validation failed." : string.Join("; ", messages);
        return new DataAnnotationsValidationResult(message, memberNames);
    }
}
