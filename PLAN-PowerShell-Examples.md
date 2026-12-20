# Plan: Result, Builder and Saga in PowerShell

**Proposal.** Write the three examples in PowerShell the way they are written in Rust, TypeScript, Python and PHP:
scaffolded with `rac scaffold --target powershell`, completed by hand from the C# products, checked by their criteria,
their linters and their breakages, and published to `Registries/.powershell`. PowerShell lacks most of what these
products are made of: generic types, interfaces, records, abstract members and async work. But PowerShell compiles
C# with `Add-Type`. So where PowerShell lacks a concept, the module holds that concept in C#, and PowerShell holds the
rest. This keeps the rule of PLAN-Scaffolding §2, that a missing concept is simulated by a class, and that class is
real C#.

It follows [PLAN-Powershell.md](PLAN-Powershell.md), which built the pack without a product. **Implemented on
2026-12-20**, with the proposed answers of §6. §8 says what the implementation found that the probes did not, and where
it differs from the steps below.

## 1. Where it stands

- The PowerShell pack (`powershell76`, `powershell77`, profile `pester`) writes the catalogue and one failing test per
  criterion. Its `WritesProduct` is false: no module, no transformer.
- [Target.cs](src/RaC.Toolchain/Target.cs) can already publish a PowerShell product. Its registry step checks
  `modules/<name>/<name>.psd1` with `Test-ModuleManifest` and copies the folder to
  `Registries/.powershell/<name>/<version>`. [tests/Registries/powershell](tests/Registries/powershell) proves it, with
  a `build.ps1` that puts `modules/` and `.rac/registry` first in `PSModulePath`.
- `CSharpTransformer.Project`, in the C# pack, writes a whole `ProductModel` as C#: one file per type, with bodies that
  throw. [Lowering.Extensions](src/RaC.Scaffold/Model/Lowering.cs) turns an extension method into a method of the type
  that it extends, as the PHP transformer uses it.
- The toolchain images are the .NET SDK images, so `dotnet` is there besides `pwsh`.

## 2. What the probes showed

Tried on 2026-12-19 with pwsh 7.7.1 on Windows, and in both toolchain images on Linux (pwsh 7.6.11 and 7.7.1). The
probes were scratch scripts. Step 1 keeps the facts that the design rests on as tests (§5).

