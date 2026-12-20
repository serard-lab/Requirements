# The image that rac test runs this workspace in. rac.toolchain.json names this file. The .NET SDK holds PowerShell 7.7.
FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:2a660309f71c98a08ed4f643fa97af262918c1ceb692121c05b08ad9b5e36e01
# The modules that build.ps1 imports, at the same versions, for every user. With Stop, a failed install fails the build.
RUN pwsh -NoProfile -NonInteractive -Command '$ErrorActionPreference = "Stop"; \
    Install-PSResource -Name Pester -Version "[6.3.0]" -Repository PSGallery -Scope AllUsers -TrustRepository; \
    Install-PSResource -Name PSScriptAnalyzer -Version "[1.25.0]" -Repository PSGallery -Scope AllUsers -TrustRepository'
