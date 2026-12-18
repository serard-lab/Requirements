using Builder.CSharp;
using Builder.Rac.Targets;
using RaC.Sdk;
using Result.CSharp;
using ValidationError = System.ComponentModel.DataAnnotations.ValidationResult;

namespace Builder.Rac;

// ---- Build ----

[Id(typeof(AC_BUILD_001_Instantiate_After_Validation))]
public sealed class InstantiateAfterValidation : Contract<FEAT_BUILD>,
    IVerifies<REQ_001_Build_Each_Object_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var builder = new ProbeBuilder();
        var built = Samples.Wait(builder.BuildAsync());
        Expect(built.IsSuccess && built.ValueOrThrow().IsResolved && built.ValueOrThrow().Resolved() == "made");
        Expect(builder.Calls.SequenceEqual(["validate", "instantiate"]));
    }
}

[Id(typeof(AC_BUILD_002_Build_Once_Concurrently))]
public sealed class BuildOnceConcurrently : Invariant<FEAT_BUILD>,
    IVerifies<REQ_001_Build_Each_Object_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var builder = new ProbeBuilder();
        var builds = Samples.Wait(Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => Task.Run(() => builder.BuildAsync(cancellationToken: CancellationToken.None)))));
        Expect(builds.All(built => built.IsSuccess));
        Expect(builds.All(built => ReferenceEquals(built.ValueOrThrow(), builds[0].ValueOrThrow())));
        Expect(builder.Instantiations == 1 && builds[0].ValueOrThrow().Resolved() == "made");
    }
}

[Id(typeof(AC_BUILD_003_Return_The_Built_Reference))]
public sealed class ReturnBuiltReference : Contract<FEAT_BUILD>,
    IVerifies<REQ_001_Build_Each_Object_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var builder = new ProbeBuilder();
        var reference = builder.Reference();
        Expect(!reference.IsResolved);
        var first = Samples.Wait(builder.BuildAsync());
        var second = Samples.Wait(builder.BuildAsync(new VisitedObjects()));
        Expect(ReferenceEquals(first.ValueOrThrow(), reference) && ReferenceEquals(second.ValueOrThrow(), reference));
        Expect(builder.Validations == 1 && builder.Instantiations == 1);
    }
}

[Id(typeof(AC_BUILD_004_Adopt_A_Resolved_Reference))]
public sealed class AdoptResolvedReference : Contract<FEAT_BUILD>,
    IVerifies<REQ_001_Build_Each_Object_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var builder = new ProbeBuilder
        {
            OnInstantiate = (_, _, _) => Task.FromResult(Result<Reference<string>>.Success(Reference<string>.Resolved("from another reference")))
        };
        var built = Samples.Wait(builder.BuildAsync());
        Expect(built.IsSuccess && ReferenceEquals(built.ValueOrThrow(), builder.Reference()));
        Expect(builder.Reference().Resolved() == "from another reference");
    }
}

[Id(typeof(AC_BUILD_005_Reject_An_Unresolved_Reference))]
public sealed class RejectUnresolvedReference : Contract<FEAT_BUILD>,
    IVerifies<REQ_001_Build_Each_Object_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var builder = new ProbeBuilder
        {
            OnInstantiate = (_, _, _) => Task.FromResult(Result<Reference<string>>.Success(Reference<string>.Unresolved()))
        };
        var built = Samples.Wait(builder.BuildAsync());
        Expect(built.IsFailure && built.ValidationResult!.ErrorMessage == "Instantiate must return the provided reference or a resolved reference.");
        Expect(!builder.Reference().IsResolved);
    }
}

[Id(typeof(AC_BUILD_006_Pass_Instantiation_Failures_On))]
public sealed class PassInstantiationFailuresOn : Contract<FEAT_BUILD>,
    IVerifies<REQ_001_Build_Each_Object_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var builder = new ProbeBuilder
        {
            OnInstantiate = (_, _, _) => Task.FromResult(Result<Reference<string>>.Failure(new ValidationError("instantiate failed", ["Name"])))
        };
        var built = Samples.Wait(builder.BuildAsync());
        Expect(built.IsFailure && built.ValidationResult!.ErrorMessage == "instantiate failed" && built.ValidationResult.MemberNames.SequenceEqual(["Name"]));
        Expect(!builder.Reference().IsResolved);
    }
}

[Id(typeof(AC_BUILD_007_Stop_When_Cancelled))]
public sealed class StopWhenCancelled : Contract<FEAT_BUILD>,
    IVerifies<REQ_001_Build_Each_Object_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        var cancelled = new CancellationToken(canceled: true);
        var builder = new ProbeBuilder();
        Expect(Samples.Thrown(() => Samples.Wait(builder.BuildAsync(null, cancelled))) is OperationCanceledException);
        Expect(builder.Calls.Length == 0);
        // A built builder has nothing left to do: it returns its reference.
        Samples.Wait(builder.BuildAsync());
        var again = Samples.Wait(builder.BuildAsync(null, cancelled));
        Expect(again.IsSuccess && ReferenceEquals(again.ValueOrThrow(), builder.Reference()));
    }
}

