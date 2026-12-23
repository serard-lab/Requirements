namespace RaC.Interchange.Sysml;

/// <summary>
/// What a model says, as one line per fact, in an order that does not depend on the text: what two readers of the same
/// files must agree on. scripts/Test-ModelInterchange.ps1 writes the same lines from an independent tool and compares.
/// </summary>
public static class SysmlFacts
{
    /// <summary>The facts of every file that was given, in the order of their text.</summary>
    public static IReadOnlyList<string> Of(SysmlModel model)
    {
        var facts = new List<string>();
        foreach (var element in model.Elements())
        {
            var name = element.QualifiedName;
            switch (element.Keyword)
            {
                case "doc" or "unsupported":
                    break;
                case "import":
                    if (element.Source != null)
                        facts.Add($"import {element.Owner?.QualifiedName} {element.Source.Last.QualifiedName}{(element.ImportsMembers ? "::*" : "")}{(element.ImportsRecursively ? "::**" : "")}");
                    break;
                case "alias":
                    if (element.Source != null) facts.Add($"alias {name} {element.Source.Last.QualifiedName}");
                    break;
                case "metadata":
                    if (element.Type != null)
                        facts.Add($"metadata {element.Owner?.QualifiedName} {element.Type.QualifiedName}{string.Concat(element.Values.Select(value => $" {value.Name}={value.Text}"))}");
                    break;
                case "flow":
                    if (element.Source != null && element.Target != null)
                        facts.Add($"flow {name ?? element.Owner?.QualifiedName} {element.Source} {element.Target} {element.Payload?.QualifiedName}");
                    break;
                case "message":
                    if (element.Source != null && element.Target != null)
                        facts.Add($"message {name ?? element.Owner?.QualifiedName} {element.Source} {element.Target} {element.Payload?.QualifiedName}");
                    break;
                case "transition":
                    if (element.Source != null && element.Target != null)
                        facts.Add($"transition {name ?? element.Owner?.QualifiedName} {element.Source.Last.QualifiedName} {element.Target.Last.QualifiedName} {element.Payload?.QualifiedName}");
                    if (element.Value != null) facts.Add($"guard {name ?? element.Owner?.QualifiedName} {element.Value.Text}");
                    break;
                case "entry":
                    if (element.Target != null) facts.Add($"entry {element.Owner?.QualifiedName} {element.Target.Last.QualifiedName}");
                    break;
                case "succession":
                    if (element.Source != null && element.Target != null) facts.Add($"succession {element.Owner?.QualifiedName} {element.Source.Last.QualifiedName} {element.Target.Last.QualifiedName}");
                    break;
                case "allocate":
                    if (element.Source != null && element.Target != null) facts.Add($"allocate {element.Source.Last.QualifiedName} {element.Target.Last.QualifiedName}");
                    break;
                case "satisfy":
                    if (element.Source != null && element.Target != null) facts.Add($"satisfy {element.Source.Last.QualifiedName} {element.Target.Last.QualifiedName}");
                    break;
                case "verify":
                    if (element.Source != null) facts.Add($"verify {Verification(element)?.QualifiedName} {element.Source.Last.QualifiedName}");
                    break;
                default:
                    if (name == null) break;
                    facts.Add($"declare {element.Keyword} {name}");
                    foreach (var type in element.Types) facts.Add($"type {name} {(element.IsConjugated ? "~" : "")}{type.QualifiedName}");
                    foreach (var general in element.Specializes) facts.Add($"specializes {name} {general.QualifiedName}");
                    if (element.Direction != null) facts.Add($"direction {name} {element.Direction}");
                    if (element.Behavior != null) facts.Add($"behavior {name} {element.Behavior}");
                    if (element.Multiplicity.IsDeclared) facts.Add($"multiplicity {name} {element.Multiplicity}");
                    break;
            }
        }
        facts.Sort(StringComparer.Ordinal);
        return facts;
    }

    // The verification that a verify belongs to: it is written in the objective of one.
    private static SysmlElement? Verification(SysmlElement verify)
    {
        for (var owner = verify.Owner; owner != null; owner = owner.Owner)
            if (owner.Keyword is "verification" or "verification def") return owner;
        return null;
    }
}
