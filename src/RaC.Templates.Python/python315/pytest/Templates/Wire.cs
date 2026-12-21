using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Python.Python315.Pytest.Templates;

/// <summary>
/// _wire.py in a shared package: the JSON of each message, as <see cref="Wire"/> describes it, with an encode and a
/// decode function per message. The module is private, so that it is not part of the design: the package's __init__ does
/// not import it, and the reader does not read it. Decoding raises its DecodeError, a ValueError. RaC rewrites the file.
/// </summary>
public class WireCodec : PythonTemplate
{
    /// <summary>The module, beside the types of the package.</summary>
    public const string Module = "_wire";

    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace) =>
        workspace is { Model.IsMessageSet: true, Product: { } product } && Wire.Messages(product.Model) is { Count: > 0 } messages
            ? [File($"{product.Folder}/src/{product.Module}/{Module}.py", Content(product, messages), ownership: FileOwnership.Generated)]
            : [];

    /// <summary>The function that encodes a message, such as encode_request_payment.</summary>
    public static string Encode(ProductType message) => $"encode_{PythonTransformer.Snake(message.Name)}";

    /// <summary>The function that decodes a message, such as decode_request_payment.</summary>
    public static string Decode(ProductType message) => $"decode_{PythonTransformer.Snake(message.Name)}";

    protected virtual Code Content(PythonProduct product, IReadOnlyList<ProductType> messages)
    {
        var used = messages.SelectMany(message => message.Fields).Select(field => Reader(field.Type)).Distinct().Order(StringComparer.Ordinal).ToArray();
        var imports = Code.Join(Code.Of($"\n"), messages.OrderBy(message => PythonTransformer.Snake(message.Name), StringComparer.Ordinal)
            .Select(message => Code.Of($"from .{Identifier(PythonTransformer.Snake(message.Name))} import {Identifier(message.Name)}")));
        var readers = Code.Join(Code.Of($"\n\n\n"), used.Select(Helper));
        var functions = Code.Join(Code.Of($"\n\n\n"), messages.Select(Functions));
        return Code.Of($$""""
            """The JSON of the messages of {{Code.Escaped(product.Model.Name)}}, which every program reads and writes the same way."""

            import json

            {{imports}}

            type _Fields = dict[str, object]


            class DecodeError(ValueError):
                """A text that is not a message: every program refuses it."""


            def _refuse(constant: str) -> object:
                raise DecodeError(f"{constant} is not a JSON number.")


            def _fields(text: str) -> _Fields:
                value = json.loads(text, parse_constant=_refuse)
                if not isinstance(value, dict):
                    raise DecodeError("A message is a JSON object.")
                return value


            def _value(fields: _Fields, key: str) -> object:
                if key not in fields:
                    raise DecodeError(f"The message has no {key}.")
                return fields[key]


            {{readers}}


            def _write(fields: _Fields) -> str:
                return json.dumps(
                    fields, ensure_ascii=False, allow_nan=False, separators=(",", ":")
                )


            {{functions}}
            """");
    }

    private static string Reader(TypeRef type) => type is BasicRef basic ? basic.Type switch
    {
        BasicType.Text => "_text",
        BasicType.Bool => "_boolean",
        BasicType.Int32 => "_integer",
        _ => "_number"
    } : throw new ArgumentException("The wire format does not write this type.", nameof(type));

    private static Code Helper(string reader) => reader switch
    {
        "_text" => Code.Of($$"""
            def _text(fields: _Fields, key: str) -> str:
                value = _value(fields, key)
                if not isinstance(value, str):
                    raise DecodeError(f"{key} is not a string.")
                return value
            """),
        "_boolean" => Code.Of($$"""
            def _boolean(fields: _Fields, key: str) -> bool:
                value = _value(fields, key)
                if not isinstance(value, bool):
                    raise DecodeError(f"{key} is not a boolean.")
                return value
            """),
        "_integer" => Code.Of($$"""
            def _integer(fields: _Fields, key: str) -> int:
                value = _value(fields, key)
                if isinstance(value, float) and value.is_integer():
                    value = int(value)
                if isinstance(value, bool) or not isinstance(value, int):
                    raise DecodeError(f"{key} is not an integer.")
                if not {{Code.Escaped(Wire.Smallest.ToString(System.Globalization.CultureInfo.InvariantCulture))}} <= value <= {{Code.Escaped(Wire.Largest.ToString(System.Globalization.CultureInfo.InvariantCulture))}}:
                    raise DecodeError(f"{key} does not fit in 32 bits.")
                return value
            """),
        _ => Code.Of($$"""
            def _number(fields: _Fields, key: str) -> float:
                value = _value(fields, key)
                if isinstance(value, bool) or not isinstance(value, int | float):
                    raise DecodeError(f"{key} is not a number.")
                return float(value)
            """)
    };

    private static Code Functions(ProductType message)
    {
        var name = Identifier(message.Name);
        var written = Code.Join(Code.Of($"\n            "), message.Fields.Select(field =>
            Code.Of($"{Literal(Wire.Key(field.Name))}: value.{Identifier(PythonTransformer.Snake(field.Name))},")));
        var read = Code.Join(Code.Of($"\n        "), message.Fields.Select(field =>
            Code.Of($"{Identifier(PythonTransformer.Snake(field.Name))}={Code.Escaped(Reader(field.Type))}(fields, {Literal(Wire.Key(field.Name))}),")));
        return Code.Of($$""""
            def {{Code.Escaped(Encode(message))}}(value: {{name}}) -> str:
                """Writes a {{name}} as JSON."""
                return _write(
                    {
                        {{written}}
                    }
                )


            def {{Code.Escaped(Decode(message))}}(text: str) -> {{name}}:
                """Reads a {{name}} from JSON, or raises DecodeError."""
                fields = _fields(text)
                return {{name}}(
                    {{read}}
                )
            """");
    }
}

/// <summary>
/// tests/payloads/test_&lt;message&gt;.py in a shared package: one test per payload of the system. A valid payload is
/// decoded and encoded again, which must give the same JSON value as <see cref="Payload.Written"/>; an invalid one must
/// raise DecodeError. RaC rewrites the files.
/// </summary>
public class PayloadTests : PythonTemplate
{
    public override IEnumerable<PlannedFile> Plan(PythonWorkspace workspace)
    {
        if (workspace is not { Model.IsMessageSet: true, Product: { } product }) return [];
        var messages = Wire.Messages(product.Model).ToDictionary(message => message.Name, StringComparer.Ordinal);
        return workspace.Model.Payloads.Where(payload => messages.ContainsKey(payload.Message)).GroupBy(payload => payload.Message, StringComparer.Ordinal)
            .Select(group => File($"tests/payloads/test_{PythonTransformer.Snake(group.Key)}.py", Content(product, messages[group.Key], [.. group]), ownership: FileOwnership.Generated));
    }

    protected virtual Code Content(PythonProduct product, ProductType message, IReadOnlyList<Payload> payloads)
    {
        var decode = Code.Escaped(WireCodec.Decode(message));
        var encode = Code.Escaped(WireCodec.Encode(message));
        var json = payloads.Any(payload => payload.IsValid) ? Code.Of($"import json\n\n") : Code.Empty;
        // pytest and the package are both installed, so isort puts them in one block.
        var pytest = payloads.Any(payload => !payload.IsValid) ? Code.Of($"import pytest\n") : Code.Empty;
        Code[] imported = [.. payloads.Any(payload => !payload.IsValid) ? [Code.Of($"DecodeError")] : Array.Empty<Code>(), decode,
            .. payloads.Any(payload => payload.IsValid) ? [encode] : Array.Empty<Code>()];
        var from = Code.Of($"from {Identifier(product.Module)}.{Code.Escaped(WireCodec.Module)} import ");
        // Ruff wraps an import that is too long: one name per line.
        var import = from.Text.Length + Code.Join(Code.Of($", "), imported).Text.Length <= PythonLanguage.Width
            ? Code.Of($"{from}{Code.Join(Code.Of($", "), imported)}")
            : Code.Of($"{from}(\n    {Code.Join(Code.Of($",\n    "), imported)},\n)");
        var tests = Code.Join(Code.Of($"\n\n\n"), payloads.Select(payload => payload.IsValid
            ? Code.Of($$"""
                def test_valid_{{Identifier(payload.Name)}}() -> None:
                    payload = {{Literal(payload.Json)}}
                    written = {{Literal(payload.Written!)}}
                    encoded = {{encode}}({{decode}}(payload))
                    assert json.loads(encoded) == json.loads(written)
                """)
            : Code.Of($$"""
                def test_invalid_{{Identifier(payload.Name)}}() -> None:
                    payload = {{Literal(payload.Json)}}
                    with pytest.raises(DecodeError):
                        {{decode}}(payload)
                """)));
        return Code.Of($$""""
            """The payloads of {{Identifier(message.Name)}}, which every program reads and writes the same way."""

            {{json}}{{pytest}}{{import}}


            {{tests}}
            """");
    }
}
