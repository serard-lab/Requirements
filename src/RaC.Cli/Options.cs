/// <summary>Takes options out of the arguments. Whatever is left at the end is a mistake.</summary>
internal sealed class Options(string[] arguments)
{
    private readonly List<string> rest = [.. arguments];

    public bool Flag(string name) => rest.Remove(name);

    public string? Value(string name)
    {
        var values = Values(name);
        return values.Count <= 1 ? values.FirstOrDefault() : throw new ArgumentException($"{name} is given more than once.");
    }

    public List<string> Values(string name)
    {
        var values = new List<string>();
        for (int at; (at = rest.IndexOf(name)) >= 0; rest.RemoveRange(at, 2))
            values.Add(at + 1 < rest.Count && !rest[at + 1].StartsWith("--", StringComparison.Ordinal) ? rest[at + 1] : throw new ArgumentException($"{name} needs a value."));
        return values;
    }

    public string? Word()
    {
        if (rest.Count == 0) return null;
        var word = rest[0];
        rest.RemoveAt(0);
        return word;
    }

    public void End()
    {
        if (rest.Count > 0) throw new ArgumentException($"Unexpected argument '{rest[0]}'. See rac --help.");
    }
}
