using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PowerShell.PowerShell76.Pester.Templates;

/// <summary>
/// Types/Wire.g.cs in the module of a shared package: the JSON of each message, as <see cref="Wire"/> describes it. It is
/// the C# pack's codec, which the module compiles with its C# types, since the messages are C# records. Inspection skips
/// the .g.cs files that RaC writes, since they are not part of the design. Decoding throws FormatException, which
/// PowerShell wraps in a MethodInvocationException. RaC rewrites the file.
/// </summary>
public class WireCodec : PowerShellTemplate
{
    /// <summary>The class of the codec.</summary>
    public const string Class = RaC.Templates.CSharp.CSharp15.Product.Templates.WireCodec.Class;

    /// <summary>The messages of a workspace that a codec writes, or none when it is not a shared package.</summary>
    public static IReadOnlyList<ProductType> Messages(PowerShellWorkspace workspace) =>
        workspace is { Model.IsMessageSet: true, Product: { } product } ? Wire.Messages(product.Model) : [];

    public override IEnumerable<PlannedFile> Plan(PowerShellWorkspace workspace) =>
        Messages(workspace) is { Count: > 0 } messages
            ? [File($"{workspace.Product!.Folder}/Types/{Class}.g.cs",
                RaC.Templates.CSharp.CSharp15.Product.Templates.WireCodec.Source(PowerShellTransformer.Namespace(workspace.Product.Model.Name), workspace.Product.Model.Name, messages),
                ownership: FileOwnership.Generated)]
            : [];
}

/// <summary>
/// tests/Payloads/&lt;Message&gt;.Tests.ps1 in a shared package: one test per payload of the system. A valid payload is
/// decoded and encoded again, which must give the same JSON value as <see cref="Payload.Written"/>; an invalid one must
/// throw FormatException. RaC rewrites the files.
/// </summary>
public class PayloadTests : PowerShellTemplate
{
    public override IEnumerable<PlannedFile> Plan(PowerShellWorkspace workspace)
    {
        var messages = WireCodec.Messages(workspace).ToDictionary(message => message.Name, StringComparer.Ordinal);
        return workspace.Model.Payloads.Where(payload => messages.ContainsKey(payload.Message)).GroupBy(payload => payload.Message, StringComparer.Ordinal)
            .Select(group => File($"tests/Payloads/{group.Key}.Tests.ps1", Content(workspace.Product!, messages[group.Key], [.. group]), ownership: FileOwnership.Generated));
    }

    protected virtual Code Content(PowerShellProduct product, ProductType message, IReadOnlyList<Payload> payloads)
    {
        var wire = Code.Escaped($"[{PowerShellTransformer.Namespace(product.Model.Name)}.{WireCodec.Class}]");
        var decode = Code.Escaped(RaC.Templates.CSharp.CSharp15.Product.Templates.WireCodec.Decode(message));
        var encode = Code.Escaped(RaC.Templates.CSharp.CSharp15.Product.Templates.WireCodec.Encode(message));
        var tests = Code.Join(Code.Of($"\n\n"), payloads.Select(payload => payload.IsValid
            ? Code.Of($$"""
                    It {{Literal($"valid {payload.Name}")}} {
                        $payload = {{Literal(payload.Json)}}
                        $written = {{Literal(payload.Written!)}}
                        $encoded = {{wire}}::{{encode}}({{wire}}::{{decode}}($payload))
                        [System.Text.Json.Nodes.JsonNode]::DeepEquals([System.Text.Json.Nodes.JsonNode]::Parse($encoded), [System.Text.Json.Nodes.JsonNode]::Parse($written)) | Should -BeTrue -Because $encoded
                    }
                """)
            : Code.Of($$"""
                    It {{Literal($"invalid {payload.Name}")}} {
                        $payload = {{Literal(payload.Json)}}
                        $thrown = { {{wire}}::{{decode}}($payload) } | Should -Throw -PassThru
                        $thrown.Exception.InnerException | Should -BeOfType ([System.FormatException])
                    }
                """)));
        // PowerShellTransformer.Module has checked the name: identifiers separated by dots.
        return Code.Of($$"""
            using module {{Code.Escaped(product.Module)}}

            Describe {{Literal($"{message.Name} payloads")}} {
            {{tests}}
            }
            """);
    }
}
