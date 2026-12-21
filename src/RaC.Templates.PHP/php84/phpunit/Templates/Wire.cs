using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PHP.Php84.PHPUnit.Templates;

/// <summary>
/// src/Wire.php in a shared package: the JSON of each message, as <see cref="Wire"/> describes it, with a static encode
/// and decode method per message. The reader does not read the class, since it is not part of the design. Decoding throws
/// UnexpectedValueException. RaC rewrites the file.
/// </summary>
public class WireCodec : PhpTemplate
{
    /// <summary>The messages of a workspace that a codec writes, or none when it is not a shared package.</summary>
    public static IReadOnlyList<ProductType> Messages(PhpWorkspace workspace) =>
        workspace is { Model.IsMessageSet: true, Product: { } product } ? Wire.Messages(product.Model) : [];

    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace) =>
        Messages(workspace) is { Count: > 0 } messages
            ? [File($"{workspace.Product!.Folder}/src/{PhpReader.WireClass}.php", Content(workspace.Product, messages), ownership: FileOwnership.Generated)]
            : [];

    /// <summary>The method that encodes a message, such as encodeRequestPayment.</summary>
    public static string Encode(ProductType message) => $"encode{message.Name}";

    /// <summary>The method that decodes a message, such as decodeRequestPayment.</summary>
    public static string Decode(ProductType message) => $"decode{message.Name}";

    protected virtual Code Content(PhpProduct product, IReadOnlyList<ProductType> messages)
    {
        var types = messages.SelectMany(message => message.Fields).Select(field => ((BasicRef)field.Type).Type).ToHashSet();
        var readers = Code.Join(Code.Of($"\n\n"), new[] { BasicType.Text, BasicType.Bool, BasicType.Int32, BasicType.Float64 }.Where(types.Contains).Select(Helper));
        var functions = Code.Join(Code.Of($"\n\n"), messages.Select(Functions));
        return Code.Of($$"""
            <?php

            declare(strict_types=1);

            namespace {{Namespace(product.Namespace)}};

            /**
             * The JSON of the messages of {{Code.Escaped(product.Model.Name)}}, which every program reads and writes the same way.
             */
            final class {{Code.Escaped(PhpReader.WireClass)}}
            {
            {{functions}}

                /**
                 * @param array<string, mixed> $fields
                 */
                private static function write(array $fields): string
                {
                    return json_encode($fields, JSON_THROW_ON_ERROR | JSON_UNESCAPED_UNICODE | JSON_UNESCAPED_SLASHES | JSON_PRESERVE_ZERO_FRACTION);
                }

                /**
                 * @return array<mixed>
                 */
                private static function parse(string $text): array
                {
                    try {
                        $value = json_decode($text, false, 512, JSON_THROW_ON_ERROR);
                    } catch (\JsonException $error) {
                        throw new \UnexpectedValueException('The text is not JSON.', 0, $error);
                    }
                    if (!$value instanceof \stdClass) {
                        throw new \UnexpectedValueException('A message is a JSON object.');
                    }
                    return get_object_vars($value);
                }

                /**
                 * @param array<mixed> $fields
                 */
                private static function field(array $fields, string $key): mixed
                {
                    if (!array_key_exists($key, $fields)) {
                        throw new \UnexpectedValueException("The message has no {$key}.");
                    }
                    return $fields[$key];
                }

            {{readers}}
            }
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
                /**
                 * @param array<mixed> $fields
                 */
                private static function readText(array $fields, string $key): string
                {
                    $value = self::field($fields, $key);
                    if (!is_string($value)) {
                        throw new \UnexpectedValueException("{$key} is not a string.");
                    }
                    return $value;
                }
            """),
        BasicType.Bool => Code.Of($$"""
                /**
                 * @param array<mixed> $fields
                 */
                private static function readBoolean(array $fields, string $key): bool
                {
                    $value = self::field($fields, $key);
                    if (!is_bool($value)) {
                        throw new \UnexpectedValueException("{$key} is not a boolean.");
                    }
                    return $value;
                }
            """),
        // An integer is a number whose value is whole: 3.0 is the integer 3, as JavaScript reads it.
        BasicType.Int32 => Code.Of($$"""
                /**
                 * @param array<mixed> $fields
                 */
                private static function readInteger(array $fields, string $key): int
                {
                    $value = self::field($fields, $key);
                    if (is_float($value) && floor($value) === $value && abs($value) < 4294967296.0) {
                        $value = (int) $value;
                    }
                    if (!is_int($value)) {
                        throw new \UnexpectedValueException("{$key} is not an integer.");
                    }
                    if ($value < {{Code.Escaped(Wire.Smallest.ToString(System.Globalization.CultureInfo.InvariantCulture))}} || $value > {{Code.Escaped(Wire.Largest.ToString(System.Globalization.CultureInfo.InvariantCulture))}}) {
                        throw new \UnexpectedValueException("{$key} does not fit in 32 bits.");
                    }
                    return $value;
                }
            """),
        _ => Code.Of($$"""
                /**
                 * @param array<mixed> $fields
                 */
                private static function readNumber(array $fields, string $key): float
                {
                    $value = self::field($fields, $key);
                    if (!is_int($value) && !is_float($value)) {
                        throw new \UnexpectedValueException("{$key} is not a number.");
                    }
                    return (float) $value;
                }
            """)
    };

    private static Code Functions(ProductType message)
    {
        var name = Identifier(message.Name);
        var written = Code.Join(Code.Of($"\n            "), message.Fields.Select(field =>
            Code.Of($"{Literal(Wire.Key(field.Name))} => $value->{Code.Escaped(PhpTransformer.Camel(field.Name))},")));
        var read = Code.Join(Code.Of($"\n            "), message.Fields.Select(field =>
            Code.Of($"self::{Code.Escaped(Reader(((BasicRef)field.Type).Type))}($fields, {Literal(Wire.Key(field.Name))}),")));
        return Code.Of($$"""
                /**
                 * Writes a {{name}} as JSON.
                 */
                public static function {{Code.Escaped(Encode(message))}}({{name}} $value): string
                {
                    return self::write([
                        {{written}}
                    ]);
                }

                /**
                 * Reads a {{name}} from JSON.
                 *
                 * @throws \UnexpectedValueException When the text is not a {{name}}: every program refuses it.
                 */
                public static function {{Code.Escaped(Decode(message))}}(string $text): {{name}}
                {
                    $fields = self::parse($text);
                    return new {{name}}(
                        {{read}}
                    );
                }
            """);
    }
}

