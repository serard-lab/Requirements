using Result.CSharp;

namespace Builder.CSharp;

public enum BuildError { MissingTitle }
public sealed record Document(string Title, IReadOnlyList<string> Sections);

public sealed class DocumentBuilder
{
    private readonly List<string> sections = [];
    public string? Title { get; private set; }
    public IReadOnlyList<string> Sections => sections.AsReadOnly();

    public DocumentBuilder SetTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        Title = title;
        return this;
    }

    public DocumentBuilder AddSection(string section)
    {
        ArgumentNullException.ThrowIfNull(section);
        sections.Add(section);
        return this;
    }

    public Result<Document, BuildError> Build() => Title is null
        ? Result<Document, BuildError>.Err(BuildError.MissingTitle)
        : Result<Document, BuildError>.Ok(new Document(Title, Array.AsReadOnly(sections.ToArray())));
}
