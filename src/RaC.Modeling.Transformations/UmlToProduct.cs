using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;
using RaC.Scaffold.Model;

namespace RaC.Modeling.Transformations;

/// <summary>A declaration of a product and the UML element that it was written from: what a reader of code compares, symbol by symbol.</summary>
/// <param name="Kind">type, case, field, property, port, method or implementation: a method of a class that an interface declares.</param>
/// <param name="Type">The name of the type in the product, such as RequestPayment.</param>
/// <param name="Member">The name of the member in the product, such as Attempt. Null for a type.</param>
/// <param name="Element">The UML element, as resource#id.</param>
public sealed record ProductSymbol(string Kind, string Type, string? Member, string Element);

/// <summary>The product that a design gives, with the UML element behind each of its declarations.</summary>
/// <param name="Model">Null when an error blocks it.</param>
public sealed record ProductProjection(ScaffoldModel? Model, IReadOnlyList<ModelDiagnostic> Diagnostics, IReadOnlyList<ProductSymbol> Symbols);

/// <summary>
/// From the UML design of one unit to the product model that the transformers of the languages write (§3 of
/// PLAN.RAC.MODELING.md, UML ↔ language). Only the design is read: no code of a product exists yet.
/// </summary>
public static class UmlToProduct
{
    /// <summary>The version of a product that was generated and never released.</summary>
    public const string InitialVersion = "0.1.0";

    /// <summary>
    /// The product of a plan or of a shared package, with the verification cases of the requirements that it realizes as
    /// criteria whose tests fail until someone writes them. Null when an error blocks it.
    /// </summary>
    /// <param name="unit">The ID of the plan or of the shared package.</param>
    public static (ScaffoldModel? Model, IReadOnlyList<ModelDiagnostic> Diagnostics) Derive(DesignSet designs, string unit)
    {
        var projection = Project(designs, unit);
        return (projection.Model, projection.Diagnostics);
    }

