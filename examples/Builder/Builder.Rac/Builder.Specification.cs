using Builder.CSharp;
using RaC.Sdk;
using Result.CSharp;
using Result.Rac;
using ValidationError = System.ComponentModel.DataAnnotations.ValidationResult;

namespace Builder.Rac;

[Spec("0.2.0", Style.Simple, Assurance.Standard)]
public sealed class BuilderSpecification : Specification
{
    public override Type Subject => typeof(AbstractBuilder<>);

    public override IReadOnlyList<NeutralName> Names =>
    [
        .. ResultNames.All,
        // Three types are named IBuilder, two AbstractBuilder and two DictionaryBuilder.
        NeutralName.Of(typeof(IBuilder<>), "IReferenceBuilder"),
        NeutralName.Of(typeof(IBuilder<,>), "IResultBuilder"),
        NeutralName.Of(typeof(AbstractBuilder<,>), "AbstractResultBuilder"),
        NeutralName.Of(typeof(DictionaryBuilder<,,>), "NestedDictionaryBuilder"),
        // An AbstractResultBuilder is both builders: its members of IResultBuilder would take the place of those of
        // AbstractBuilder in the languages without overloads and explicit implementations.
        NeutralName.Of((IBuilder<string, Exception> b) => b.BuildAsync(default), "BuildResultAsync"),
        NeutralName.Of((AbstractBuilder<string, Exception> b) => b.BuildAsync(default), "BuildResultAsync"),
        NeutralName.Of((IBuilder<string, Exception> b) => b.Reference(), "ResultReference"),
        // Overloads, which most languages do not have.
        NeutralName.Of((string value) => Reference<string>.Resolved(value), "ResolvedTo"),
        NeutralName.Of((ValidationResult v, IEnumerable<(MemberName, Exception)> errors) => v.AddErrors(errors), "AddErrorPairs"),
        // DataAnnotations' ValidationResult is a ValidationError of Result in the other languages.
        NeutralName.Of((ValidationResult v) => v.ToDataAnnotationsValidationResult(), "ToValidationError"),
        NeutralName.Of((ReferenceList<string> l, Reference<string> r) => l.Add(r), "AddReference"),
        NeutralName.Of((ReferenceList<string> l, Reference<string> r) => l.Contains(r), "ContainsReference"),
        NeutralName.Of((ReferenceList<string> l, Func<string, bool> p) => l.Any(p), "AnyMatching"),
        NeutralName.Of((DictionaryBuilder<string, Item, ItemBuilder> d, string k, Func<ItemBuilder, ItemBuilder> c) => d.With(k, c), "WithConfigured"),
        NeutralName.Of((DictionaryBuilder<string, Item, ItemBuilder> d, string k, ItemBuilder b) => d.With(k, b), "WithBuilder"),
        NeutralName.Of((ListBuilder<Item, ItemBuilder> l, Action<ItemBuilder> c) => l.Add(c), "AddConfigured"),
        NeutralName.Of((ListBuilder<Item, ItemBuilder> l, ItemBuilder b) => l.Add(b), "AddBuilder")
    ];

