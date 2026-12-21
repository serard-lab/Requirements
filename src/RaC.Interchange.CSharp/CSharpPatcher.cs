using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Host.Mef;
using Microsoft.CodeAnalysis.Rename;

namespace RaC.Interchange.CSharp;

/// <summary>The C# sources of one workspace, which the patcher compiles together, with the workspaces whose types they use.</summary>
/// <param name="Name">The name of the workspace, such as Orders.CSharp.</param>
/// <param name="Sources">Every C# file of the workspace, by the path that the result names it with.</param>
/// <param name="References">The names of the other projects that it uses, such as Contracts.CSharp.</param>
public sealed record CSharpProject(string Name, IReadOnlyList<CSharpSource> Sources, IReadOnlyList<string> References);

/// <summary>A change of a declaration of a project, named as the code names it now.</summary>
/// <param name="Project">The name of the project that declares the type.</param>
/// <param name="Type">The type, such as RequestPayment.</param>
public abstract record CSharpChange(string Project, string Type);

/// <summary>A rename of a type, or of a member of it, with every use in every project.</summary>
/// <param name="Member">The member, or null for the type itself.</param>
public sealed record CSharpRename(string Project, string Type, string? Member, string Name) : CSharpChange(Project, Type);

/// <summary>A new type of a field, a property or a parameter of a positional record: its declaration alone.</summary>
/// <param name="Written">The type as C# writes it, such as IReadOnlyList&lt;int&gt;.</param>
public sealed record CSharpRetype(string Project, string Type, string Member, string Written) : CSharpChange(Project, Type);

/// <summary>A source whose text the patch changes.</summary>
/// <param name="Path">Its path, as the project gave it.</param>
/// <param name="NewPath">Where it goes: the same path, or the name of the type that it declares when the type is renamed.</param>
public sealed record CSharpPatched(string Path, string NewPath, string Text);

/// <param name="Changed">The sources that change, in the order of the projects.</param>
/// <param name="Refused">Why a change was not made, one line each.</param>
public sealed record CSharpPatch(IReadOnlyList<CSharpPatched> Changed, IReadOnlyList<string> Refused);

/// <summary>
/// Makes code follow its design with the semantic tools of C#: a rename is Roslyn's own, which renames every use that
/// the compilation binds, in every project given; a new type changes the declaration only, and the code that uses the
/// member is its author's to adapt. Nothing is written: the result is the text of each changed source.
/// </summary>
public static class CSharpPatcher
{
    /// <summary>Patches the sources of the projects, renames after the new types, so that each change finds its declaration by the name that the code has when it is made.</summary>
    public static CSharpPatch Patch(IReadOnlyList<CSharpProject> projects, IReadOnlyList<CSharpChange> changes, CancellationToken cancel = default)
    {
        using var workspace = new AdhocWorkspace(MefHostServices.DefaultHost);
        var solution = workspace.CurrentSolution;
        var parse = new CSharpParseOptions(LanguageVersion.Preview);
        var platform = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToList();
        var ids = projects.ToDictionary(project => project.Name, _ => ProjectId.CreateNewId(), StringComparer.Ordinal);
        var paths = new Dictionary<DocumentId, string>();
        foreach (var project in projects)
        {
            solution = solution.AddProject(ProjectInfo.Create(ids[project.Name], VersionStamp.Create(), project.Name, project.Name, LanguageNames.CSharp,
                parseOptions: parse, compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable),
                metadataReferences: platform, projectReferences: project.References.Where(ids.ContainsKey).Select(reference => new ProjectReference(ids[reference]))));
            foreach (var source in project.Sources)
            {
                var id = DocumentId.CreateNewId(ids[project.Name]);
                solution = solution.AddDocument(id, Path.GetFileName(source.Path), source.Text, filePath: source.Path);
                paths[id] = source.Path;
            }
        }
        var original = solution;
        var refused = new List<string>();
        var moved = new Dictionary<DocumentId, string>();

        foreach (var retype in changes.OfType<CSharpRetype>())
        {
            if (Declaration(solution, ids, retype, cancel) is not ({ } document, { } typeSyntax))
            {
                refused.Add($"{retype.Type}.{retype.Member}: {retype.Project} declares no field, property or record parameter of this name.");
                continue;
            }
            var root = document.GetSyntaxRootAsync(cancel).GetAwaiter().GetResult()!;
            var written = SyntaxFactory.ParseTypeName(retype.Written).WithTriviaFrom(typeSyntax);
            solution = solution.WithDocumentSyntaxRoot(document.Id, root.ReplaceNode(typeSyntax, written));
        }

