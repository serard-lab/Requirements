namespace Builder.PowerShell;

/// <summary>A member that a validation error is about, with the type that declares it.</summary>
public record MemberName(string Name, Type DeclaringType);