| # | Tried | Result | So |
| --- | --- | --- | --- |
| 1 | Add-Type in both images | It compiles C# 14, such as an `extension` block. Roslyn is 5.0 in pwsh 7.6.11 and 5.9 in 7.7.1. | The C# part stays at C# 14, so that `powershell76` compiles it. |
| 2 | The four files of Result.CSharp, unchanged | They compile in 1.0 to 1.4 s, given a file of global usings, since Add-Type has no implicit usings, and `-CompilerOptions '-nullable:enable'`. A warning fails the compile. | The module carries its usings. The C# part builds without warnings. |
| 3 | Types of different arity | `[Result]`, `[Result[int]]` and `[Result[int, ArgumentException]]` are three types. Records compare by value with `-eq`. | C# names need no neutral replacement. |
| 4 | Calls from PowerShell | An extension method is not a method. A generic method takes a script block with explicit type arguments, `$r.Map[string]({ ... })`, or a typed one, `[Func[int, string]] { ... }`. A bare script block finds no overload. | Extension methods are lowered. The tests name the types. |
| 5 | Members added with `Update-TypeData` | They reach a closed generic type, `Box[int]`, but not ``Box`1``. | Extended members cannot give behaviour to a generic type. |
| 6 | Threads | A script block called on a thread-pool thread fails: "There is no Runspace available". A PowerShell class method called there runs, one call at a time, through the runspace that defined its class, even while the pipeline thread waits for the task. A script block wrapped in such a method runs after an `await`. | A callback that C# may run on another thread is a class method. |
| 7 | Deriving from C# | A PowerShell class derives from a C# class and overrides its abstract member when a nested module compiles the C# before the root module is parsed. In one file, the class does not parse. A PowerShell class used as the type argument of a C# base, `class B : AbstractBuilder[Product]`, must come from another module through `using module`; in one file it throws `NotSupportedException`. | The C# loads in a nested module. Generated builders get their own file. |
| 8 | Two modules | A second Add-Type cannot use the types of a first one compiled in memory: that assembly has no location. Compiled to a file with `-OutputAssembly`, then loaded, it can. | Each module compiles to a DLL, which Builder's C# references. |
| 9 | Compiling again | The same source again is ignored. A changed type in the same session fails: "The type name ... already exists". | The loader says to start a new session. |
| 10 | Exceptions | A C# exception reaches PowerShell as the `InnerException` of a `MethodInvocationException`. | The tests read the inner exception. |

## 3. The split: what is C#, what is PowerShell

**Rule.** A type is written in C# when PowerShell cannot declare it, or when a C# type uses it: the C# compiles first,
so it cannot see PowerShell classes. Every other type is PowerShell. A type's methods are written in the type's
language.

| In the model | PowerShell 7.6 | Written as |
| --- | --- | --- |
| Enumeration | `enum`, with `[Flags()]` | PowerShell, unless a C# type uses it |
| Interface | can implement one, cannot declare one | C# |
| Record | no value equality, no `init`, no `with` | C# record |
| Generic type or method | no | C# |
| Abstract class, protected or virtual member | no `abstract`, no `protected` | C#. A PowerShell class may derive from it and override its members (probe 7). |
| Property with a body | no accessors | C# |
| Concrete, non-generic class | hidden fields, overloaded constructors and methods, static methods | PowerShell class |
| Exception | can derive from `Exception` | PowerShell, unless a C# type uses it |
| Attribute | | C#. PowerShell classes carry it. |
| Extension method | not bound (probe 4) | A method of the type that it extends, after `Lowering.Extensions`, in that type's language |
| Async value, cancellation | no `await` | `Task` and `CancellationToken`. PowerShell waits with `.GetAwaiter().GetResult()`. |
| Callback | script block | `Func` or `Action`. A caller gives a typed script block or explicit type arguments (probe 4). A callback that C# may run on another thread is a PowerShell class method (probe 6). |

For the three products:

| Product | C# | PowerShell |
| --- | --- | --- |
| Result | All of it: `IResult`, `Result`, `Result<T>`, `Result<T, TError>`, `ValidationError` and their methods | The tests |
| Builder | `IBuilder`, `Reference<T>`, `VisitedObjects`, `ValidationResult`, the abstract builders, the collection builders and `BuilderAttribute` | The builders of the targets, as classes that the generator writes; the generator; the tests |
| Saga | The messages, their interfaces and `OrderContext`, all records | `OrderSaga`, a state machine with a `switch`; the tests |

Result and Builder are therefore mostly C#. That is the cost of the rule. Decision D1 (§6) is where to change it.

**Names.** C# names. C# and PowerShell both tell `Result`, `Result<T>` and `Result<T, TError>` apart by arity
(probe 3), and PowerShell picks an overload such as `Combine` by its arguments. So the other languages' neutral names,
`ValidatedResult` and `Combine2`, are not needed. The namespace is `<Component>.PowerShell`, as the C# product's is
`<Component>.CSharp`, so both can be loaded in one process.

## 4. The module

```text
modules/<Name>/
  <Name>.psd1              Scaffold: version, RequiredModules, NestedModules = <Name>.Types.psm1, RootModule = <Name>.psm1
  <Name>.Types.psm1        Generated: compiles Types/ once and loads it
  Types/GlobalUsings.g.cs  Generated: the usings that the SDK would imply (probe 2)
  Types/<Type>.cs          Scaffold: the C# part, written by CSharpTransformer, whose bodies throw
  <Name>.psm1              Scaffold: the PowerShell classes and enumerations, whose methods throw
