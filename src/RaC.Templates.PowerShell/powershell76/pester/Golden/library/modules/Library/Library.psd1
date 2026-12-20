# The manifest of Library, which rac publish puts in the local registry. Library.Types.psm1 compiles and loads its
# C# types, in Types/, first. Then Library.psm1 declares its PowerShell types, which may use them.
@{
    RootModule        = 'Library.psm1'
    NestedModules     = @('Library.Types.psm1')
    ModuleVersion     = '0.1.0'
    GUID              = '240e6191-cb1f-819b-937b-db252a0da0dc'
    PowerShellVersion = '7.6'
    FunctionsToExport = @()
    CmdletsToExport   = @()
    VariablesToExport = @()
    AliasesToExport   = @()
}
