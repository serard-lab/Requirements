namespace Result.PowerShell;

/// <summary>Non-generic marker interface for all Result types.</summary>
/// <remarks>
/// <b>Thread safety:</b> all implementations in this assembly are immutable after construction
/// and safe to share across threads without synchronization.
/// </remarks>
public interface IResult
{
    bool IsSuccess { get; }
    bool IsFailure { get; }
}
