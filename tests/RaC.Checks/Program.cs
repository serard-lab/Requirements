using RaC.Compiler;
using System.Collections.Immutable;
using System.Reflection;
using RaC.Sdk;
using ExecutionScope = RaC.Sdk.ExecutionScope;
using Builder.Rac;
using Result.Rac;
using Saga.Rac;

// Only execute trusted projects explicitly included in this solution.
var types = new[] { typeof(BuilderSpecification), typeof(ResultSpecification), typeof(SagaSpecification) }
    .SelectMany(root => root.Assembly.GetExportedTypes()).ToArray();
var specs = types.Where(t => t.IsDefined(typeof(SpecAttribute))).ToArray();
Check(specs.Length == 3, "Expected three specification roots");
var specIds = new HashSet<string>();
var compiler = new NativeCompiler(new BuilderSpecification(), new ResultSpecification(), new SagaSpecification());
var report = new TraceReport(compiler);
var pending = 0;
var failures = 0;
foreach (var root in specs)
{
    var spec = root.GetCustomAttribute<SpecAttribute>()!;
    var nodes = types.Where(t => t.Namespace == root.Namespace).ToArray();
    var criteria = nodes.Where(t => t.IsSubclassOf(typeof(Criterion))).ToArray();
    var requirements = nodes.Where(t => t.IsSubclassOf(typeof(Requirement))).ToArray();
    var features = nodes.Where(t => t.IsSubclassOf(typeof(Feature))).ToArray();
    var ids = new HashSet<string>();
    void Register(Type id, MemberInfo owner)
    {
        var label = RacId.Format(id);
        Check(nodes.Contains(id), $"Foreign ID {label} on {owner}");
        Check(ids.Add(label), $"Duplicate ID {label} on {owner}");
    }
    Register(root, root);
    Check(specIds.Add(RacId.Format(root)), $"Duplicate specification ID on {root}");
    var definition = compiler.Specs.Single(s => s.GetType() == root);
    var contexts = definition.Scopes(DateOnly.FromDateTime(DateTime.UtcNow));
    foreach (var context in contexts) FeatureContext.Validate(features, context);
    foreach (var feature in features)
        Check(definition.Operations.Any(op => op.Features.Contains(feature)), $"Unbound feature {feature}");
    var product = definition.Subject.Assembly;
    Check(root.Assembly.GetReferencedAssemblies().Any(a => a.Name == product.GetName().Name),
        $"{root} must reference its product");
    Check(product.GetReferencedAssemblies().All(a =>
        a.Name != "RaC.Sdk" && !a.Name!.EndsWith(".Rac", StringComparison.OrdinalIgnoreCase)),
        $"Product {product} depends on RaC");
    foreach (var operation in definition.Operations)
    {
        // A library spreads its operations over several types, such as Result's extension methods: each one
        // belongs to the product's assembly.
        Check(operation.Method.DeclaringType!.Assembly == product && ids.Add(operation.Id),
            $"Foreign or duplicate operation {operation.Id}");
        foreach (var precondition in operation.Preconditions)
            Register(precondition.GetType(), operation.Method);
    }
    if (root == typeof(BuilderSpecification))
        Check(definition.Operations.Select(op => op.Id).ToHashSet().IsSupersetOf(
            ["OP-BUILD", "OP-REFERENCE", "OP-BUILD-TYPED", "OP-RESOLVE"]), "Builder bindings changed");
    var policy = new RequirementPolicy(spec.Style, spec.Assurance);
    foreach (var risk in nodes.Where(t => t.IsSubclassOf(typeof(Risk))))
        Register(risk, risk);
    foreach (var requirement in requirements)
    {
        Register(requirement, requirement);
        var entity = (Requirement)Activator.CreateInstance(requirement)!;
        var errors = policy.Validate(entity).ToArray();
        Check(errors.Length == 0, $"{entity.Id} {string.Join(", ", errors)}");
        Check(!string.IsNullOrWhiteSpace(entity.Title), $"Missing title on {requirement}");
    }
    foreach (var node in nodes.Where(t => t.IsSubclassOf(typeof(Record)))
                              .Concat(features))
    {
        Register(node, node);
    }
    var runs = 0;
    foreach (var ac in criteria)
    {
        var id = ac.GetCustomAttribute<IdAttribute>()?.Value
            ?? throw new InvalidOperationException($"Missing ID on {ac}");
        Register(id, ac);
        Check(id.IsSubclassOf(typeof(AcceptanceId)), $"Expected a criterion record on {ac}");
        var feature = compiler.Targets(id, "belongsTo").Single();
        var verifies = compiler.Targets(id, "verifies").ToArray();
        Check(features.Contains(feature) && verifies.Length > 0, $"Orphan {ac}");
        Check(!verifies.Except(compiler.Targets(feature, "satisfies")).Any(), $"Wrong feature for {ac}");
        var applicable = contexts.Where(scope => FeatureContext.Enabled(feature, scope) &&
            FeatureContext.Matches(ac, scope)).ToArray();
        Check(applicable.Length > 0, $"No applicable context for {ac}");
        foreach (var scope in applicable)
        foreach (var concrete in Expand(ac))
        {
            foreach (var req in verifies)
                Check(((Requirement)Activator.CreateInstance(req)!).Applicability.AppliesTo(scope),
                    $"Inapplicable requirement {req.Name} on {ac.Name} in {scope.Configuration}");
            var instance = Activator.CreateInstance(concrete)!;
            if (instance is not IAcceptanceCheck test)
            {
                string reason;
                if (instance is ILatencyBinding measurement)
                {
                    var requirement = (LatencyRequirement)Activator.CreateInstance(measurement.RequirementType)!;
                    var plan = LatencyPlanner.Plan(requirement, [scope], [measurement]).Single();
                    Check(plan.IsBound, $"Missing latency binding for {ac}");
                    reason = $"Unmeasured P{plan.Percentile.Value} <= {plan.MaximumLatency.TotalMilliseconds} ms in {plan.Environment.Name}";
                }
                else
                {
                    reason = ((PlannedCheckInfo)instance).MissingCapability;
                }
                pending++;
                compiler.Observe(ac, concrete, scope, "pending", reason, product.ManifestModule.ModuleVersionId);
                continue;
            }
            try
            {
                test.Verify(scope);
                compiler.Observe(ac, concrete, scope, "passed", null, product.ManifestModule.ModuleVersionId);
                runs++;
            }
            catch (Exception failure)
            {
                compiler.Observe(ac, concrete, scope, "failed", failure.Message, product.ManifestModule.ModuleVersionId);
                Console.Error.WriteLine($"{root.Name}:{id.Name} ({scope.Configuration}) {failure}");
                failures++;
            }
        }
    }
    foreach (var feature in features)
        foreach (var req in compiler.Targets(feature, "satisfies"))
            Check(compiler.Graph.In(compiler.Ids[feature]).Where(e => e.Relation == "belongsTo")
                .Any(e => compiler.Graph.Out(e.From).Any(r => r.Relation == "verifies" && r.To == compiler.Ids[req])), $"Missing criterion for {feature} / {req}");
    Console.WriteLine($"{RacId.Format(root)}: {requirements.Length} requirements, {features.Length} features, {criteria.Length} criteria, {runs} native checks passed");
}