// ---- Validation ----

[Id(typeof(AC_VALID_001_Fail_Without_Instantiating))]
public sealed class FailWithoutInstantiating : Contract<FEAT_VALIDATE>,
    IVerifies<REQ_002_Validate_Before_Building>
{
    public override void Verify(ExecutionScope scope)
    {
        var builder = new ProbeBuilder { OnValidate = () => ProbeBuilder.Invalid("too short", "not a word") };
        var built = Samples.Wait(builder.BuildAsync());
        Expect(built.IsFailure && builder.Instantiations == 0 && !builder.Reference().IsResolved);
        // The messages of one member keep their order. A member is named by the full name of its type.
        Expect(built.ValidationResult!.ErrorMessage == "too short; not a word");
        Expect(built.ValidationResult.MemberNames.SequenceEqual([$"{typeof(ProbeBuilder).FullName}.Name"]));
    }
}

[Id(typeof(AC_VALID_002_Pass_Validation_Failures_On))]
public sealed class PassValidationFailuresOn : Contract<FEAT_VALIDATE>,
    IVerifies<REQ_002_Validate_Before_Building>
{
    public override void Verify(ExecutionScope scope)
    {
        var builder = new ProbeBuilder
        {
            OnValidate = () => Task.FromResult(Result<ValidationResult>.Failure(new ValidationError("validate step failed", ["Source"])))
        };
        var built = Samples.Wait(builder.BuildAsync());
        Expect(built.IsFailure && built.ValidationResult!.ErrorMessage == "validate step failed");
        Expect(built.ValidationResult!.MemberNames.SequenceEqual(["Source"]) && builder.Instantiations == 0);
    }
}

[Id(typeof(AC_VALID_003_Validate_Again_After_A_Failure))]
public sealed class ValidateAgainAfterFailure : Contract<FEAT_VALIDATE>,
    IVerifies<REQ_002_Validate_Before_Building>
{
    public override void Verify(ExecutionScope scope)
    {
        var valid = false;
        var builder = new ProbeBuilder
        {
            OnValidate = () => valid
                ? Task.FromResult(Result<ValidationResult>.Success(new ValidationResult()))
                : ProbeBuilder.Invalid("not yet")
        };
        Expect(Samples.Wait(builder.BuildAsync()).IsFailure);
        valid = true;
        var built = Samples.Wait(builder.BuildAsync());
        Expect(built.IsSuccess && built.ValueOrThrow().Resolved() == "made");
        Expect(builder.Validations == 2 && builder.Instantiations == 1);
    }
}

// ---- Graphs ----

[Id(typeof(AC_GRAPH_001_Stop_At_Visited_Builders))]
public sealed class StopAtVisitedBuilders : Contract<FEAT_GRAPH>,
    IVerifies<REQ_003_Build_Object_Graphs>
{
    public override void Verify(ExecutionScope scope)
    {
        Result<Reference<string>>? nested = null;
        var builder = new ProbeBuilder();
        builder.OnInstantiate = async (reference, visited, token) =>
        {
            nested = await builder.BuildAsync(visited, token);
            return Result<Reference<string>>.Success(reference.Resolve("recursive"));
        };
        var built = Samples.Wait(builder.BuildAsync());
        // The nested build met the builder in the visited objects: it returned the reference before its resolution.
        Expect(nested is { IsSuccess: true } && ReferenceEquals(nested.ValueOrThrow(), builder.Reference()));
        Expect(built.ValueOrThrow().Resolved() == "recursive" && builder.Instantiations == 1);
    }
}

[Id(typeof(AC_GRAPH_002_Link_Back_References))]
public sealed class LinkBackReferences : Scenario<FEAT_GRAPH>,
    IVerifies<REQ_003_Build_Object_Graphs>
{
    public override void Verify(ExecutionScope scope)
    {
        var built = Samples.Wait(new TeamBuilder("Core", "Ada", "Grace").BuildAsync());
        var team = built.ValueOrThrow().Resolved();
        Expect(team.Name == "Core" && team.Members.Select(member => member.Name).SequenceEqual(["Ada", "Grace"]));
        Expect(team.Members.All(member => ReferenceEquals(member.Team, team)));
    }
}

[Id(typeof(AC_GRAPH_003_Track_Objects_By_Identity))]
public sealed class TrackObjectsByIdentity : Contract<FEAT_GRAPH>,
    IVerifies<REQ_003_Build_Object_Graphs>
{
    public override void Verify(ExecutionScope scope)
    {
        var visited = new VisitedObjects();
        var builder = new ProbeBuilder();
        Expect(!visited.IsVisited(null, builder) && !visited.IsVisited(null, builder));
        var first = new MemberName("Name", typeof(Item));
        var equal = new MemberName("Name", typeof(Item));
        Expect(first == equal);
        Expect(!visited.IsVisited(first, builder) && visited.IsVisited(first, builder));
        Expect(!visited.IsVisited(equal, builder) && visited.IsVisited(equal, builder));
    }
}

