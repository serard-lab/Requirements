namespace RaC.Interchange.Sysml;

/// <summary>A qualified name as it is written, such as ScalarValues::String or ~PaymentPort.</summary>
internal sealed record NameSyntax(IReadOnlyList<Token> Segments, bool IsConjugated = false)
{
    public SourceSpan Span => Parser.Cover(Segments[0].Span, Segments[^1].Span);
}

/// <summary>A feature chain as it is written, such as orders.payment.request: a qualified name, then the features after each dot.</summary>
internal sealed record ChainSyntax(NameSyntax Head, IReadOnlyList<Token> Steps)
{
    public SourceSpan Span => Steps.Count == 0 ? Head.Span : Parser.Cover(Head.Span, Steps[^1].Span);
}

/// <param name="Lower">Null when a bound is an expression, which the reader does not evaluate.</param>
/// <param name="Upper">Null for *.</param>
internal sealed record MultiplicitySyntax(int? Lower, int? Upper, bool IsLiteral, SourceSpan Span);

/// <summary>What a value is. A <see cref="Reference"/> is a name, such as Priority::Could, that the reader resolves.</summary>
public enum SysmlValueKind { String, Boolean, Integer, Real, Expression, Reference }

/// <param name="Name">The name that a reference is written with.</param>
internal sealed record ValueSyntax(SysmlValueKind Kind, string Text, SourceSpan Span, NameSyntax? Name = null);

/// <summary>One member of a namespace as it is written. The resolver turns it into a <see cref="SysmlElement"/>.</summary>
internal sealed class SyntaxNode
{
    /// <summary>What the member is, such as part def, part, flow or allocate; unsupported for what the reader skips.</summary>
    public string Keyword = "";
    public Token? Name, ShortName;
    public string Visibility = "public";
    public string? Direction;
    /// <summary>entry, do or exit, for an action that a state performs.</summary>
    public string? Behavior;
    public bool IsAbstract, IsReference, IsReadOnly, IsDerived, IsOrdered, IsNonUnique, IsLibrary;
    public List<NameSyntax> Types = [];
    public List<NameSyntax> Specializes = [];
    public List<NameSyntax> Redefines = [];
    public MultiplicitySyntax? Multiplicity;
    public ValueSyntax? Value;
    /// <summary>What a flow carries.</summary>
    public NameSyntax? Payload;
    /// <summary>The ends of a relationship: of a flow, of an allocation, the requirement and what satisfies it, what an alias or a verify names.</summary>
    public ChainSyntax? From, To;
    public bool ImportsMembers, ImportsRecursively;
    public List<SyntaxNode> Members = [];
    /// <summary>The values that a metadata usage gives.</summary>
    public List<(Token Name, ValueSyntax Value)> Values = [];
    /// <summary>The parameter that a transition names for what it accepts, such as rejection.</summary>
    public Token? Accepted;
    /// <summary>The text of a doc, or the first words of what was skipped.</summary>
    public string? Text;
    /// <summary>For a doc: the place of its comment, from /* to */.</summary>
    public SourceSpan? TextSpan;
    public SourceSpan Span;
}

internal sealed class SyntaxError(string message, SourceSpan span) : Exception(message)
{
    public SourceSpan Span => span;
}

/// <summary>
/// Reads the members of a SysML file. It knows the declarations that RaC maps, and skips every other one whole, as
/// unsupported, so that a model may hold more than RaC reads.
/// </summary>
internal sealed class Parser(List<Token> tokens, List<SysmlDiagnostic> diagnostics)
{
    // The usages and definitions that the reader keeps. A def of the last two does not exist.
    private static readonly HashSet<string> Declared = ["part", "item", "attribute", "port", "action", "enum", "requirement", "verification", "metadata", "subject", "objective", "state"];
    private static readonly HashSet<string> WithoutDefinition = ["subject", "objective"];

