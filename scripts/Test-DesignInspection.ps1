#requires -Version 7.0
<#
.SYNOPSIS
Changes the C# that was generated from the Saga system, builds it, and takes the changes back to the system.
.DESCRIPTION
The tests of RaC.Modeling.Tests inspect C# as text, in memory. This script does it for real with the rac command, on a
copy of the Saga fixture under .rac/design-inspection: it accepts the designs, generates the C# of Orders, adds a public
operation to its component class and changes the type of a field of a shared message, and builds the result with the
.NET SDK of this computer. rac design inspect must then propose the operation as a refinement of Orders and the type as
an edit of the system text, and name Payments among those that the type concerns. After rac design apply, the system
text must differ by that one type, every other file of the models must keep its bytes, and inspect, derive and generate
must be clean. An export of the designs that nobody changed must also be clean. The system then renames the field,
which a private method of Orders uses: rac design patch must rename it with that use, and the code must build again once
it is generated. Returns one object with the findings,
what was written and the problems, and throws when there is a problem.

With -Target php, Payments and Contracts are generated in PHP instead and read with PHP's own tokenizer, through the
toolchain of each workspace: the PHP of this computer on Windows when it has one, otherwise the container. The tokenizer
must still write the declarations that the tests of RaC.Modeling.Tests have as fixtures. A private change must be clean,
a public method that may be a property or an operation must be ambiguous, and a changed field of a shared message and a
new public operation must become a proposal for the system and one for the refinement of Payments.

With -Target rust, Orders and Contracts are generated in Rust and read with syn, in a reader that cargo builds in
.rac/inspect of each workspace: the cargo of this computer on Windows when it has one, otherwise the container. The
reader must write the fixtures of RaC.Modeling.Tests. A private change must be clean, a renamed field must be ambiguous,
and a changed field of a shared message and a new public function must become a proposal for the system and one for
the refinement of Orders.

With -Target powershell, Payments and Contracts are generated as PowerShell modules. PowerShell's parser reads their
scripts, without importing them, and RaC's C# reader reads the C# types that they compile. A hidden member must be
clean, a renamed field of a C# record must be ambiguous, and a changed field and a new public method of a PowerShell
class must become the two proposals.

With -Target python, Payments and Contracts are generated in Python and read with Python's ast module, without importing
them: the Python of this computer on Windows when it is the toolchain's version or newer, otherwise the container. A
protected member must be clean, a renamed field of a dataclass must be ambiguous, and a changed field and a new public
method must become the two proposals.

With -Target typescript, Orders and Contracts are generated in TypeScript and read with TypeScript's own parser, in a
script that Node runs with the typescript package that its lock file pins, which npm installs in .rac/inspect of each
workspace: the Node of this computer on Windows when it has one, otherwise the container. A private member must be clean,
a renamed field must be ambiguous, and a changed field and a new public method must become the two proposals.
.PARAMETER Target
The language of the code: csharp, the default, php, powershell, python, rust or typescript.
.PARAMETER Framework
The framework of the rac that is built and run.
.PARAMETER Configuration
Build configuration of rac.
.PARAMETER NoBuild
Use the rac that is already built.
.PARAMETER Keep
Leave the copy in place, to look at what was written.
.PARAMETER PassThru
Return the object even when there is a problem, instead of throwing.
.EXAMPLE
./scripts/Test-DesignInspection.ps1
.EXAMPLE
./scripts/Test-DesignInspection.ps1 -Keep -PassThru | Format-List
.EXAMPLE
./scripts/Test-DesignInspection.ps1 -Target php -NoBuild
.EXAMPLE
./scripts/Test-DesignInspection.ps1 -Target rust -NoBuild -PassThru | Format-List
#>
[CmdletBinding()]
param(
    [ValidateSet('csharp', 'php', 'powershell', 'python', 'rust', 'typescript')][string]$Target,
    [ValidateSet('net10.0', 'net11.0')][string]$Framework,
    [ValidateSet('Debug', 'Release')][string]$Configuration,
    [switch]$NoBuild,
    [switch]$Keep,
    [switch]$PassThru
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-DesignInspection.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-DesignInspection @PSBoundParameters