```

`<Name>.Types.psm1`:

1. Hashes the `.cs` files, the DLLs of the modules that `RequiredModules` names, and the PowerShell version, because
   7.6 and 7.7 have different versions of Roslyn.
2. Looks for `<cache>/<Name>/<hash>/<Name>.dll`. If it is missing, it compiles `Types/*.cs` with `-OutputAssembly`,
   `-ReferencedAssemblies` for those DLLs, and `-CompilerOptions '-nullable:enable'`. It writes to a temporary file
   and moves it into place, so that when two processes compile at once, one of the two DLLs is kept.
3. Loads the DLL with `Add-Type -Path`. If the session already holds these types from another hash, it stops with
   "The C# of <Name> changed after this session loaded it. Start a new session." (probe 9).

The sources stay read-only, as in rac's containers. The first import compiles in about a second, and later imports
load the DLL without compiling.

- **`build.ps1`** puts `modules/` and `.rac/registry` first in `PSModulePath`, as
  [App/build.ps1](tests/Registries/powershell/App/build.ps1) does.
- **Tests.** A test file that declares a class deriving from a product type starts with `using module`, so that the
  types exist when the file is parsed (probe 7). Other test files import the module in `BeforeAll`.
- **Linting.** PSScriptAnalyzer reads PowerShell files only. The C# part compiles without warnings (probe 2), and
  `dotnet format whitespace --folder --verify-no-changes` checks its layout: `Get-WorkspaceLinter` runs it for
  `powershell`, as it runs Prettier for TypeScript.

## 5. Steps

### Step 1. The pack writes a product

- `PowerShellTransformer`, in the pack, applies `Lowering.Extensions` and splits the model by the rule of §3. It writes
  the C# part with `CSharpTransformer`, which the pack takes from `RaC.Templates.CSharp` by project reference, under
  the namespace `<Component>.PowerShell`. It writes the PowerShell part as classes and enumerations whose methods throw
  `[NotImplementedException]`.
- New templates for the manifest, `<Name>.Types.psm1`, `GlobalUsings.g.cs` and `<Name>.psm1`. `build.ps1` gains the
  `PSModulePath` lines. `rac.toolchain.json` names the module in `publish`.
- `WritesProduct` becomes true, and `PowerShellWorkspace.Published` names the module.
- Add the golden cases `builder`, `shapes` and `library`. The `result` case gains its module. Both versions go to
  generator version 1.1.0, then run `scripts/Update-PackDigest.ps1`.
- `RaC.Scaffold.Tests`: one test per row of §3, and one for a C# type that uses an enumeration, which makes the
  enumeration C#.
- The golden workspaces turn probes 2, 6, 7 and 8 into checks. `builder` uses the module of `result`, so its C#
  references another module's DLL. `library` overrides an abstract member in PowerShell and calls back from a task.
- A test of the loader: a changed `.cs` file gives a new DLL; in the same session the loader stops with its message;
  two processes that import at once both succeed.

### Step 2. Saga.PowerShell

Saga comes first: it is the smallest product, and it uses both halves.

- `rac scaffold --spec examples/Saga/Saga.Rac --target powershell`, then complete it by hand from
  [OrderSaga.cs](examples/Saga/Saga.CSharp/OrderSaga.cs).
- The messages and `OrderContext` are C# records with their interfaces. `OrderSaga` is a PowerShell class. `Handle`
  is a `switch` whose cases test the type with `-is` and its guards. The second constructor is an overload, which
  PowerShell classes have.
- A pending criterion's test calls `Set-ItResult -Skipped -Because`, with the missing capability as the reason.
- Eight breakages in `Saga.PowerShell.breakages.json`, checked with `scripts/Test-Breakage.ps1`. Publish version 0.1.0.

### Step 3. Result.PowerShell

- Write the C# part by hand from Result.CSharp, at C# 14 (probe 1).
- The tests pass script blocks typed or with explicit type arguments, and wait for the `Task` variants with
  `.GetAwaiter().GetResult()`. A callback that runs after an `await` is a class method (probe 6). An expected C#
  exception is read as the inner exception (probe 10).
- All 37 criteria pass. Add breakages in both the C# and the PowerShell files. Publish version 0.2.0.

### Step 4. Builder.PowerShell and BuilderGen

- Write the C# core by hand from Builder.CSharp. The module takes Result from `Registries/.powershell` through
  `RequiredModules`, and its C# references Result's DLL (probe 8).
- The targets are PowerShell classes marked `[Builder()]` in `tests/Targets.psm1`, with the options as named
  arguments, as the PHP attribute has them.
- The generator is the module `BuilderGen`, with the command `Update-Builder <files or folders>`. It reads classes
  with PowerShell's own parser, `[System.Management.Automation.Language.Parser]::ParseFile`. For each file it writes
  `<File>.Builders.g.psm1`, which starts with `using module ./<File>.psm1` (probe 7), and holds
  `<X>Builder : Builder.PowerShell.AbstractBuilder[<X>]` with its `With<Property>` and `Validate<Property>` methods,
  and the builders of the collections whose items have one. It formats its output with `Invoke-Formatter` and the
  workspace's analyzer settings, so that `Analyze` accepts it. Like the other generators, it writes only when its
  output changes, and when it cannot write, it fails and gives the `rac run --write tests -- ...` command that writes
  the file. `build.ps1` runs it before Pester.
- The hooks that a PowerShell builder overrides run one at a time through the runspace (probe 6). Concurrent builds
  still share one reference, but their hooks never overlap. The README says so.
- All 46 criteria pass. Add breakages, including some in the generator. Publish version 0.2.0, after Result.

### Step 5. CI and documentation

- `.github/workflows/containers.yml`: add `{ lang: PowerShell, target: powershell }` to the examples matrix.
- `README.md`: the sentence about the languages that `rac scaffold` writes a product for, the PowerShell column of the
  table of C# constructs, and the list of examples.
- `examples/*/README.md`: the PowerShell rows, and a section "In PowerShell" that says what is C# and why.
- `PLAN-Scaffolding.md`: a paragraph under §2 "Concepts and transformers", and the state in §8 step 7.

## 6. Decisions to take first

| # | Question | Proposed | Other way |
| --- | --- | --- | --- |
| D1 | Where does the behaviour live? | By the rule of §3, so the core of Result and Builder is C#. | PowerShell first: C# declares only the shapes, and PowerShell holds the behaviour. Readers see more PowerShell, but generic results are built at run time, extended members need a non-generic base (probe 5), async callbacks need class-method wrappers (probe 6), and C# cannot call the behaviour. |
| D2 | Names | C# names, since arity and overloads work (probes 3 and 4) | The neutral names of the other languages, such as `ValidatedResult` |
| D3 | Namespace | `<Component>.PowerShell` | `<Component>`, where `Result.Result` reads badly |
| D4 | Where compiled DLLs go | A cache per user, under `LocalApplicationData` | A DLL that `rac publish` compiles into the published module: no compile for users, but the workspace itself still needs the cache. |
| D5 | Commands | None: the types are the API, as PowerShell uses any .NET library | Functions with approved verbs, such as `New-Result`, generated from the constructors |
| D6 | The examples' version | `powershell76`, so that each example runs on 7.6 LTS and 7.7, and the C# part is proven on both versions of Roslyn | `powershell77`, the pack's default, on 7.7 only |

## 7. Still to confirm

1. Pester 6.3.0's `Set-ItResult -Skipped -Because` puts the reason in the JUnit report.
2. `dotnet format whitespace --folder` checks the C# part in both SDK images, without a project file.
3. `Test-ModuleManifest`, in the registry step, accepts `NestedModules` and a `RequiredModules` entry that the local
   registry provides.
4. Builder's criteria about concurrent builds and cancellation still hold when the runspace runs PowerShell hooks one
   at a time.
5. A whole C# 14 projection, such as the `library` fixture's, compiles with the Roslyn 5.0 of pwsh 7.6. Probe 1 tried
   a single construct.

## 8. What the implementation found

**Probe 7 needs manifests.** PowerShell resolves the base types of a module's classes when it reads the module, and
`using module` of a bare `.psm1` whose classes derive from C# fails with "Unable to find type". A module whose classes
derive from Builder's has a manifest that requires `Builder`. So the targets are `tests/Targets/Targets.psm1` with
`Targets.psd1`, and `Update-Builder` writes, for each `X.psm1`, the module `X.Builders.g.psm1`, which starts with
`using module ./X.psd1`, and its manifest `X.Builders.g.psd1`. The builders that the criteria write by hand are the
module `tests/Probes`, and the objects that they build are `Probes/Objects.psm1`, another module, as probe 7 requires
of a type argument.

**PowerShell classes as builders.** A PowerShell class overrides C#'s protected abstract and virtual members, as
`hidden` methods, and calls its base's protected instance members with `$this`, but not its protected static ones. It
must implement every abstract member, or its type cannot be created. PowerShell has no abstract class, so a generated
builder that C# would leave abstract implements the member with a `NotImplementedException`, and its constructor
refuses to make the class itself. C#'s `new TBuilder()` makes a PowerShell class, so the collection builders take
PowerShell builders. C# may call a hook on a thread of the pool: a class method runs there through its runspace, and a
script block that the method runs does too. AC-BUILD-002 and AC-BUILD-007 hold.

**Scopes of `using`.** In a Pester file, `using namespace` does not reach the `It` blocks, so the tests name C# types
in full, such as `[Builder.PowerShell.Reference[string]]`. The classes that `using module` brings do reach them, and
the script blocks that a hook runs. A test file's `using module` does not reach the functions of a file that it
dot-sources, so the tests' helpers name no product type.

**Add-Type.** It gives each assembly a name of its own, so the loader finds a module's DLL by its folder in the cache.
Given references, it leaves out its defaults, .NET's reference assemblies in `$PSHOME/ref` and PowerShell's own, so
the loader passes them too. A warning fails the compile. `RAC_POWERSHELL_CACHE` moves the cache. A new DLL is renamed
into place, and the rename is tried again, because a scanner may hold a new file for a moment.

**Calls.** A script block that throws reaches C# as a `RuntimeException`, with the original exception inside. PowerShell
chooses between overloads by their arguments, and a script block finds the overload that takes a delegate. A generic
method takes its type arguments as literals, such as `$list.Select[int]({ ... })`. `[type]'System.Func``2'` gives a
type whose `MakeGenericType` fails, where the literal ``[System.Func`2]`` works.