    public override IReadOnlyList<Operation> Operations =>
    [
        Operation.Bind((AbstractBuilder<string> b, VisitedObjects? v, CancellationToken t) => b.BuildAsync(v, t))
            .Named("BUILD").For<FEAT_BUILD>().For<FEAT_VALIDATE>().For<FEAT_GRAPH>(),
        Operation.Bind((AbstractBuilder<string> b) => b.Reference()).Named("REFERENCE").For<FEAT_BUILD>(),
        Operation.Bind((AbstractBuilder<string, InvalidOperationException> b, CancellationToken t) => b.BuildAsync(t))
            .Named("BUILD-TYPED").For<FEAT_TYPED>(),
        Operation.Bind((VisitedObjects v, object o, IBuilder b) => v.IsVisited(o, b)).Named("IS-VISITED").For<FEAT_GRAPH>(),

        Operation.Bind(() => Reference<string>.Unresolved()).Named("REFERENCE-UNRESOLVED").For<FEAT_REFERENCE>(),
        Operation.Bind((string value) => Reference<string>.Resolved(value)).Named("REFERENCE-RESOLVED-TO").For<FEAT_REFERENCE>(),
        Operation.Bind((Reference<string> r, string value) => r.Resolve(value)).Named("RESOLVE").For<FEAT_REFERENCE>(),
        Operation.Bind((Reference<string> r) => r.Resolved()).Named("RESOLVED").For<FEAT_REFERENCE>(),

        Operation.Bind((ValidationResult v, MemberName m, Exception e) => v.AddError(m, e)).Named("ADD-ERROR").For<FEAT_ERRORS>(),
        Operation.Bind((ValidationResult v, MemberName m, IEnumerable<Exception> e) => v.AddErrors(m, e)).Named("ADD-ERRORS").For<FEAT_ERRORS>(),
        Operation.Bind((ValidationResult v, IEnumerable<(MemberName, Exception)> e) => v.AddErrors(e)).Named("ADD-ERROR-PAIRS").For<FEAT_ERRORS>(),
        Operation.Bind((ValidationResult v) => v.ToDataAnnotationsValidationResult()).Named("TO-VALIDATION-ERROR").For<FEAT_ERRORS>(),

        Operation.Bind((ReferenceList<string> l, Reference<string> r) => l.Add(r)).Named("REFERENCE-LIST-ADD-REFERENCE").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, string item) => l.Add(item)).Named("REFERENCE-LIST-ADD").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, Reference<string> r) => l.Contains(r)).Named("REFERENCE-LIST-CONTAINS-REFERENCE").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, string item) => l.Contains(item)).Named("REFERENCE-LIST-CONTAINS").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l) => l.AsEnumerable()).Named("REFERENCE-LIST-AS-ENUMERABLE").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l) => l.GetEnumerator()).Named("REFERENCE-LIST-GET-ENUMERATOR").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, int index) => l.ElementAt(index)).Named("REFERENCE-LIST-ELEMENT-AT").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, Func<string, bool> p) => l.Any(p)).Named("REFERENCE-LIST-ANY-MATCHING").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l) => l.Any()).Named("REFERENCE-LIST-ANY").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, Func<string, bool> p) => l.All(p)).Named("REFERENCE-LIST-ALL").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, Func<string, bool> p) => l.Where(p)).Named("REFERENCE-LIST-WHERE").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, Func<string, int> f) => l.Select(f)).Named("REFERENCE-LIST-SELECT").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, string item) => l.IndexOf(item)).Named("REFERENCE-LIST-INDEX-OF").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, int index, string item) => l.Insert(index, item)).Named("REFERENCE-LIST-INSERT").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, int index) => l.RemoveAt(index)).Named("REFERENCE-LIST-REMOVE-AT").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, string item) => l.Remove(item)).Named("REFERENCE-LIST-REMOVE").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l) => l.Clear()).Named("REFERENCE-LIST-CLEAR").For<FEAT_REFERENCE_LIST>(),
        Operation.Bind((ReferenceList<string> l, string[] array, int index) => l.CopyTo(array, index)).Named("REFERENCE-LIST-COPY-TO").For<FEAT_REFERENCE_LIST>(),

        Operation.Bind((BuilderList<Item, ItemBuilder> l, Action<ItemBuilder> configure) => l.New(configure)).Named("BUILDER-LIST-NEW").For<FEAT_BUILDER_LIST>(),
        Operation.Bind((BuilderList<Item, ItemBuilder> l) => l.AsReferenceList()).Named("BUILDER-LIST-AS-REFERENCE-LIST").For<FEAT_BUILDER_LIST>(),

        // The generated builders use the collection builders.
        Operation.Bind((DictionaryBuilder<string, int> d, string k, int v) => d.With(k, v)).Named("DICTIONARY-WITH").For<FEAT_DICTIONARY>().For<FEAT_GENERATE>(),
        Operation.Bind((DictionaryBuilder<string, int> d) => d.Build()).Named("DICTIONARY-BUILD").For<FEAT_DICTIONARY>().For<FEAT_GENERATE>(),
        Operation.Bind((DictionaryBuilder<string, Item, ItemBuilder> d, string k, Item v) => d.With(k, v))
            .Named("NESTED-DICTIONARY-WITH").For<FEAT_DICTIONARY>().For<FEAT_GENERATE>(),
        Operation.Bind((DictionaryBuilder<string, Item, ItemBuilder> d, string k, Func<ItemBuilder, ItemBuilder> c) => d.With(k, c))
            .Named("NESTED-DICTIONARY-WITH-CONFIGURED").For<FEAT_DICTIONARY>().For<FEAT_GENERATE>(),
        Operation.Bind((DictionaryBuilder<string, Item, ItemBuilder> d, string k, ItemBuilder b) => d.With(k, b))
            .Named("NESTED-DICTIONARY-WITH-BUILDER").For<FEAT_DICTIONARY>().For<FEAT_GENERATE>(),
        Operation.Bind((DictionaryBuilder<string, Item, ItemBuilder> d, VisitedObjects v, CancellationToken t) => d.BuildAsync(v, t))
            .Named("NESTED-DICTIONARY-BUILD").For<FEAT_DICTIONARY>().For<FEAT_GENERATE>(),
        Operation.Bind((ListBuilder<Item, ItemBuilder> l, Item item) => l.Add(item)).Named("LIST-BUILDER-ADD").For<FEAT_LIST_BUILDER>().For<FEAT_GENERATE>(),
        Operation.Bind((ListBuilder<Item, ItemBuilder> l, Action<ItemBuilder> c) => l.Add(c))
            .Named("LIST-BUILDER-ADD-CONFIGURED").For<FEAT_LIST_BUILDER>().For<FEAT_GENERATE>(),
        Operation.Bind((ListBuilder<Item, ItemBuilder> l, ItemBuilder b) => l.Add(b)).Named("LIST-BUILDER-ADD-BUILDER").For<FEAT_LIST_BUILDER>().For<FEAT_GENERATE>(),
        Operation.Bind((ListBuilder<Item, ItemBuilder> l, VisitedObjects v, CancellationToken t) => l.BuildAsync(v, t))
            .Named("LIST-BUILDER-BUILD").For<FEAT_LIST_BUILDER>().For<FEAT_GENERATE>()
    ];
}

