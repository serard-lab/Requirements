namespace Library.PowerShell;

public sealed class Grid
{
    public string this[int row, int column] { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
    public bool TryFind(string name, out int position) => throw new NotImplementedException();
    public IEnumerator<int> Positions() => throw new NotImplementedException();
    public IEnumerable<(string, int?)> Pairs() => throw new NotImplementedException();
    public global::System.ComponentModel.DataAnnotations.ValidationResult Validate(Type kind) => throw new NotImplementedException();
}
