using RaC.Templates.PowerShell.PowerShell76.Pester;

namespace RaC.Templates.PowerShell.PowerShell77.Pester;

/// <summary>
/// PowerShell 7.7 with Pester: the files of powershell76/pester, for PowerShell 7.7 only. A change to a template of
/// powershell76 also changes this output, so its own golden files catch it. Its expected output is in Golden/.
/// </summary>
public class PowerShell77PesterProfile : PowerShell76PesterProfile
{
    public override PowerShellVersion Version => PowerShellPack.PowerShell77;
}
