using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;
using RaC.Scaffold.Model;
using Facts = System.Collections.Generic.SortedDictionary<string, System.Collections.Generic.SortedDictionary<string, string>>;

namespace RaC.Modeling.Transformations;

/// <summary>What an inspection found about one declaration.</summary>
public enum FindingKind
{
    /// <summary>A change that only the observed side made, and that a rule can take to its owner. Applying the proposal writes it there.</summary>
    Proposal,
    /// <summary>The owner changed, and the observed side still has what was accepted before. The required change is shown, and nothing is written.</summary>
    OutOfSync,
    /// <summary>Both sides changed the same field, each its own way. Nothing can be applied until one of them gives way.</summary>
    Conflict,
    /// <summary>The difference has two readings, such as a rename or a replacement. RaC never matches by name: someone must decide.</summary>
    Ambiguous,
    /// <summary>The observed side differs from the design in a way that no rule takes back. It stays where it is, and it is reported.</summary>
    Unmapped
}

/// <param name="Unit">The ID of the plan or of the shared package.</param>
/// <param name="Subject">What the finding is about, as its side names it, such as RequestPayment.Attempt.</param>
public sealed record InspectionFinding(FindingKind Kind, string Unit, string Subject, string Message)
{
    /// <summary>The UML element, as resource#id, when there is one.</summary>
    public string? Element { get; init; }

    /// <summary>Who owns the fact, and so who must accept the change: a file of the system, or the refinement file of a plan.</summary>
    public string? Owner { get; init; }

    /// <summary>The reverse rule, with its version, for a proposal.</summary>
    public string? Rule { get; init; }

    public string? Resolution { get; init; }

    /// <summary>Where the observed declaration is written.</summary>
    public string? Location { get; init; }

    /// <summary>Who else the change concerns: the plans that use the element, their targets and the checks of what they realize.</summary>
    public IReadOnlyList<string> Impact { get; init; } = [];

    /// <summary>For an out-of-sync finding of code, the change that makes the code follow its design, which rac design patch makes.</summary>
    public CodeFix? Fix { get; init; }

    /// <summary>The kind as the commands show it: proposal, out-of-sync, conflict, ambiguous or unmapped.</summary>
    public string KindName => Kind == FindingKind.OutOfSync ? "out-of-sync" : Kind.ToString().ToLowerInvariant();

    public override string ToString() =>
        $"{(Location == null ? "" : $"{Location}: ")}{KindName}: {Subject}: {Message}{(Owner == null ? "" : $" Owner: {Owner}.")}{(Resolution == null ? "" : $" {Resolution}")}";
}

/// <summary>A change that code must make to follow its design. It names the declaration as the code names it now.</summary>
/// <param name="Type">The type, as the code names it, such as RequestPayment.</param>
public abstract record CodeFix(string Type);

/// <summary>A type, or a member of it, that the system renamed.</summary>
/// <param name="Member">The member as the code names it, or null for the type itself.</param>
/// <param name="Name">The name that the design gives it now.</param>
public sealed record CodeRename(string Type, string? Member, string Name) : CodeFix(Type);

/// <summary>A field or a property whose type the system changed, with its multiplicity.</summary>
/// <param name="To">The type that the design gives it now.</param>
public sealed record CodeRetype(string Type, string Member, TypeRef To) : CodeFix(Type);

/// <summary>A change of a UML design that an observed side asks for. It names the element by ID, never by name.</summary>
/// <param name="Unit">The unit whose observed side asks.</param>
/// <param name="Element">The UML element, as resource#id.</param>
/// <param name="Subject">The declaration on the observed side.</param>
public abstract record UmlProposal(string Unit, string Element, string Subject, string? Location);

/// <param name="Type">What the element would be typed by, as the facts write a pointer.</param>
public sealed record RetypeProposal(string Unit, string Element, string Subject, string? Location, string Type) : UmlProposal(Unit, Element, Subject, Location);

public sealed record RenameProposal(string Unit, string Element, string Subject, string? Location, string Name) : UmlProposal(Unit, Element, Subject, Location);

/// <summary>Another multiplicity of a feature: an optional value is 0..1, a list 0..*, and a value exactly one.</summary>
/// <param name="Upper">Null for any number.</param>
public sealed record BoundsProposal(string Unit, string Element, string Subject, string? Location, int Lower, int? Upper) : UmlProposal(Unit, Element, Subject, Location)
{
    /// <summary>The bounds as the facts of UML give them, such as 0..1 or 0..*.</summary>
    public string Bounds => $"{Lower}..{Upper?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "*"}";
}

/// <summary>A field of a value that the design does not have. The element is the data type.</summary>
/// <param name="Name">The name as the system writes it, such as currency.</param>
/// <param name="Type">What the field is typed by, as the facts write a pointer.</param>
/// <param name="Upper">Null for any number.</param>
public sealed record AttributeProposal(string Unit, string Element, string Subject, string? Location, string Name, string Type, int Lower, int? Upper) : UmlProposal(Unit, Element, Subject, Location);

/// <summary>An operation of a component that the system does not ask for. The element is the component.</summary>
public sealed record OperationProposal(string Unit, string Element, string Subject, string? Location, RefinedOperation Operation) : UmlProposal(Unit, Element, Subject, Location);

/// <summary>
/// A value or an enumeration that the code of a plan has, and the system does not, or one of the plan's own that the code
/// changed. The element is the type when the plan has it already, and the root of the plan's design otherwise.
/// </summary>
public sealed record TypeProposal(string Unit, string Element, string Subject, string? Location, RefinedType Type) : UmlProposal(Unit, Element, Subject, Location);

/// <summary>The public declarations of a product as its sources have them, read without running or building them.</summary>
/// <param name="Locations">Where each declaration is written, by Type or Type.Member.</param>
/// <param name="Unreadable">The public declarations that the reader cannot express, each with its place and the reason.</param>
public sealed record ObservedProduct(ProductModel Model, IReadOnlyDictionary<string, string> Locations, IReadOnlyList<(string Location, string Subject, string Reason)> Unreadable)
{
    /// <summary>
    /// The public declarations that the language writes the same way for two things of a design, such as a property and
    /// an operation without parameters in PHP. They are not in <see cref="Model"/>: someone must decide which they are.
    /// </summary>
    public IReadOnlyList<(string Location, string Subject, string Reason)> Ambiguous { get; init; } = [];
}

