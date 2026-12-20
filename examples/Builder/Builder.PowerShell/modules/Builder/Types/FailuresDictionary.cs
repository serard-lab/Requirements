namespace Builder.PowerShell;

/// <summary>The failures of builds, by member.</summary>
public class FailuresDictionary : Dictionary<MemberName, List<Exception>>
{
    public FailuresDictionary() : base() { }

    public FailuresDictionary(IDictionary<MemberName, List<Exception>> dictionary) : base(dictionary) { }

    public FailuresDictionary(IEqualityComparer<MemberName> comparer) : base(comparer) { }

    public FailuresDictionary(int capacity) : base(capacity) { }

    public FailuresDictionary(IDictionary<MemberName, List<Exception>> dictionary, IEqualityComparer<MemberName> comparer) : base(dictionary, comparer) { }

    public FailuresDictionary(int capacity, IEqualityComparer<MemberName> comparer) : base(capacity, comparer) { }
}