// ---- References ----

[Id(typeof(AC_REF_001_Start_Unresolved))]
public sealed class StartUnresolved<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_REFERENCE>,
    IVerifies<REQ_004_Resolve_References_Once>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        foreach (var reference in new[] { new Reference<T>(), Reference<T>.Unresolved() })
        {
            Expect(!reference.IsResolved);
            Expect(!reference.TryResolved(out var value) && EqualityComparer<T>.Default.Equals(value, default!));
            Expect(Samples.Thrown(() => reference.Resolved()) is ReferenceNotResolvedException { Message: "Reference not resolved." });
        }
        Expect(!ReferenceEquals(Reference<T>.Unresolved(), Reference<T>.Unresolved()));
    }
}

[Id(typeof(AC_REF_002_Resolve_Once))]
public sealed class ResolveOnce<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_REFERENCE>,
    IVerifies<REQ_004_Resolve_References_Once>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var reference = new Reference<T>();
        var value = Samples.Of<T>(1);
        Expect(ReferenceEquals(reference.Resolve(value), reference));
        Expect(reference.IsResolved && reference.TryResolved(out var read) && EqualityComparer<T>.Default.Equals(read, value));
        Expect(EqualityComparer<T>.Default.Equals(reference.Resolved(), value));
        Expect(Samples.Thrown(() => reference.Resolve(Samples.Of<T>(2))) is InvalidOperationException { Message: "Reference already resolved." });
        Expect(EqualityComparer<T>.Default.Equals(reference.Resolved(), value));
        if (!typeof(T).IsValueType)
            Expect(Samples.Thrown(() => new Reference<T>().Resolve(default!)) is ArgumentNullException);
    }
}

[Id(typeof(AC_REF_003_Start_Resolved))]
public sealed class StartResolved<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_REFERENCE>,
    IVerifies<REQ_004_Resolve_References_Once>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var value = Samples.Of<T>();
        foreach (var reference in new[] { new Reference<T>(value), Reference<T>.Resolved(value) })
        {
            Expect(reference.IsResolved && EqualityComparer<T>.Default.Equals(reference.Resolved(), value));
            Expect(Samples.Thrown(() => reference.Resolve(value)) is InvalidOperationException);
        }
    }
}

[Id(typeof(AC_REF_004_Resolve_Concurrently))]
public sealed class ResolveConcurrently : Invariant<FEAT_REFERENCE>,
    IVerifies<REQ_004_Resolve_References_Once>
{
    public override void Verify(ExecutionScope scope)
    {
        for (var round = 0; round < 20; round++)
        {
            var reference = new Reference<string>();
            var outcomes = Samples.Wait(Task.WhenAll(Enumerable.Range(0, 32).Select(index => Task.Run(() =>
                Samples.Thrown(() => reference.Resolve($"value-{index}")) is null ? $"value-{index}" : null))));
            var winners = outcomes.Where(outcome => outcome is not null).ToArray();
            Expect(winners.Length == 1 && reference.Resolved() == winners[0]);
        }
    }
}

// ---- Validation errors ----

[Id(typeof(AC_ERRORS_001_Start_Without_Errors))]
public sealed class StartWithoutErrors : Contract<FEAT_ERRORS>,
    IVerifies<REQ_005_Collect_Errors_By_Member>
{
    public override void Verify(ExecutionScope scope)
    {
        var validation = new ValidationResult();
        Expect(validation.IsSuccess);
        var error = validation.ToDataAnnotationsValidationResult();
        Expect(error.ErrorMessage == "Validation failed." && !error.MemberNames.Any());
    }
}

[Id(typeof(AC_ERRORS_002_Collect_Errors_By_Member))]
public sealed class CollectErrorsByMember : Contract<FEAT_ERRORS>,
    IVerifies<REQ_005_Collect_Errors_By_Member>
{
    public override void Verify(ExecutionScope scope)
    {
        var name = new MemberName("Name", typeof(Item));
        var size = new MemberName("Size", typeof(Item));
        var validation = new ValidationResult();
        validation.AddError(name, new ArgumentException("a"));
        // AddErrors skips the null exceptions of a list.
        validation.AddErrors(name, [new ArgumentException("b"), null!, new InvalidOperationException("c")]);
        Expect(!validation.IsSuccess);
        var one = validation.ToDataAnnotationsValidationResult();
        Expect(one.ErrorMessage == "a; b; c" && one.MemberNames.SequenceEqual([$"{typeof(Item).FullName}.Name"]));

        validation.AddErrors([(size, new ArgumentException("d")), (name, new ArgumentException("e"))]);
        var both = validation.ToDataAnnotationsValidationResult();
        Expect(Samples.Same(Samples.Messages(both), "a", "b", "c", "d", "e"));
        Expect(Samples.Same(Samples.Members(both), $"{typeof(Item).FullName}.Name", $"{typeof(Item).FullName}.Size"));
        // Each member keeps its messages in order.
        Expect(both.ErrorMessage!.Contains("a; b; c; e", StringComparison.Ordinal));
    }
}

