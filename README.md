# Requirements as Code

Open [RaC.slnx](RaC.slnx) with the .NET 11 SDK and both .NET 10 and 11 runtimes and targeting packs installed. The test project uses MSTest and Microsoft.NET.Test.Sdk from NuGet.

## Build and run

```powershell
dotnet build examples/Builder.CSharp/Builder.CSharp.csproj -c Release
dotnet build RaC.slnx -c Release
dotnet run --project tests/RaC.Checks -c Release --no-build -f net10.0
dotnet run --project tests/RaC.Checks -c Release --no-build -f net11.0
```

The first command builds the Builder library independently. The other commands build the entire solution and run the acceptance checks. Only run trusted specification and test assemblies. The runner invokes constructors, reads metadata and executes native C# checks.

Run `dotnet test tests/Saga.Tests -c Release` to run the [Saga tests](tests/Saga.Tests/OrderSagaRetryTests.cs) independently. Each RaC.Checks run also runs the matching built test assembly with VSTest and imports its fresh TRX file from `.rac/test-results`. Rerun RaC.Checks to refresh the diagram after changes.

The retry fixture uses the retry-enabled context. Add a parameterless MSTest method with `[TestMethod, Id(typeof(AC_RETRY_001_Retry_Only_Once))]` to link it to that criterion. The runner matches the class and method names to the TRX result. Roslyn records the method declaration and direct operation calls. In the diagram, click a test box or the file and line beside its result to open the method. Click the result itself to inspect the trace.

### Fuzz, property, coverage and mutation scores

The two RaC.Checks commands above execute [generated cases](tests/Saga.Tests/GeneratedCases.cs) for the three passing Saga MSTest methods. Standalone `dotnet test` runs the fixed examples. Each method receives 256 reproducible fuzz cases (seed 1729) and 128 property cases (four order IDs and 0–31 repetitions). Fuzz inputs include boundary strings, unrelated events and extreme attempt numbers. The property checks exercise the invariants for duplicate reservations, unrelated payments and stale attempts. A generated failure fails the check and records the first failing case number.

[SagaMutations](tests/RaC.Checks/SagaMutations.cs) compiles an unchanged baseline and eight named, single-edit variants of OrderSaga in memory. It replays the fixed example and generated cases on each variant. An assertion failure kills the variant for that method. Each method's denominator includes the full set, even changes outside its scenario. A survivor identifies a gap for that method. The variants are a bounded, hand-selected sample. Compilation and binding failures stop the run. Product files are never modified.

[CoverageProbes](tests/RaC.Checks/CoverageProbes.cs) measures statement coverage on one more in-memory build of OrderSaga. A probe before each statement records that it ran while the fixed example and generated cases replay. Each method reports the statements it reached out of the twelve in the file and the lines it never reached. Expression-bodied members, initializers and `case` guards hold no statement and are not counted. A probed build that fails a passing test stops the run.

Open the diagram on `FEAT_PAYMENT_RETRY` or `FEAT_RESERVATION`. Each test box holds its run results. Scored test boxes also show the seed, case pass rates, statement coverage with missed lines, mutant detection rates and surviving variants. Use **RaC: Show Related Symbols and Evidence** to open the recorded result for failures and killed variants.

## Project references

Every arrow means “references”. The graph is acyclic.

```mermaid
flowchart LR
    Checks[RaC.Checks] --> BR[Builder.Rac]
    Checks --> Compiler[RaC.Compiler]
    Compiler --> Graph[RaC.Graph]
    Compiler --> SDK[RaC.Sdk]
    CLI[RaC.Cli] --> Graph
    Checks --> RR[Result.Rac]
    Checks --> SR[Saga.Rac]
    Checks --> ST[Saga.Tests]
    ST --> SR
    ST --> S
    BR --> B[Builder.CSharp]
    B --> R[Result.CSharp]
    RR --> R
    SR --> S[Saga.CSharp]
    BR --> SDK[RaC.Sdk]
    RR --> SDK
    SR --> SDK
```

| Product | Native specification | Requirements and criterion descriptions |
| --- | --- | --- |
| [Builder](examples/Builder.CSharp/Builder.cs) | [BuilderSpecification](examples/Builder.Rac/Builder.Specification.cs) | [2 requirements, 3 criteria](examples/Builder.Rac/Builder.Requirements.cs) |
| [Result](examples/Result.CSharp/Result.cs) | [ResultSpecification](examples/Result.Rac/Result.Specification.cs) | [3 requirements, 6 criteria](examples/Result.Rac/Result.Requirements.cs) |
| [Saga](examples/Saga.CSharp/OrderSaga.cs) | [SagaSpecification](examples/Saga.Rac/Saga.Specification.cs) | [12 requirements, 11 criteria](examples/Saga.Rac/Saga.Requirements.cs) |

