using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Interchange.Uml;
using RaC.Modeling.Transformations;
using uml4net.Classification;
using uml4net.CommonStructure;
using uml4net.InformationFlows;
using uml4net.Packages;
using uml4net.SimpleClassifiers;
using uml4net.StructuredClassifiers;
using uml4net.xmi;

namespace RaC.Modeling.Tests;

/// <summary>
/// M2: a UML reader that RaC did not write resolves what RaC wrote. RaC's own reader could share a bug with its
/// writer, so the files are read by uml4net, from another directory than the one they were written in.
/// </summary>
[TestClass]
public sealed class IndependentUmlReaderTests
{
    [TestMethod]
    public void AnotherReaderResolvesEveryReferenceFromARelocatedDirectory()
    {
        foreach (var designs in new[] { Fixtures.SagaDesigns(), DerivationTests.Renamed() })
        {
            using var directory = new TestDirectory();
            foreach (var resource in designs.Resources) directory.Write($"written/{resource.Name}", Xmi.Write(resource));
            var relocated = Path.Combine(directory.Root, "elsewhere", "designs");
            Directory.CreateDirectory(Path.GetDirectoryName(relocated)!);
            Directory.Move(Path.Combine(directory.Root, "written"), relocated);

            foreach (var resource in designs.Resources)
            {
                // A reference that does not resolve throws: nothing is skipped.
                var reader = XmiReaderBuilder.Create().WithLogger(NullLoggerFactory.Instance).UsingSettings(settings =>
                {
                    settings.LocalReferenceBasePath = relocated;
                    settings.ThrowOnUnresolvedReferences = true;
                    settings.UseStrictReading = true;
                }).Build();
                var read = reader.Read(Path.Combine(relocated, resource.Name));
                var root = read.Packages.Single(package => package.XmiId == resource.Root.Id);
                var found = new Dictionary<string, IElement>(StringComparer.Ordinal);
                void Walk(IElement element)
                {
                    found.Add(element.XmiId, element);
                    foreach (var child in element.OwnedElement) Walk(child);
                }
                Walk(root);

                // The same elements, of the same metaclasses, under the same owners and names.
                CollectionAssert.AreEquivalent(resource.Elements().Keys.ToArray(), found.Keys.ToArray(), resource.Name);
                foreach (var (id, expected) in resource.Elements())
                {
                    var actual = found[id];
                    Assert.AreEqual(expected.Metaclass, actual.GetType().Name, id);
                    Assert.AreEqual(expected.Owner?.Id, actual.Owner?.XmiId, id);
                    if (expected.Name != null) Assert.AreEqual(expected.Name, ((INamedElement)actual).Name, id);
                    foreach (var property in expected.References.Select(reference => reference.Property).Distinct())
                        CollectionAssert.AreEqual(expected.Targets(property).Select(target => Shown(resource, target)).ToArray(), Pointed(actual, property).Select(Shown).ToArray(), $"{id} {property}");
                    if (expected.Metaclass is "Property" or "Parameter" or "Port")
                    {
                        var (lower, upper) = Uml.BoundsOf(expected);
                        Assert.AreEqual($"{lower}..{upper?.ToString() ?? "*"}", $"{((IMultiplicityElement)actual).Lower}..{((IMultiplicityElement)actual).Upper}", id);
                    }
                    if (expected.Metaclass == "Parameter") Assert.AreEqual(expected["direction"], ((IParameter)actual).Direction.ToString().ToLowerInvariant(), id);
                    if (expected.Metaclass == "Comment") Assert.AreEqual(expected["body"], ((IComment)actual).Body, id);
                }
            }
        }
    }

