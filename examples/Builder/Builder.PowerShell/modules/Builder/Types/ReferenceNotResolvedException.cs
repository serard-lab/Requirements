namespace Builder.PowerShell;

/// <summary>What a reference throws when it is read before its resolution. C# throws it, so it is C#.</summary>
public class ReferenceNotResolvedException : Exception
{
    public ReferenceNotResolvedException(string message) : base(message)
    {
    }
}
