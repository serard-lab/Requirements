using System.Text.RegularExpressions;

namespace RaC.Sdk;

public enum Style { Simple, Business, Industrial }
public enum Assurance { Basic, Standard, High, Critical }
public enum Lifecycle { Active, Proposed, Deprecated, Retired }

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SpecAttribute(string version, Style style, Assurance assurance) : Attribute
{
    public string Version => version;
    public Style Style => style;
    public Assurance Assurance => assurance;
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
public sealed class IdAttribute(Type value) : Attribute
{
    public Type Value => value;
}

public interface IRacId;

public abstract record AcceptanceId(string Why, string When, string Where, string How) : IRacId;

public static class RacId
{
    public static string Format(Type marker)
    {
        if (!marker.IsSealed || !marker.IsClass || marker.IsGenericType ||
            !typeof(IRacId).IsAssignableFrom(marker))
            throw new ArgumentException("Expected a sealed, non-generic RaC ID marker.", nameof(marker));

        if (typeof(Specification).IsAssignableFrom(marker) && marker.Name.EndsWith(nameof(Specification), StringComparison.Ordinal))
            return marker.Name[..^nameof(Specification).Length].ToUpperInvariant();

        var pattern = marker.IsSubclassOf(typeof(Requirement)) ? @"REQ_[0-9]+"
            : marker.IsSubclassOf(typeof(AcceptanceId)) ? @"AC_[A-Z0-9]+_[0-9]+"
            : null;
        if (pattern is null)
            return marker.Name.Replace('_', '-');

        var match = Regex.Match(marker.Name, $@"^({pattern})_[A-Za-z][A-Za-z0-9]*(?:_[A-Za-z0-9]+)*$");
        if (!match.Success)
            throw new ArgumentException($"Expected a numbered ID and descriptive suffix on {marker.Name}.", nameof(marker));
        return match.Groups[1].Value.Replace('_', '-');
    }
}

public abstract class Feature : IRacId { public abstract string Title { get; } }
public interface ISatisfies<T> where T : Requirement;
public interface IVerifies<T> where T : Requirement;
public interface IRefines<T> where T : Requirement;
public interface IDerivedFrom<T> where T : Requirement;
public interface IRequires<T> where T : Feature;
public interface IRequiresRequirement<T> where T : Requirement;
public interface IPartOf<T> where T : Requirement;
public interface IConflictsWith<T> where T : Requirement;
public interface ISupersedes<T> where T : Requirement;
public interface IExcludes<T> where T : IRacId;
public interface IConstrains<T> where T : IRacId;
public interface IDependsOn<T> where T : IRacId;
public interface IAddresses<T> where T : Risk;
public abstract class Risk : IRacId;
public interface IControlledBy<T> where T : Toggle;
public interface IWhenEnabled<T> where T : Toggle;
public interface IWhenDisabled<T> where T : Toggle;

public abstract class Toggle
{
    public abstract string Key { get; }
    public abstract bool Default { get; }
    public abstract DateOnly Expires { get; }
}

public abstract class Record : IRacId { public abstract string Path { get; } }
public abstract class Design : Record;
public abstract class Inspection : Record;

public abstract class Criterion;
public abstract class Criterion<TFeature> : Criterion where TFeature : Feature;

public interface IAcceptanceCheck
{
    void Verify(ExecutionScope scope);
}

public abstract class ExecutableCriterion<F> : Criterion<F>, IAcceptanceCheck where F : Feature
{
    public abstract void Verify(ExecutionScope scope);

    protected static void Expect(bool condition,
        [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition) throw new InvalidOperationException($"Failed expectation: {expression}");
    }
}

public abstract class Contract<F> : ExecutableCriterion<F> where F : Feature;
public abstract class Invariant<F> : ExecutableCriterion<F> where F : Feature;
public abstract class Scenario<F> : ExecutableCriterion<F> where F : Feature;

[AttributeUsage(AttributeTargets.GenericParameter)]
public sealed class DomainAttribute(params Type[] types) : Attribute
{
    public Type[] Types => types;
}