        // Members first, while their types still have the names that the changes give.
        foreach (var rename in changes.OfType<CSharpRename>().OrderBy(rename => rename.Member == null))
        {
            if (Symbol(solution, ids, rename, cancel) is not { } symbol)
            {
                refused.Add($"{rename.Type}{(rename.Member == null ? "" : "." + rename.Member)}: {rename.Project} declares nothing of this name.");
                continue;
            }
            if (rename.Member == null)
                foreach (var location in symbol.Locations.Where(location => location.IsInSource))
                    if (solution.GetDocumentId(location.SourceTree) is { } id && Path.GetFileNameWithoutExtension(paths[id]) == rename.Type)
                        moved[id] = Path.Combine(Path.GetDirectoryName(paths[id]) ?? "", rename.Name + Path.GetExtension(paths[id])).Replace('\\', '/');
            solution = Renamer.RenameSymbolAsync(solution, symbol, new SymbolRenameOptions(), rename.Name, cancel).GetAwaiter().GetResult();
        }

        var changed = new List<CSharpPatched>();
        foreach (var project in projects)
            foreach (var id in solution.GetProject(ids[project.Name])!.DocumentIds.OrderBy(id => paths[id], StringComparer.Ordinal))
            {
                var text = solution.GetDocument(id)!.GetTextAsync(cancel).GetAwaiter().GetResult().ToString();
                if (text != original.GetDocument(id)!.GetTextAsync(cancel).GetAwaiter().GetResult().ToString() || moved.ContainsKey(id))
                    changed.Add(new(paths[id], moved.GetValueOrDefault(id) ?? paths[id], text));
            }
        return new(changed, refused);
    }

    private static INamedTypeSymbol? Type(Solution solution, IReadOnlyDictionary<string, ProjectId> ids, CSharpChange change, CancellationToken cancel)
    {
        if (!ids.TryGetValue(change.Project, out var id)) return null;
        var compilation = solution.GetProject(id)!.GetCompilationAsync(cancel).GetAwaiter().GetResult()!;
        return compilation.GetSymbolsWithName(change.Type, SymbolFilter.Type, cancel).OfType<INamedTypeSymbol>()
            .FirstOrDefault(type => type.ContainingType == null && type.Locations.Any(location => location.IsInSource));
    }

    // A member of a positional record is its parameter: Roslyn renames the property that it gives with it.
    private static ISymbol? Symbol(Solution solution, IReadOnlyDictionary<string, ProjectId> ids, CSharpRename rename, CancellationToken cancel)
    {
        if (Type(solution, ids, rename, cancel) is not { } type) return null;
        if (rename.Member == null) return type;
        return (ISymbol?)type.InstanceConstructors.SelectMany(constructor => constructor.Parameters)
                .FirstOrDefault(parameter => parameter.Name == rename.Member && parameter.Locations.Any(location => location.IsInSource && location.SourceTree?.GetRoot(cancel).FindNode(location.SourceSpan) is ParameterSyntax { Parent.Parent: RecordDeclarationSyntax }))
            ?? type.GetMembers(rename.Member).FirstOrDefault(member => !member.IsImplicitlyDeclared);
    }

    private static (Document Document, TypeSyntax Type)? Declaration(Solution solution, IReadOnlyDictionary<string, ProjectId> ids, CSharpRetype retype, CancellationToken cancel)
    {
        if (Type(solution, ids, retype, cancel) is not { } type) return null;
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var node = reference.GetSyntax(cancel);
            TypeSyntax? found = node switch
            {
                RecordDeclarationSyntax { ParameterList: { } parameters } when parameters.Parameters.FirstOrDefault(parameter => parameter.Identifier.Text == retype.Member) is { Type: { } held } => held,
                _ => null
            };
            found ??= ((TypeDeclarationSyntax)node).Members.Select(member => member switch
            {
                PropertyDeclarationSyntax property when property.Identifier.Text == retype.Member => property.Type,
                FieldDeclarationSyntax field when field.Declaration.Variables.Any(variable => variable.Identifier.Text == retype.Member) => field.Declaration.Type,
                _ => null
            }).FirstOrDefault(each => each != null);
            if (found != null && solution.GetDocument(node.SyntaxTree) is { } document) return (document, found);
        }
        return null;
    }
}
