# The manifest of Saga, which rac publish puts in the local registry. Saga.Types.psm1 compiles and loads its
# C# types, in Types/, first. Then Saga.psm1 declares its PowerShell types, which may use them.
@{
    RootModule        = 'Saga.psm1'
    NestedModules     = @('Saga.Types.psm1')
    ModuleVersion     = '0.1.0'
    GUID              = 'ae26deea-fa7a-8711-bbd0-bd87d356c5fc'
    Description       = 'An order saga with payment retry and compensation.'
    PowerShellVersion = '7.6'
    FunctionsToExport = @()
    CmdletsToExport   = @()
    VariablesToExport = @()
    AliasesToExport   = @()
}
