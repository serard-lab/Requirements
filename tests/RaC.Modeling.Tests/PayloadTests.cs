using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Modeling.Design;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using RaC.Templates.CSharp;
using RaC.Templates.CSharp.CSharp15.Product;

namespace RaC.Modeling.Tests;

/// <summary>
/// The JSON of the messages that the plans exchange: the rules of <see cref="Wire"/>, which every language follows, and
/// the payloads of models/payloads, which become a test in each generated shared package. scripts/Test-PayloadExchange.ps1
/// runs those tests in the six languages.
/// </summary>
[TestClass]
public sealed class PayloadTests
{
    private static readonly ProductType Request = new("RequestPayment", TypeShape.Record)
    {
        Fields = [new("OrderId", new BasicRef(BasicType.Text)), new("Attempt", new BasicRef(BasicType.Int32))]
    };

    private static Generation Preview(SagaCopy copy) =>
        DesignGenerator.Preview(copy.Load(), "Orders", "csharp", new CSharp15ProductProfile(), product => product + CSharpTransformer.Suffix);

    private static string Payload(string message, string kind, string name) => $"models/payloads/{message}/{kind}/{name}.json";

    private static void Write(SagaCopy copy, string path, string text)
    {
        var file = Path.Combine(copy.Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    // ---- The rules ----

    [TestMethod]
    [DataRow("""{"orderId": "order-1", "attempt": 1}""")]
    [DataRow("""{"attempt": -2147483648, "orderId": ""}""")]
    [DataRow("""{"orderId": "order-1", "attempt": 3.0}""")]
    [DataRow("""{"orderId": "order-1", "attempt": 1e1}""")]
    [DataRow("""{"orderId": "order-1", "attempt": 1, "currency": "EUR"}""")]
    public void AMessageIsAnObjectWithEveryKeyOfItsType(string json) => Assert.IsNull(Wire.Refusal(Request, json));

    [TestMethod]
    [DataRow("""["order-1", 1]""", "it is not a JSON object")]
    [DataRow("""{"orderId": "order-1"}""", "it has no attempt")]
    [DataRow("""{"OrderId": "order-1", "attempt": 1}""", "it has no orderId")]
    [DataRow("""{"orderId": null, "attempt": 1}""", "its orderId is not a single value")]
    [DataRow("""{"orderId": 1, "attempt": 1}""", "its orderId is not a string")]
    [DataRow("""{"orderId": "order-1", "attempt": "1"}""", "its attempt is not an integer from -2147483648 to 2147483647")]
    [DataRow("""{"orderId": "order-1", "attempt": 1.5}""", "its attempt is not an integer from -2147483648 to 2147483647")]
    [DataRow("""{"orderId": "order-1", "attempt": 2147483648}""", "its attempt is not an integer from -2147483648 to 2147483647")]
    [DataRow("""{"orderId": "order-1", "attempt": true}""", "its attempt is not an integer from -2147483648 to 2147483647")]
    public void EveryProgramRefusesWhatBreaksARule(string json, string reason) => Assert.AreEqual(reason, Wire.Refusal(Request, json));

    [TestMethod]
    public void AProgramWritesTheKeysOfItsTypeInTheirOrder() =>
        Assert.AreEqual("""{"orderId":"commande-été","attempt":3}""", Wire.Expected(Request, """{"attempt": 3.0, "currency": "EUR", "orderId": "commande-\u00e9t\u00e9"}"""));

    [TestMethod]
    public void TheMessagesAreTheRecordsOfValues()
    {
        var product = new ProductModel("Contracts", [
            Request,
            new("Empty", TypeShape.Record),
            new("Listed", TypeShape.Record) { Fields = [new("Items", new ListRef(new BasicRef(BasicType.Text)))] },
            new("Service", TypeShape.Class) { Fields = [new("Name", new BasicRef(BasicType.Text))] }]);
        CollectionAssert.AreEqual(new[] { "RequestPayment" }, Wire.Messages(product).Select(type => type.Name).ToArray());
    }

    // ---- The payloads in a generated package ----

    [TestMethod]
    public void ASharedPackageHasACodecAndATestPerMessageWithPayloads()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        var generation = Preview(copy);
        Assert.AreEqual(DesignStatus.Pending, generation.Status, string.Join("\n", generation.Diagnostics));
        var contracts = generation.Workspaces.Single(workspace => workspace.Product == "Contracts").Changes.Select(change => change.Path).ToArray();
        var orders = generation.Workspaces.Single(workspace => workspace.Product == "Orders").Changes.Select(change => change.Path).ToArray();
        CollectionAssert.Contains(contracts, "Contracts.CSharp/Wire.g.cs");
        CollectionAssert.Contains(contracts, "Contracts.Tests/Payloads/RequestPaymentPayloads.cs");
        CollectionAssert.Contains(contracts, "Contracts.Tests/Payloads/PaymentRejectedPayloads.cs");
        Assert.IsFalse(orders.Any(path => path.Contains("Wire", StringComparison.Ordinal) || path.Contains("Payloads", StringComparison.Ordinal)), "A plan is not a set of messages.");
    }

    [TestMethod]
    public void APayloadChangesTheTestsOfItsMessage()
    {
        using var copy = new SagaCopy();
        copy.Accept();
        var first = Preview(copy);
        Assert.AreEqual(DesignStatus.Clean, DesignGenerator.Apply(first.Token!, first).Status);
        Write(copy, Payload("RequestPayment", "valid", "third"), """{"orderId": "order-3", "attempt": 3}""");
        var second = Preview(copy);
        Assert.AreEqual(DesignStatus.Pending, second.Status);
        var changed = second.Workspaces.SelectMany(workspace => workspace.Changes).Where(change => change.Action != FileAction.Preserve).Select(change => change.Path).ToArray();
        CollectionAssert.AreEqual(new[] { "Contracts.Tests/Payloads/RequestPaymentPayloads.cs" }, changed);
    }

    [TestMethod]
    [DataRow("valid", "a-list", """["order-1", 1]""", "would be refused by every program: it is not a JSON object.")]
    [DataRow("valid", "missing", """{"orderId": "order-1"}""", "would be refused by every program: it has no attempt.")]
    [DataRow("invalid", "accepted", """{"orderId": "order-1", "attempt": 1}""", "would be accepted by every program.")]
    [DataRow("valid", "Not_Kebab", """{"orderId": "order-1", "attempt": 1}""", "has a name that each language cannot make a test of.")]
    public void APayloadThatContradictsItsFolderIsAnError(string kind, string name, string json, string message)
    {
        using var copy = new SagaCopy();
        copy.Accept();
        Write(copy, Payload("RequestPayment", kind, name), json);
        var generation = Preview(copy);
        Assert.AreEqual(DesignStatus.Invalid, generation.Status);
        var diagnostic = generation.Diagnostics.Single(each => each.Code == "payload");
        StringAssert.Contains(diagnostic.Message, message);
        Assert.AreEqual($"{Payload("RequestPayment", kind, name)}(1,1)", diagnostic.Location);
    }
}
