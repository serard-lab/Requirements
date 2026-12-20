# The manifest of Shapes, which rac publish puts in the local registry. Shapes.Types.psm1 compiles and loads its
# C# types, in Types/, first. Then Shapes.psm1 declares its PowerShell types, which may use them.
@{
    RootModule        = 'Shapes.psm1'
    NestedModules     = @('Shapes.Types.psm1')
    ModuleVersion     = '0.1.0'
    GUID              = '2468dede-dbd9-8eda-8d00-a2747d82d887'
    PowerShellVersion = '7.7'
    FunctionsToExport = @()
    CmdletsToExport   = @()
    VariablesToExport = @()
    AliasesToExport   = @()
}