/// <summary>The first boundary, from code to UML: what the sources of a product ask of its design.</summary>
public static class ProductComparison
{
    /// <summary>
    /// Compares the product that the design gives with the one that the sources have, declaration by declaration. A private
    /// member is not a declaration of the product: the reader never gave it.
    /// </summary>
    /// <param name="projections">The projection of each unit in scope, by the name of its product: the types of one may be mentioned by another.</param>
    /// <param name="baseline">The facts that were accepted last, to tell a change of the code from a change of the system that the code has not followed.</param>
    /// <param name="renamed">The subjects of ambiguous findings that someone decided are renames, such as RequestPayment.Tries.</param>
    public static (IReadOnlyList<UmlProposal> Proposals, IReadOnlyList<InspectionFinding> Findings) Compare(string unit, ProductProjection expected, ObservedProduct observed,
        IReadOnlyDictionary<string, ProductProjection> projections, DesignSet designs, Facts baseline, IReadOnlySet<string>? renamed = null)
    {
        var proposals = new List<UmlProposal>();
        var findings = new List<InspectionFinding>();
        var model = expected.Model!.Product!;
        var refined = designs.Correspondences.Where(Refinements.IsRefinement).Select(correspondence => correspondence.Target!).ToHashSet(StringComparer.Ordinal);
        string? Place(string subject) => observed.Locations.GetValueOrDefault(subject);
        string? Element(string kind, string type, string? member) => expected.Symbols.FirstOrDefault(symbol => symbol.Kind == kind && symbol.Type == type && symbol.Member == member)?.Element;
        void Find(FindingKind kind, string subject, string message, string? element = null, string? resolution = null, CodeFix? fix = null) =>
            findings.Add(new(kind, unit, subject, message) { Element = element, Resolution = resolution, Location = Place(subject) ?? Place(subject.Split('.')[0]), Fix = fix });

        // The name that a member had when the design was last accepted, when the owner renamed it since.
        string? Before(string? element) => element != null && baseline.TryGetValue(element, out var fields) && fields.TryGetValue("name", out var name) ? Pascal(name) : null;

        // The member of the code that a decided rename pairs with a member of the design, by the type and the design's name.
        var decided = new Dictionary<(string Type, string Member), string>();
        string InCode(string type, string member) => decided.GetValueOrDefault((type, member)) ?? member;

        // Members that one side has and the other lacks. One that the owner renamed is not a change of the code.
        // A member that only the code has is taken back when added gives a proposal for it.
        void Members(ProductType type, string kind, IReadOnlyList<string> wanted, IReadOnlyList<string> found, string what, Func<string, bool>? added = null)
        {
            var missing = wanted.Except(found).ToList();
            var extra = found.Except(wanted).ToList();
            foreach (var name in missing.ToArray())
            {
                var element = Element(kind, type.Name, name);
                if (Before(element) is { } old && old != name && extra.Remove(old))
                {
                    missing.Remove(name);
                    Find(FindingKind.OutOfSync, $"{type.Name}.{old}", $"The system renamed this {what} to {name}, and the code still has {old}.", element, $"Rename {type.Name}.{old} to {name} in the code.",
                        new CodeRename(type.Name, old, name));
                }
            }
            if (missing.Count > 0 && extra.Count > 0)
            {
                var subject = $"{type.Name}.{extra[0]}";
                var gone = Element(kind, type.Name, missing[0]);
                // Someone decided that it is a rename: the element keeps its ID, and takes the name that the code gives it.
                if (renamed?.Contains(subject) == true && missing.Count == 1 && extra.Count == 1 && gone != null)
                {
                    var spelled = baseline.TryGetValue(gone, out var fields) && fields.GetValueOrDefault("name") is { Length: > 0 } old && char.IsLower(old[0]) ? Camel(extra[0]) : extra[0];
                    proposals.Add(new RenameProposal(unit, gone, subject, Place(subject), spelled));
                    // Its type is compared too: a rename that also changes the type proposes both.
                    decided[(type.Name, missing[0])] = extra[0];
                    return;
                }
                Find(FindingKind.Ambiguous, subject, $"{string.Join(", ", missing)} of the design {(missing.Count == 1 ? "is" : "are")} gone, and {string.Join(", ", extra)} {(extra.Count == 1 ? "is" : "are")} new: " +
                    $"a rename, or another {what}? RaC never matches by name.", gone,
                    (missing.Count == 1 && extra.Count == 1 ? $"For a rename, decide it with --decide {subject}=rename, which renames {missing[0]} where the design gets it from, or " : "For a rename, ") +
                    $"change the name in the owner of {type.Name}, whose ID stays, and accept it: the code then agrees. Otherwise restore {string.Join(", ", missing)}.");
                return;
            }
            foreach (var name in missing)
                Find(FindingKind.Unmapped, $"{type.Name}.{name}", $"The design has this {what}, and the code does not.", Element(kind, type.Name, name), "Restore it, or remove it where the design gets it from.");
            foreach (var name in extra.Where(name => added?.Invoke(name) != true))
                Find(FindingKind.Unmapped, $"{type.Name}.{name}", $"The code has this {what}, and the design does not. No rule proposes a new {what} yet.", null, "Add it where the design gets its own from, or keep it out of the public declarations.");
        }

        // A type of a member, as the facts of UML write a pointer to it. Null when UML has no plain type for it.
        string? Pointer(TypeRef type) => type switch
        {
            BasicRef { Type: BasicType.Bool } => Uml.Primitive("Boolean").ToString(),
            BasicRef { Type: BasicType.Int32 } => Uml.Primitive("Integer").ToString(),
            BasicRef { Type: BasicType.Float64 } => Uml.Primitive("Real").ToString(),
            BasicRef { Type: BasicType.Text } => Uml.Primitive("String").ToString(),
            DeclaredRef { Arguments.Count: 0 } declared when projections.TryGetValue(declared.Component, out var owner) =>
                owner.Symbols.FirstOrDefault(symbol => symbol.Kind == "type" && symbol.Type == declared.Name)?.Element,
            _ => null
        };
        // A type of the plan's refinement, or one that the code adds and the refinement gets, is pointed to inside the refinement file.
        var plan = designs.Allocation.Plans.FirstOrDefault(candidate => candidate.Plan.Id == unit);
        var added = new Dictionary<string, string>(StringComparer.Ordinal);
        UmlReference? Reference(TypeRef type) => type is DeclaredRef { Arguments.Count: 0 } declared && declared.Component == observed.Model.Name && added.TryGetValue(declared.Name, out var id) ? new(null, id)
            : Pointer(type) is not { } pointer ? null
            : refined.Contains(pointer) ? new(null, pointer[(pointer.LastIndexOf('#') + 1)..])
            : new(pointer[..pointer.LastIndexOf('#')], pointer[(pointer.LastIndexOf('#') + 1)..]);

        // The records and the enumerations that only the code of a plan has, and that UML of the subset can say: each
        // with the ID that the refinement file gives it. A record of them may have a field of another of them.
        if (plan != null)
        {
            var candidates = observed.Model.Types.Where(type => model.Types.All(known => known.Name != type.Name) && Plain(type) == null).ToList();
            foreach (var candidate in candidates) added[candidate.Name] = $"{unit}.design.{Refinements.Slug(candidate.Name)}";
            for (var changed = true; changed;)
            {
                changed = false;
                foreach (var candidate in candidates.Where(candidate => added.ContainsKey(candidate.Name) && candidate.Fields.Any(field => Reference(Bounds(field.Type).Plain) == null)).ToArray())
                    changed = added.Remove(candidate.Name);
            }
        }

        void Retype(string subject, string? element, TypeRef wanted, TypeRef found)
        {
            if (Text(wanted) == Text(found)) return;
            if (element != null && Pointer(wanted) != null && Pointer(found) is { } pointer) proposals.Add(new RetypeProposal(unit, element, subject, Place(subject), pointer));
            // The same type, one value or more: a multiplicity of the attribute.
            else if (element != null && Bounds(wanted) is var (_, plain) && Bounds(found) is var ((lower, upper), same) && Text(plain) == Text(same) && Pointer(same) != null)
                proposals.Add(new BoundsProposal(unit, element, subject, Place(subject), lower, upper));
            else Find(FindingKind.Unmapped, subject, $"The design types it by {wanted}, and the code by {found}. No rule takes an optional value, a list or a type outside the designs back to UML.", element,
                "Change the multiplicity or the type where the design gets it from.");
        }

        foreach (var type in model.Types)
        {
            var element = Element("type", type.Name, null);
            if (observed.Model.Types.FirstOrDefault(candidate => candidate.Name == type.Name) is not { } found)
            {
                if (Before(element) is { } old && old != type.Name && observed.Model.Types.Any(candidate => candidate.Name == old))
                    Find(FindingKind.OutOfSync, old, $"The system renamed this type to {type.Name}, and the code still has {old}.", element, $"Rename {old} to {type.Name} in the code.",
                        new CodeRename(old, null, type.Name));
                else Find(FindingKind.Unmapped, type.Name, "The design has this type, and the code does not.", element, "Restore it, or remove it where the design gets it from.");
                continue;
            }
            if (found.Shape != type.Shape)
            {
                Find(FindingKind.Unmapped, type.Name, $"The design makes it {Shape(type.Shape)}, and the code {Shape(found.Shape)}.", element);
                continue;
            }
            // A type of the plan: the refinement file owns it, and the code gives it whole.
            if (element != null && refined.Contains(element) && type.Shape is TypeShape.Record or TypeShape.Enum)
            {
                if (Local(found, element[(element.LastIndexOf('#') + 1)..]) is { } local && !Same(type, found))
                    proposals.Add(new TypeProposal(unit, element, type.Name, Place(type.Name), local));
                continue;
            }
            switch (type.Shape)
            {
                case TypeShape.Enum:
                    Members(type, "case", type.Cases, found.Cases, "value");
                    break;
                case TypeShape.Record:
                    Members(type, "field", [.. type.Fields.Select(field => field.Name)], [.. found.Fields.Select(field => field.Name)], "field", name => Field(type, found, name));
                    foreach (var field in type.Fields)
                        if (found.Fields.FirstOrDefault(candidate => candidate.Name == InCode(type.Name, field.Name)) is { } other)
                            Retype($"{type.Name}.{other.Name}", Element("field", type.Name, field.Name), field.Type, other.Type);
                    // A value is its fields. What else a record shows is its own, and the design does not have it.
                    foreach (var member in found.Properties.Select(property => property.Name).Concat(found.Methods.Select(method => method.Name)).Distinct())
                        Find(FindingKind.Unmapped, $"{type.Name}.{member}", "The code gives this value a public member besides its fields. A value of the system has fields only.", null,
                            "Keep it out of the public declarations, or make it an attribute of the item in the system.");
                    break;
                case TypeShape.Interface:
                    // What a port carries belongs to the system, and to both of its ends.
                    foreach (var method in type.Methods)
                        if (found.Methods.Where(candidate => candidate.Name == method.Name).ToArray() is not [var same] || Signature(same) != Signature(method))
                            Find(FindingKind.Unmapped, $"{type.Name}.{method.Name}", $"The design declares {Signature(method)}, and the code {(found.Methods.Any(candidate => candidate.Name == method.Name) ? "another signature" : "nothing")}. " +
                                "The contract of a port belongs to the system and to both of its ends.", Element("method", type.Name, method.Name), "Change the port definition or the message in the system.");
                    foreach (var method in found.Methods.Where(method => type.Methods.All(known => known.Name != method.Name)))
                        Find(FindingKind.Unmapped, $"{type.Name}.{method.Name}", "The code adds an operation to the contract of a port, which belongs to the system and to both of its ends.", null,
                            "Add the message to the port definition in the system, or move the operation to the class.");
                    break;
                case TypeShape.Class:
                    Class(type, found);
                    break;
            }
        }
        foreach (var type in observed.Model.Types.Where(type => model.Types.All(known => known.Name != type.Name) && findings.All(finding => finding.Subject != type.Name)))
        {
            var what = Shape(type.Shape)[(Shape(type.Shape).IndexOf(' ') + 1)..];
            if (plan == null)
                Find(FindingKind.Unmapped, type.Name, $"The code has this public {what}, and the design does not. The system owns the definitions that plans share: no rule adds one from the code of a package.", null,
                    "Make it internal, or add it as an item or an enumeration of the system.");
            else if (type.Shape is not (TypeShape.Record or TypeShape.Enum))
                Find(FindingKind.Unmapped, type.Name, $"The code has this public {what}, and the design does not. A plan adds values and enumerations of its own, and operations to its components: no rule proposes a new {what}.", null,
                    "Make it internal, or give its operations to a component of the plan.");
            // A type that Local cannot say is reported there.
            else if (Local(type, added.GetValueOrDefault(type.Name)) is { } local)
                proposals.Add(new TypeProposal(unit, $"{DesignSet.FileOf(plan.Plan.Name)}#{designs.Resource(unit)!.Root.Id}", type.Name, Place(type.Name), local));
        }
        foreach (var (location, subject, reason) in observed.Unreadable)
            findings.Add(new(FindingKind.Unmapped, unit, subject, reason) { Location = location });
        foreach (var (location, subject, reason) in observed.Ambiguous)
            findings.Add(new(FindingKind.Ambiguous, unit, subject, $"{reason} RaC never guesses which one it is.")
            {
                Location = location,
                Resolution = "Add it where the design gets its own from, as a property or as an operation: the code then agrees. Otherwise give it a parameter, or keep it out of the public declarations."
            });
        return (proposals, findings);

        void Class(ProductType type, ProductType found)
        {
            var component = Element("type", type.Name, null);
            Members(type, "property", [.. type.Properties.Select(property => property.Name)], [.. found.Properties.Select(property => property.Name)], "property");
            foreach (var property in type.Properties)
                if (found.Properties.FirstOrDefault(candidate => candidate.Name == InCode(type.Name, property.Name)) is { } other)
                {
                    Retype($"{type.Name}.{other.Name}", Element("property", type.Name, property.Name), property.Type, other.Type);
                    if (other.Access != property.Access)
                        Find(FindingKind.Unmapped, $"{type.Name}.{other.Name}", "The code lets other code set this property. The design gives the value once, when the component is made.",
                            Element("property", type.Name, property.Name), "Make the setter private.");
                }
            if (string.Join("|", type.Implements.Select(Text)) != string.Join("|", found.Implements.Select(Text)))
                Find(FindingKind.Unmapped, type.Name, $"The design makes it implement {Shown(type.Implements)}, and the code {Shown(found.Implements)}. What a component provides comes from its ports.", component,
                    "Change the ports of the part in the system.");
            if (string.Join("|", type.Constructors.Select(Parameters)) != string.Join("|", found.Constructors.Select(Parameters)))
                Find(FindingKind.Unmapped, type.Name, $"The design constructs it with ({string.Join(") or (", type.Constructors.Select(Parameters))}), and the code with ({string.Join(") or (", found.Constructors.Select(Parameters))}). " +
                    "A component is given its attributes and what its ports require.", component, "Keep the constructor of the design, and take what else the class needs another way.");

            foreach (var method in type.Methods)
            {
                var subject = $"{type.Name}.{method.Name}";
                var operation = Element("method", type.Name, method.Name) ?? Element("implementation", type.Name, method.Name);
                var local = operation != null && refined.Contains(operation);
                var same = found.Methods.Where(candidate => candidate.Name == method.Name).ToArray();
                if (same.Length == 1 && Signature(same[0]) == Signature(method)) continue;
                if (same.Length == 1 && local && Operation(type, same[0], subject) is { } changed) proposals.Add(new OperationProposal(unit, component!, subject, Place(subject), changed));
                else if (same.Length == 0 && local)
                    Find(FindingKind.OutOfSync, subject, "The refinement of the plan has this operation, and the code does not.", operation, "Write it in the code, or remove it from the refinement file.");
                else if (same.Length == 0) Find(FindingKind.Unmapped, subject, "The design has this operation, and the code does not.", operation, "Restore it: an action of the system is allocated to it.");
                else if (!local)
                    Find(FindingKind.Unmapped, subject, $"The design declares {Signature(method)}, and the code {string.Join(" and ", same.Select(Signature))}. Only the action in the system changes a signature that it is traced to.", operation,
                        "Change the parameters of the action in the system, or restore the signature.");
            }
            foreach (var same in found.Methods.Where(method => type.Methods.All(known => known.Name != method.Name)).GroupBy(method => method.Name))
            {
                var subject = $"{type.Name}.{same.Key}";
                if (same.Count() > 1) Find(FindingKind.Unmapped, subject, $"The code has {same.Count()} public methods of this name. UML tells operations apart by name here, so no rule proposes overloads.", null, "Give each its own name.");
                else if (component != null && Operation(type, same.First(), subject) is { } added) proposals.Add(new OperationProposal(unit, component, subject, Place(subject), added));
            }
        }

        // Why UML of the subset cannot say a record or an enumeration as a type of the plan, or null when it can.
        string? Plain(ProductType type) => type.TypeParameters.Count > 0 ? "it has type parameters"
            : type.Base != null || type.Implements.Count > 0 ? "it extends another type"
            : type.Properties.Count + type.Methods.Count > 0 ? "it has public members besides its fields"
            : null;

        // A record or an enumeration of the code as a type of the plan. Null, with a finding, when UML of the subset cannot say it.
        RefinedType? Local(ProductType type, string? id)
        {
            var reason = Plain(type);
            if (reason == null && type.Fields.Select(field => field.Type).FirstOrDefault(each => Reference(Bounds(each).Plain) == null) is { } unknown) reason = $"{unknown} has no plain type in UML";
            if (reason != null)
            {
                Find(FindingKind.Unmapped, type.Name, $"The code has this public {Shape(type.Shape)[(Shape(type.Shape).IndexOf(' ') + 1)..]}, and no rule takes it to the refinement of the plan: {reason}.", null,
                    "A value of the plan has fields only, typed by primitives, types of the designs or other types of the plan.");
                return null;
            }
            return new(type.Name, type.Shape == TypeShape.Enum,
                [.. type.Fields.Select(field =>
                {
                    var ((lower, upper), plain) = Bounds(field.Type);
                    return new RefinedAttribute(Camel(field.Name), Reference(plain)!, lower, upper);
                })], type.Cases) { Id = id };
        }

        // Whether the code gives a type of the plan as the design has it.
        static bool Same(ProductType type, ProductType found) => type.Shape == TypeShape.Enum ? type.Cases.SequenceEqual(found.Cases)
            : type.Fields.Count == found.Fields.Count && type.Fields.Zip(found.Fields).All(pair => pair.First.Name == pair.Second.Name && Text(pair.First.Type) == Text(pair.Second.Type));

        // A field that only the code has, as a new attribute of the item that gives the value. False when UML has no plain type for it.
        bool Field(ProductType type, ProductType found, string name)
        {
            var field = found.Fields.First(candidate => candidate.Name == name);
            var ((lower, upper), plain) = Bounds(field.Type);
            if (Element("type", type.Name, null) is not { } value || Pointer(plain) is not { } pointer) return false;
            var subject = $"{type.Name}.{name}";
            proposals.Add(new AttributeProposal(unit, value, subject, Place(subject), Camel(name), pointer, lower, upper));
            return true;
        }

        // A public method of a component class as an operation of a refinement. Null, with a finding, when UML of the subset cannot say it.
        RefinedOperation? Operation(ProductType type, ProductMethod method, string subject)
        {
            string? reason = method.IsStatic ? "it is static" : method.TypeParameters.Count > 0 ? "it has type parameters"
                : method.Parameters.Any(parameter => parameter.Direction != ParameterDirection.In || parameter.HasDefault) ? "a parameter is out, or has a default value"
                : method.Parameters.Select(parameter => parameter.Type).Concat(method.Returns is { } returned ? [returned] : []).FirstOrDefault(each => Reference(each) == null) is { } unknown ? $"{unknown} has no plain type in UML" : null;
            if (reason != null)
            {
                Find(FindingKind.Unmapped, subject, $"The code has this public method, and the design does not. No rule proposes it as an operation of the plan: {reason}.", null, "Keep it out of the public declarations, or give it plain types of the designs.");
                return null;
            }
            var component = Element("type", type.Name, null)!;
            return new(component[(component.LastIndexOf('#') + 1)..], Camel(method.Name),
                [.. method.Parameters.Select(parameter => new RefinedParameter(parameter.Name, "in", Reference(parameter.Type)!)), .. method.Returns is { } returns ? [new RefinedParameter("result", "return", Reference(returns)!)] : Array.Empty<RefinedParameter>()]);
        }
    }

