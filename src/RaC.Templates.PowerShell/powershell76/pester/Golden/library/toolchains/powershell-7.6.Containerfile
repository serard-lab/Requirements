# The image that rac test runs this workspace in. rac.toolchain.json names this file. The .NET SDK holds PowerShell 7.6.
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:8e275ae10c1e25bad09a33afd15ae38a96fb8c7b7183b3a158a35d58e4dd46da
# The modules that build.ps1 imports, at the same versions, for every user. With Stop, a failed install fails the build.
RUN pwsh -NoProfile -NonInteractive -Command '$ErrorActionPreference = "Stop"; \
    Install-PSResource -Name Pester -Version "[6.3.0]" -Repository PSGallery -Scope AllUsers -TrustRepository; \
    Install-PSResource -Name PSScriptAnalyzer -Version "[1.25.0]" -Repository PSGallery -Scope AllUsers -TrustRepository'
