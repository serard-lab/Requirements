namespace RaC.Interchange.ReqIF;

public enum DifferenceKind
{
    /// <summary>Only the file changed the field since it was agreed: a proposal for the owner of the requirement.</summary>
    Proposal,

    /// <summary>Only RaC changed it since: the file is older than what RaC holds. Exporting again brings the file up to date.</summary>
    OutOfSync,

    /// <summary>RaC and the file both changed the field, each its own way.</summary>
    Conflict,

    /// <summary>The file holds an object that RaC does not know: a tool created it.</summary>
    Added,

    /// <summary>The file no longer holds an object that RaC holds and that was agreed.</summary>
    Removed
}

/// <summary>One difference between a ReqIF file and what RaC holds, told against what they last agreed on.</summary>
/// <param name="Id">The ID of the object, or its ReqIF IDENTIFIER for an object without a ForeignID.</param>
public sealed record ReqifDifference(DifferenceKind Kind, string Id, ObjectRole Role)
{
    /// <summary>The field, or null when the whole object is added or removed.</summary>
    public string? Field { get; init; }

    public string? Agreed { get; init; }
    public string? Current { get; init; }
    public string? Observed { get; init; }

    /// <summary>For an object that is added, the object as the file holds it; for one that is removed, as RaC holds it.</summary>
    public RequirementObject? Object { get; init; }

    public string KindName => Kind == DifferenceKind.OutOfSync ? "out-of-sync" : Kind.ToString().ToLowerInvariant();

    public override string ToString() => Field == null ? $"{KindName} {Id}" : $"{KindName} {Id}.{Field}: '{Current}' -> '{Observed}'";
}

/// <summary>
/// The three-way comparison of §4 of PLAN.RAC.MODELING.md, for requirements: what was agreed, what RaC holds now, and
/// what a ReqIF file holds. A value that the file and RaC agree on is no difference, whatever was agreed. A field that
/// the file does not state is not read, and is no difference either; a relation that it does not hold is absent.
/// </summary>
public static class ReqifComparison
{
    /// <param name="agreed">What was last agreed: the document that RaC exported, or that an apply accepted. Null when
    /// nothing was agreed yet: RaC is then taken as agreed, and every difference that the file makes is a proposal.</param>
    public static IReadOnlyList<ReqifDifference> Compare(RequirementDocument? agreed, RequirementDocument current, ReqifContent observed)
    {
        var differences = new List<ReqifDifference>();
        var file = observed.Document ?? throw new ArgumentException("The file was not read: its diagnostics say why.", nameof(observed));
        var agreedObjects = agreed?.Objects.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var observedObjects = file.Objects.ToDictionary(item => item.Id, StringComparer.Ordinal);

        foreach (var held in current.Objects)
        {
            RequirementObject? before = null;
            var known = agreedObjects == null || agreedObjects.TryGetValue(held.Id, out before);
            if (!observedObjects.TryGetValue(held.Id, out var seen))
            {
                differences.Add(new(known ? DifferenceKind.Removed : DifferenceKind.OutOfSync, held.Id, held.Role) { Object = held });
                continue;
            }
            before ??= held;
            var fields = held.Fields.Keys.Concat(seen.Fields.Keys).Concat(before.Fields.Keys).Where(field => RequirementField.IsRelation(field) || seen.Fields.ContainsKey(field))
                .Distinct(StringComparer.Ordinal).OrderBy(Order).ThenBy(field => field, StringComparer.Ordinal);
            foreach (var field in fields)
            {
                var relation = RequirementField.IsRelation(field);
                string? Value(RequirementObject item) => item[field] ?? (relation ? "" : null);
                var (was, now, there) = (Value(before), Value(held), Value(seen));
                if (Same(now, there)) continue;
                var kind = Same(was, now) ? DifferenceKind.Proposal : Same(was, there) ? DifferenceKind.OutOfSync : DifferenceKind.Conflict;
                differences.Add(new(kind, held.Id, held.Role) { Field = field, Agreed = was, Current = now, Observed = there });
            }
        }
        var currentIds = current.Objects.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var seen in file.Objects.Where(item => !currentIds.Contains(item.Id)))
            differences.Add(new(agreedObjects?.ContainsKey(seen.Id) == true ? DifferenceKind.OutOfSync : DifferenceKind.Added, seen.Id, seen.Role) { Object = seen });
        foreach (var created in observed.Unidentified)
            differences.Add(new(DifferenceKind.Added, created.Id, created.Role) { Object = created });
        return differences;
    }

    /// <summary>
    /// What RaC and a file agree on once the proposals that were applied hold: each field that RaC and the file give
    /// the same value now has that value, and every other one keeps what was agreed before, so that a difference that
    /// stays is told the same way next time. The objects are those that were agreed and that one side still holds, and
    /// those that both hold; an object that only the file holds stays new.
    /// </summary>
    /// <param name="agreed">What was agreed before, or null when nothing was: RaC is then taken as agreed.</param>
    /// <param name="current">What RaC holds once the proposals are applied.</param>
    public static RequirementDocument Agree(RequirementDocument? agreed, RequirementDocument current, ReqifContent observed)
    {
        var file = observed.Document ?? throw new ArgumentException("The file was not read: its diagnostics say why.", nameof(observed));
        var before = agreed?.Objects.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var seenObjects = file.Objects.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var objects = new List<RequirementObject>();
        foreach (var held in current.Objects)
        {
            RequirementObject? was = null;
            var known = before == null || before.TryGetValue(held.Id, out was);
            if (!seenObjects.TryGetValue(held.Id, out var seen))
            {
                // The file removed it: it stays agreed, and removed. One that RaC added since stays out of sync.
                if (known) objects.Add(was ?? held);
                continue;
            }
            was ??= held;
            var fields = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var field in held.Fields.Keys.Concat(seen.Fields.Keys).Concat(was.Fields.Keys).Distinct(StringComparer.Ordinal))
            {
                var relation = RequirementField.IsRelation(field);
                string? Value(RequirementObject item) => item[field] ?? (relation ? "" : null);
                var agreedNow = (relation || seen.Fields.ContainsKey(field)) && Same(Value(held), Value(seen));
                if ((agreedNow ? held[field] : was[field]) is { } value && (value.Length > 0 || !relation)) fields[field] = value;
            }
            objects.Add(held with { Fields = fields, Location = null });
        }
        var currentIds = current.Objects.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        // RaC removed it, and the file still holds it: it stays agreed, and out of sync.
        objects.AddRange((agreed?.Objects ?? []).Where(item => !currentIds.Contains(item.Id) && seenObjects.ContainsKey(item.Id)));
        return new() { Title = current.Title, Origin = current.Origin, Objects = [.. objects.OrderBy(item => item.Id, StringComparer.Ordinal)] };
    }

    /// <summary>Whether two values are the same once their white space is normalized. An absent value is an empty one.</summary>
    public static bool Same(string? left, string? right) => RequirementField.Normalize(left ?? "") == RequirementField.Normalize(right ?? "");

    private static readonly Dictionary<string, int> Orders = RequirementField.All.Select((field, index) => (field, index)).ToDictionary(pair => pair.field, pair => pair.index, StringComparer.Ordinal);

    private static int Order(string field) => Orders.GetValueOrDefault(field, int.MaxValue);
}
