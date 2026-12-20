# The manifest of BuilderGen, which rac publish puts in the local registry with Builder. Its command, Update-Builder,
# writes the builders of PowerShell classes, which derive from Builder's. It formats them with PSScriptAnalyzer's
# Invoke-Formatter.
@{
    RootModule        = 'BuilderGen.psm1'
    ModuleVersion     = '0.2.0'
    GUID              = '9ebae8ee-745d-4699-9d98-d07c85cdf259'
    Description       = 'Writes the builders of the PowerShell classes that a Builder attribute marks.'
    PowerShellVersion = '7.6'
    RequiredModules   = @(@{ ModuleName = 'PSScriptAnalyzer'; ModuleVersion = '1.25.0' })
    FunctionsToExport = @('Update-Builder')
    CmdletsToExport   = @()
    VariablesToExport = @()
    AliasesToExport   = @()
}
