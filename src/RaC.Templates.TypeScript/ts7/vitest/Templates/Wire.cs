using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.TypeScript.Ts7.Vitest.Templates;

/// <summary>
/// src/wire.ts in a shared package: the JSON of each message, as <see cref="Wire"/> describes it, with an encode and a
/// decode function per message. index.ts does not export it, so that it is not part of the design and the reader does
/// not read it: the package exports it as its subpath ./wire. Decoding throws its DecodeError. RaC rewrites the file.
/// </summary>
public class WireCodec : TypeScriptTemplate
{
    /// <summary>The module, beside the types of the package.</summary>
    public const string Module = "wire";

    /// <summary>The subpath of the package that exports the module.</summary>
    public const string Subpath = "./wire";

    /// <summary>The messages of a workspace that a codec writes, or none when it is not a shared package.</summary>
    public static IReadOnlyList<ProductType> Messages(TypeScriptWorkspace workspace) =>
        workspace is { Model.IsMessageSet: true, Product: { } product } ? Wire.Messages(product.Model) : [];

    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace) =>
        Messages(workspace) is { Count: > 0 } messages
            ? [File($"{workspace.Product!.Folder}/src/{Module}.ts", Content(workspace.Product, messages), ownership: FileOwnership.Generated)]
            : [];

    /// <summary>The function that encodes a message, such as encodeRequestPayment.</summary>
    public static string Encode(ProductType message) => $"encode{message.Name}";

    /// <summary>The function that decodes a message, such as decodeRequestPayment.</summary>
    public static string Decode(ProductType message) => $"decode{message.Name}";

    protected virtual Code Content(TypeScriptProduct product, IReadOnlyList<ProductType> messages)
    {
        var types = messages.SelectMany(message => message.Fields).Select(field => ((BasicRef)field.Type).Type).ToHashSet();
        var imports = Code.Join(Code.Of($"\n"), messages.OrderBy(message => TypeScriptTransformer.ModuleOf(message.Name), StringComparer.Ordinal)
            .Select(message => Code.Of($"import {{ {Identifier(message.Name)} }} from {Literal($"./{TypeScriptTransformer.ModuleOf(message.Name)}.ts")};")));
        var readers = Code.Join(Code.Of($"\n\n"), new[] { BasicType.Text, BasicType.Bool, BasicType.Int32, BasicType.Float64 }.Where(types.Contains).Select(Helper));
        var finite = types.Contains(BasicType.Float64) ? Code.Of($$"""


            function finite(value: number): number {
              if (!Number.isFinite(value)) {
                throw new RangeError(`${value} cannot be written as JSON.`);
              }
              return value;
            }
            """) : Code.Empty;
        var functions = Code.Join(Code.Of($"\n\n"), messages.Select(Functions));
        return Code.Of($$"""
            /**
             * The JSON of the messages of {{TypeScriptLanguage.Instance.Comment(product.Model.Name)}}, which every program reads and writes the same way.
             * @packageDocumentation
             */

            {{imports}}

            /** A text that is not a message: every program refuses it. */
            export class DecodeError extends Error {}

            type Fields = Readonly<Record<string, unknown>>;

            function parse(text: string): Fields {
              let value: unknown;
              try {
                value = JSON.parse(text);
              } catch (error) {
                throw new DecodeError("The text is not JSON.", { cause: error });
              }
              if (typeof value !== "object" || value === null || Array.isArray(value)) {
                throw new DecodeError("A message is a JSON object.");
              }
              return value as Fields;
            }

            function field(fields: Fields, key: string): unknown {
              if (!Object.hasOwn(fields, key)) {
                throw new DecodeError(`The message has no ${key}.`);
              }
              return fields[key];
            }

            {{readers}}{{finite}}

            {{functions}}
            """);
    }

    private static string Reader(BasicType type) => type switch
    {
        BasicType.Text => "readText",
        BasicType.Bool => "readBoolean",
        BasicType.Int32 => "readInteger",
        _ => "readNumber"
    };

    private static Code Helper(BasicType type) => type switch
    {
        BasicType.Text => Code.Of($$"""
            function readText(fields: Fields, key: string): string {
              const value = field(fields, key);
              if (typeof value !== "string") {
                throw new DecodeError(`${key} is not a string.`);
              }
              return value;
            }
            """),
        BasicType.Bool => Code.Of($$"""
            function readBoolean(fields: Fields, key: string): boolean {
              const value = field(fields, key);
              if (typeof value !== "boolean") {
                throw new DecodeError(`${key} is not a boolean.`);
              }
              return value;
            }
            """),
        BasicType.Int32 => Code.Of($$"""
            function readInteger(fields: Fields, key: string): number {
              const value = field(fields, key);
              if (typeof value !== "number" || !Number.isInteger(value)) {
                throw new DecodeError(`${key} is not an integer.`);
              }
              if (value < {{Code.Escaped(Wire.Smallest.ToString(System.Globalization.CultureInfo.InvariantCulture))}} || value > {{Code.Escaped(Wire.Largest.ToString(System.Globalization.CultureInfo.InvariantCulture))}}) {
                throw new DecodeError(`${key} does not fit in 32 bits.`);
              }
              return value;
            }
            """),
        _ => Code.Of($$"""
            function readNumber(fields: Fields, key: string): number {
              const value = field(fields, key);
              if (typeof value !== "number") {
                throw new DecodeError(`${key} is not a number.`);
              }
              return value;
            }
            """)
    };

    private static Code Functions(ProductType message)
    {
        var name = Identifier(message.Name);
        var written = Code.Join(Code.Of($"\n    "), message.Fields.Select(field =>
        {
            var value = Code.Of($"value.{Identifier(TypeScriptTransformer.MemberName(field.Name))}");
            return Code.Of($"{Identifier(Wire.Key(field.Name))}: {(((BasicRef)field.Type).Type == BasicType.Float64 ? Code.Of($"finite({value})") : value)},");
        }));
        var read = message.Fields.Select(field => Code.Of($"{Code.Escaped(Reader(((BasicRef)field.Type).Type))}(fields, {Literal(Wire.Key(field.Name))})")).ToArray();
        // Prettier puts the arguments on one line when they fit, and one per line otherwise.
        var line = Code.Of($"  return new {name}({Code.Join(Code.Of($", "), read)});");
        var construct = line.Text.Length <= TypeScriptLanguage.Width ? line
            : Code.Of($"  return new {name}(\n    {Code.Join(Code.Of($",\n    "), read)},\n  );");
        return Code.Of($$"""
            /** Writes a {{name}} as JSON. */
            export function {{Code.Escaped(Encode(message))}}(value: {{name}}): string {
              return JSON.stringify({
                {{written}}
              });
            }

            /** Reads a {{name}} from JSON, or throws DecodeError. */
            export function {{Code.Escaped(Decode(message))}}(text: string): {{name}} {
              const fields = parse(text);
            {{construct}}
            }
            """);
    }
}