    /// <summary>The words that SysML keeps for itself. One of them is a name only between apostrophes.</summary>
    internal static readonly HashSet<string> Reserved =
    [
        "about", "abstract", "accept", "action", "actor", "after", "alias", "all", "allocate", "allocation", "analysis", "and", "as", "assert", "assign",
        "assume", "at", "attribute", "bind", "binding", "by", "calc", "case", "comment", "concern", "connect", "connection", "constant", "constraint",
        "crosses", "decide", "def", "default", "defined", "dependency", "derived", "do", "doc", "else", "end", "entry", "enum", "event", "exhibit", "exit",
        "expose", "false", "filter", "first", "flow", "for", "fork", "frame", "from", "hastype", "if", "implies", "import", "in", "include", "individual",
        "inout", "interface", "istype", "item", "join", "language", "library", "locale", "loop", "merge", "message", "meta", "metadata", "nonunique", "not",
        "null", "objective", "occurrence", "of", "or", "ordered", "out", "package", "parallel", "part", "perform", "port", "private", "protected", "public",
        "redefines", "ref", "references", "render", "rendering", "rep", "require", "requirement", "return", "satisfy", "send", "snapshot", "specializes",
        "stakeholder", "standard", "state", "subject", "subsets", "succession", "terminate", "then", "timeslice", "to", "transition", "true", "until", "use",
        "variant", "variation", "verification", "verify", "via", "view", "viewpoint", "when", "while", "xor"
    ];

    private int position;

    private Token Current => tokens[position];
    private Token Next => tokens[Math.Min(position + 1, tokens.Count - 1)];

    public List<SyntaxNode> ParseFile()
    {
        var members = new List<SyntaxNode>();
        while (Current.Kind != TokenKind.End)
        {
            if (Current.Is("}"))
            {
                diagnostics.Add(new("sysml-syntax", DiagnosticSeverity.Error, "This } closes nothing.", Current.Span));
                position++;
            }
            else Member(members, null);
        }
        return members;
    }

    internal static SourceSpan Cover(SourceSpan first, SourceSpan last) => first with { Length = Math.Max(first.Length, last.End - first.Start) };

    // ---- Members ----

    private void Member(List<SyntaxNode> into, SyntaxNode? parent)
    {
        var start = position;
        try
        {
            if (ParseMember(parent) is { } node) into.Add(node);
        }
        catch (SyntaxError error)
        {
            diagnostics.Add(new("sysml-syntax", DiagnosticSeverity.Error, error.Message, error.Span));
            if (position == start && Current.Kind != TokenKind.End) position++;
            SkipToMemberEnd();
        }
    }

