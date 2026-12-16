using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Graph;
using Saga.Tests;

internal static class SagaMutations
{
    // One edit per build. Every method sees the same denominator, including uncovered mutants.
    private static readonly (string Name, string Before, string After)[] Mutants =
    [
        ("allow early reservation", "reserved && attempt == 0", "attempt == 0"),
        ("repeat payment", "reserved && attempt == 0", "reserved"),
        ("accept foreign reservation", "stock.OrderId == orderId &&", ""),
        ("accept foreign rejection", "rejected.OrderId == orderId &&", ""),
        ("ignore attempt number", "rejected.Attempt == attempt &&", ""),
        ("disable retry", "context.PaymentRetry &&", "!context.PaymentRetry &&"),
        ("retry twice", "attempt == 1", "attempt <= 2"),
        ("cancel before release", "releasing && !cancelled", "!cancelled")
    ];

    public static CaseScore Measure(IEnumerable<Action> cases)
    {
        int total = 0, passed = 0;
        string? failure = null;
        foreach (var run in cases)
        {
            total++;
            try { run(); passed++; }
            catch (Exception ex) { failure ??= $"Case {total}: {ex.Message}"; }
        }
        if (total == 0) throw new InvalidDataException("Empty generated case set");
        return new(passed, total, failure);
    }

    public static Dictionary<string, TestScores> Execute(string root, MethodInfo[] methods)
    {
        var scores = methods.ToDictionary(m => m.Name, m => new TestScores(GeneratedCases.Seed,
            Measure(GeneratedCases.For(m, true)), Measure(GeneratedCases.For(m, false)), [], []));
        var passing = methods.Where(m => scores[m.Name].Fuzz.FirstFailure == null &&
            scores[m.Name].Property.FirstFailure == null).ToArray();
        if (passing.Length == 0) return scores;
        const string file = "examples/Saga/Saga.CSharp/OrderSaga.cs";
        var source = File.ReadAllText(Path.Combine(root, file));
        var references = new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) };
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable);
        HashSet<string> Run(string code, string? support = null, Dictionary<string, bool[]>? hits = null)
        {
            var identity = typeof(Saga.CSharp.OrderSaga).Assembly.GetName();
            var version = $"[assembly:System.Reflection.AssemblyVersion(\"{identity.Version}\")]";
            var compilation = CSharpCompilation.Create(identity.Name,
                new[] { version, code, support }.OfType<string>().Select(text => CSharpSyntaxTree.ParseText(text)),
                references, options);
            using var image = new MemoryStream();
            var result = compilation.Emit(image);
            if (!result.Success) throw new InvalidDataException(string.Join(Environment.NewLine, result.Diagnostics));
            image.Position = 0;
            return Replay(image, passing, hits);
        }
        // Check the unmodified in-memory build first. A broken harness cannot earn kills.
        if (Run(source).Count != 0) throw new InvalidDataException("The mutation baseline failed.");
        // Probes only record. A probed build that fails a passing test would report false coverage.
        var probes = new CoverageProbes();
        var hits = new Dictionary<string, bool[]>();
        if (Run(probes.Instrument(source), probes.Declaration, hits).Count != 0)
            throw new InvalidDataException("The coverage build failed.");
        foreach (var test in passing)
            scores[test.Name] = scores[test.Name] with { Coverage = probes.Score(file, hits[test.Name]) };
        foreach (var (name, before, after) in Mutants)
        {
            var start = source.IndexOf(before, StringComparison.Ordinal);
            if (start < 0 || start != source.LastIndexOf(before, StringComparison.Ordinal))
                throw new InvalidDataException($"Ambiguous or missing mutation site for {name}");
            var killed = Run(source.Remove(start, before.Length).Insert(start, after));
            foreach (var test in passing)
            {
                var previous = scores[test.Name];
                scores[test.Name] = killed.Contains(test.Name)
                    ? previous with { Killed = [..previous.Killed, name] }
                    : previous with { Survived = [..previous.Survived, name] };
            }
        }
        return scores;
    }

    private static HashSet<string> Replay(Stream product, MethodInfo[] methods, Dictionary<string, bool[]>? hits)
    {
        var context = new AssemblyLoadContext(null, isCollectible: true);
        try
        {
            var mutant = context.LoadFromStream(product);
            var tests = context.LoadFromAssemblyPath(typeof(OrderSagaRetryTests).Assembly.Location);
            var fixture = tests.GetType(typeof(OrderSagaRetryTests).FullName!, true)!;
            var generate = tests.GetType(typeof(GeneratedCases).FullName!, true)!.GetMethod(nameof(GeneratedCases.For))!;
            var eventType = tests.GetType("Saga.Tests.Scenario", true)!.GetProperty("Noise")!.PropertyType.GetElementType()!;
            if (eventType.Assembly != mutant)
                throw new InvalidOperationException("Test assembly did not bind to the in-memory product.");
            var probes = hits == null ? null
                : (bool[])mutant.GetType(CoverageProbes.Counter, true)!.GetField("Hits")!.GetValue(null)!;
            var killed = new HashSet<string>();
            foreach (var original in methods)
            {
                var test = fixture.GetMethod(original.Name)!;
                var example = test.CreateDelegate<Action>(Activator.CreateInstance(fixture));
                if (probes != null) Array.Clear(probes);
                try
                {
                    example();
                    foreach (var fuzz in new[] { true, false })
                        foreach (var run in (IEnumerable<Action>)generate.Invoke(null, [test, fuzz])!)
                            run();
                }
                catch (AssertFailedException) { killed.Add(test.Name); }
                if (probes != null) hits![test.Name] = [..probes];
            }
            return killed;
        }
        finally { context.Unload(); }
    }
}
