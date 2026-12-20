# Third-party software

RaC is licensed under the [MIT License](LICENSE). The software it uses keeps its own license.

## Shipped with RaC

| Artifact | Third-party content |
| --- | --- |
| RaC.Sdk and RaC.Graph NuGet packages | None |
| RaC.Frontend NuGet package | None. It declares Roslyn's Microsoft.CodeAnalysis.CSharp.Workspaces (MIT) as a dependency, which NuGet downloads with its own license, together with Humanizer.Core and System.Composition (both MIT). |
| RaC.Compiler NuGet package | None. It declares RaC.Frontend as a dependency. |
| RaC.Scaffold and RaC.Scaffold.Files, not published yet | None |
| RaC.Templates.CSharp, RaC.Templates.PHP, RaC.Templates.PowerShell, RaC.Templates.Python, RaC.Templates.Rust and RaC.Templates.TypeScript, not published yet | None. They are under MIT-0, so the files they generate carry no notice. |
| The standalone `rac` executable, built locally and not distributed yet | The .NET runtime, Roslyn with its Workspaces layer, Humanizer.Core, System.Composition and YamlDotNet, all MIT. Their notices must go with it when it is distributed. |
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

Exact versions are in [Directory.Packages.props](Directory.Packages.props) and [package-lock.json](tools/vscode-rac/package-lock.json).
