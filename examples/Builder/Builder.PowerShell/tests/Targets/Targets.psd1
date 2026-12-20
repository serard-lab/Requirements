# The manifest of the targets. PowerShell imports Builder, whose attribute marks them, before it reads them.
@{
    RootModule        = 'Targets.psm1'
    ModuleVersion     = '1.0.0'
    RequiredModules   = @('Builder')
    FunctionsToExport = @()
    CmdletsToExport   = @()
    VariablesToExport = @()
    AliasesToExport   = @()
}
