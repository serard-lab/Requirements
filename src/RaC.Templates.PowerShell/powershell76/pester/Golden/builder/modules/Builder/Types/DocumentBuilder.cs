using Result.PowerShell;

namespace Builder.PowerShell;

public sealed class DocumentBuilder
{
    public string? Title => throw new NotImplementedException();
    public IReadOnlyList<string> Sections => throw new NotImplementedException();
    public DocumentBuilder SetTitle(string title) => throw new NotImplementedException("Not implemented: BUILDER:OP-SET-TITLE");
    public DocumentBuilder AddSection(string section) => throw new NotImplementedException("Not implemented: BUILDER:OP-ADD-SECTION");
    public Result<Document, BuildError> Build() => throw new NotImplementedException("Not implemented: BUILDER:OP-BUILD");
}
