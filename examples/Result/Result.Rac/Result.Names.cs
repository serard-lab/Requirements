using System.ComponentModel.DataAnnotations;
using Result.CSharp;
using RaC.Sdk;
using PlainResult = global::Result.CSharp.Result;

namespace Result.Rac;

/// <summary>
/// The names that the other languages give to the types and methods of Result.CSharp: three types are named Result in
/// C#, which differ only in their type parameters, and overloads need a name each. The specification of a product that uses Result includes this file, so both
/// agree. It is internal, so that each specification that compiles it keeps its own copy.
/// </summary>
internal static class ResultNames
{
    public static IReadOnlyList<NeutralName> All { get; } =
    [
        NeutralName.Of(typeof(Result<>), "ValidatedResult"),
        NeutralName.Of(typeof(Result<,>), "TypedResult"),
        // DataAnnotations is .NET's: Result's package declares the type that stands for it in the other languages.
        NeutralName.Of(typeof(ValidationResult), "ValidationError"),
        // Combine for 2 to 7 results.
        NeutralName.Of((Result<int> a, Result<int> b) => PlainResult.Combine(a, b), "Combine2"),
        NeutralName.Of((Result<int> a, Result<int> b, Result<int> c) => PlainResult.Combine(a, b, c), "Combine3"),
        NeutralName.Of((Result<int> a, Result<int> b, Result<int> c, Result<int> d) => PlainResult.Combine(a, b, c, d), "Combine4"),
        NeutralName.Of((Result<int> a, Result<int> b, Result<int> c, Result<int> d, Result<int> e) => PlainResult.Combine(a, b, c, d, e), "Combine5"),
        NeutralName.Of((Result<int> a, Result<int> b, Result<int> c, Result<int> d, Result<int> e, Result<int> f) =>
            PlainResult.Combine(a, b, c, d, e, f), "Combine6"),
        NeutralName.Of((Result<int> a, Result<int> b, Result<int> c, Result<int> d, Result<int> e, Result<int> f, Result<int> g) =>
            PlainResult.Combine(a, b, c, d, e, f, g), "Combine7"),
        // The error of Ensure, from the value.
        NeutralName.Of((Result<int> r, Func<int, bool> p, Func<int, ValidationResult> e) => r.Ensure(p, e), "EnsureFromValue"),
        // A pending result, with a mapper or a binder that is async too: it is awaited.
        NeutralName.Of((Task<Result<int>> t, Func<int, Task<int>> f) => t.MapAsync(f), "MapAwaitAsync"),
        NeutralName.Of((Task<Result<int>> t, Func<int, Task<Result<int>>> f) => t.BindAsync(f), "BindAwaitAsync"),
        NeutralName.Of((Task<Result<int, string>> t, Func<int, Task<int>> f) => t.MapAsync(f), "MapAwaitAsync"),
        NeutralName.Of((Task<Result<int, string>> t, Func<int, Task<Result<int, string>>> f) => t.BindAsync(f), "BindAwaitAsync")
    ];
}