/// <summary>
/// tests/payloads/&lt;message&gt;.test.ts in the tests package of a shared package: one test per payload of the system. A
/// valid payload is decoded and encoded again, which must give the same JSON value as <see cref="Payload.Written"/>; an
/// invalid one must throw DecodeError. RaC rewrites the files.
/// </summary>
public class PayloadTests : TypeScriptTemplate
{
    public override IEnumerable<PlannedFile> Plan(TypeScriptWorkspace workspace)
    {
        var messages = WireCodec.Messages(workspace).ToDictionary(message => message.Name, StringComparer.Ordinal);
        return workspace.Model.Payloads.Where(payload => messages.ContainsKey(payload.Message)).GroupBy(payload => payload.Message, StringComparer.Ordinal)
            .Select(group => File($"{workspace.TestsFolder}/tests/payloads/{TypeScriptTransformer.Kebab(group.Key)}.test.ts",
                Content(workspace.Product!, messages[group.Key], [.. group]), ownership: FileOwnership.Generated));
    }

    protected virtual Code Content(TypeScriptProduct product, ProductType message, IReadOnlyList<Payload> payloads)
    {
        var decode = Code.Escaped(WireCodec.Decode(message));
        var encode = Code.Escaped(WireCodec.Encode(message));
        Code[] imported = [.. payloads.Any(payload => !payload.IsValid) ? [Code.Of($"DecodeError")] : Array.Empty<Code>(), decode,
            .. payloads.Any(payload => payload.IsValid) ? [encode] : Array.Empty<Code>()];
        var from = Literal($"{product.Package}/{WireCodec.Module}");
        // Prettier puts the names on one line when they fit, and one per line otherwise.
        var line = Code.Of($"import {{ {Code.Join(Code.Of($", "), imported)} }} from {from};");
        var import = line.Text.Length <= TypeScriptLanguage.Width ? line
            : Code.Of($"import {{\n  {Code.Join(Code.Of($",\n  "), imported)},\n}} from {from};");
        var tests = Code.Join(Code.Of($"\n\n"), payloads.Select(payload => payload.IsValid
            ? Code.Of($$"""
                test({{Literal($"valid {payload.Name}")}}, () => {
                {{Constant("payload", payload.Json)}}
                {{Constant("written", payload.Written!)}}
                  const encoded = {{encode}}({{decode}}(payload));
                  expect(JSON.parse(encoded)).toEqual(JSON.parse(written));
                });
                """)
            : Code.Of($$"""
                test({{Literal($"invalid {payload.Name}")}}, () => {
                {{Constant("payload", payload.Json)}}
                  expect(() => {{decode}}(payload)).toThrow(DecodeError);
                });
                """)));
        return Code.Of($$"""
            import { expect, test } from "vitest";
            {{import}}

            {{tests}}
            """);
    }

    // Prettier breaks after = when a string does not fit on the line.
    private static Code Constant(string name, string value)
    {
        var line = Code.Of($"  const {Code.Escaped(name)} = {Literal(value)};");
        return line.Text.Length <= TypeScriptLanguage.Width ? line : Code.Of($"  const {Code.Escaped(name)} =\n    {Literal(value)};");
    }
}
