# The manifest of Result, which rac publish puts in the local registry. Result.Types.psm1 compiles and loads its
# C# types, in Types/, first. Then Result.psm1 declares its PowerShell types, which may use them.
@{
    RootModule        = 'Result.psm1'
    NestedModules     = @('Result.Types.psm1')
    ModuleVersion     = '0.2.0'
    GUID              = 'ce1e07e1-a3ad-8ae3-b5a4-d6833827df55'
    Description       = 'Immutable results that replace exceptions and null with explicit, composable success and failure values.'
    PowerShellVersion = '7.6'
    FunctionsToExport = @()
    CmdletsToExport   = @()
    VariablesToExport = @()
    AliasesToExport   = @()
}
