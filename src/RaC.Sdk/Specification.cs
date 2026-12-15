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
}

public abstract record Precondition(string Statement) : IRacId;

// Read the method symbol without invoking the product or supplying dummy parameter values.
public sealed class Operation
{
    private Operation(MethodInfo method, Precondition[] preconditions)
    {
        Method = method;
        Preconditions = Array.AsReadOnly(preconditions);
    }

    public MethodInfo Method { get; }
    private readonly HashSet<Type> features = [];
    public IReadOnlySet<Type> Features => features;
    public Operation For<TFeature>() where TFeature : Feature
    {
        features.Add(typeof(TFeature));
        return this;
    }
    public IReadOnlyList<Precondition> Preconditions { get; }
    public string Id => "OP-" + Regex.Replace(Method.Name, "(?<=[a-z0-9])(?=[A-Z])", "-").ToUpperInvariant();

    public static Operation Bind(LambdaExpression call, params Precondition[] preconditions)
    {
        if (call.Body is not MethodCallExpression method)
            throw new ArgumentException("Expected a method call.", nameof(call));
        return new Operation(method.Method, preconditions);
    }
}
