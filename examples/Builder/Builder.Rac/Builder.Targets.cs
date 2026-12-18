using Builder.CSharp;
using Result.CSharp;

namespace Builder.Rac.Targets;

// Classes marked as builders. The generator writes a builder for each, named after it, such as ProductBuilder. Their
// properties are nullable, because a builder may leave any of them unset.

/// <summary>Instantiated with an initializer, the default.</summary>
[Builder]
public class Product
{
    public string? Name { get; set; }
    public int? Price { get; set; }
    public List<string>? Tags { get; set; }
    public Dictionary<string, int>? Scores { get; set; }
}

/// <summary>An item of an order, which has a generated builder of its own.</summary>
[Builder]
public class OrderLine
{
    public string? Sku { get; set; }
    public int? Quantity { get; set; }
}

/// <summary>Collections of a class marked as a builder: the generated builder builds their items.</summary>
[Builder]
public class Order
{
    public List<OrderLine>? Lines { get; set; }
    public Dictionary<string, OrderLine>? Extras { get; set; }
}

/// <summary>Instantiated with its constructor, which takes the properties in their order.</summary>
[Builder(Instantiation = "ctor")]
public class Point(int? x, int? y)
{
    public int? X { get; set; } = x;
    public int? Y { get; set; } = y;
    public bool MadeByConstructor { get; } = true;
}

/// <summary>Instantiated with its factory, which takes the properties in their order.</summary>
[Builder(Instantiation = "factory:Of")]
public class Money
{
    private Money() { }

    public decimal? Amount { get; set; }
    public string? Currency { get; set; }
    public bool MadeByFactory { get; private set; }

    public static Money Of(decimal? amount, string? currency) => new() { Amount = amount, Currency = currency, MadeByFactory = true };
}

/// <summary>Instantiated by a subclass of its builder.</summary>
[Builder(Instantiation = "custom")]
public class Label
{
    public string? Text { get; set; }
}

public sealed class UpperLabelBuilder : LabelBuilder
{
    protected override Label CreateInstance() => new() { Text = Text?.ToUpperInvariant() };
}

/// <summary>Built in typed mode: a failure is an InvalidOperationException.</summary>
[Builder(Exception = typeof(InvalidOperationException))]
public class Account
{
    public string? Owner { get; set; }
}

// The generator leaves the typed instantiation to the developer.
public partial class AccountBuilder
{
    protected override Task<Result<Account, InvalidOperationException>> InstantiateAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<Account, InvalidOperationException>.Success(CreateInstance()));
}

public sealed class StrictAccountBuilder : AccountBuilder
{
    protected override IEnumerable<Exception>? ValidateOwner(string? value) =>
        value is null ? [new ArgumentException("Owner is required.")] : null;
}

/// <summary>A product builder whose hooks reject a missing name, a negative price and empty tags.</summary>
public sealed class StrictProductBuilder : ProductBuilder
{
    protected override IEnumerable<Exception>? ValidateName(string? value) =>
        value is null ? [new ArgumentException("Name is required.")] : null;

    protected override IEnumerable<Exception>? ValidatePrice(int? value) =>
        value < 0 ? [new ArgumentException("Price is negative."), new ArgumentException("Prices start at 0.")] : null;

    protected override IEnumerable<Exception>? ValidateTagsItem(string item, int index) =>
        item.Length == 0 ? [new ArgumentException($"Tag {index} is empty.")] : null;
}
