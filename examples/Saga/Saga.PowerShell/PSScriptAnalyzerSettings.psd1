# The settings of PSScriptAnalyzer, which build.ps1 -Task Analyze applies to every file of the workspace.
@{
    Severity     = @('Error', 'Warning')
    ExcludeRules = @(
        # The catalogue holds text such as an em dash, and pwsh reads UTF-8 without a byte order mark.
        'PSUseBOMForUnicodeEncodedFile',
        # The rule does not follow a variable from Pester's BeforeAll to the It blocks that read it.
        'PSUseDeclaredVarsMoreThanAssignments'
    )
    # The formatting rules, which Invoke-Formatter applies too.
    Rules        = @{
        PSPlaceOpenBrace           = @{ Enable = $true; OnSameLine = $true; NewLineAfter = $true; IgnoreOneLineBlock = $true }
        PSPlaceCloseBrace          = @{ Enable = $true; NewLineAfter = $false; IgnoreOneLineBlock = $true; NoEmptyLineBefore = $false }
        PSUseConsistentIndentation = @{ Enable = $true; Kind = 'space'; IndentationSize = 4; PipelineIndentation = 'IncreaseIndentationForFirstPipeline' }
        PSUseConsistentWhitespace  = @{
            Enable                                  = $true
            CheckInnerBrace                         = $true
            CheckOpenBrace                          = $true
            CheckOpenParen                          = $true
            CheckOperator                           = $true
            CheckPipe                               = $true
            CheckPipeForRedundantWhitespace         = $true
            CheckSeparator                          = $true
            CheckParameter                          = $true
            # The = of a hashtable on several lines is aligned instead, as the next rule asks.
            IgnoreAssignmentOperatorInsideHashTable = $true
        }
        PSAlignAssignmentStatement = @{ Enable = $true; CheckHashtable = $true }
    }
}