    // How many values a type holds, and the type of each: an optional value or a list of a plain type, else one value.
    private static ((int Lower, int? Upper) Bounds, TypeRef Plain) Bounds(TypeRef type) => type switch
    {
        OptionalRef { Value: not (OptionalRef or ListRef) } optional => ((0, 1), optional.Value),
        ListRef { Item: not (OptionalRef or ListRef) } list => ((0, null), list.Item),
        _ => ((1, 1), type)
    };

    private static string Text(TypeRef type) => type switch
    {
        DeclaredRef declared => $"{declared.Component}::{declared}",
        OptionalRef optional => $"{Text(optional.Value)}?",
        ListRef list => $"list<{Text(list.Item)}>",
        _ => type.ToString()
    };

    private static string Shown(IReadOnlyList<TypeRef> types) => types.Count == 0 ? "nothing" : string.Join(", ", types);
    private static string Parameters(IReadOnlyList<Parameter> parameters) => string.Join(", ", parameters.Select(parameter => $"{parameter.Name}: {Text(parameter.Type)}"));
    private static string Signature(ProductMethod method) => $"{(method.IsStatic ? "static " : "")}{method.Name}({Parameters(method.Parameters)}){(method.Returns == null ? "" : $": {Text(method.Returns)}")}";
    private static string Shape(TypeShape shape) => shape switch { TypeShape.Enum => "an enumeration", TypeShape.Interface => "an interface", TypeShape.Record => "a record", TypeShape.Class => "a class", _ => $"a {shape.ToString().ToLowerInvariant()}" };
    private static string Pascal(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];
    private static string Camel(string name) => name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];
}