    private SyntaxNode? ParseMember(SyntaxNode? parent)
    {
        var start = position;
        var node = new SyntaxNode();
        while (true)
        {
            if (Word("public", "private", "protected")) node.Visibility = Take().Text;
            else if (Word("in", "out", "inout")) node.Direction = Take().Text;
            else if (Word("abstract")) (node.IsAbstract, position) = (true, position + 1);
            else if (Word("readonly")) (node.IsReadOnly, position) = (true, position + 1);
            else if (Word("derived")) (node.IsDerived, position) = (true, position + 1);
            else break;
        }
        // A comment without the keyword annotates its owner, and nothing reads it.
        if (Current.Kind == TokenKind.Comment)
        {
            position++;
            return null;
        }
        if (Word("comment"))
        {
            while (Current.Kind is not (TokenKind.Comment or TokenKind.End) && !Current.Is(";") && !Current.Is("}")) position++;
            if (Current.Kind == TokenKind.Comment || Current.Is(";")) position++;
            return null;
        }
        if (Word("standard") && Next.Is("library")) position++;
        if (Word("library") && Next.Is("package")) (node.IsLibrary, position) = (true, position + 1);
        if (Word("package")) return Finish(Package(node), start);
        if (Word("import")) return Finish(Import(node), start);
        if (Word("alias")) return Finish(Alias(node), start);
        if (Word("doc")) return Finish(Doc(node), start);
        if (Current.Is("@") || Word("metadata") && !Next.Is("def")) return Finish(MetadataUsage(node), start);
        if (Word("flow") && !Next.Is("def")) return Finish(Flow(node), start);
        if (Word("allocate") && !Next.Is("(")) return Finish(Allocate(node), start);
        if (Word("assert") && Next.Is("satisfy")) position++;
        if (Word("satisfy")) return Finish(Satisfy(node), start);
        if (Word("verify")) return Finish(Verify(node), start);
        // Behavior: the states of a state definition, its transitions, the messages of a scenario and their order.
        if (Word("exhibit") && Next.Is("state")) position++;
        if (Word("entry") && Next.Is(";") && position + 2 < tokens.Count && tokens[position + 2] is { Kind: TokenKind.Word, Text: "then" }) return Finish(Entry(node), start);
        if (Word("transition")) return Finish(Transition(node), start);
        // entry action notify; do action charge : Charge; exit action release { ... } in a state. Those of a state
        // definition are valid SysML that RaC does not map: a state usage says what each state performs.
        if ((Word("entry") || Word("do") || Word("exit")) && Next is { Kind: TokenKind.Word, Text: "action" })
        {
            if (parent?.Keyword == "state def") return Unsupported(node, start);
            node.Behavior = Take().Text;
        }
        if (Word("message") && !Next.Is("def")) return Finish(Flow(node), start);
        if (Word("first") || Word("succession") && !Next.Is("def")) return Succession(node, start) is { } succession ? Finish(succession, start) : Unsupported(node, start);
        if (Word("ref") && (Next.Kind == TokenKind.Word && Declared.Contains(Next.Text) || Next.IsName && !IsReserved(Next) || Next.Is("<") || Next.Is(":>>")))
            (node.IsReference, position) = (true, position + 1);
        if (Current.Kind == TokenKind.Word && Declared.Contains(Current.Text))
        {
            node.Keyword = Take().Text;
            if (Word("def") && !WithoutDefinition.Contains(node.Keyword)) node.Keyword += " " + Take().Text;
            return Finish(Declaration(node), start);
        }
        // in rejection : PaymentRejected; is a parameter: a reference without the keyword.
        if ((node.Direction != null || node.IsReference) && (Current.IsName && !IsReserved(Current) || Current.Is("<") || Current.Is(":>>")))
        {
            node.Keyword = "ref";
            return Finish(Declaration(node), start);
        }
        // In an enumeration, a value may be written without the keyword.
        if (parent?.Keyword == "enum def" && Current.IsName && !IsReserved(Current))
        {
            node.Keyword = "enum";
            return Finish(Declaration(node), start);
        }
        if (Current.Kind == TokenKind.End) throw new SyntaxError("A declaration is expected here, not the end of the file.", Current.Span);
        return Unsupported(node, start);
    }

    private SyntaxNode Finish(SyntaxNode node, int start)
    {
        node.Span = Cover(tokens[start].Span, tokens[Math.Max(start, position - 1)].Span);
        return node;
    }

    // A declaration outside the subset, kept whole in the source: up to its ; or to the end of its body.
    private SyntaxNode Unsupported(SyntaxNode node, int start)
    {
        position = start;
        var words = new List<string>();
        for (var at = start; at < tokens.Count && tokens[at].Kind == TokenKind.Word && Reserved.Contains(tokens[at].Text) && words.Count < 3; at++) words.Add(tokens[at].Text);
        node.Keyword = "unsupported";
        node.Text = words.Count > 0 ? string.Join(' ', words) : Describe(Current);
        if (position == start && (Current.Is("}") || Current.Is(")") || Current.Is("]")))
            throw new SyntaxError($"A declaration is expected here, not {Describe(Current)}.", Current.Span);
        SkipToMemberEnd();
        return Finish(node, start);
    }

    private void SkipToMemberEnd()
    {
        var depth = 0;
        while (Current.Kind != TokenKind.End)
        {
            if (Current.Is("{") || Current.Is("(") || Current.Is("[")) depth++;
            else if (Current.Is("}") || Current.Is(")") || Current.Is("]"))
            {
                // The } of the body that holds the member: its owner reads it.
                if (depth == 0) return;
                if (--depth == 0 && Current.Is("}"))
                {
                    position++;
                    return;
                }
            }
            else if (depth == 0 && Current.Is(";"))
            {
                position++;
                return;
            }
            position++;
        }
    }

