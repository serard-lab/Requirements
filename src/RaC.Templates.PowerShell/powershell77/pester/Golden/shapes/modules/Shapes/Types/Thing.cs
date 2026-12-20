namespace Shapes.PowerShell;

public sealed class Thing<T> : INamed<T>
{
    public Thing(T item) => throw new NotImplementedException();
    public Thing(T item, long size, double? ratio) => throw new NotImplementedException();
    public T Item => throw new NotImplementedException();
    public T? Last => throw new NotImplementedException();
    public long Size { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
    public string Name => throw new NotImplementedException();
    public string? Nick { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }
    public void Rename(string name) => throw new NotImplementedException();
    public IReadOnlyList<T> Visit(Func<T, bool> each) => throw new NotImplementedException();
    public T? Find(string name) => throw new NotImplementedException();
    public IReadOnlyList<string?>? Find(Func<T, string?> key, Action done) => throw new NotImplementedException();
    public IEvent? Send(IMessage message) => throw new NotImplementedException("Not implemented: SHAPES:OP-SEND");
    public ITagged Link(ITagged other, Color type) => throw new NotImplementedException();
    public static Options Make<U>(U first, IReadOnlyList<U?> all) => throw new NotImplementedException();
}