[Id(typeof(AC_ERRORS_003_Reject_Missing_Errors))]
public sealed class RejectMissingErrors : Contract<FEAT_ERRORS>,
    IVerifies<REQ_005_Collect_Errors_By_Member>
{
    public override void Verify(ExecutionScope scope)
    {
        var validation = new ValidationResult();
        var name = new MemberName("Name", typeof(Item));
        Expect(Samples.Thrown(() => validation.AddError(name, null!)) is ArgumentNullException);
        Expect(Samples.Thrown(() => validation.AddErrors(name, (IEnumerable<Exception>)null!)) is ArgumentNullException);
        Expect(Samples.Thrown(() => validation.AddErrors((IEnumerable<(MemberName, Exception)>)null!)) is ArgumentNullException);
        Expect(validation.IsSuccess);
    }
}

[Id(typeof(AC_ERRORS_004_Keep_Members_Without_Messages))]
public sealed class KeepMembersWithoutMessages : Contract<FEAT_ERRORS>,
    IVerifies<REQ_005_Collect_Errors_By_Member>
{
    public override void Verify(ExecutionScope scope)
    {
        var validation = new ValidationResult();
        validation.AddErrors(new MemberName("Name", typeof(Item)), []);
        Expect(!validation.IsSuccess);
        var error = validation.ToDataAnnotationsValidationResult();
        Expect(error.ErrorMessage == "Validation failed." && error.MemberNames.SequenceEqual([$"{typeof(Item).FullName}.Name"]));
    }
}

[Id(typeof(AC_ERRORS_005_Collect_Concurrently))]
public sealed class CollectConcurrently : Invariant<FEAT_ERRORS>,
    IVerifies<REQ_005_Collect_Errors_By_Member>
{
    public override void Verify(ExecutionScope scope)
    {
        var validation = new ValidationResult();
        Samples.Wait(Task.WhenAll(Enumerable.Range(0, 8).SelectMany(member => Enumerable.Range(0, 50).Select(error => Task.Run(() =>
        {
            validation.AddError(new MemberName($"M{member}", typeof(Item)), new ArgumentException($"{member}-{error}"));
            return true;
        })))));
        var merged = validation.ToDataAnnotationsValidationResult();
        Expect(Samples.Same(Samples.Messages(merged),
            [.. Enumerable.Range(0, 8).SelectMany(member => Enumerable.Range(0, 50).Select(error => $"{member}-{error}"))]));
        Expect(Samples.Same(Samples.Members(merged), [.. Enumerable.Range(0, 8).Select(member => $"{typeof(Item).FullName}.M{member}")]));
    }
}

// ---- Typed builds ----

[Id(typeof(AC_TYPED_001_Fail_With_The_Typed_Exception))]
public sealed class FailWithTypedException : Contract<FEAT_TYPED>,
    IVerifies<REQ_006_Report_Typed_Failures>
{
    public override void Verify(ExecutionScope scope)
    {
        var builder = new TypedProbeBuilder("invalid", "still invalid");
        var built = Samples.Wait(builder.BuildAsync(CancellationToken.None));
        Expect(built.IsFailure && built.Error is { Message: "invalid; still invalid" } && builder.Instantiations == 0);
    }
}

[Id(typeof(AC_TYPED_002_Instantiate_After_Validation))]
public sealed class InstantiateTypedAfterValidation : Contract<FEAT_TYPED>,
    IVerifies<REQ_006_Report_Typed_Failures>
{
    public override void Verify(ExecutionScope scope)
    {
        var builder = new TypedProbeBuilder();
        var built = Samples.Wait(builder.BuildAsync(CancellationToken.None));
        Expect(built == Result<string, InvalidOperationException>.Success("typed") && builder.Instantiations == 1);
    }
}

[Id(typeof(AC_TYPED_003_Share_The_Exception_Factory))]
public sealed class ShareExceptionFactory : Contract<FEAT_TYPED>,
    IVerifies<REQ_006_Report_Typed_Failures>
{
    public override void Verify(ExecutionScope scope)
    {
        var validation = new ValidationResult();
        validation.AddError(new MemberName("Name", typeof(Item)), new ArgumentException("invalid"));
        var exception = new TypedProbeBuilder().UntypedException(Result<ValidationResult>.Success(validation));
        Expect(exception is InvalidOperationException { Message: "invalid" });
    }
}

// ---- Lists of references ----