    private SyntaxNode Package(SyntaxNode node)
    {
        node.Keyword = Take().Text;
        Names(node);
        Body(node);
        return node;
    }

    private SyntaxNode Import(SyntaxNode node)
    {
        node.Keyword = Take().Text;
        if (Word("all")) position++;
        var name = QualifiedName("the name of what is imported");
        node.From = new(name, []);
        if (Current.Is("::") && Next.Is("*")) (node.ImportsMembers, position) = (true, position + 2);
        if (Current.Is("::") && Next.Is("**")) (node.ImportsRecursively, position) = (true, position + 2);
        if (Current.Is("[")) SkipBalanced();
        Body(node);
        return node;
    }

    private SyntaxNode Alias(SyntaxNode node)
    {
        node.Keyword = Take().Text;
        Names(node);
        ExpectWord("for");
        node.From = new(QualifiedName("the name that the alias stands for"), []);
        Body(node);
        return node;
    }

    private SyntaxNode Doc(SyntaxNode node)
    {
        node.Keyword = Take().Text;
        if (Current.IsName && !IsReserved(Current)) node.Name = Take();
        if (Word("locale"))
        {
            position++;
            if (Current.Kind == TokenKind.String) position++;
        }
        if (Current.Kind != TokenKind.Comment) throw new SyntaxError($"The text of the doc is expected here, between /* and */, not {Describe(Current)}.", Current.Span);
        node.TextSpan = Current.Span;
        node.Text = CommentText(Take().Text);
        return node;
    }

    // The text between /* and */, without the * that begins each of its lines.
    private static string CommentText(string body) => string.Join(' ', body.Split('\n')
        .Select(line => line.Trim()).Select(line => line.StartsWith('*') ? line[1..].Trim() : line).Where(line => line.Length > 0));

    private SyntaxNode MetadataUsage(SyntaxNode node)
    {
        position++;
        node.Keyword = "metadata";
        var first = QualifiedName("the name of a metadata definition");
        if (Current.Is(":") || Word("defined"))
        {
            // @name : Definition
            node.Name = first.Segments[0];
            position += Current.Is(":") ? 1 : 2;
            first = QualifiedName("the name of a metadata definition");
        }
        node.Types.Add(first);
        if (Word("about"))
        {
            do
            {
                position++;
                Chain("the element that the metadata is about");
            } while (Current.Is(","));
            throw new SyntaxError("A metadata usage with 'about' is outside the subset that RaC reads: write it in the body of the element that it annotates.", first.Span);
        }
        if (Current.Is(";"))
        {
            position++;
            return node;
        }
        Expect("{");
        while (!Current.Is("}") && Current.Kind != TokenKind.End)
        {
            var at = position;
            if (Word("ref")) position++;
            if (Current.Is(":>>") || Word("redefines")) position++;
            if (Current.IsName && !IsReserved(Current) && (Next.Is("=") || Next.Is(":=")))
            {
                var name = Take();
                position++;
                node.Values.Add((name, Expression()));
                Expect(";");
            }
            else
            {
                position = at;
                Member(node.Members, node);
            }
        }
        Expect("}");
        return node;
    }

    private SyntaxNode Flow(SyntaxNode node)
    {
        node.Keyword = Take().Text;
        if (Current.Is("<")) ShortName(node);
        if (Current.IsName && !IsReserved(Current))
        {
            // flow a.b to c.d; has no name: its first words are where it starts.
            var chain = Chain("the name of the flow");
            if (Word("to")) node.From = chain;
            else if (chain.Steps.Count == 0 && chain.Head.Segments.Count == 1) node.Name = chain.Head.Segments[0];
            else throw new SyntaxError("'to' is expected after the feature that a flow starts from.", Current.Span);
        }
        Specializations(node);
        if (Word("of"))
        {
            position++;
            node.Payload = QualifiedName("the type of what the flow carries");
            if (Current.Is("[")) Multiplicity();
        }
        if (node.From == null)
        {
            ExpectWord("from");
            node.From = Chain("the feature that the flow starts from");
        }
        ExpectWord("to");
        node.To = Chain("the feature that the flow ends at");
        Body(node);
        return node;
    }