var payOnceId = typeof(PayOnce).GetCustomAttribute<IdAttribute>()!.Value;
Check(payOnceId == typeof(AC_RES_002_Request_Payment_Once) && RacId.Format(payOnceId) == "AC-RES-002",
    "PayOnce must preserve its typed identity and external ID");
Check(RacId.Format(typeof(REQ_008_Request_Payment_After_Reservation)) == "REQ-008",
    "Requirement suffix leaked into the external ID");

var sla = new REQ_009_Publish_Stock_Release_Within_SLA();
Check(sla.Id == "REQ-009" && sla.Title == "Publish Stock Release Within SLA", "Unexpected identity");
Check(sla.Statement.Contains("500 ms") && sla.Statement.Contains("99%"), "Statement and SLA diverged");

var scopes = new[] { false, true }.Select(enabled => new ExecutionScope(
    "csharp", enabled ? "retry" : "direct", "reference", new DateOnly(2026, 12, 14),
    ImmutableDictionary<Type, bool>.Empty.Add(typeof(RetrySwitch), enabled))).ToArray();
var retry = new REQ_006_Retry_Rejected_Payment_Once();
Check(!retry.Applicability.AppliesTo(scopes[0]) && retry.Applicability.AppliesTo(scopes[1]),
    "Retry must apply only when enabled");