A consumer of Builder ships Builder.CSharp and Result.CSharp. [Directory.Build.targets](Directory.Build.targets) rejects direct RaC project and package references by naming convention in product projects. [RaC.Checks](tests/RaC.Checks/Program.cs) also inspects compiled assembly references.

## Identity and bindings

The specification class identifies its subject. `BuilderSpecification` formats as `BUILDER`. The feature class `FEAT_BUILD` declares the requirements it satisfies and formats as `FEAT-BUILD`. Neither needs an empty ID record.

`Operation.Bind((DocumentBuilder b, string title) => b.SetTitle(title))` captures the actual method without executing it. Removing or changing the signature breaks compilation. The method name produces `OP-SET-TITLE`. Renaming a method can change the external ID. Overloads with identical derived IDs are rejected by the checks until an explicit disambiguation mechanism is added.

Requirement classes and acceptance description records keep stable numeric prefixes across descriptive suffix changes. The compiler resolves typed relationships. A criterion's description holds the review context and its Verify method exercises the product. The SDK separates [requirement metadata](src/RaC.Sdk/Requirements.cs), [verification policy](src/RaC.Sdk/Verification.cs) and [latency obligations](src/RaC.Sdk/Measurements.cs).

## Query the graph

The [native compiler](src/RaC.Compiler/NativeCompiler.cs) resolves typed relationships, including declarations that have no test runs. [Roslyn](src/RaC.Compiler/SourceIndex.cs) indexes declarations and references using the build's sources, references and conditional symbols. The compiler uses Roslyn from the .NET SDK. The product projects do not reference it.

After running the checks from this repository, query the latest snapshot from the solution root.

```powershell
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- summary
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- links RetrySwitch
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- impact SAGA:REQ-009 --json
dotnet run --project src/RaC.Cli -c Release --no-build -f net11.0 -- impact RESULT:OP-MAP --trace .rac/trace.net10.0.json
```

Use a qualified ID, a unique symbol name, or a repository-relative C# path with 1-based line and column. `links` lists adjacent edges in both directions. `impact` follows reverse dependencies and explains one shortest path per affected node. Changing REQ-009 affects two latency checks. Its feature merits review, but other criteria on that feature do not automatically require reruns. This is potential impact based on declarations and static references. Only native check results are observations.

## Follow a feature in VS Code

Run the checks, then use [RaC Links](tools/vscode-rac/README.md). Hold Shift and hover over `FEAT_PAYMENT_RETRY` on Windows for a local Mermaid diagram with named, directed relationships. Choose **Explore diagram** to open the diagram editor: double-click a concept to see its neighbors, Ctrl-click it to open its declaration, and declare or withdraw relations such as **satisfies** directly in the diagram, which rewrites the C# source. Ctrl+click the symbol, or use **RaC: Show Related Symbols and Evidence**. Follow the links in either direction between `REQ_006_Retry_Rejected_Payment_Once`, the feature, `RetrySwitch`, `OrderContext.PaymentRetry`, `OrderSaga.Handle`, `RetryFirstRejection` and the run record. Feature-to-method links come from explicit `Operation.Bind(...).For<TFeature>()` declarations.

The [runner](tests/RaC.Checks/Program.cs) writes local, unsigned schema 2 snapshots to `.rac/trace.net10.0.json` and `.rac/trace.net11.0.json`. Use **RaC: Show Change Impact** for the same graph traversal as the CLI. Rebuild and rerun after editing indexed source files. The default command fails on native failures. Add `-- --require-complete` to the dotnet run command to also reject pending checks. This checks execution completeness only.

## What the checks establish

- Builder checks title handling, section order and independent document snapshots. The invariant explores 341 histories of zero to four steps over two titles and two section values.
- Result runs 56 closed generic checks over integer and string domains. The examples use deterministic sample values. They do not exhaust the input space.
- Saga runs seven synchronous checks across two contexts for ten executions. The context is fixed for the order. The reservation checks run in both configurations. They include a reservation for another order. Retry checks include a stale rejection and run only when enabled. Each compensation flow has an explicit guard.
- Six obligations remain pending in each framework run. Both configurations require reference-environment latency measurements, a durable crash/restart test and independent replay. The native checks observe emitted messages and cannot establish committed effects, actual delivery deadlines, inspection results or compliance.

See [PLAN-CSharp.md](PLAN-CSharp.md) for the separation between these native checks and the planned portable compiler, oracle and evidence gate.
