using System.Linq.Expressions;
using System.Reflection;
using System.Text.RegularExpressions;

namespace RaC.Sdk;

public abstract class Specification : IRacId
{
    public abstract Type Subject { get; }
    public abstract IReadOnlyList<Operation> Operations { get; }
    public virtual IReadOnlyList<ExecutionScope> Scopes(DateOnly date) =>
        [FeatureContext.Create("default", "local", date)];

    /// <summary>
    /// The names that the other languages give to types and members of the product, where the C# name cannot serve:
    /// three types named Result, which differ only in their type parameters, or an interface member that clashes with a
    /// member of a class in languages without explicit implementations. A type of another product that this one uses is
    /// named here too, as that product's specification names it.
    /// </summary>
    public virtual IReadOnlyList<NeutralName> Names => [];
}

/// <summary>The name that every language other than C# gives to a type or a member.</summary>
/// <param name="Member">A type, as typeof(Result&lt;&gt;), or a method, which <see cref="Of(LambdaExpression, string)"/> finds.</param>
public sealed record NeutralName(MemberInfo Member, string Name)
{
    private static readonly Regex Pattern = new("^[A-Z][A-Za-z0-9]*$");

    /// <summary>A name for a type. A generic type is given by its definition, as typeof(Result&lt;&gt;).</summary>
    public static NeutralName Of(Type type, string name) =>
        new(type.IsGenericType ? type.GetGenericTypeDefinition() : type, Checked(name));

    /// <summary>
    /// A name for the method that a call names, such as (IBuilder&lt;int, Exception&gt; b) =&gt; b.Reference(). The name
    /// holds the method as its generic type and its generic method declare it, whatever arguments the call gives.
    /// </summary>
    public static NeutralName Of(LambdaExpression call, string name) => call.Body is MethodCallExpression method
        ? new(Definition(method.Method), Checked(name))
        : throw new ArgumentException("Expected a method call.", nameof(call));

    private static MethodInfo Definition(MethodInfo method)
    {
        if (method.IsGenericMethod) method = method.GetGenericMethodDefinition();
        var type = method.DeclaringType!;
        if (!type.IsGenericType || type.IsGenericTypeDefinition) return method;
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        return type.GetGenericTypeDefinition().GetMethods(all).Single(candidate => candidate.MetadataToken == method.MetadataToken);
    }

    private static string Checked(string name) => Pattern.IsMatch(name) ? name
        : throw new ArgumentException($"'{name}' is not a name in Pascal case.", nameof(name));
}

public abstract record Precondition(string Statement) : IRacId;

// Read the method symbol without invoking the product or supplying dummy parameter values.
public sealed class Operation
{
    private static readonly Regex Name = new("^[A-Z][A-Z0-9]*(-[A-Z0-9]+)*$");

    private Operation(MethodInfo method, Precondition[] preconditions)
    {
        Method = method;
        Preconditions = Array.AsReadOnly(preconditions);
    }

    public MethodInfo Method { get; }
    private readonly HashSet<Type> features = [];
    private string? name;
    public IReadOnlySet<Type> Features => features;
    public Operation For<TFeature>() where TFeature : Feature
    {
        features.Add(typeof(TFeature));
        return this;
    }
    public IReadOnlyList<Precondition> Preconditions { get; }

    /// <summary>OP- and the name of the method in capitals, such as OP-MAP-ASYNC, or the name that <see cref="Named"/> gave.</summary>
    public string Id => "OP-" + (name ?? Regex.Replace(Method.Name, "(?<=[a-z0-9])(?=[A-Z])", "-").ToUpperInvariant());

    /// <summary>
    /// Names the operation, such as MAP-TYPED, which gives OP-MAP-TYPED. Overloads need it, because each operation has an
    /// ID of its own.
    /// </summary>
    public Operation Named(string id)
    {
        if (!Name.IsMatch(id)) throw new ArgumentException($"'{id}' is not an operation name, such as MAP-TYPED.", nameof(id));
        name = id;
        return this;
    }

    public static Operation Bind(LambdaExpression call, params Precondition[] preconditions)
    {
        if (call.Body is not MethodCallExpression method)
            throw new ArgumentException("Expected a method call.", nameof(call));
        return new Operation(method.Method, preconditions);
    }
}