    /// <summary>The product of a unit, as <see cref="Derive"/> gives it, with the UML element of each type and member.</summary>
    public static ProductProjection Project(DesignSet designs, string unit)
    {
        var diagnostics = new List<ModelDiagnostic>();
        var symbols = new List<ProductSymbol>();
        if (designs.Resource(unit) is not { } resource)
            return new(null, [new("unknown-unit", DiagnosticSeverity.Error, $"'{unit}' is neither a plan nor a shared package of the manifest: {string.Join(", ", designs.Allocation.BuildOrder)}.")], []);
        void Symbol(string kind, UmlElement type, UmlElement? member, UmlElement element) =>
            symbols.Add(new(kind, Pascal(type.Name!), member == null ? null : Pascal(member.Name!), $"{resource.Name}#{element.Id}"));
        var plan = designs.Allocation.Plans.FirstOrDefault(plan => plan.Plan.Id == unit);
        void Block(string code, string message, string? resolution = null) =>
            diagnostics.Add(new(code, DiagnosticSeverity.Error, message) { Plans = [unit], Resolution = resolution, Rule = Rules.Named("design-to-product") });

        var elements = resource.Elements();
        var name = resource.Root.Name!;
        var bindings = designs.Correspondences.Where(correspondence => correspondence.Binding != null && correspondence.Target != null).ToDictionary(correspondence => correspondence.Target!, correspondence => correspondence.Binding!);

        // ---- Types of members ----

        TypeRef? Plain(UmlElement owner, UmlReference reference)
        {
            if (reference.Resource == Uml.PrimitiveTypes)
                return reference.Id switch
                {
                    "Boolean" => new BasicRef(BasicType.Bool),
                    // UML's Integer has no bounds. The products use 32 bits until a wire binding of the contract says otherwise.
                    "Integer" => new BasicRef(BasicType.Int32),
                    "Real" => new BasicRef(BasicType.Float64),
                    "String" => new BasicRef(BasicType.Text),
                    _ => null
                };
            var other = reference.Resource == null ? resource : designs.Resources.FirstOrDefault(candidate => candidate.Name == reference.Resource);
            return other?.Elements().GetValueOrDefault(reference.Id) is { Metaclass: "DataType" or "Enumeration" or "Interface", Name: { } type } ? new DeclaredRef(other.Root.Name!, Pascal(type), []) : null;
        }
        TypeRef? Typed(UmlElement element)
        {
            if (element.Targets("type").FirstOrDefault() is not { } reference || Plain(element, reference) is not { } type)
            {
                Block("unsupported-type", $"{resource.Name}#{element.Id} has a type that no product type stands for.");
                return null;
            }
            var (lower, upper) = Uml.BoundsOf(element);
            return upper != 1 ? new ListRef(type) : lower == 0 ? new OptionalRef(type) : type;
        }
        ProductMethod? Method(UmlElement operation)
        {
            var parameters = new List<Parameter>();
            TypeRef? returns = null;
            foreach (var parameter in operation.Owned("ownedParameter"))
            {
                if (Typed(parameter) is not { } type) return null;
                switch (parameter["direction"])
                {
                    case "return": returns = type; break;
                    case "in" or null: parameters.Add(new(parameter.Name!, type)); break;
                    default:
                        Block("unsupported-direction", $"The parameter {parameter.Name} of {operation.Name} is {parameter["direction"]}. RaC has no policy yet for what a call gives back besides its result.");
                        return null;
                }
            }
            return new(Pascal(operation.Name!), parameters, returns) { Operation = bindings.GetValueOrDefault($"{resource.Name}#{operation.Id}") };
        }

        // ---- Types ----

        var types = new List<ProductType>();
        var generals = resource.Root.Descendants().Where(element => element.Metaclass == "Generalization").SelectMany(element => element.Targets("general")).ToArray();
        foreach (var element in resource.Root.Owned("packagedElement"))
        {
            switch (element.Metaclass)
            {
                case "Enumeration":
                    types.Add(new(Pascal(element.Name!), TypeShape.Enum) { Cases = [.. element.Owned("ownedLiteral").Select(literal => Pascal(literal.Name!))] });
                    Symbol("type", element, null, element);
                    foreach (var literal in element.Owned("ownedLiteral")) Symbol("case", element, literal, literal);
                    break;
                case "DataType":
                    TypeRef? extended = null;
                    foreach (var general in element.Owned("generalization").SelectMany(generalization => generalization.Targets("general")))
                    {
                        if (general.Resource != null || extended != null)
                            Block("unsupported-generalization", $"{element.Name} specializes {general}. A value extends at most one value, of its own package.", "Copy the attributes, or move both definitions into one package.");
                        else extended = Plain(element, general);
                    }
                    types.Add(new(Pascal(element.Name!), TypeShape.Record)
                    {
                        Base = extended,
                        IsAbstract = element["isAbstract"] == "true",
                        IsOpen = element["isAbstract"] == "true" || generals.Any(general => general.Resource == null && general.Id == element.Id),
                        Fields = [.. element.Owned("ownedAttribute").Select(attribute => Typed(attribute) is { } type ? new Parameter(Pascal(attribute.Name!), type) : null).OfType<Parameter>()]
                    });
                    Symbol("type", element, null, element);
                    foreach (var attribute in element.Owned("ownedAttribute")) Symbol("field", element, attribute, attribute);
                    break;
                case "Interface":
                    types.Add(new(Pascal(element.Name!), TypeShape.Interface) { Methods = [.. element.Owned("ownedOperation").Select(Method).OfType<ProductMethod>()] });
                    Symbol("type", element, null, element);
                    foreach (var operation in element.Owned("ownedOperation")) Symbol("method", element, operation, operation);
                    break;
                case "Component":
                    if (plan?.Plan.Realization != PlanManifest.RealizedByComponent)
                    {
                        Block("no-realization", $"Nothing says which class realizes the operations of the component {element.Name}. A component alone supplies no class API.",
                            $"Add 'realization: {PlanManifest.RealizedByComponent}' to the plan {unit}: the component is then its own class.");
                        break;
                    }
                    types.Add(Component(element));
                    break;
            }
        }

        // The component as its own class: it implements what its ports provide, and is given what they require.
        ProductType Component(UmlElement component)
        {
            var provided = new List<UmlElement>();
            var given = new List<Parameter>();
            var properties = new List<ProductProperty>();
            foreach (var attribute in component.Owned("ownedAttribute"))
            {
                if (attribute.Metaclass != "Port")
                {
                    if (Typed(attribute) is not { } value) continue;
                    given.Add(new(attribute.Name!, value));
                    properties.Add(new(Pascal(attribute.Name!), value, PropertyAccess.Read));
                    Symbol("property", component, attribute, attribute);
                    continue;
                }
                var type = elements[attribute.Targets("type").First().Id];
                var used = resource.Root.Owned("packagedElement").Where(usage => usage.Metaclass == "Usage" && usage.Targets("client").Any(client => client.Id == type.Id))
                    .SelectMany(usage => usage.Targets("supplier")).Select(supplier => elements[supplier.Id]).ToArray();
                var conjugated = attribute["isConjugated"] == "true";
                provided.AddRange(conjugated ? used : [type]);
                Symbol("port", component, attribute, attribute);
                var required = conjugated ? [type] : used;
                given.AddRange(required.Select((needed, index) => new Parameter(required.Length == 1 ? attribute.Name! : $"{attribute.Name}{index + 1}", new DeclaredRef(name, Pascal(needed.Name!), []))));
            }
            Symbol("type", component, null, component);
            foreach (var operation in provided.SelectMany(contract => contract.Owned("ownedOperation"))) Symbol("implementation", component, operation, operation);
            foreach (var operation in component.Owned("ownedOperation")) Symbol("method", component, operation, operation);
            return new(Pascal(component.Name!), TypeShape.Class)
            {
                Implements = [.. provided.Select(contract => (TypeRef)new DeclaredRef(name, Pascal(contract.Name!), [])).Distinct()],
                Constructors = [given],
                Properties = properties,
                Methods =
                [
                    .. provided.SelectMany(contract => contract.Owned("ownedOperation")).Select(Method).OfType<ProductMethod>(),
                    .. component.Owned("ownedOperation").Select(Method).OfType<ProductMethod>()
                ]
            };
        }

        foreach (var same in types.GroupBy(type => type.Name).Where(same => same.Count() > 1))
            Block("duplicate-type", $"{same.Count()} elements of {resource.Name} give a type named {same.Key}.", "Give one of them another name in the system.");

        // ---- Pending checks ----

        // The verification cases of the requirements that this unit realizes. A test is written for each, and fails until someone writes it.
        var cases = designs.Requirements.Where(requirement => requirement.Realizations.Any(realization => realization.Plan == unit))
            .SelectMany(requirement => requirement.Verifications.Select(verification => (Requirement: requirement, Verification: verification))).DistinctBy(pair => pair.Verification.Id).ToArray();
        var criteria = new List<AcceptanceCriterion>();
        string? specification = null;
        foreach (var (requirement, verification) in cases)
        {
            var at = verification.Id.IndexOf(':');
            if (at <= 0 || verification.Id.Contains("::", StringComparison.Ordinal) || specification != null && specification != verification.Id[..at])
            {
                diagnostics.Add(new("verification-id", DiagnosticSeverity.Warning, $"The verification case {verification.Id} gets no pending test: its ID is not <specification>:<local ID>, with the specification of the other cases of {unit}.")
                    { Location = verification.Location, Plans = [unit], Resolution = "Give it a Rac::Id such as SAGA:AC-RETRY-001." });
                continue;
            }
            specification = verification.Id[..at];
            criteria.Add(new(verification.Id[(at + 1)..], (verification.Text ?? verification.Name ?? verification.Id).ReplaceLineEndings(" "))
            {
                Kind = CriterionKind.Planned,
                Missing = $"the test of this verification case of {requirement.Id}, which RaC derived from the system and nobody wrote yet"
            });
        }

        if (diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)) return new(null, diagnostics, symbols);
        var product = new ProductModel(name, [.. types.OrderBy(type => type.Name, StringComparer.Ordinal)])
        {
            Version = InitialVersion,
            Description = plan == null ? $"The shared package {name}, derived from the system by RaC." : $"The software of {string.Join(", ", plan.Usages.Select(usage => usage.Identity))}, derived from the system by RaC."
        };
        product = product with { DependencyVersions = product.Dependencies.ToDictionary(dependency => dependency, _ => InitialVersion) };
        return new(new(specification ?? name.ToUpperInvariant(), [.. criteria.OrderBy(criterion => criterion.LocalId, StringComparer.Ordinal)]) { Product = product }, diagnostics, symbols);
    }

    private static string Pascal(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];
}
