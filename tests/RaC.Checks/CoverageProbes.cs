using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using RaC.Graph;

// Statement coverage from source probes. One flag is set before each statement runs.
// Expression-bodied members, initializers and case guards hold no statement and are not counted.
internal sealed class CoverageProbes : CSharpSyntaxRewriter
{
    public const string Counter = "RaCCoverageProbes";
    private readonly List<int> lines = [];

    public string Instrument(string source) => Visit(CSharpSyntaxTree.ParseText(source).GetRoot())!.ToFullString();

    public string Declaration =>
        $"internal static class {Counter} {{ public static readonly bool[] Hits = new bool[{lines.Count}]; }}";

    public Coverage Score(string file, bool[] hits)
    {
        if (hits.Length != lines.Count) throw new InvalidDataException("Coverage probes and hits diverged.");
        var missed = lines.Where((_, index) => !hits[index]).Distinct().Order().ToArray();
        return new(file, hits.Count(hit => hit), hits.Length, missed);
    }

    public override SyntaxNode? Visit(SyntaxNode? node)
    {
        // A statement without braces gets a block, so its probe runs under the same condition.
        if (node is StatementSyntax statement && Counted(statement) &&
            statement.Parent is not (BlockSyntax or SwitchSectionSyntax or LabeledStatementSyntax or GlobalStatementSyntax))
            return SyntaxFactory.Block(Probe(statement), (StatementSyntax)base.Visit(statement)!);
        return base.Visit(node);
    }

    public override SyntaxNode? VisitBlock(BlockSyntax node) =>
        node.WithStatements(SyntaxFactory.List(node.Statements.SelectMany(Probed)));

    public override SyntaxNode? VisitSwitchSection(SwitchSectionSyntax node) =>
        node.WithStatements(SyntaxFactory.List(node.Statements.SelectMany(Probed)));

    // Siblings keep the scope of local declarations intact.
    private IEnumerable<StatementSyntax> Probed(StatementSyntax statement)
    {
        if (Counted(statement)) yield return Probe(statement);
        yield return (StatementSyntax)Visit(statement)!;
    }

    private static bool Counted(StatementSyntax statement) =>
        statement is not (BlockSyntax or LocalFunctionStatementSyntax or EmptyStatementSyntax or LabeledStatementSyntax);

    private StatementSyntax Probe(StatementSyntax statement)
    {
        lines.Add(statement.GetLocation().GetLineSpan().StartLinePosition.Line + 1);
        return SyntaxFactory.ParseStatement($"global::{Counter}.Hits[{lines.Count - 1}] = true;");
    }
}