[Id(typeof(AC_REFLIST_001_Read_Resolved_Items))]
public sealed class ReadResolvedItems : Contract<FEAT_REFERENCE_LIST>,
    IVerifies<REQ_007_Hold_References_In_Lists>
{
    public override void Verify(ExecutionScope scope)
    {
        var list = new ReferenceList<string>([Reference<string>.Resolved("a"), Reference<string>.Unresolved(), Reference<string>.Resolved("b")]);
        Expect(list.Count == 3 && !list.IsReadOnly);
        Expect(list.AsEnumerable().SequenceEqual(["a", "b"]) && list.Queryable.SequenceEqual(["a", "b"]));
        var enumerated = new List<string>();
        foreach (var item in list) enumerated.Add(item);
        Expect(enumerated.SequenceEqual(["a", "b"]));
        var copy = new string[4];
        list.CopyTo(copy, 1);
        Expect(copy.SequenceEqual([null!, "a", "b", null!]));
        Expect(list.ElementAt(0) == "a" && list[2] == "b");
        Expect(Samples.Thrown(() => list.ElementAt(1)) is ReferenceNotResolvedException);
        Expect(Samples.Thrown(() => _ = list[1]) is ReferenceNotResolvedException);
        Expect(!new ReferenceList<string>().AsEnumerable().Any());
    }
}

[Id(typeof(AC_REFLIST_002_Query_Resolved_Items))]
public sealed class QueryResolvedItems : Contract<FEAT_REFERENCE_LIST>,
    IVerifies<REQ_007_Hold_References_In_Lists>
{
    public override void Verify(ExecutionScope scope)
    {
        Item ab = new("ab"), unresolvedSibling = new("ab"), abc = new("abc");
        var unresolved = Reference<Item>.Unresolved();
        var first = Reference<Item>.Resolved(ab);
        var list = new ReferenceList<Item>([first, unresolved, Reference<Item>.Resolved(abc)]);
        Expect(list.Any() && list.Any(item => item.Name == "abc") && !list.Any(item => item.Name == "x"));
        Expect(!new ReferenceList<Item>().Any() && !new ReferenceList<Item>([unresolved]).Any());
        // All is false as soon as one reference is unresolved, and true for an empty list.
        Expect(!list.All(item => item.Name.Length >= 2) && new ReferenceList<Item>().All(_ => false));
        Expect(new ReferenceList<Item>([first, Reference<Item>.Resolved(abc)]).All(item => item.Name.Length >= 2));
        Expect(list.Where(item => item.Name.Length > 2).SequenceEqual([abc]) && list.Select(item => item.Name.Length).SequenceEqual([2, 3]));
        // Items are found by identity: an equal item is another item.
        Expect(list.Contains(ab) && !list.Contains(unresolvedSibling));
        Expect(list.Contains(first) && !list.Contains(Reference<Item>.Resolved(ab)));
        // An index counts the unresolved references too.
        Expect(list.IndexOf(abc) == 2);
        Expect(Samples.Thrown(() => list.IndexOf(unresolvedSibling)) is InvalidOperationException { Message: "Item not found" });
    }
}

[Id(typeof(AC_REFLIST_003_Change_Items))]
public sealed class ChangeItems : Contract<FEAT_REFERENCE_LIST>,
    IVerifies<REQ_007_Hold_References_In_Lists>
{
    public override void Verify(ExecutionScope scope)
    {
        Item a = new("a"), b = new("b"), c = new("c"), d = new("d");
        var list = new ReferenceList<Item>();
        list.Add(Reference<Item>.Resolved(a));
        list.Add(b);
        list.Insert(0, c);
        Expect(list.AsEnumerable().SequenceEqual([c, a, b]));
        list[1] = d;
        Expect(list.AsEnumerable().SequenceEqual([c, d, b]));
        list.RemoveAt(0);
        Expect(list.Remove(b) && !list.Remove(a) && list.AsEnumerable().SequenceEqual([d]));
        list.Clear();
        Expect(list.Count == 0);
    }
}

// ---- Lists of builders ----

[Id(typeof(AC_BUILDERLIST_001_Add_Configured_Builders))]
public sealed class AddConfiguredBuilders : Contract<FEAT_BUILDER_LIST>,
    IVerifies<REQ_007_Hold_References_In_Lists>
{
    public override void Verify(ExecutionScope scope)
    {
        var list = new BuilderList<Item, ItemBuilder>();
        Expect(ReferenceEquals(list.New(builder => builder.WithName("first")).New(builder => builder.WithName("second")), list));
        Expect(list.Count == 2);
        var built = list.Select(builder => Samples.Wait(builder.BuildAsync()).ValueOrThrow().Resolved().Name);
        Expect(built.SequenceEqual(["first", "second"]));
    }
}