**Values.** PowerShell gives a `[string]` parameter an empty string for `$null`, so a test passes `[NullString]::Value`.
Its index operator gives nothing when an indexer throws, so a test calls `get_Item`. `-eq` ignores the case of
strings, so the tests compare with `-ceq`. Variable names ignore case too: in `Update-Builder`, a loop variable
`$target` overwrote the parameter `$Target`.

**The analyzer.** PSScriptAnalyzer loads no module, so a type of a product that a class names is unknown to it, which
it reports as information; `build.ps1` leaves information out. It wants `ShouldProcess` in a function whose verb
changes state, and singular nouns.

**Breakages.** The criteria catch the 8 breakages of Saga, the 10 of Result and the 17 of Builder, 3 of them in
`BuilderGen`. A breakage must still compile, and Add-Type fails on a warning: one that tested `builtReference is not
null` made the nullable analysis warn of a later dereference (CS8602), so it tests `instantiateResult.IsSuccess`
instead. Each breakage is a full `rac test` in a new container, and a generator's breakage adds two `rac run`: Builder's
17 took 32 minutes one at a time, and 14.5 with `Test-Breakage -ThrottleLimit 3`, which gives each worker its own copy.

**§7, confirmed.** Pester 6.3.0 writes the reason of `Set-ItResult -Skipped` in the JUnit report. `dotnet format
whitespace --folder` checks the C# of `modules/` in both SDK images. `Test-ModuleManifest` accepts `NestedModules` and a
module that the local registry provides. The `library` fixture's C# compiles with pwsh 7.6's Roslyn.

## Verification

1. After step 1: `dotnet test tests/RaC.Scaffold.Tests -c Release` passes on both frameworks after
   `scripts/Update-PackDigest.ps1`. `scripts/Test-GoldenWorkspace.ps1 -Name 'powershell/*'`: in every case the module
   compiles and loads on each version, PSScriptAnalyzer and `dotnet format` accept the workspace, and each test fails
   with its ID and reason.
2. For each example, `scripts/Test-Example.ps1 -Name '<Example>.PowerShell'`: every criterion passes, and Saga's four
   pending criteria are skipped with their reasons.
3. `scripts/Test-Breakage.ps1` for each example: every breakage is caught by the criteria that it names.
4. In a new clone, `rac publish` Result, then `rac test` Builder, which takes Result from `Registries/.powershell`.
5. `rac scaffold --diff` on each example keeps every file.
6. `rac test` on this repository, and the container workflow on a pull request.