    // entry; then waiting; names the state that a state definition starts in.
    private SyntaxNode Entry(SyntaxNode node)
    {
        node.Keyword = Take().Text;
        Expect(";");
        ExpectWord("then");
        node.To = Chain("the state that is entered first");
        Body(node);
        return node;
    }

    // transition name first source accept parameter : Type if guard then target;
    private SyntaxNode Transition(SyntaxNode node)
    {
        node.Keyword = Take().Text;
        if (Current.Is("<")) ShortName(node);
        if (Current.IsName && !IsReserved(Current)) node.Name = Take();
        ExpectWord("first");
        node.From = Chain("the state that the transition leaves");
        if (Word("accept"))
        {
            position++;
            if (Current.IsName && !IsReserved(Current) && Next.Is(":"))
            {
                node.Accepted = Take();
                position++;
            }
            node.Payload = QualifiedName("the type of what the transition accepts");
        }
        if (Word("if"))
        {
            position++;
            node.Value = Guard();
        }
        ExpectWord("then");
        node.To = Chain("the state that the transition enters");
        Body(node);
        return node;
    }

    // A guard, up to then, kept as text: the reader evaluates no expression.
    private ValueSyntax Guard()
    {
        var start = position;
        var depth = 0;
        while (Current.Kind != TokenKind.End && !(depth == 0 && (Word("then") || Current.Is(";") || Current.Is("{") || Current.Is("}"))))
        {
            if (Current.Is("(") || Current.Is("[")) depth++;
            else if (Current.Is(")") || Current.Is("]")) depth--;
            position++;
        }
        if (position == start) throw new SyntaxError($"A condition is expected after 'if', not {Describe(Current)}.", Current.Span);
        return new(SysmlValueKind.Expression, Text(start, position), Cover(tokens[start].Span, tokens[position - 1].Span));
    }

    // The tokens as they are written: a space only where the text has one.
    private string Text(int start, int end)
    {
        var text = new System.Text.StringBuilder(tokens[start].Text);
        for (var at = start + 1; at < end; at++) text.Append(tokens[at].Span.Start > tokens[at - 1].Span.End ? " " : "").Append(tokens[at].Text);
        return text.ToString();
    }

    // first a then b; or succession name first a then b;. Null for what is outside the subset, such as first start;.
    private SyntaxNode? Succession(SyntaxNode node, int start)
    {
        if (Word("succession"))
        {
            position++;
            if (Current.IsName && !IsReserved(Current)) node.Name = Take();
        }
        node.Keyword = "succession";
        ExpectWord("first");
        if (!Current.IsName || IsReserved(Current)) return null;
        node.From = Chain("what comes first");
        if (!Word("then"))
        {
            position = start;
            return null;
        }
        position++;
        node.To = Chain("what comes next");
        Body(node);
        return node;
    }

    private SyntaxNode Allocate(SyntaxNode node)
    {
        node.Keyword = Take().Text;
        node.From = Chain("what is allocated");
        ExpectWord("to");
        node.To = Chain("what it is allocated to");
        Body(node);
        return node;
    }

    private SyntaxNode Satisfy(SyntaxNode node)
    {
        node.Keyword = Take().Text;
        if (Word("requirement")) position++;
        var first = Chain("the requirement that is satisfied");
        if (Current.Is(":") || Word("defined"))
        {
            // satisfy requirement name : Definition by ...
            if (first.Steps.Count > 0 || first.Head.Segments.Count > 1) throw new SyntaxError("A name is expected before ':'.", first.Span);
            node.Name = first.Head.Segments[0];
            position += Current.Is(":") ? 1 : 2;
            node.Types.Add(QualifiedName("the definition of the requirement"));
            first = new(node.Types[0], []);
        }
        node.From = first;
        ExpectWord("by");
        node.To = Chain("what satisfies the requirement");
        Body(node);
        return node;
    }

    private SyntaxNode Verify(SyntaxNode node)
    {
        node.Keyword = Take().Text;
        if (Word("requirement")) position++;
        node.From = Chain("the requirement that is verified");
        Body(node);
        return node;
    }

