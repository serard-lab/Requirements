using RaC.Templates.PHP.Php84.PHPUnit;

namespace RaC.Templates.PHP.Php85.PHPUnit;

/// <summary>
/// PHP 8.5 with PHPUnit: the files of php84/phpunit, for PHP 8.5 only. A change to a template of php84 also changes
/// this output, so its own golden files catch it. Its expected output is in Golden/.
/// </summary>
public class Php85PHPUnitProfile : Php84PHPUnitProfile
{
    public override PhpVersion Version => PhpPack.Php85;
}
