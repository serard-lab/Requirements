using RaC.Templates.CSharp.CSharp15.MSTest;

namespace RaC.Templates.CSharp.CSharp14.MSTest;

/// <summary>
/// C# 14 on .NET 10 with MSTest: the files of csharp15/mstest, with the framework, language version, SDK and image of
/// this version. A change to a template of csharp15 also changes this output, so its own golden files catch it.
/// Its expected output is in Golden/.
/// </summary>
public class CSharp14MSTestProfile : CSharp15MSTestProfile
{
    public override CSharpVersion Version => CSharpPack.CSharp14;
}
