using System.Text.Json.Nodes;
using RaC.Scaffold.Files;
using RaC.Scaffold.Rendering;

namespace RaC.Templates.PHP.Php84.PHPUnit.Templates;

/// <summary>
/// The product's composer.json: its classes under the namespace of the C# product, and the packages it uses. The version
/// is the one of the C# product, which rac publish gives the package.
/// </summary>
public class ProductComposer : PhpTemplate
{
    /// <summary>The versions of Amp that the product's futures and cancellations accept.</summary>
    public const string AmpVersion = "^3.1";

    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace) =>
        workspace.Product == null ? [] : [Json($"{workspace.Product.Folder}/composer.json", Content(workspace, workspace.Product))];

    protected virtual JsonObject Content(PhpWorkspace workspace, PhpProduct product)
    {
        var package = new JsonObject { ["name"] = product.Package, ["version"] = product.Model.Version };
        if (product.Model.Description.Length > 0) package["description"] = product.Model.Description;
        package["type"] = "library";
        var require = new JsonObject { ["php"] = $">={workspace.Version.Php}" };
        if (PhpTransformer.UsesAmp(product.Model)) require[PhpTransformer.Amp] = AmpVersion;
        foreach (var (name, version) in product.Dependencies) require[name] = version;
        package["require"] = require;
        package["autoload"] = new JsonObject { ["psr-4"] = new JsonObject { [product.Namespace + @"\"] = "src/" } };
        return package;
    }
}

/// <summary>The product's classes, whose methods fail until someone writes them. The developer owns them.</summary>
public class ProductSources : PhpTemplate
{
    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace) => workspace.Product == null ? []
        : new PhpTransformer().Project(workspace.Product.Model).Select(file => file with { Path = $"{workspace.Product.Folder}/{file.Path}" });
}

/// <summary>
/// phpstan.dist.neon: PHPStan checks the product and the tests at its highest level, as PHP checks no types itself.
/// </summary>
public class PhpStanConfig : PhpTemplate
{
    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace) => [File("phpstan.dist.neon", Code.Of($"""
        parameters:
            level: max
            paths:
                - packages{(HasTests(workspace) ? Code.Of($"\n        - tests") : Code.Empty)}
        """))];

    /// <summary>
    /// Whether the workspace has a tests folder for the linters. A workspace without criteria, such as a shared package of
    /// a system, has none unless its messages have payloads, and both linters refuse to name a folder that does not exist.
    /// </summary>
    public static bool HasTests(PhpWorkspace workspace) => workspace.Model.Criteria.Count > 0 || PayloadTests.Any(workspace);
}

/// <summary>
/// .php-cs-fixer.dist.php: the PER coding style, for the packages and the tests. PHP-CS-Fixer refuses a PHP line newer
/// than those it knows, unless the configuration allows it.
/// </summary>
public class PhpCsFixerConfig : PhpTemplate
{
    public override IEnumerable<PlannedFile> Plan(PhpWorkspace workspace) => [File(".php-cs-fixer.dist.php", Code.Of($$"""
        <?php

        declare(strict_types=1);

        return (new PhpCsFixer\Config())
            ->setUnsupportedPhpVersionAllowed(true)
            ->setRules(['@PER-CS' => true])
            ->setFinder(PhpCsFixer\Finder::create()->in([__DIR__ . '/packages'{{(PhpStanConfig.HasTests(workspace) ? Code.Of($", __DIR__ . '/tests'") : Code.Empty)}}]));
        """))];
}
