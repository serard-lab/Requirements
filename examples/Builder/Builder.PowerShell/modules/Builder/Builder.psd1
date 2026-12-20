# The manifest of Builder, which rac publish puts in the local registry. Builder.Types.psm1 compiles and loads its
# C# types, in Types/, first. Then Builder.psm1 declares its PowerShell types, which may use them.
@{
    RootModule        = 'Builder.psm1'
    NestedModules     = @('Builder.Types.psm1')
    ModuleVersion     = '0.2.0'
    GUID              = 'c601e9c7-4fba-8dac-a1e9-4b3cfd7e3214'
    Description       = 'Asynchronous object construction, with validation before construction and safe handling of circular object graphs.'
    PowerShellVersion = '7.6'
    RequiredModules   = @(@{ ModuleName = 'Result'; RequiredVersion = '0.2.0' })
    FunctionsToExport = @()
    CmdletsToExport   = @()
    VariablesToExport = @()
    AliasesToExport   = @()
}
