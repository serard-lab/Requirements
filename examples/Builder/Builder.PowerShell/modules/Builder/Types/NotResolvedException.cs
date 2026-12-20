namespace Builder.PowerShell;

/// <summary>What a reference list would throw for an item without a value. C# throws it, so it is C#.</summary>
public class NotResolvedException : Exception
{
    public NotResolvedException(string message) : base(message)
    {
    }
}