/// <summary>The same boundary for a UML file that another tool changed: what the file asks of the design that RaC derives.</summary>
public static class UmlComparison
{
    /// <summary>Compares the design of a unit with a file of the same resource, field by field. A file that RaC wrote and nobody changed gives nothing.</summary>
    public static (IReadOnlyList<UmlProposal> Proposals, IReadOnlyList<InspectionFinding> Findings) Compare(string unit, UmlResource design, UmlResource observed, string location)
    {
        var proposals = new List<UmlProposal>();
        var findings = new List<InspectionFinding>();
        var (before, after) = (UmlFacts.Of([design]), UmlFacts.Of([observed]));
        var known = design.Elements();
        var read = observed.Elements();
        var changes = UmlFacts.Compare(before, after);
        var consumed = new HashSet<string>(StringComparer.Ordinal);
        string Id(string key) => key[(key.LastIndexOf('#') + 1)..];

        // An operation that the file adds to a component, with what it owns.
        foreach (var change in changes.Where(change => change.Kind == UmlChangeKind.Added && change.Metaclass == "Operation"))
        {
            var operation = read[Id(change.Element)];
            if (operation.Owner is not { Metaclass: "Component" } owner || !known.ContainsKey(owner.Id)) continue;
            foreach (var part in operation.Descendants()) consumed.Add($"{observed.Name}#{part.Id}");
            var parameters = operation.Owned("ownedParameter").ToArray();
            var subject = $"{owner.Name}.{operation.Name}";
            if (operation.Name == null || parameters.Any(parameter => parameter.Name == null || parameter["direction"] is not (null or "in" or "return") || parameter.Targets("type").FirstOrDefault() == null
                || Uml.BoundsOf(parameter) != (1, 1)))
            {
                findings.Add(new(FindingKind.Unmapped, unit, subject, "The file adds this operation, and RaC takes back only operations whose parameters are in or return, typed and exactly one.") { Location = location, Element = change.Element });
                continue;
            }
            // The IDs of the file are kept, so that the design that is derived afterwards has the elements that the file has.
            proposals.Add(new OperationProposal(unit, $"{design.Name}#{owner.Id}", subject, location, new(owner.Id, operation.Name,
                [.. parameters.Select(parameter => new RefinedParameter(parameter.Name!, parameter["direction"] ?? "in", parameter.Targets("type").First() is { Resource: null } inside ? new(design.Name, inside.Id) : parameter.Targets("type").First())
                    { Id = parameter.Id })]) { Id = operation.Id }));
        }
        foreach (var change in changes.Where(change => !consumed.Contains(change.Element)))
        {
            var subject = known.GetValueOrDefault(Id(change.Element))?.ToString() ?? change.Element;
            if (change is { Kind: UmlChangeKind.Changed, Field: "name", After: not null }) proposals.Add(new RenameProposal(unit, change.Element, subject, location, change.After));
            else if (change is { Kind: UmlChangeKind.Changed, Field: "type", After: not null }) proposals.Add(new RetypeProposal(unit, change.Element, subject, location, change.After));
            else findings.Add(new(FindingKind.Unmapped, unit, subject, $"The file has {change}. No rule takes this back to the owner of the element.")
                { Location = location, Element = change.Element, Resolution = "Make the change where the design gets the element from, then derive." });
        }
        return (proposals, findings);
    }
}

