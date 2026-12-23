using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace RaC.Frontend;

/// <summary>What the sources write for a property of a concept, read from the syntax and never run.</summary>
internal static class PropertySyntax
{
    /// <summary>
    /// The type that declares a property, from the type up through its base types in the sources. Null when the
    /// declaration that applies is RaC.Sdk's own default.
    /// </summary>
    public static INamedTypeSymbol? Declaring(INamedTypeSymbol type, string property)
    {
        for (var current = type; current != null; current = current.BaseType)
            if (current.GetMembers(property).OfType<IPropertySymbol>().Any())
                return current.Locations.Any(l => l.IsInSource) ? current : null;
        return null;
    }

    public static IPropertySymbol? Property(INamedTypeSymbol type, string name) =>
        type.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault();

    /// <summary>The expression that a property of a type returns: => expression, a getter that returns it, or an initializer.</summary>
    public static ExpressionSyntax? Expression(INamedTypeSymbol type, string name)
    {
        var owner = Declaring(type, name) ?? type;
        foreach (var reference in Property(owner, name)?.DeclaringSyntaxReferences ?? [])
            if (reference.GetSyntax() is PropertyDeclarationSyntax property)
            {
                if (property.ExpressionBody != null) return property.ExpressionBody.Expression;
                if (property.Initializer != null) return property.Initializer.Value;
                var getter = property.AccessorList?.Accessors.FirstOrDefault(a => a.IsKind(SyntaxKind.GetAccessorDeclaration));
                if (getter?.ExpressionBody != null) return getter.ExpressionBody.Expression;
                if (getter?.Body?.Statements is [ReturnStatementSyntax { Expression: { } returned }]) return returned;
            }
        return null;
    }
}
