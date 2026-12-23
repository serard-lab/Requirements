namespace RaC.Interchange.Sysml;

/// <summary>A SysML text, with the name that diagnostics give it.</summary>
/// <param name="Path">Relative to the workspace, with / between folders, such as models/system/Saga.sysml.</param>
/// <param name="IsLibrary">Whether the file is a pinned library, whose elements belong to no system.</param>
public sealed record SourceFile(string Path, string Text, bool IsLibrary = false);

/// <summary>A place in a source file.</summary>
/// <param name="Start">The offset of its first character, from 0.</param>
/// <param name="Line">From 1.</param>
/// <param name="Column">From 1.</param>
public readonly record struct SourceSpan(string File, int Start, int Length, int Line, int Column)
{
    public int End => Start + Length;

    /// <summary>file(line,column), as compilers write a location.</summary>
    public override string ToString() => $"{File}({Line},{Column})";
}

public enum DiagnosticSeverity
{
    /// <summary>The model cannot be used until it is corrected.</summary>
    Error,
    Warning,
    /// <summary>Something that the reader leaves at the source, such as a construct outside the subset.</summary>
    Information
}

/// <param name="Code">A stable name for the kind of problem, such as sysml-unresolved.</param>
public sealed record SysmlDiagnostic(string Code, DiagnosticSeverity Severity, string Message, SourceSpan Span)
{
    public override string ToString() => $"{Span}: {Severity.ToString().ToLowerInvariant()}: {Code}: {Message}";
}
