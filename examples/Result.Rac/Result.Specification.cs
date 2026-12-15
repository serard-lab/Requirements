using Result.CSharp;
using RaC.Sdk;

namespace Result.Rac;

[Spec("0.1.0", Style.Simple, Assurance.Standard)]
public sealed class ResultSpecification : Specification
{
    public override Type Subject => typeof(Result<,>);
    public override IReadOnlyList<Operation> Operations =>
    [
        Operation.Bind((Result<int, string> r, Func<int, int> f) => r.Map(f),
            new PRE_PURE_CALLBACK(), new PRE_NO_NULL()).For<FEAT_MAP>()
    ];
}

public sealed record PRE_PURE_CALLBACK() : Precondition("The callback is total and deterministic on exercised values.");
public sealed record PRE_NO_NULL() : Precondition("Inputs and callback outputs exclude null.");

internal static class Samples
{
    public static T Of<T>(int number = 42)
    {
        if (typeof(T) == typeof(int)) return (T)(object)number;
        if (typeof(T) == typeof(string)) return (T)(object)$"value-{number}";
        throw new NotSupportedException($"No sample for {typeof(T)}.");
    }
}

public sealed class FEAT_MAP : Feature,
    ISatisfies<REQ_001_Preserve_Business_Errors>,
    ISatisfies<REQ_002_Limit_Map_Side_Effects>,
    ISatisfies<REQ_003_Transform_Success_Values>
{
    public override string Title => "Transform the success value";
}

[Id(typeof(AC_MAP_001_Transform_Success))]
public sealed class TransformValue<
    [Domain(typeof(int), typeof(string))] T,
    [Domain(typeof(int), typeof(string))] U,
    [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_MAP>,
    IVerifies<REQ_003_Transform_Success_Values>
{
    public override void Verify(ExecutionScope scope)
    {
        var x = Samples.Of<T>();
        var expected = Samples.Of<U>(84);
        var actual = Result<T, E>.Ok(x).Map(_ => expected);
        Expect(actual.IsOk && EqualityComparer<U>.Default.Equals(actual.Value, expected));
    }
}

[Id(typeof(AC_MAP_002_Keep_Original_Error))]
public sealed class KeepError<
    [Domain(typeof(int), typeof(string))] T,
    [Domain(typeof(int), typeof(string))] U,
    [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_MAP>,
    IVerifies<REQ_001_Preserve_Business_Errors>
{
    public override void Verify(ExecutionScope scope)
    {
        var error = Samples.Of<E>();
        var actual = Result<T, E>.Err(error).Map(_ => Samples.Of<U>());
        Expect(!actual.IsOk && EqualityComparer<E>.Default.Equals(actual.Error, error));
    }
}

[Id(typeof(AC_MAP_003_Skip_Callback_On_Error))]
public sealed class SkipCallback<
    [Domain(typeof(int), typeof(string))] T,
    [Domain(typeof(int), typeof(string))] U,
    [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_MAP>,
    IVerifies<REQ_002_Limit_Map_Side_Effects>
{
    public override void Verify(ExecutionScope scope)
    {
        var calls = 0;
        _ = Result<T, E>.Err(Samples.Of<E>()).Map(_ =>
        {
            calls++;
            return Samples.Of<U>();
        });
        Expect(calls == 0);
    }
}

[Id(typeof(AC_MAP_004_Call_Once_On_Success))]
public sealed class CallOnce<
    [Domain(typeof(int), typeof(string))] T,
    [Domain(typeof(int), typeof(string))] U,
    [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_MAP>,
    IVerifies<REQ_002_Limit_Map_Side_Effects>
{
    public override void Verify(ExecutionScope scope)
    {
        var x = Samples.Of<T>();
        var calls = new List<T>();
        _ = Result<T, E>.Ok(x).Map(input =>
        {
            calls.Add(input);
            return Samples.Of<U>();
        });
        Expect(calls.SequenceEqual([x]));
    }
}

[Id(typeof(AC_MAP_005_Preserve_Input))]
public sealed class KeepInput<
    [Domain(typeof(int), typeof(string))] T,
    [Domain(typeof(int), typeof(string))] U,
    [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_MAP>,
    IVerifies<REQ_002_Limit_Map_Side_Effects>
{
    public override void Verify(ExecutionScope scope)
    {
        var ok = Result<T, E>.Ok(Samples.Of<T>());
        var err = Result<T, E>.Err(Samples.Of<E>());
        var beforeOk = ok with { };
        var beforeErr = err with { };
        _ = ok.Map(_ => Samples.Of<U>());
        _ = err.Map(_ => Samples.Of<U>());
        Expect(ok == beforeOk && err == beforeErr);
    }
}

[Id(typeof(AC_MAP_006_Preserve_Composition))]
public sealed class Compose<
    [Domain(typeof(int), typeof(string))] T,
    [Domain(typeof(int), typeof(string))] U,
    [Domain(typeof(int), typeof(string))] E,
    [Domain(typeof(int), typeof(string))] V> : Invariant<FEAT_MAP>,
    IVerifies<REQ_003_Transform_Success_Values>
{
    public override void Verify(ExecutionScope scope)
    {
        U F(T x) => Samples.Of<U>(x!.ToString()!.Length + 1);
        V G(U y) => Samples.Of<V>(y!.ToString()!.Length + 2);
        foreach (var r in new[] { Result<T, E>.Ok(Samples.Of<T>()), Result<T, E>.Err(Samples.Of<E>()) })
            Expect(r.Map(F).Map(G) == r.Map(x => G(F(x))));
    }
}