[Id(typeof(AC_BUILDERLIST_002_List_The_References))]
public sealed class ListTheReferences : Contract<FEAT_BUILDER_LIST>,
    IVerifies<REQ_007_Hold_References_In_Lists>
{
    public override void Verify(ExecutionScope scope)
    {
        var list = new BuilderList<Item, ItemBuilder>().New(builder => builder.WithName("a")).New(builder => builder.WithName("b"));
        var references = list.AsReferenceList();
        Expect(references.Count == 2 && !references.Any());
        Expect(list.All(builder => references.Contains(builder.Reference())));
        foreach (var builder in list) Samples.Wait(builder.BuildAsync());
        Expect(references.Select(item => item.Name).SequenceEqual(["a", "b"]));
    }
}

// ---- Dictionaries ----

[Id(typeof(AC_DICT_001_Collect_Entries))]
public sealed class CollectEntries : Contract<FEAT_DICTIONARY>,
    IVerifies<REQ_008_Compose_Collections>
{
    public override void Verify(ExecutionScope scope)
    {
        Expect(new DictionaryBuilder<string, int>().Build().Count == 0);
        var builder = new DictionaryBuilder<string, int>();
        Expect(ReferenceEquals(builder.With("a", 1).With("b", 2).With("a", 3), builder));
        var built = builder.Build();
        Expect(built.Count == 2 && built["a"] == 3 && built["b"] == 2);
    }
}

[Id(typeof(AC_DICT_002_Build_Nested_Values))]
public sealed class BuildNestedValues : Contract<FEAT_DICTIONARY>,
    IVerifies<REQ_008_Compose_Collections>
{
    public override void Verify(ExecutionScope scope)
    {
        var direct = new Item("direct");
        var builder = new DictionaryBuilder<string, Item, ItemBuilder>();
        Expect(ReferenceEquals(builder.With("value", direct), builder));
        Expect(ReferenceEquals(builder.With("configured", item => item.WithName("configured")), builder));
        Expect(ReferenceEquals(builder.With("builder", new ItemBuilder().WithName("builder")), builder));
        var built = Samples.Wait(builder.BuildAsync(new VisitedObjects()));
        Expect(built.Count == 3 && ReferenceEquals(built["value"], direct));
        Expect(built["configured"].Name == "configured" && built["builder"].Name == "builder");
        Expect(Samples.Wait(new DictionaryBuilder<string, Item, ItemBuilder>().BuildAsync(new VisitedObjects())).Count == 0);

        // The last entry of a key wins, whatever its kind.
        var overridden = Samples.Wait(new DictionaryBuilder<string, Item, ItemBuilder>()
            .With("a", item => item.WithName("built")).With("a", direct)
            .With("b", direct).With("b", item => item.WithName("built"))
            .With("c", direct).With("c", new ItemBuilder().WithName("builder"))
            .BuildAsync(new VisitedObjects()));
        Expect(ReferenceEquals(overridden["a"], direct) && overridden["b"].Name == "built" && overridden["c"].Name == "builder");
    }
}

[Id(typeof(AC_DICT_003_Build_Shared_Builders_Once))]
public sealed class BuildSharedDictionaryBuildersOnce : Contract<FEAT_DICTIONARY>,
    IVerifies<REQ_008_Compose_Collections>
{
    public override void Verify(ExecutionScope scope)
    {
        var shared = new ItemBuilder().WithName("shared");
        var built = Samples.Wait(new DictionaryBuilder<string, Item, ItemBuilder>().With("a", shared).With("b", shared)
            .BuildAsync(new VisitedObjects()));
        Expect(ReferenceEquals(built["a"], built["b"]) && shared.Instantiations == 1);
        // The value builders see the visited objects of the parent: one that the parent visited is not built again.
        var visited = new VisitedObjects();
        var pending = new ItemBuilder();
        visited.IsVisited(pending, pending);
        Expect(Samples.Thrown(() => Samples.Wait(new DictionaryBuilder<string, Item, ItemBuilder>().With("a", pending)
            .BuildAsync(visited))) is ReferenceNotResolvedException);
    }
}

[Id(typeof(AC_DICT_004_Fail_With_A_Value))]
public sealed class FailWithValue : Contract<FEAT_DICTIONARY>,
    IVerifies<REQ_008_Compose_Collections>
{
    public override void Verify(ExecutionScope scope) =>
        Expect(Samples.Thrown(() => Samples.Wait(new DictionaryBuilder<string, Item, ItemBuilder>()
            .With("a", item => item.Invalid()).BuildAsync(new VisitedObjects()))) is InvalidOperationException);
}

// ---- Lists built from builders ----

