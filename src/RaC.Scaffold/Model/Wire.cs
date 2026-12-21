using System.Text.Json;
using System.Text.Json.Nodes;

namespace RaC.Scaffold.Model;

/// <summary>A payload of a message, as a file of the system workspace gives it.</summary>
/// <param name="Message">The message, such as RequestPayment.</param>
/// <param name="Name">The name of its file without .json, such as first.</param>
/// <param name="IsValid">Whether every program must accept it. An invalid one must be refused.</param>
/// <param name="Json">The text of the file.</param>
/// <param name="Written">What a program writes back after reading a valid payload, as <see cref="Wire.Expected"/> gives it; null for an invalid one.</param>
public sealed record Payload(string Message, string Name, bool IsValid, string Json, string? Written = null);

/// <summary>
/// The JSON of a message that programs exchange, which every language writes and reads the same way: one object per
/// message, whose keys are the names of its attributes in the system, in their order, and whose values are strings,
/// booleans, integers and numbers. A program refuses a payload that is not an object, that lacks a key, whose value has
/// another type, or whose integer is not a whole number that fits in 32 bits (1.0 is the integer 1). It ignores the keys that it does not know, so that a message
/// can gain an attribute before every program reads it.
/// </summary>
public static class Wire
{
    /// <summary>The smallest and the largest integer of a message.</summary>
    public const long Smallest = int.MinValue, Largest = int.MaxValue;

    /// <summary>The records of a product that the wire format writes: those whose fields are all text, booleans, 32-bit integers or numbers.</summary>
    public static IReadOnlyList<ProductType> Messages(ProductModel product) =>
        [.. product.Types.Where(type => type is { Shape: TypeShape.Record, TypeParameters.Count: 0, Fields.Count: > 0 } && type.Fields.All(field => IsWritten(field.Type)))];

    /// <summary>Whether the wire format writes a value of this type.</summary>
    public static bool IsWritten(TypeRef type) => type is BasicRef { Type: BasicType.Text or BasicType.Bool or BasicType.Int32 or BasicType.Float64 };

    /// <summary>The key of a field: its name in the system, which begins with a lower-case letter. OrderId gives orderId.</summary>
    public static string Key(string field) => field.Length == 0 ? field : char.ToLowerInvariant(field[0]) + field[1..];

    /// <summary>
    /// What a program writes back for a valid payload: its values of the keys of the message, in their order, without the
    /// keys that the message does not have. An integer is written without a fraction or an exponent.
    /// </summary>
    /// <exception cref="ArgumentException">The payload is not an object that has every key of the message.</exception>
    public static string Expected(ProductType message, string json)
    {
        var given = JsonNode.Parse(json) as JsonObject ?? throw new ArgumentException($"A payload of {message.Name} is not a JSON object.", nameof(json));
        var written = new JsonObject();
        foreach (var field in message.Fields)
        {
            var key = Key(field.Name);
            if (!given.TryGetPropertyValue(key, out var value)) throw new ArgumentException($"A payload of {message.Name} has no {key}.", nameof(json));
            // An integer is written as one, whatever form the payload gave it.
            written[key] = field.Type is BasicRef { Type: BasicType.Int32 } && value is JsonValue number
                ? JsonValue.Create((long)decimal.Parse(number.ToJsonString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture))
                : value?.DeepClone();
        }
        return written.ToJsonString(Options);
    }

    /// <summary>Why a program refuses this payload of the message, or null when it accepts it. This is the reference that every language follows.</summary>
    public static string? Refusal(ProductType message, string json)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(json);
        }
        catch (JsonException exception)
        {
            return $"it is not JSON: {exception.Message}";
        }
        if (node is not JsonObject given) return "it is not a JSON object";
        foreach (var field in message.Fields)
        {
            var key = Key(field.Name);
            if (!given.TryGetPropertyValue(key, out var value)) return $"it has no {key}";
            if (value is not JsonValue scalar) return $"its {key} is not a single value";
            var kind = scalar.GetValueKind();
            var accepted = field.Type is BasicRef basic && basic.Type switch
            {
                BasicType.Text => kind == JsonValueKind.String,
                BasicType.Bool => kind is JsonValueKind.True or JsonValueKind.False,
                BasicType.Float64 => kind == JsonValueKind.Number,
                BasicType.Int32 => kind == JsonValueKind.Number && IsInteger(scalar),
                _ => false
            };
            if (!accepted) return $"its {key} is not {Describe(field.Type)}";
        }
        return null;
    }

    // An integer is a number whose value is whole, written as 1, 1.0 or 1e0: JavaScript cannot tell them apart.
    private static bool IsInteger(JsonValue value) =>
        decimal.TryParse(value.ToJsonString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number)
        && number == decimal.Truncate(number) && number is >= Smallest and <= Largest;

    private static string Describe(TypeRef type) => type is BasicRef basic
        ? basic.Type switch
        {
            BasicType.Text => "a string",
            BasicType.Bool => "a boolean",
            BasicType.Int32 => $"an integer from {Smallest} to {Largest}",
            _ => "a number"
        }
        : "a value";

    private static readonly JsonSerializerOptions Options = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}