    [TestMethod]
    public void AnotherReaderDerivesWhatEachPortProvidesAndRequires()
    {
        using var directory = new TestDirectory();
        var designs = Fixtures.SagaDesigns();
        foreach (var resource in designs.Resources) directory.Write(resource.Name, Xmi.Write(resource));
        var reader = XmiReaderBuilder.Create().WithLogger(NullLoggerFactory.Instance).UsingSettings(settings =>
        {
            settings.LocalReferenceBasePath = directory.Root;
            settings.ThrowOnUnresolvedReferences = true;
        }).Build();
        var orders = reader.Read(Path.Combine(directory.Root, "Orders.uml")).Packages.Single(package => package.XmiId == "orders");
        var coordinator = orders.PackagedElement.OfType<IComponent>().Single(component => component.XmiId == "orders.component.part-orders");
        var ports = coordinator.OwnedAttribute.OfType<IPort>().ToDictionary(port => port.Name);

        // UML derives both from the type of the port and from isConjugated. RaC never writes them.
        CollectionAssert.AreEqual(new[] { "PaymentPortInput" }, ports["payment"].Provided.Select(provided => provided.Name).ToArray());
        CollectionAssert.AreEqual(new[] { "StockPortOutput" }, ports["stock"].Required.Select(required => required.Name).ToArray());
        Assert.AreEqual(0, ports["stock"].Provided.Count);

        // The operation of the coordinator, with a parameter whose type is in the other file.
        var handle = coordinator.OwnedOperation.Single();
        Assert.AreEqual("handlePaymentRejection", handle.Name);
        var rejection = handle.OwnedParameter.Single(parameter => parameter.Direction == ParameterDirectionKind.In);
        Assert.AreEqual("PaymentRejected", rejection.Type.Name);
        Assert.IsInstanceOfType<IDataType>(rejection.Type);
        CollectionAssert.AreEqual(new[] { "orderId", "eventId", "attempt" }, ((IDataType)rejection.Type).OwnedAttribute.Select(attribute => attribute.Name).ToArray());
        Assert.AreEqual("Integer", ((IDataType)rejection.Type).OwnedAttribute.Last().Type.Name);
        Assert.IsInstanceOfType<IEnumeration>(handle.OwnedParameter.Single(parameter => parameter.Direction == ParameterDirectionKind.Return).Type);
    }

    [TestMethod]
    public void AnotherReaderResolvesARefinementFileNextToTheDesigns()
    {
        using var directory = new TestDirectory();
        foreach (var resource in Fixtures.SagaDesigns().Resources) directory.Write(resource.Name, Xmi.Write(resource));
        // What rac design apply writes for a public operation of the code: a class that refines the component of the plan.
        var refinement = Refinements.With(null, ("orders", "Orders", "Orders.uml"), "OrderCoordinator", new("orders.component.part-orders", "cancelOrder",
            [new("last", "in", new("Contracts.uml", "contracts.type.item-payment-rejected")), new("result", "return", Uml.Primitive("Boolean"))]));
        directory.Write(refinement.Name, Xmi.Write(refinement));
        var reader = XmiReaderBuilder.Create().WithLogger(NullLoggerFactory.Instance).UsingSettings(settings =>
        {
            settings.LocalReferenceBasePath = directory.Root;
            settings.ThrowOnUnresolvedReferences = true;
            settings.UseStrictReading = true;
        }).Build();
        var package = reader.Read(Path.Combine(directory.Root, refinement.Name)).Packages.Single(package => package.XmiId == "orders.design");

        // The abstraction points from the class of the file to the component of the derived design, in the other file.
        var abstraction = package.PackagedElement.OfType<IAbstraction>().Single();
        var refining = (IClass)abstraction.Client.Single();
        Assert.AreEqual("OrderCoordinator", refining.Name);
        Assert.IsInstanceOfType<IComponent>(abstraction.Supplier.Single());
        Assert.AreEqual("orders.component.part-orders", abstraction.Supplier.Single().XmiId);
        var operation = refining.OwnedOperation.Single();
        Assert.AreEqual("cancelOrder", operation.Name);
        Assert.AreEqual("PaymentRejected", operation.OwnedParameter.Single(parameter => parameter.Direction == ParameterDirectionKind.In).Type.Name);
        Assert.AreEqual("Boolean", operation.OwnedParameter.Single(parameter => parameter.Direction == ParameterDirectionKind.Return).Type.Name);
    }

    // What a property of an element points to, as uml4net resolved it.
    private static IEnumerable<IElement> Pointed(IElement element, string property) => (element, property) switch
    {
        (ITypedElement typed, "type") => [typed.Type],
        (IPackageImport import, "importedPackage") => [import.ImportedPackage],
        (IInformationFlow flow, "conveyed") => flow.Conveyed,
        (IInformationFlow flow, "informationSource") => flow.InformationSource,
        (IInformationFlow flow, "informationTarget") => flow.InformationTarget,
        (IDependency dependency, "client") => dependency.Client,
        (IDependency dependency, "supplier") => dependency.Supplier,
        (IComment comment, "annotatedElement") => comment.AnnotatedElement,
        (IGeneralization generalization, "general") => [generalization.General],
        _ => throw new AssertFailedException($"The test does not know how uml4net holds {property} of {element.GetType().Name}.")
    };

    // An element by the name of its root package and its ID, or by its name alone for a primitive type of the UML library.
    private static string Shown(IElement element)
    {
        if (element is IPrimitiveType primitive) return $"primitive {primitive.Name}";
        var root = element;
        while (root.Owner != null) root = root.Owner;
        return $"{((IPackage)root).Name}.uml#{element.XmiId}";
    }

    private static string Shown(UmlResource resource, UmlReference target) =>
        target.Resource == Uml.PrimitiveTypes ? $"primitive {target.Id}" : $"{target.Resource ?? resource.Name}#{target.Id}";
}