// ---- Features ----

public sealed class FEAT_BUILD : Feature, ISatisfies<REQ_001_Build_Each_Object_Once>
{
    public override string Title => "Build an object once";
}

public sealed class FEAT_VALIDATE : Feature, ISatisfies<REQ_002_Validate_Before_Building>
{
    public override string Title => "Validate before instantiating";
}

public sealed class FEAT_GRAPH : Feature, ISatisfies<REQ_003_Build_Object_Graphs>
{
    public override string Title => "Build graphs of objects";
}

public sealed class FEAT_REFERENCE : Feature, ISatisfies<REQ_004_Resolve_References_Once>
{
    public override string Title => "Refer to objects before they exist";
}

public sealed class FEAT_ERRORS : Feature, ISatisfies<REQ_005_Collect_Errors_By_Member>
{
    public override string Title => "Collect validation errors";
}

public sealed class FEAT_TYPED : Feature, ISatisfies<REQ_006_Report_Typed_Failures>
{
    public override string Title => "Build with a typed exception";
}

public sealed class FEAT_REFERENCE_LIST : Feature, ISatisfies<REQ_007_Hold_References_In_Lists>
{
    public override string Title => "List references";
}

public sealed class FEAT_BUILDER_LIST : Feature, ISatisfies<REQ_007_Hold_References_In_Lists>
{
    public override string Title => "List builders";
}

