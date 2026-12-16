using System.Diagnostics;
using System.Reflection;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaC.Compiler;
using Saga.Rac;
using Saga.Tests;

internal static class SagaTestRun
{
    public static int Run(NativeCompiler compiler)
    {
        var fixture = typeof(OrderSagaRetryTests);
        var methods = fixture.GetMethods().Where(m => m.IsDefined(typeof(TestMethodAttribute))).ToArray();
        if (methods.Length == 0) throw new InvalidDataException("No Saga test methods found.");
        foreach (var method in methods) compiler.RegisterTest(method);

        var root = TraceReport.FindRoot();
        var framework = $"net{Environment.Version.Major}.0";
        var config = fixture.Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;
        var dir = SourceIndex.BuildFolder(root, "tests", "Saga.Tests", "bin", config, framework);
        var results = Directory.CreateDirectory(Path.Combine(root, ".rac", "test-results")).FullName;
        var file = $"Saga.Tests.{framework}.{Guid.NewGuid():N}.trx";
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            ArgumentList = { "vstest", Path.Combine(dir, "Saga.Tests.dll"),
                $"--ResultsDirectory:{results}", $"--logger:trx;LogFileName={file}" }
        };
        using var run = Process.Start(start) ?? throw new InvalidOperationException("Cannot start VSTest.");
        run.WaitForExit();
        var trx = XDocument.Load(Path.Combine(results, file));
        var ns = trx.Root!.Name.Namespace;
        var definitions = trx.Descendants(ns + "UnitTest").ToDictionary(
            t => (string)t.Attribute("id")!, t => t.Element(ns + "TestMethod")!);
        var rows = trx.Descendants(ns + "UnitTestResult").ToDictionary(row =>
        {
            var definition = definitions[(string)row.Attribute("testId")!];
            return $"{definition.Attribute("className")!.Value}.{definition.Attribute("name")!.Value}";
        });
        if (rows.Count != methods.Length) throw new InvalidDataException("Unexpected Saga test result count.");

        var saga = compiler.Specs.OfType<SagaSpecification>().Single();
        var scope = saga.Scopes(DateOnly.FromDateTime(DateTime.UtcNow))
            .Single(s => s.Switches[typeof(RetrySwitch)] == OrderSagaRetryTests.RetryEnabled);
        var failures = 0;
        var scores = SagaMutations.Execute(root, methods.Where(method =>
            (string?)rows[$"{fixture.FullName}.{method.Name}"].Attribute("outcome") == "Passed").ToArray());
        foreach (var method in methods)
        {
            var row = rows[$"{fixture.FullName}.{method.Name}"];
            var outcome = (string?)row.Attribute("outcome");
            scores.TryGetValue(method.Name, out var score);
            var generatedFailure = score?.Fuzz.FirstFailure ?? score?.Property.FirstFailure;
            var passed = outcome == "Passed" && generatedFailure == null;
            if (!passed) failures++;
            var reason = generatedFailure ?? row.Descendants(ns + "Message").FirstOrDefault()?.Value ?? outcome;
            if (score != null)
                Console.WriteLine($"{method.Name} fuzz {score.Fuzz.Passed}/{score.Fuzz.Total}, property {score.Property.Passed}/{score.Property.Total}, mutants killed {score.Killed.Length}/{score.Killed.Length + score.Survived.Length}" +
                    (score.Coverage is { } coverage ? $", statements covered {coverage.Covered}/{coverage.Total}" : ""));
            compiler.Observe(method, scope, passed ? "passed" : "failed", passed ? null : reason,
                saga.Subject.Assembly.ManifestModule.ModuleVersionId, score);
        }
        return run.ExitCode == 0 ? failures : Math.Max(1, failures);
    }
}