/// <summary>The edits of the system text that a proposal needs, written two ways: with the short name of a type, and with its qualified name.</summary>
public sealed record RoutedEdit(IReadOnlyList<SysmlEdit> Short, IReadOnlyList<SysmlEdit> Qualified);

/// <summary>What a proposed input must give once the designs are derived again from it: the change survives, or it is not applied.</summary>
public sealed record Expectation(InspectionFinding Finding, string Description, Func<Facts, bool> Holds);

/// <param name="Operations">The operations to write in the refinement file of each plan, with the name of the component.</param>
/// <param name="Types">The values and the enumerations to write in the refinement file of each plan.</param>
public sealed record Routing(IReadOnlyList<InspectionFinding> Findings, IReadOnlyList<RoutedEdit> Edits,
    IReadOnlyList<(string Plan, string ComponentName, RefinedOperation Operation)> Operations, IReadOnlyList<Expectation> Expectations)
{
    public IReadOnlyList<(string Plan, RefinedType Type)> Types { get; init; } = [];
}

/// <summary>
/// The second boundary, from UML to the owner of each fact: a field that the system gave goes back to the text of the
/// system, and what a plan added goes to its refinement file. Each field is compared three ways: what was accepted,
/// what the owner has now, and what the observed side asks for.
/// </summary>
public static class DesignRouter
{
    // The forward rules that copy a name or a type as it is, so that the change of one is the change of the other.
    private static readonly string[] Renamed = ["item-to-data-type", "enumeration-to-enumeration", "attribute-to-property", "call-to-operation"];
    private static readonly string[] Retyped = ["attribute-to-property", "call-to-operation"];
    private static readonly string[] Rebounded = ["attribute-to-property"];

