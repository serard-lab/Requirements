# The manifest of the builders that the criteria write by hand. PowerShell imports Builder, whose C# classes they derive
# from, before it reads them.
@{
    RootModule        = 'Probes.psm1'
    ModuleVersion     = '1.0.0'
    RequiredModules   = @('Builder')
    FunctionsToExport = @()
    CmdletsToExport   = @()
    VariablesToExport = @()
    AliasesToExport   = @()
}