/// <summary>
/// tests/Payloads/&lt;Message&gt;Test.php in a shared package: one test per payload of the system. A valid payload is
/// decoded and encoded again, which must give the same JSON value as <see cref="Payload.Written"/>; an invalid one must
/// throw UnexpectedValueException. RaC rewrites the files.
/// </summary>
public class PayloadTests : PhpTemplate
{
    /// <summary>The folder of the tests, which phpunit.xml names as the test suite payloads.</summary>
    public const string Folder = "tests/Payloads";

    /// <summary>Whether the workspace has payload tests.</summary>
    public static bool Any(PhpWorkspace workspace)
    {
        var messages = WireCodec.Messages(workspace).Select(message => message.Name).ToHashSet(StringComparer.Ordinal);
        return workspace.Model.Payloads.Any(payload => messages.Contains(payload.Message));
    }

    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace)
    {
        var messages = WireCodec.Messages(workspace).ToDictionary(message => message.Name, StringComparer.Ordinal);
        return workspace.Model.Payloads.Where(payload => messages.ContainsKey(payload.Message)).GroupBy(payload => payload.Message, StringComparer.Ordinal)
            .Select(group => File($"{Folder}/{group.Key}Test.php", Content(workspace, messages[group.Key], [.. group]), ownership: FileOwnership.Generated));
    }

    protected virtual Code Content(PhpWorkspace workspace, ProductType message, IReadOnlyList<Payload> payloads)
    {
        var decode = Code.Escaped(WireCodec.Decode(message));
        var encode = Code.Escaped(WireCodec.Encode(message));
        var wire = Code.Escaped(PhpReader.WireClass);
        var tests = Code.Join(Code.Of($"\n\n"), payloads.Select(payload => payload.IsValid
            ? Code.Of($$"""
                    #[Test]
                    public function {{Method("valid", payload.Name)}}(): void
                    {
                        $payload = {{Literal(payload.Json)}};
                        $written = {{Literal(payload.Written!)}};
                        $encoded = {{wire}}::{{encode}}({{wire}}::{{decode}}($payload));
                        self::assertEquals(json_decode($written, true, 512, JSON_THROW_ON_ERROR), json_decode($encoded, true, 512, JSON_THROW_ON_ERROR));
                    }
                """)
            : Code.Of($$"""
                    #[Test]
                    public function {{Method("invalid", payload.Name)}}(): void
                    {
                        $payload = {{Literal(payload.Json)}};
                        $this->expectException(\UnexpectedValueException::class);
                        {{wire}}::{{decode}}($payload);
                    }
                """)));
        return Code.Of($$"""
            <?php

            declare(strict_types=1);

            namespace {{Namespace(workspace.TestsNamespace)}}\Payloads;

            use {{Namespace(workspace.Product!.Namespace)}}\{{wire}};
            use PHPUnit\Framework\Attributes\Test;
            use PHPUnit\Framework\TestCase;

            /**
             * The payloads of {{Identifier(message.Name)}}, which every program reads and writes the same way.
             */
            final class {{Identifier(message.Name)}}Test extends TestCase
            {
            {{tests}}
            }
            """);
    }

    // validFirst for the valid payload first, and invalidAttemptAsText for attempt-as-text.
    private static Code Method(string kind, string name) =>
        Identifier(kind + string.Concat(name.Split('-').Select(PhpTransformer.Pascal)));
}