var bindings = types.Where(t => typeof(ILatencyBinding).IsAssignableFrom(t))
    .Select(t => (ILatencyBinding)Activator.CreateInstance(t)!).ToArray();
var obligations = LatencyPlanner.Plan(sla, scopes, bindings).ToArray();
Check(obligations.Length == 2 && obligations.All(o => o.IsBound && o.MatchesEnvironment &&
    o.MaximumLatency == TimeSpan.FromMilliseconds(500) && o.Percentile.Value == 99 &&
    o.Environment.Name == "reference" && o.Measurement == new Measurement(2000, 200, 3) &&
    o.Goal == TimeSpan.FromMilliseconds(200)), "SLA obligations changed");
Check(obligations[0].Process == typeof(WithoutRetry) && obligations[0].Window?.Attempt == 1 &&
      obligations[1].Process == typeof(AfterRetry) && obligations[1].Window?.Attempt == 2,
      "Measurement must start at the final rejection");
var wrongEnvironment = scopes[0] with { Environment = "developer-machine" };
Check(!LatencyPlanner.Plan(sla, [wrongEnvironment], bindings).Single().MatchesEnvironment,
    "A different environment must not count as the reference environment");
foreach (var removed in bindings)
{
    var reduced = LatencyPlanner.Plan(sla, scopes, bindings.Except([removed])).ToArray();
    var missing = reduced.Single(o => !o.IsBound);
    Check(missing.Scope == obligations.Single(o => o.Criterion == removed.GetType()).Scope,
        "An unbound measurement must remain visible in its original scope");
}

var strategy = Verification.AllOf(Verification.Test,
    Verification.OneOf(Verification.Analysis, Verification.FormalProof));
Check(!strategy.IsMetBy(new HashSet<Method> { Method.Test }) &&
       strategy.IsMetBy(new HashSet<Method> { Method.Test, Method.FormalProof }),
       "Nested verification strategy is incorrect");
var riskPolicy = new RequirementPolicy(Style.Industrial, Assurance.High)
{
    RiskRules = ImmutableDictionary<Severity, VerificationStrategy>.Empty.Add(Severity.Major, Verification.Mutation)
};
var payment = new REQ_005_Request_Payment_Once_Per_Attempt();
Check(riskPolicy.RequiredReview(payment).MinimumApprovers == 2, "High assurance requires co-signing");
var required = riskPolicy.RequiredEvidence(payment);
var methods = new HashSet<Method> { Method.Process, Method.Property };
Check(!required.IsMetBy(methods), "Missing risk-based obligation");
methods.Add(Method.Mutation);
Check(required.IsMetBy(methods), "Risk policy discarded declared evidence");
methods.Remove(Method.Process);
Check(!required.IsMetBy(methods), "Risk policy replaced declared evidence");
Check(new RequirementPolicy(Style.Simple, Assurance.High).Validate(sla).Any(),
    "High assurance was accepted outside industrial style");
failures += SagaTestRun.Run(compiler);
report.Save();
Console.WriteLine($"Check failures: {failures}. Pending verification obligations: {pending}. No compliance decision.");
if (failures != 0 || (pending != 0 && args.Contains("--require-complete"))) Environment.ExitCode = 1;

static void Check(bool success, string message)
{
    if (!success) throw new InvalidOperationException(message);
}


static IEnumerable<Type> Expand(Type criterion)
{
    if (!criterion.IsGenericTypeDefinition)
    {
        yield return criterion;
        yield break;
    }
    IEnumerable<Type[]> combinations = [Array.Empty<Type>()];
    foreach (var parameter in criterion.GetGenericArguments())
    {
        var domain = parameter.GetCustomAttribute<DomainAttribute>()?.Types;
        if (domain is not { Length: > 0 }) throw new InvalidOperationException($"Missing domain on {parameter}");
        combinations = combinations.SelectMany(prefix => domain.Select(value => prefix.Append(value).ToArray()));
    }
    foreach (var arguments in combinations)
        yield return criterion.MakeGenericType(arguments);
}