    private static readonly Dictionary<string, string> Scalars = new(StringComparer.Ordinal) { ["Boolean"] = "Boolean", ["String"] = "String", ["Integer"] = "Integer", ["Real"] = "Real" };

    /// <param name="baseline">The facts that were accepted last.</param>
    /// <param name="refinements">The folder of the refinement files from the root of the workspace, to name the owner of an operation.</param>
    public static Routing Route(DesignSet designs, Facts baseline, IReadOnlyList<UmlProposal> proposals, string refinements = Refinements.Folder)
    {
        var findings = new List<InspectionFinding>();
        var edits = new List<RoutedEdit>();
        var operations = new List<(string, string, RefinedOperation)>();
        var types = new List<(string, RefinedType)>();
        var expectations = new List<Expectation>();
        var current = DesignFacts.Of(designs);
        var model = designs.Allocation.Model;
        var files = designs.Resources.ToDictionary(resource => resource.Name, resource => resource, StringComparer.Ordinal);

        foreach (var proposal in proposals)
        {
            InspectionFinding Found(FindingKind kind, string message, string? owner = null, string? rule = null, string? resolution = null) =>
                new(kind, proposal.Unit, proposal.Subject, message) { Element = proposal.Element, Owner = owner, Rule = rule, Resolution = resolution, Location = proposal.Location };

            if (proposal is OperationProposal added)
            {
                var resource = proposal.Element[..proposal.Element.LastIndexOf('#')];
                var plan = designs.Allocation.Plans.FirstOrDefault(plan => DesignSet.FileOf(plan.Plan.Name) == resource);
                var component = plan == null ? null : files[resource].Elements().GetValueOrDefault(added.Operation.Component);
                if (plan == null || component is not { Metaclass: "Component" })
                {
                    findings.Add(Found(FindingKind.Unmapped, "Only a component of a plan takes an operation of its own. A shared package holds values, which the system owns."));
                    continue;
                }
                var finding = Found(FindingKind.Proposal, $"A public operation that the system does not ask for: {added.Operation.Name}({string.Join(", ", added.Operation.Parameters.Where(parameter => parameter.Direction == "in").Select(parameter => parameter.Name))}). " +
                    "It stays local to the design of the plan. Only an explicit binding in the system makes it an obligation.", $"{refinements}/{Refinements.FileOf(plan.Plan.Name)}", Rules.Named("operation-to-refinement"));
                findings.Add(finding);
                operations.Add((plan.Plan.Id, component.Name!, added.Operation));
                expectations.Add(new(finding, $"{component.Name} has the operation {added.Operation.Name}", facts => facts.Any(element =>
                    element.Key.StartsWith(resource + "#", StringComparison.Ordinal) && element.Value.GetValueOrDefault(UmlFacts.Owner) == component.Id
                    && element.Value[UmlFacts.Metaclass] == "Operation" && element.Value.GetValueOrDefault("name") == added.Operation.Name)));
                continue;
            }

            if (proposal is TypeProposal typed)
            {
                var plan = designs.Allocation.Plans.FirstOrDefault(plan => plan.Plan.Id == proposal.Unit);
                if (plan == null)
                {
                    findings.Add(Found(FindingKind.Unmapped, "Only a plan takes a type of its own. A shared package holds the values of the system, which owns them."));
                    continue;
                }
                var type = typed.Type;
                var resource = DesignSet.FileOf(plan.Plan.Name);
                var shown = type.IsEnumeration ? $"an enumeration {type.Name} of {string.Join(", ", type.Literals)}"
                    : $"a value {type.Name} of {string.Join(", ", type.Attributes.Select(attribute => $"{attribute.Name} : {Short(attribute.Type.ToString())}" +
                        ((attribute.Lower, attribute.Upper) == (1, 1) ? "" : $" {Written(new BoundsProposal(proposal.Unit, proposal.Element, proposal.Subject, null, attribute.Lower, attribute.Upper))}")))}";
                var finding = Found(FindingKind.Proposal, (proposal.Element.EndsWith("#" + designs.Resource(plan.Plan.Id)!.Root.Id, StringComparison.Ordinal) ? "A type that the system does not have: " : "The code changed a type of the plan: ") +
                    $"{shown}. It stays local to the design of the plan. Only the system makes it a value that plans share.", $"{refinements}/{Refinements.FileOf(plan.Plan.Name)}", Rules.Named("type-to-refinement"));
                findings.Add(finding);
                types.Add((plan.Plan.Id, type));
                var members = type.IsEnumeration ? type.Literals : [.. type.Attributes.Select(attribute => attribute.Name)];
                expectations.Add(new(finding, $"{plan.Plan.Name} has the type {type.Name}", facts => facts.Any(element =>
                    element.Key.StartsWith(resource + "#", StringComparison.Ordinal) && element.Value.GetValueOrDefault("name") == type.Name
                    && element.Value.GetValueOrDefault(UmlFacts.Metaclass) == (type.IsEnumeration ? "Enumeration" : "DataType")
                    && members.All(member => facts.Any(owned => owned.Key.StartsWith(resource + "#", StringComparison.Ordinal) && owned.Value.GetValueOrDefault(UmlFacts.Owner) == element.Key[(resource.Length + 1)..]
                        && owned.Value.GetValueOrDefault("name") == member)))));
                continue;
            }

            if (proposal is AttributeProposal attribute)
            {
                Attribute(attribute, Found);
                continue;
            }

            var (field, wanted) = proposal switch
            {
                RetypeProposal retype => ("type", retype.Type),
                BoundsProposal bounds => (Multiplicity, bounds.Bounds),
                _ => ("name", ((RenameProposal)proposal).Name)
            };
            if (!current.ContainsKey(proposal.Element))
            {
                findings.Add(Found(FindingKind.Unmapped, "The design no longer has this element."));
                continue;
            }
            var has = Value(current, proposal.Element, field);
            var had = baseline.ContainsKey(proposal.Element) ? Value(baseline, proposal.Element, field) : has;
            if (wanted == has) continue;
            if (has != had)
            {
                findings.Add(wanted == had
                    ? Found(FindingKind.OutOfSync, $"The owner changed its {field} from {Short(had)} to {Short(has)}, and this side still has {Short(had)}.", resolution: $"Change it to {Short(has)} here.") with
                    {
                        Fix = field == "name" || proposal.Subject.Split('.') is not [var type, var member] || Designed(designs, proposal) is not { } to ? null : new CodeRetype(type, member, to)
                    }
                    : Found(FindingKind.Conflict, $"Both sides changed its {field}: {Short(had)} was accepted, the owner now has {Short(has)}, and this side has {Short(wanted)}.",
                        resolution: "Decide which one holds, and undo the other. Nothing is written while both stand."));
                continue;
            }

            // The owner: the one element of the system that a rule copied this field from.
            var sources = designs.Correspondences.Where(correspondence => correspondence.Target == proposal.Element).ToArray();
            if (sources.Any(Refinements.IsRefinement) || sources.Length == 0 && Owned(designs, proposal.Element))
            {
                findings.Add(Found(FindingKind.Unmapped, $"A refinement of the plan owns this element. RaC writes whole operations and types there, not a change of one {field}.", resolution: "Change it in the refinement file of the plan."));
                continue;
            }
            var allowed = field == "name" ? Renamed : field == Multiplicity ? Rebounded : Retyped;
            if (sources is not [{ Outcome: Outcome.Exact } source] || !allowed.Any(rule => source.Rule == Rules.Named(rule)) || Element(model, source.Source) is not { IsLibrary: false } element)
            {
                findings.Add(Found(FindingKind.Unmapped, sources.Length > 1 ? $"{sources.Length} elements of the system give this element, so its {field} has no single owner."
                    : $"A convention of RaC gives this element its {field}, not a {field} of the system: no rule takes the change back.", resolution: "Make the change in the system, then derive."));
                continue;
            }
            var owner = element.NameSpan.File;
            try
            {
                if (field == "name")
                {
                    var renamed = SysmlEdits.Rename(model, element, wanted);
                    edits.Add(new(renamed, renamed));
                }
                else if (field == Multiplicity)
                {
                    var rebound = SysmlEdits.Rebound(element, Written((BoundsProposal)proposal));
                    edits.Add(new(rebound, rebound));
                }
                else
                {
                    var (name, qualified) = Spelling(designs, wanted) ?? throw new ArgumentException($"{Short(wanted)} is not a type that the system declares or a scalar that RaC maps.");
                    edits.Add(new(SysmlEdits.Retype(element, name), SysmlEdits.Retype(element, qualified)));
                }
            }
            catch (ArgumentException error)
            {
                findings.Add(Found(FindingKind.Unmapped, error.Message, owner));
                continue;
            }
            var proposed = Found(FindingKind.Proposal, $"Its {field} was {Short(had)}, and this side has {Short(wanted)}. The system owns it: {element} at {element.NameSpan}.", owner,
                Rules.Named(field == "name" ? "name-to-name" : field == Multiplicity ? "multiplicity-to-multiplicity" : "type-to-type"));
            findings.Add(proposed);
            expectations.Add(new(proposed, $"{proposal.Element} has the {field} {Short(wanted)}", facts => facts.ContainsKey(proposal.Element) && Value(facts, proposal.Element, field) == wanted));
        }
        return new(findings, edits, operations, expectations) { Types = types };

        // A field of a value: a new attribute of the item of the system that gives the value, with an ID of its own.
        void Attribute(AttributeProposal attribute, Func<FindingKind, string, string?, string?, string?, InspectionFinding> found)
        {
            var at = attribute.Element.LastIndexOf('#');
            var (resource, value) = (attribute.Element[..at], attribute.Element[(at + 1)..]);
            bool Has(Facts facts) => facts.Any(element => element.Key.StartsWith(resource + "#", StringComparison.Ordinal) && element.Value.GetValueOrDefault(UmlFacts.Owner) == value
                && element.Value.GetValueOrDefault(UmlFacts.Metaclass) == "Property" && element.Value.GetValueOrDefault("name") == attribute.Name);
            // The system has added it since: the code agrees with it.
            if (Has(current)) return;
            var sources = designs.Correspondences.Where(correspondence => correspondence.Target == attribute.Element).ToArray();
            if (sources is not [{ Outcome: Outcome.Exact } source] || source.Rule != Rules.Named("item-to-data-type") || Element(model, source.Source) is not { IsLibrary: false, Name: { } item } definition)
            {
                findings.Add(found(FindingKind.Unmapped, "Only a value that one item of the system gives takes a new attribute from the code.", null, null, "Add the attribute to the system, then derive."));
                return;
            }
            var bounds = new BoundsProposal(attribute.Unit, attribute.Element, attribute.Subject, attribute.Location, attribute.Lower, attribute.Upper);
            var multiplicity = (attribute.Lower, attribute.Upper) == (1, 1) ? null : Written(bounds);
            var id = $"{Kebab(item)}-{Kebab(attribute.Name)}";
            var owner = definition.NameSpan.File;
            if (model.Ids.ContainsKey(id))
            {
                findings.Add(found(FindingKind.Unmapped, $"The ID that RaC would give the attribute, {id}, is taken already.", owner, null, $"Add the attribute {attribute.Name} to {item} yourself, with an ID of your choice."));
                return;
            }
            try
            {
                var (name, qualified) = Spelling(designs, attribute.Type) ?? throw new ArgumentException($"{Short(attribute.Type)} is not a type that the system declares or a scalar that RaC maps.");
                edits.Add(new(SysmlEdits.AddAttribute(model, definition, attribute.Name, name, multiplicity, id), SysmlEdits.AddAttribute(model, definition, attribute.Name, qualified, multiplicity, id)));
            }
            catch (ArgumentException error)
            {
                findings.Add(found(FindingKind.Unmapped, error.Message, owner, null, null));
                return;
            }
            var proposed = found(FindingKind.Proposal, $"A field that the system does not have: {attribute.Name} : {Short(attribute.Type)}{(multiplicity == null ? "" : " " + multiplicity)}, with the ID {id}. " +
                $"The system owns the values of its messages: it is added to {definition} at {definition.NameSpan}.", owner, Rules.Named("field-to-attribute"), null);
            findings.Add(proposed);
            expectations.Add(new(proposed, $"{item} has the attribute {attribute.Name}", Has));
        }
    }

    // The field of a feature that its bounds give, which no fact holds by itself.
    private const string Multiplicity = "multiplicity";

    // A field of an element as the facts give it. The multiplicity is that of its bounds, exactly one when it has none.
    private static string? Value(Facts facts, string element, string field)
    {
        if (field != Multiplicity) return facts.TryGetValue(element, out var fields) ? fields.GetValueOrDefault(field) : null;
        string Bound(string end, string none) => facts.TryGetValue($"{element}.{end}", out var bound) ? bound.GetValueOrDefault("value") ?? none : none;
        return $"{Bound("lower", "1")}..{Bound("upper", "1")}";
    }

    // A multiplicity as the system writes it.
    private static string Written(BoundsProposal bounds) => (bounds.Lower, bounds.Upper) switch
    {
        (0, null) => "[*]",
        var (lower, upper) when lower == upper => $"[{lower}]",
        var (lower, upper) => $"[{lower}..{upper?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "*"}]"
    };

    // A name of the system as the words of an ID: RequestPayment is request-payment.
    private static string Kebab(string name) =>
        string.Concat(name.Select((letter, index) => char.IsUpper(letter) ? (index > 0 ? "-" : "") + char.ToLowerInvariant(letter) : letter.ToString()));

    /// <summary>
    /// Who a change of an element concerns besides its owner: the plans that use it, the languages that each is written in,
    /// and the verification cases of what they realize. The selection of a plan never shortens this list.
    /// </summary>
    public static IReadOnlyList<string> Impact(DesignSet designs, string unit, IEnumerable<string> consumers)
    {
        var lines = new List<string>();
        // The requirements of the system also point to what realizes them. They are named by their checks, below.
        var concerned = consumers.Prepend(unit).Distinct().Where(id => designs.Allocation.Plans.Any(plan => plan.Plan.Id == id) || designs.Allocation.Packages.Any(package => package.Package.Id == id)).ToArray();
        foreach (var id in concerned)
        {
            var plan = designs.Allocation.Plans.FirstOrDefault(plan => plan.Plan.Id == id);
            var package = designs.Allocation.Packages.FirstOrDefault(package => package.Package.Id == id);
            var name = plan?.Plan.Name ?? package?.Package.Name ?? id;
            lines.Add($"{(id == unit ? "owner" : "uses it")}: {name}{(plan == null ? " (shared package)" : $" ({(plan.Plan.Targets.Count == 0 ? "no target" : string.Join(", ", plan.Plan.Targets))})")}");
        }
        var checks = designs.Requirements.Where(requirement => requirement.Realizations.Any(realization => concerned.Contains(realization.Plan)))
            .SelectMany(requirement => requirement.Verifications.Select(verification => $"{verification.Id} of {requirement.Id}")).Distinct().ToArray();
        if (checks.Length > 0) lines.Add($"checks to run again: {string.Join(", ", checks)}");
        return lines;
    }

    // Whether an element is an operation or a type that a refinement added, or a part of one.
    private static bool Owned(DesignSet designs, string element)
    {
        var at = element.LastIndexOf('#');
        var resource = designs.Resources.FirstOrDefault(resource => resource.Name == element[..at]);
        var refined = designs.Correspondences.Where(Refinements.IsRefinement).Select(correspondence => correspondence.Target).ToHashSet(StringComparer.Ordinal);
        for (var each = resource?.Elements().GetValueOrDefault(element[(at + 1)..]); each != null; each = each.Owner)
            if (refined.Contains($"{resource!.Name}#{each.Id}")) return true;
        return false;
    }

    private static SysmlElement? Element(SysmlModel model, string identity) => model.Ids.GetValueOrDefault(identity) ?? model.Find(identity);

    // How the system writes a type that a pointer of UML names: its name alone, and its qualified name.
    private static (string Name, string Qualified)? Spelling(DesignSet designs, string pointer)
    {
        var at = pointer.LastIndexOf('#');
        if (pointer[..at] == Uml.PrimitiveTypes) return Scalars.TryGetValue(pointer[(at + 1)..], out var scalar) ? (scalar, $"ScalarValues::{scalar}") : null;
        var source = designs.Correspondences.FirstOrDefault(correspondence => correspondence.Target == pointer && correspondence.Role is "data type" or "enumeration");
        return source != null && Element(designs.Allocation.Model, source.Source) is { Name: { } name, QualifiedName: { } qualified } ? (name, qualified) : null;
    }

    /// <summary>The type, with its multiplicity, that the product of the proposal's unit gives the field or the property of its element now.</summary>
    private static TypeRef? Designed(DesignSet designs, UmlProposal proposal)
    {
        var projection = UmlToProduct.Project(designs, proposal.Unit);
        if (projection.Model?.Product is not { } product
            || projection.Symbols.FirstOrDefault(symbol => symbol.Element == proposal.Element && symbol.Kind is "field" or "property" && symbol.Member != null) is not { } held
            || product.Types.FirstOrDefault(type => type.Name == held.Type) is not { } owner) return null;
        return owner.Fields.FirstOrDefault(field => field.Name == held.Member)?.Type ?? owner.Properties.FirstOrDefault(property => property.Name == held.Member)?.Type;
    }

    private static string Short(string? pointer) => pointer == null ? "nothing" : pointer.StartsWith(Uml.PrimitiveTypes, StringComparison.Ordinal) ? pointer[(pointer.LastIndexOf('#') + 1)..] : pointer;
}
