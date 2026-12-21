using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.Rust.Rust1100.Nextest.Templates;

/// <summary>
/// src/wire.rs in a shared package: the JSON of each message, as <see cref="Wire"/> describes it, with an encode and a
/// decode function per message, written with serde_json. lib.rs declares it as pub mod wire; the reader does not read it,
/// since it is not part of the design. Decoding returns its DecodeError. RaC rewrites the file.
/// </summary>
public class WireCodec : RustTemplate
{
    /// <summary>The crate that reads and writes JSON, from crates.io.</summary>
    public static readonly (string Crate, string Version) JsonCrate = ("serde_json", "1");

    /// <summary>The messages of a workspace that a codec writes, or none when it is not a shared package.</summary>
    public static IReadOnlyList<ProductType> Messages(RustWorkspace workspace) =>
        workspace is { Model.IsMessageSet: true, Product: { } product } ? Wire.Messages(product.Model) : [];

    public override IEnumerable<PlannedFile> Plan(RustWorkspace workspace) =>
        Messages(workspace) is { Count: > 0 } messages
            ? [File($"{RustWorkspace.CrateFolder(workspace.Product!.Crate)}/src/{RustReader.WireModule}.rs", Content(workspace.Product, messages), ownership: FileOwnership.Generated)]
            : [];

    /// <summary>The function that encodes a message, such as encode_request_payment.</summary>
    public static string Encode(ProductType message) => $"encode_{RustTransformer.Snake(message.Name)}";

    /// <summary>The function that decodes a message, such as decode_request_payment.</summary>
    public static string Decode(ProductType message) => $"decode_{RustTransformer.Snake(message.Name)}";

    protected virtual Code Content(RustProduct product, IReadOnlyList<ProductType> messages)
    {
        var types = messages.SelectMany(message => message.Fields).Select(field => ((BasicRef)field.Type).Type).ToHashSet();
        var names = messages.Select(message => message.Name).Order(StringComparer.Ordinal).Select(name => Identifier(name)).ToArray();
        var imported = names.Length == 1 ? Code.Of($"crate::{names[0]}") : Code.Of($"crate::{{{Code.Join(Code.Of($", "), names)}}}");
        var readers = Code.Join(Code.Of($"\n\n"), new[] { BasicType.Text, BasicType.Bool, BasicType.Int32, BasicType.Float64 }.Where(types.Contains).Select(Helper));
        var functions = Code.Join(Code.Of($"\n\n"), messages.Select(Functions));
        return Code.Of($$"""
            //! The JSON of the messages of {{RustLanguage.Instance.Comment(product.Model.Name)}}, which every program reads and writes the same way.

            use serde_json::{Map, Value};

            use {{imported}};

            /// A text that is not a message: every program refuses it.
            #[derive(Debug, Clone, PartialEq, Eq)]
            pub struct DecodeError(String);

            impl std::fmt::Display for DecodeError {
                fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
                    formatter.write_str(&self.0)
                }
            }

            impl std::error::Error for DecodeError {}

            type Fields = Map<String, Value>;

            fn parse(text: &str) -> Result<Fields, DecodeError> {
                match serde_json::from_str::<Value>(text) {
                    Ok(Value::Object(fields)) => Ok(fields),
                    Ok(_) => Err(DecodeError("A message is a JSON object.".to_owned())),
                    Err(error) => Err(DecodeError(format!("The text is not JSON: {error}."))),
                }
            }

            fn field<'a>(fields: &'a Fields, key: &str) -> Result<&'a Value, DecodeError> {
                fields
                    .get(key)
                    .ok_or_else(|| DecodeError(format!("The message has no {key}.")))
            }

            {{readers}}

            {{functions}}
            """);
    }

    private static string Reader(BasicType type) => type switch
    {
        BasicType.Text => "read_text",
        BasicType.Bool => "read_boolean",
        BasicType.Int32 => "read_integer",
        _ => "read_number"
    };

    private static Code Helper(BasicType type) => type switch
    {
        BasicType.Text => Code.Of($$"""
            fn read_text(fields: &Fields, key: &str) -> Result<String, DecodeError> {
                match field(fields, key)? {
                    Value::String(value) => Ok(value.clone()),
                    _ => Err(DecodeError(format!("{key} is not a string."))),
                }
            }
            """),
        BasicType.Bool => Code.Of($$"""
            fn read_boolean(fields: &Fields, key: &str) -> Result<bool, DecodeError> {
                field(fields, key)?
                    .as_bool()
                    .ok_or_else(|| DecodeError(format!("{key} is not a boolean.")))
            }
            """),
        // An integer is a number whose value is whole: 3.0 is the integer 3, as JavaScript reads it.
        BasicType.Int32 => Code.Of($$"""
            fn read_integer(fields: &Fields, key: &str) -> Result<i32, DecodeError> {
                let Some(value) = field(fields, key)?.as_f64() else {
                    return Err(DecodeError(format!("{key} is not an integer.")));
                };
                if value.fract() != 0.0 {
                    return Err(DecodeError(format!("{key} is not an integer.")));
                }
                if !(f64::from(i32::MIN)..=f64::from(i32::MAX)).contains(&value) {
                    return Err(DecodeError(format!("{key} does not fit in 32 bits.")));
                }
                Ok(value as i32)
            }
            """),
        _ => Code.Of($$"""
            fn read_number(fields: &Fields, key: &str) -> Result<f64, DecodeError> {
                field(fields, key)?
                    .as_f64()
                    .ok_or_else(|| DecodeError(format!("{key} is not a number.")))
            }
            """)
    };