    // [<short name>] [name] [: types] [:> generals] [:>> redefined] [multiplicity] [= value] ; or { members }
    private SyntaxNode Declaration(SyntaxNode node)
    {
        Names(node);
        Specializations(node);
        if (Current.Is("=") || Current.Is(":=") || Word("default"))
        {
            position++;
            if (Current.Is("=") || Current.Is(":=")) position++;
            node.Value = Expression();
        }
        Body(node);
        return node;
    }

    private void Names(SyntaxNode node)
    {
        if (Current.Is("<")) ShortName(node);
        if (Current.IsName && !IsReserved(Current)) node.Name = Take();
        else if (Current.Kind == TokenKind.Word && (Next.Is(":") || Next.Is(";") || Next.Is("{") || Next.Is("[") || Next.Is("=")) && !Word("specializes", "subsets", "redefines", "references", "defined", "default", "ordered", "nonunique"))
            throw new SyntaxError($"'{Current.Text}' is a keyword of SysML, so it cannot be a name. Write it between apostrophes: '{Current.Text}'.", Current.Span);
    }

    private void ShortName(SyntaxNode node)
    {
        position++;
        node.ShortName = Current.IsName ? Take() : throw new SyntaxError($"A short name is expected between < and >, not {Describe(Current)}.", Current.Span);
        Expect(">");
    }

    private void Specializations(SyntaxNode node)
    {
        while (true)
        {
            if (Current.Is(":") || Word("defined"))
            {
                position += Current.Is(":") ? 1 : 2;
                do
                {
                    var conjugated = Current.Is("~");
                    if (conjugated) position++;
                    node.Types.Add(QualifiedName("the name of a definition") with { IsConjugated = conjugated });
                } while (Comma());
            }
            else if (Current.Is(":>") || Word("specializes", "subsets"))
            {
                position++;
                do node.Specializes.Add(Chain("the name of what is specialized").Head); while (Comma());
            }
            else if (Current.Is(":>>") || Word("redefines"))
            {
                position++;
                do node.Redefines.Add(Chain("the name of what is redefined").Head); while (Comma());
            }
            else if (Current.Is("::>") || Word("references"))
            {
                position++;
                Chain("the name of what is referenced");
            }
            else if (Current.Is("[")) node.Multiplicity = Multiplicity();
            else if (Word("ordered")) (node.IsOrdered, position) = (true, position + 1);
            else if (Word("nonunique")) (node.IsNonUnique, position) = (true, position + 1);
            else return;
        }
    }

    private bool Comma()
    {
        if (!Current.Is(",")) return false;
        position++;
        return true;
    }

    private void Body(SyntaxNode node)
    {
        if (Current.Is(";"))
        {
            position++;
            return;
        }
        if (!Current.Is("{")) throw new SyntaxError($"';' or '{{' is expected here, not {Describe(Current)}.", Current.Span);
        position++;
        while (!Current.Is("}") && Current.Kind != TokenKind.End) Member(node.Members, node);
        Expect("}");
    }

    // ---- Names, multiplicities and values ----

    private NameSyntax QualifiedName(string what)
    {
        var segments = new List<Token>();
        while (true)
        {
            if (!Current.IsName) throw new SyntaxError($"{char.ToUpperInvariant(what[0])}{what[1..]} is expected here, not {Describe(Current)}.", Current.Span);
            if (IsReserved(Current)) throw new SyntaxError($"'{Current.Text}' is a keyword of SysML, so it cannot be a name. Write it between apostrophes: '{Current.Text}'.", Current.Span);
            segments.Add(Take());
            if (!(Current.Is("::") && Next.IsName)) return new(segments);
            position++;
        }
    }

    private ChainSyntax Chain(string what)
    {
        var head = QualifiedName(what);
        var steps = new List<Token>();
        while (Current.Is(".") && Next.IsName)
        {
            position++;
            steps.Add(Take());
        }
        return new(head, steps);
    }

