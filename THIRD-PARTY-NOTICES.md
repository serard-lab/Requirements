# Third-party software

RaC is licensed under the [MIT License](LICENSE). The software it uses keeps its own license.

## Shipped with RaC

| Artifact | Third-party content |
| --- | --- |
| RaC.Sdk and RaC.Graph NuGet packages | None |
| RaC.Frontend NuGet package | None. It declares Roslyn's Microsoft.CodeAnalysis.CSharp.Workspaces (MIT) as a dependency, which NuGet downloads with its own license, together with Humanizer.Core and System.Composition (both MIT). |
| RaC.Compiler NuGet package | None. It declares RaC.Frontend as a dependency. |
| RaC.Scaffold and RaC.Scaffold.Files, not published yet | None |
| RaC.Interchange.Sysml, RaC.Interchange.Uml, RaC.Interchange.CSharp, RaC.Modeling.Transformations and RaC.Modeling.Design, not published yet | None. RaC.Modeling.Transformations declares YamlDotNet (MIT) as a dependency, for the manifest. RaC.Interchange.CSharp declares Roslyn's Microsoft.CodeAnalysis.CSharp and Microsoft.CodeAnalysis.CSharp.Workspaces (MIT) as dependencies: it uses the parser to read C# sources, and the Workspaces layer to rename in them. The readers of SysML and of UML are RaC's own: no parser or UML library is referenced. |
| RaC.Interchange.ReqIF and RaC.Frontend.Exchange, not published yet | None. RaC.Interchange.ReqIF declares ReqIFSharp 11.0.0 (Apache-2.0, by Starion Group), which writes and reads ReqIF, and Microsoft.Extensions.Logging.Abstractions (MIT) as dependencies. Apache-2.0 asks that a distribution that carries ReqIFSharp carry its license and its NOTICE file too. RaC.Frontend.Exchange declares RaC.Frontend and RaC.Interchange.ReqIF. |
| RaC.Templates.CSharp, RaC.Templates.PHP, RaC.Templates.PowerShell, RaC.Templates.Python, RaC.Templates.Rust and RaC.Templates.TypeScript, not published yet | None. They are under MIT-0, so the files they generate carry no notice. RaC.Templates.PHP, RaC.Templates.PowerShell and RaC.Templates.Python carry the readers of declarations that `rac design inspect` runs with PHP, PowerShell and Python. RaC.Templates.TypeScript carries the TypeScript reader with its `package-lock.json`, which names typescript 6.0.3 (Apache-2.0, by Microsoft): npm downloads it, with its license, into `.rac/inspect` of the workspace that is inspected, and it is not part of RaC. RaC.Templates.Rust carries the sources of the Rust reader and its `Cargo.lock`, which name syn, quote and proc-macro2 (MIT or Apache-2.0) and unicode-ident (MIT or Apache-2.0, with Unicode-3.0 for its Unicode data), all by David Tolnay: cargo downloads them, with their own licenses, into `.rac/inspect` of the workspace that is inspected, and none of them is part of RaC. RaC.Templates.Python also carries the patcher that `rac design patch` runs with node, with its `package-lock.json`, which names pyright 1.1.414 (MIT, by Microsoft): npm downloads it, with its license, into `.rac/patch-tools/python` of the workspace, and it is not part of RaC. |
| The standalone `rac` executable, built locally and not distributed yet | The .NET runtime, Roslyn with its Workspaces layer, Humanizer.Core, System.Composition, YamlDotNet and Microsoft.Extensions.Logging.Abstractions, all MIT, and ReqIFSharp, Apache-2.0. Their notices must go with it when it is distributed, with the license and the NOTICE file of ReqIFSharp. |
| RaC Links, the VS Code extension | The npm packages bundled by [build.cjs](tools/vscode-rac/build.cjs) |

The extension contains `dist/NOTICE.md`, which is generated on each build from the files that were really bundled. It gives the version, license, source link and license text of every package.

| License | Bundled packages |
| --- | --- |
| MIT, ISC, BSD-2-Clause, Apache-2.0 | Most packages, including beautiful-mermaid, Inversify, Winston, vscode-languageclient and yaml |
| BlueOak-1.0.0 | minimatch, through vscode-languageclient. A permissive license: its notice must go with the code. |
| EPL-2.0 | Eclipse GLSP, Sprotty and elkjs. GLSP and Sprotty also offer GPL-2.0 with the Classpath exception; RaC uses them under EPL-2.0. |
| MPL-2.0 | @resvg/resvg-wasm |
| CC-BY-4.0 | The Codicons icon font, by Microsoft |

These packages are bundled and minified, with no change to their source. EPL-2.0 and MPL-2.0 apply to those packages, not to RaC's own code. The notice links to the source of the exact version used.

The build fails if a bundled package has a license outside this list, or no license text. To accept a new license, review its conditions, then update this file and the list in `build.cjs`.

## Used to build and test, not shipped

| Software | License |
| --- | --- |
| Microsoft.NET.Test.Sdk, MSTest and their dependencies | MIT |
| Roslyn: the compiler of the installed .NET SDK, and the Microsoft.CodeAnalysis packages that Builder's generator references | MIT |
| esbuild, @types/node, @types/vscode | MIT |
| TypeScript | Apache-2.0 |
| uml4net.xmi 9.4.1 and its dependencies, by Starion Group. [RaC.Modeling.Tests](tests/RaC.Modeling.Tests/IndependentUmlReaderTests.cs) reads with it the UML files that RaC writes. No product references it. | Apache-2.0 |
| SysML2Tools 0.3.0 (DemaConsulting.SysML2Tools.Tool), which [scripts/Test-ModelInterchange.ps1](scripts/Test-ModelInterchange.ps1) installs under `.rac/tools` and runs on the SysML files that RaC reads. It is not referenced, and not restored by a build. | MIT |

Exact versions are in [Directory.Packages.props](Directory.Packages.props) and [package-lock.json](tools/vscode-rac/package-lock.json).

The two tools above check RaC's own reader and writer, so their versions are the ones that were tested, and a newer one is a change to review:

| Tool | What was tested | What it does not check |
| --- | --- | --- |
| SysML2Tools 0.3.0 | `lint --strict-unresolved` and `export --format json` on the Saga fixture: 206 facts are the same as RaC's, among them the metadata values that name a literal, such as `Priority::Could`, and a copy with an unresolved type is refused at the same line and column. | It keeps as text the type of a conjugated port, the payload of a flow, specializations and aliases, and drops the body of a flow. RaC's facts about those are compared with nothing. |
| uml4net.xmi 9.4.1 | A strict read of the three UML files of the Saga fixture from another folder, before and after a rename: every element, owner, name, pointer, bound, direction and comment, and the provided and required interfaces of each port. | It reads. Nothing that it writes, or that another UML tool writes, has been given to RaC. |

ReqIFSharp is not among them: RaC writes and reads ReqIF with it, so it cannot check RaC's ReqIF on its own. The tests check what it writes with System.Xml.Linq as well, against the ReqIF schema, and with files whose identifiers were all regenerated, as a tool saves them. No requirements tool, such as ReqIF Studio, DOORS or Polarion, has read a file that RaC wrote, and no file that one of them wrote has been given to RaC.