    private static Code Functions(ProductType message)
    {
        var name = Identifier(message.Name);
        var finite = message.Fields.Where(field => ((BasicRef)field.Type).Type == BasicType.Float64).ToArray();
        var panics = finite.Length == 0 ? Code.Empty : Code.Of($"\n///\n/// # Panics\n///\n/// When a number is not finite, which JSON cannot write.");
        var checks = Code.Join(Code.Empty, finite.Select(field => Code.Of($$"""
                assert!(
                    value.{{Identifier(RustTransformer.Snake(field.Name))}}.is_finite(),
                    {{Literal($"{Wire.Key(field.Name)} cannot be written as JSON.")}}
                );

            """)));
        // The keys are written in the order of the message: serde_json's map would sort them.
        var template = $"{{{{{string.Join(",", message.Fields.Select(field => $"{JsonKey(field.Name)}:{{}}"))}}}}}";
        var arguments = Code.Join(Code.Of($"\n        "), message.Fields.Select(field =>
        {
            var value = Code.Of($"value.{Identifier(RustTransformer.Snake(field.Name))}");
            return Code.Of($"Value::from({(((BasicRef)field.Type).Type == BasicType.Text ? Code.Of($"{value}.as_str()") : value)}),");
        }));
        var read = Code.Join(Code.Of($"\n        "), message.Fields.Select(field =>
            Code.Of($"{Identifier(RustTransformer.Snake(field.Name))}: {Code.Escaped(Reader(((BasicRef)field.Type).Type))}(&fields, {Literal(Wire.Key(field.Name))})?,")));
        return Code.Of($$"""
            /// Writes a {{name}} as JSON.{{panics}}
            #[must_use]
            pub fn {{Code.Escaped(Encode(message))}}(value: &{{name}}) -> String {
            {{checks}}    format!(
                    {{Literal(template)}},
                    {{arguments}}
                )
            }

            /// Reads a {{name}} from JSON.
            ///
            /// # Errors
            ///
            /// When the text is not a {{name}}: every program refuses it.
            pub fn {{Code.Escaped(Decode(message))}}(text: &str) -> Result<{{name}}, DecodeError> {
                let fields = parse(text)?;
                Ok({{name}} {
                    {{read}}
                })
            }
            """);
    }

    // A key as JSON writes it, inside the template of format!.
    private static string JsonKey(string field) => System.Text.Json.JsonSerializer.Serialize(Wire.Key(field)).Replace("{", "{{").Replace("}", "}}");
}

/// <summary>
/// tests/payloads_&lt;message&gt;.rs in the crate of a shared package: one test per payload of the system. A valid
/// payload is decoded and encoded again, which must give the same JSON value as <see cref="Payload.Written"/>; an invalid
/// one must give DecodeError. RaC rewrites the files.
/// </summary>
public class PayloadTests : RustTemplate
{
    public override IEnumerable<PlannedFile> Plan(RustWorkspace workspace)
    {
        var messages = WireCodec.Messages(workspace).ToDictionary(message => message.Name, StringComparer.Ordinal);
        return workspace.Model.Payloads.Where(payload => messages.ContainsKey(payload.Message)).GroupBy(payload => payload.Message, StringComparer.Ordinal)
            .Select(group => File($"{RustWorkspace.CrateFolder(workspace.Product!.Crate)}/tests/payloads_{RustTransformer.Snake(group.Key)}.rs",
                Content(workspace.Product, messages[group.Key], [.. group]), ownership: FileOwnership.Generated));
    }

    protected virtual Code Content(RustProduct product, ProductType message, IReadOnlyList<Payload> payloads)
    {
        var decode = Code.Escaped(WireCodec.Decode(message));
        var encode = Code.Escaped(WireCodec.Encode(message));
        var valid = payloads.Any(payload => payload.IsValid);
        var imported = valid ? Code.Of($"{{{decode}, {encode}}}") : decode;
        var json = valid ? Code.Of($$"""
            use serde_json::Value;

            fn json(text: &str) -> Value {
                serde_json::from_str(text).expect("the text is JSON")
            }

            """) : Code.Empty;
        var tests = Code.Join(Code.Of($"\n\n"), payloads.Select(payload => payload.IsValid
            ? Code.Of($$"""
                #[test]
                fn valid_{{Identifier(RustTransformer.Snake(payload.Name.Replace('-', '_')))}}() {
                    let payload = {{Literal(payload.Json)}};
                    let written = {{Literal(payload.Written!)}};
                    let decoded = {{decode}}(payload).expect("the payload is valid");
                    assert_eq!(json(&{{encode}}(&decoded)), json(written));
                }
                """)
            : Code.Of($$"""
                #[test]
                fn invalid_{{Identifier(RustTransformer.Snake(payload.Name.Replace('-', '_')))}}() {
                    let payload = {{Literal(payload.Json)}};
                    assert!({{decode}}(payload).is_err());
                }
                """)));
        return Code.Of($$"""
            //! The payloads of {{Identifier(message.Name)}}, which every program reads and writes the same way.

            use {{Identifier(product.Crate)}}::{{Code.Escaped(RustReader.WireModule)}}::{{imported}};
            {{json}}
            {{tests}}
            """);
    }
}