    private MultiplicitySyntax Multiplicity()
    {
        var open = Take();
        int? Bound(out bool literal)
        {
            literal = true;
            if (Current.Is("*"))
            {
                position++;
                return null;
            }
            if (Current.Kind == TokenKind.Number && int.TryParse(Current.Text, out var value))
            {
                position++;
                return value;
            }
            literal = false;
            return null;
        }
        var first = Bound(out var literal);
        var (lower, upper) = (first, first);
        if (literal && Current.Is(".."))
        {
            position++;
            upper = Bound(out literal);
        }
        else if (literal && first == null) lower = 0;
        if (!literal || !Current.Is("]"))
        {
            // A bound that is an expression: the reader keeps its place, not its value.
            position = tokens.IndexOf(open);
            SkipBalanced();
            return new(null, null, false, Cover(open.Span, tokens[position - 1].Span));
        }
        position++;
        return new(lower, upper, true, Cover(open.Span, tokens[position - 1].Span));
    }

    private void SkipBalanced()
    {
        var depth = 0;
        do
        {
            if (Current.Is("[") || Current.Is("(") || Current.Is("{")) depth++;
            else if (Current.Is("]") || Current.Is(")") || Current.Is("}")) depth--;
            position++;
        } while (depth > 0 && Current.Kind != TokenKind.End);
    }

    private ValueSyntax Expression()
    {
        var start = position;
        var negative = Current.Is("-") && Next.Kind == TokenKind.Number;
        if (negative) position++;
        ValueSyntax? literal = Current.Kind switch
        {
            TokenKind.String => new(SysmlValueKind.String, Current.Text, Current.Span),
            TokenKind.Number => new(Current.Text.Any(character => character is '.' or 'e' or 'E') ? SysmlValueKind.Real : SysmlValueKind.Integer,
                (negative ? "-" : "") + Current.Text, Cover(tokens[start].Span, Current.Span)),
            TokenKind.Word when Current.Text is "true" or "false" => new(SysmlValueKind.Boolean, Current.Text, Current.Span),
            _ => null
        };
        if (literal != null && (Next.Is(";") || Next.Is("{") || Next.Is("}")))
        {
            position++;
            return literal;
        }
        // A name alone, such as Priority::Could, is a reference that the reader resolves.
        position = start;
        if (literal == null && Current.IsName && !IsReserved(Current))
        {
            var name = QualifiedName("a name");
            if (Current.Is(";") || Current.Is("{") || Current.Is("}"))
                return new(SysmlValueKind.Reference, string.Join("::", name.Segments.Select(segment => segment.Text)), name.Span, name);
        }
        // Anything else is an expression, which the reader keeps as text.
        position = start;
        var depth = 0;
        while (Current.Kind != TokenKind.End && !(depth == 0 && (Current.Is(";") || Current.Is("{") || Current.Is("}"))))
        {
            if (Current.Is("(") || Current.Is("[")) depth++;
            else if (Current.Is(")") || Current.Is("]")) depth--;
            position++;
        }
        if (position == start) throw new SyntaxError($"A value is expected here, not {Describe(Current)}.", Current.Span);
        var span = Cover(tokens[start].Span, tokens[position - 1].Span);
        return new(SysmlValueKind.Expression, string.Join(' ', tokens[start..position].Select(token => token.Text)), span);
    }

    // ---- Tokens ----

    private bool Word(params ReadOnlySpan<string> words) => Current.Kind == TokenKind.Word && words.Contains(Current.Text);

    private static bool IsReserved(Token token) => token.Kind == TokenKind.Word && Reserved.Contains(token.Text);

    private Token Take() => tokens[position++];

    private void Expect(string symbol)
    {
        if (!Current.Is(symbol)) throw new SyntaxError($"'{symbol}' is expected here, not {Describe(Current)}.", Current.Span);
        position++;
    }

    private void ExpectWord(string word)
    {
        if (!Word(word)) throw new SyntaxError($"'{word}' is expected here, not {Describe(Current)}.", Current.Span);
        position++;
    }

    private static string Describe(Token token) => token.Kind switch
    {
        TokenKind.End => "the end of the file",
        TokenKind.String => $"\"{token.Text}\"",
        TokenKind.Comment => "a comment",
        _ => $"'{token.Text}'"
    };
}