[Id(typeof(AC_LISTBUILDER_001_Put_Values_Before_Built_Items))]
public sealed class PutValuesBeforeBuiltItems : Contract<FEAT_LIST_BUILDER>,
    IVerifies<REQ_008_Compose_Collections>
{
    public override void Verify(ExecutionScope scope)
    {
        Item a = new("a"), b = new("b");
        var builder = new ListBuilder<Item, ItemBuilder>();
        Expect(ReferenceEquals(builder.Add(item => item.WithName("c")), builder));
        Expect(ReferenceEquals(builder.Add(a), builder));
        Expect(ReferenceEquals(builder.Add(new ItemBuilder().WithName("d")), builder));
        builder.Add(b);
        var built = Samples.Wait(builder.BuildAsync(new VisitedObjects()));
        Expect(built.Select(item => item.Name).SequenceEqual(["a", "b", "c", "d"]));
        Expect(ReferenceEquals(built[0], a) && ReferenceEquals(built[1], b));
        Expect(Samples.Wait(new ListBuilder<Item, ItemBuilder>().BuildAsync(new VisitedObjects())).Count == 0);
    }
}

[Id(typeof(AC_LISTBUILDER_002_Build_Shared_Builders_Once))]
public sealed class BuildSharedListBuildersOnce : Contract<FEAT_LIST_BUILDER>,
    IVerifies<REQ_008_Compose_Collections>
{
    public override void Verify(ExecutionScope scope)
    {
        var shared = new ItemBuilder().WithName("shared");
        var built = Samples.Wait(new ListBuilder<Item, ItemBuilder>().Add(shared).Add(shared).BuildAsync(new VisitedObjects()));
        Expect(built.Count == 2 && ReferenceEquals(built[0], built[1]) && shared.Instantiations == 1);
        var visited = new VisitedObjects();
        var pending = new ItemBuilder();
        visited.IsVisited(pending, pending);
        Expect(Samples.Thrown(() => Samples.Wait(new ListBuilder<Item, ItemBuilder>().Add(pending).BuildAsync(visited)))
            is ReferenceNotResolvedException);
    }
}

[Id(typeof(AC_LISTBUILDER_003_Fail_With_An_Item))]
public sealed class FailWithItem : Contract<FEAT_LIST_BUILDER>,
    IVerifies<REQ_008_Compose_Collections>
{
    public override void Verify(ExecutionScope scope) =>
        Expect(Samples.Thrown(() => Samples.Wait(new ListBuilder<Item, ItemBuilder>()
            .Add(item => item.Invalid()).BuildAsync(new VisitedObjects()))) is InvalidOperationException);
}

// ---- Generated builders ----

[Id(typeof(AC_GEN_001_Set_Properties))]
public sealed class SetProperties : Contract<FEAT_GENERATE>,
    IVerifies<REQ_009_Generate_Builders>
{
    public override void Verify(ExecutionScope scope)
    {
        var builder = new ProductBuilder();
        Expect(ReferenceEquals(builder.WithName("Pen").WithPrice(3), builder));
        var product = Samples.Wait(builder.BuildAsync()).ValueOrThrow().Resolved();
        Expect(product is { Name: "Pen", Price: 3, Tags: null, Scores: null });
        Expect(Samples.Wait(new ProductBuilder().BuildAsync()).ValueOrThrow().Resolved() is { Name: null, Price: null });
    }
}

[Id(typeof(AC_GEN_002_Accumulate_Items))]
public sealed class AccumulateItems : Contract<FEAT_GENERATE>,
    IVerifies<REQ_009_Generate_Builders>
{
    public override void Verify(ExecutionScope scope)
    {
        var product = Samples.Wait(new ProductBuilder().WithTag("new").WithTag("sale")
            .WithScore("math", 1).WithScore("art", 2).WithScore("math", 3).BuildAsync()).ValueOrThrow().Resolved();
        Expect(product.Tags!.SequenceEqual(["new", "sale"]));
        Expect(product.Scores!.Count == 2 && product.Scores["math"] == 3 && product.Scores["art"] == 2);

        List<string> tags = ["kept"];
        Dictionary<string, int> scores = new() { ["kept"] = 1 };
        var given = Samples.Wait(new ProductBuilder().WithTags(tags).WithScores(scores).BuildAsync()).ValueOrThrow().Resolved();
        Expect(ReferenceEquals(given.Tags, tags) && ReferenceEquals(given.Scores, scores));
        var configured = Samples.Wait(new ProductBuilder().WithScores(entries => entries.With("x", 9)).BuildAsync()).ValueOrThrow().Resolved();
        Expect(configured.Scores!.Count == 1 && configured.Scores["x"] == 9);
    }
}