public sealed class FEAT_DICTIONARY : Feature, ISatisfies<REQ_008_Compose_Collections>
{
    public override string Title => "Build dictionaries";
}

public sealed class FEAT_LIST_BUILDER : Feature, ISatisfies<REQ_008_Compose_Collections>
{
    public override string Title => "Build lists";
}

public sealed class FEAT_GENERATE : Feature, ISatisfies<REQ_009_Generate_Builders>
{
    public override string Title => "Generate builders";
}

// ---- Builders that the criteria use ----

internal static class Samples
{
    public static T Of<T>(int number = 42) where T : notnull
    {
        if (typeof(T) == typeof(int)) return (T)(object)number;
        if (typeof(T) == typeof(string)) return (T)(object)$"value-{number}";
        throw new NotSupportedException($"No sample for {typeof(T)}.");
    }

    public static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

    /// <summary>The exception that a call throws, or null.</summary>
    public static Exception? Thrown(Action call)
    {
        try { call(); return null; }
        catch (Exception exception) { return exception; }
    }

    /// <summary>The messages of a validation error, which joins them with "; ".</summary>
    public static string[] Messages(ValidationError error) => error.ErrorMessage!.Split("; ");

    public static string[] Members(ValidationError error) => [.. error.MemberNames];

    /// <summary>The same strings, in any order: a validation does not order its members.</summary>
    public static bool Same(IEnumerable<string> actual, params string[] expected) =>
        actual.Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal));
}

/// <summary>A builder of strings whose hooks the criteria choose, and which records the calls to them.</summary>
internal sealed class ProbeBuilder : AbstractBuilder<string>
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> calls = new();
    public Func<Task<Result<ValidationResult>>>? OnValidate { get; init; }
    public Func<Reference<string>, VisitedObjects, CancellationToken, Task<Result<Reference<string>>>>? OnInstantiate { get; set; }
    public string[] Calls => [.. calls];
    public int Validations => Calls.Count(call => call == "validate");
    public int Instantiations => Calls.Count(call => call == "instantiate");

    protected override Exception BuildException(Result<ValidationResult> validationResult) => new InvalidOperationException("probe");

    protected override async Task<Result<Reference<string>>> Instantiate(Reference<string> reference, VisitedObjects visitedObjects,
        CancellationToken cancellationToken)
    {
        calls.Enqueue("instantiate");
        if (OnInstantiate is not null) return await OnInstantiate(reference, visitedObjects, cancellationToken);
        await Task.Delay(20, cancellationToken);
        return Result<Reference<string>>.Success(reference.Resolve("made"));
    }

    protected override Task<Result<ValidationResult>> ValidateAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("validate");
        return OnValidate?.Invoke() ?? Task.FromResult(Result<ValidationResult>.Success(new ValidationResult()));
    }

    /// <summary>A validation that holds one error per message, all about the member Name of the probe.</summary>
    public static Task<Result<ValidationResult>> Invalid(params string[] messages)
    {
        var validation = new ValidationResult();
        foreach (var message in messages) validation.AddError(new MemberName("Name", typeof(ProbeBuilder)), new ArgumentException(message));
        return Task.FromResult(Result<ValidationResult>.Success(validation));
    }
}

/// <summary>A builder of strings that fails with InvalidOperationException in typed mode.</summary>
internal sealed class TypedProbeBuilder(params string[] errors) : AbstractBuilder<string, InvalidOperationException>
{
    public int Instantiations { get; private set; }

    public Exception UntypedException(Result<ValidationResult> validation) => BuildException(validation);

    protected override InvalidOperationException TypedBuildException(Result<ValidationResult> validationResult) =>
        new(validationResult.ValueOrThrow().ToDataAnnotationsValidationResult().ErrorMessage);

    protected override Task<Result<string, InvalidOperationException>> InstantiateAsync(CancellationToken cancellationToken)
    {
        Instantiations++;
        return Task.FromResult(Result<string, InvalidOperationException>.Success("typed"));
    }

