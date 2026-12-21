using RaC.Scaffold;
using RaC.Scaffold.Model;
using RaC.Templates.CSharp.CSharp15.MSTest;
using RaC.Templates.CSharp.CSharp15.MSTest.Templates;
using RaC.Templates.CSharp.CSharp15.Product.Templates;

namespace RaC.Templates.CSharp.CSharp15.Product;

/// <summary>
/// C# 15 on .NET 11 with MSTest, and the product itself: a project that holds the types of the model, which the tests
/// reference. It is for a product that does not exist yet, such as the one that rac design generate derives from a UML
/// design. The mstest profile stays the default: a specification is written against a C# product that already exists,
/// and that profile never writes one. A model without a product gives the tests alone. Its expected output is in Golden/.
/// </summary>
public class CSharp15ProductProfile : CSharp15MSTestProfile
{
    public CSharp15ProductProfile()
    {
        Templates =
        [
            .. Replace<PackagesProps>(Replace<SolutionFile>(Replace<TestsProject>(base.Templates, new ProductTestsProject()), new ProductSolutionFile()), new ProductPackagesProps()),
            new ProductBuildTargets(),
            new ProductProject(),
            new ProductTypes(),
            new ProductNuGetConfig(),
            new WireCodec(),
            new PayloadTests()
        ];
    }

    public override string Name => "product";
    public override bool WritesProduct => true;
    public override IReadOnlyList<FileTemplate<CSharpWorkspace>> Templates { get; }

    protected override CSharpWorkspace Workspace(ScaffoldModel model) => new(model, Version, model.Product);
}
