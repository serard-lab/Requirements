BeforeAll {
    Import-Module RacSampleApp
}

Describe 'Get-RacSampleWelcome' {
    It 'uses the published package' {
        Get-RacSampleWelcome -Name 'RaC' | Should -BeExactly 'Hello, RaC!'
    }
}
