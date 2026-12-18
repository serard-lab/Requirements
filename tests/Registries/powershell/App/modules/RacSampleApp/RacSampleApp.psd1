@{
    RootModule        = 'RacSampleApp.psm1'
    ModuleVersion     = '0.1.0'
    GUID              = '5f0c2a0e-6f0b-4f0f-9d0e-2b7a6a1f3c02'
    Author            = 'RaC'
    Description       = 'A sample product for the local registry.'
    PowerShellVersion = '7.6'
    RequiredModules   = @(@{ ModuleName = 'RacSampleBase'; RequiredVersion = '0.1.0' })
    FunctionsToExport = @('Get-RacSampleWelcome')
    CmdletsToExport   = @()
    VariablesToExport = @()
    AliasesToExport   = @()
}