    protected override Task<Result<Reference<string>>> Instantiate(Reference<string> reference, VisitedObjects visitedObjects,
        CancellationToken cancellationToken) => Task.FromResult(Result<Reference<string>>.Success(reference.Resolve("untyped")));

    protected override Task<Result<ValidationResult>> ValidateAsync(CancellationToken cancellationToken)
    {
        var validation = new ValidationResult();
        foreach (var error in errors) validation.AddError(new MemberName("Name", typeof(TypedProbeBuilder)), new ArgumentException(error));
        return Task.FromResult(Result<ValidationResult>.Success(validation));
    }
}

/// <summary>An item of the collections, which equal items do not stand for: the lists compare items by identity.</summary>
internal sealed class Item(string name)
{
    public string Name { get; } = name;
}

internal sealed class ItemBuilder : AbstractBuilder<Item>
{
    private string? name;
    private bool invalid;
    public int Instantiations { get; private set; }

    public ItemBuilder WithName(string value) { name = value; return this; }

    public ItemBuilder Invalid() { invalid = true; return this; }

    protected override Exception BuildException(Result<ValidationResult> validationResult) => new InvalidOperationException("item");

    protected override Task<Result<Reference<Item>>> Instantiate(Reference<Item> reference, VisitedObjects visitedObjects,
        CancellationToken cancellationToken)
    {
        Instantiations++;
        return Task.FromResult(Result<Reference<Item>>.Success(reference.Resolve(new Item(name ?? "default"))));
    }

    protected override Task<Result<ValidationResult>> ValidateAsync(CancellationToken cancellationToken)
    {
        var validation = new ValidationResult();
        if (invalid) validation.AddError(new MemberName("Name", typeof(ItemBuilder)), new ArgumentException("invalid item"));
        return Task.FromResult(Result<ValidationResult>.Success(validation));
    }
}

/// <summary>A team and its members, which refer to their team.</summary>
internal sealed class Team(string name)
{
    public string Name { get; } = name;
    public List<Member> Members { get; } = [];
}

internal sealed class Member(string name)
{
    public string Name { get; } = name;
    public Team? Team { get; set; }
}

internal sealed class TeamBuilder(string name, params string[] members) : AbstractBuilder<Team>
{
    protected override Exception BuildException(Result<ValidationResult> validationResult) => new InvalidOperationException("team");

    protected override async Task<Result<Reference<Team>>> Instantiate(Reference<Team> reference, VisitedObjects visitedObjects,
        CancellationToken cancellationToken)
    {
        var team = new Team(name);
        reference.Resolve(team);
        foreach (var member in members)
        {
            var built = await new MemberBuilder(member, this).BuildAsync(visitedObjects, cancellationToken);
            if (built.IsFailure) return Result<Reference<Team>>.Failure(built.ValidationResult!);
            team.Members.Add(built.ValueOrThrow().Resolved());
        }
        return Result<Reference<Team>>.Success(reference);
    }

    protected override Task<Result<ValidationResult>> ValidateAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Result<ValidationResult>.Success(new ValidationResult()));
}

internal sealed class MemberBuilder(string name, TeamBuilder team) : AbstractBuilder<Member>
{
    protected override Exception BuildException(Result<ValidationResult> validationResult) => new InvalidOperationException("member");

    protected override async Task<Result<Reference<Member>>> Instantiate(Reference<Member> reference, VisitedObjects visitedObjects,
        CancellationToken cancellationToken)
    {
        var member = new Member(name);
        reference.Resolve(member);
        var built = await team.BuildAsync(visitedObjects, cancellationToken);
        if (built.IsFailure) return Result<Reference<Member>>.Failure(built.ValidationResult!);
        member.Team = built.ValueOrThrow().Resolved();
        return Result<Reference<Member>>.Success(reference);
    }

    protected override Task<Result<ValidationResult>> ValidateAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Result<ValidationResult>.Success(new ValidationResult()));
}