[Id(typeof(AC_GEN_003_Build_Nested_Items))]
public sealed class BuildNestedItems : Contract<FEAT_GENERATE>,
    IVerifies<REQ_009_Generate_Builders>
{
    public override void Verify(ExecutionScope scope)
    {
        var given = new OrderLine { Sku = "GIVEN", Quantity = 5 };
        var order = Samples.Wait(new OrderBuilder()
            .WithLine(line => line.WithSku("A").WithQuantity(1))
            .WithLine(given)
            .WithExtra("gift", line => line.WithSku("G"))
            .BuildAsync()).ValueOrThrow().Resolved();
        // The given lines come before the built ones.
        Expect(order.Lines!.Select(line => line.Sku).SequenceEqual(["GIVEN", "A"]) && ReferenceEquals(order.Lines![0], given));
        Expect(order.Extras!.Count == 1 && order.Extras["gift"].Sku == "G");

        // A bulk configuration replaces the lines added before it.
        var replaced = Samples.Wait(new OrderBuilder()
            .WithLine(line => line.WithSku("dropped"))
            .WithLines(lines => lines.Add(line => line.WithSku("X")).Add(new OrderLine { Sku = "Y" }))
            .WithExtras(extras => extras.With("k", new OrderLine { Sku = "K" }))
            .BuildAsync()).ValueOrThrow().Resolved();
        Expect(replaced.Lines!.Select(line => line.Sku).SequenceEqual(["Y", "X"]) && replaced.Extras!["k"].Sku == "K");

        List<OrderLine> lines = [given];
        Expect(ReferenceEquals(Samples.Wait(new OrderBuilder().WithLines(lines).BuildAsync()).ValueOrThrow().Resolved().Lines, lines));
    }
}

[Id(typeof(AC_GEN_004_Validate_Properties))]
public sealed class ValidateProperties : Contract<FEAT_GENERATE>,
    IVerifies<REQ_009_Generate_Builders>
{
    public override void Verify(ExecutionScope scope)
    {
        var built = Samples.Wait(new StrictProductBuilder().WithPrice(-1).BuildAsync());
        Expect(built.IsFailure);
        Expect(Samples.Same(Samples.Messages(built.ValidationResult!), "Name is required.", "Price is negative.", "Prices start at 0."));
        // A member is named by the generated builder, whatever subclass validates it.
        var type = typeof(ProductBuilder).FullName;
        Expect(Samples.Same(Samples.Members(built.ValidationResult!), $"{type}.Name", $"{type}.Price"));
        Expect(Samples.Wait(new StrictProductBuilder().WithName("Pen").WithPrice(0).BuildAsync()).IsSuccess);
    }
}

[Id(typeof(AC_GEN_005_Validate_Items))]
public sealed class ValidateItems : Contract<FEAT_GENERATE>,
    IVerifies<REQ_009_Generate_Builders>
{
    public override void Verify(ExecutionScope scope)
    {
        var built = Samples.Wait(new StrictProductBuilder().WithName("Pen").WithTag("a").WithTag("").WithTag("b").WithTag("").BuildAsync());
        var type = typeof(ProductBuilder).FullName;
        Expect(built.IsFailure && Samples.Same(Samples.Members(built.ValidationResult!), $"{type}.Tags[1]", $"{type}.Tags[3]"));
        Expect(Samples.Same(Samples.Messages(built.ValidationResult!), "Tag 1 is empty.", "Tag 3 is empty."));
    }
}

[Id(typeof(AC_GEN_006_Instantiate_With_A_Constructor))]
public sealed class InstantiateWithConstructor : Contract<FEAT_GENERATE>,
    IVerifies<REQ_009_Generate_Builders>
{
    public override void Verify(ExecutionScope scope) =>
        Expect(Samples.Wait(new PointBuilder().WithX(1).WithY(2).BuildAsync()).ValueOrThrow().Resolved()
            is { X: 1, Y: 2, MadeByConstructor: true });
}

[Id(typeof(AC_GEN_007_Instantiate_With_A_Factory))]
public sealed class InstantiateWithFactory : Contract<FEAT_GENERATE>,
    IVerifies<REQ_009_Generate_Builders>
{
    public override void Verify(ExecutionScope scope) =>
        Expect(Samples.Wait(new MoneyBuilder().WithAmount(9.5m).WithCurrency("EUR").BuildAsync()).ValueOrThrow().Resolved()
            is { Amount: 9.5m, Currency: "EUR", MadeByFactory: true });
}

[Id(typeof(AC_GEN_008_Instantiate_Custom))]
public sealed class InstantiateCustom : Contract<FEAT_GENERATE>,
    IVerifies<REQ_009_Generate_Builders>
{
    public override void Verify(ExecutionScope scope)
    {
        Expect(typeof(LabelBuilder).IsAbstract);
        Expect(Samples.Wait(new UpperLabelBuilder().WithText("hello").BuildAsync()).ValueOrThrow().Resolved() is { Text: "HELLO" });
    }
}

[Id(typeof(AC_GEN_009_Fail_With_The_Declared_Exception))]
public sealed class FailWithDeclaredException : Contract<FEAT_GENERATE>,
    IVerifies<REQ_009_Generate_Builders>
{
    public override void Verify(ExecutionScope scope)
    {
        var failed = Samples.Wait(new StrictAccountBuilder().BuildAsync(CancellationToken.None));
        Expect(failed.IsFailure && failed.Error is { Message: "Owner is required." });
        var built = Samples.Wait(new StrictAccountBuilder().WithOwner("Ada").BuildAsync(CancellationToken.None));
        Expect(built.IsSuccess && built.ValueOrThrow().Owner == "Ada");
    }
}
