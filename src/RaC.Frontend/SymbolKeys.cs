using Microsoft.CodeAnalysis;

namespace RaC.Frontend;

/// <summary>
/// Names a symbol the same way in every compilation of the workspace: by its declaring assembly, its type and, for a
/// method, its arity and ordered parameter types. Reflection gives the same key for the same member (RaC.Compiler).
/// </summary>
public static class SymbolKeys
{
    public static string Key(ISymbol symbol)
    {
        var assembly = symbol.ContainingAssembly.Name;
        if (symbol is INamedTypeSymbol type) return $"{assembly}:{FullName(type)}";
        var key = $"{assembly}:{FullName(symbol.ContainingType)}.{symbol.MetadataName}";
        if (symbol is not IMethodSymbol method) return key;
        var args = method.Parameters.Select(p => Signature(p.Type) + (p.RefKind == RefKind.None ? "" : "&"));
        return $"{key}`{method.Arity}({string.Join(",", args)})";
    }

    /// <summary>The name that reflection gives as Type.FullName: nested types after a plus, generic arity after a backtick.</summary>
    public static string FullName(INamedTypeSymbol type) => type.ContainingType != null
        ? FullName(type.ContainingType) + "+" + type.MetadataName
        : type.ContainingNamespace.IsGlobalNamespace ? type.MetadataName
        : type.ContainingNamespace.ToDisplayString() + "." + type.MetadataName;

    private static string Signature(ITypeSymbol type) => type switch
    {
        ITypeParameterSymbol p => (p.TypeParameterKind == TypeParameterKind.Method ? "!!" : "!") + p.Ordinal,
        IArrayTypeSymbol a => Signature(a.ElementType) + "[]",
        INamedTypeSymbol n when n.IsGenericType => FullName(n.OriginalDefinition) + "<" + string.Join(",", n.TypeArguments.Select(Signature)) + ">",
        INamedTypeSymbol n => FullName(n),
        _ => type.ToDisplayString()
    };

    /// <summary>Whether a type is the RaC.Sdk type of this metadata name, such as RaC.Sdk.ISatisfies`1.</summary>
    public static bool IsSdk(ITypeSymbol? type, string metadataName) =>
        type is INamedTypeSymbol named && named.ContainingAssembly?.Name == "RaC.Sdk" && FullName(named.OriginalDefinition) == metadataName;

    /// <summary>The nearest base type, from the type itself, that is this RaC.Sdk type.</summary>
    public static INamedTypeSymbol? SdkBase(ITypeSymbol type, string metadataName)
    {
        for (var current = type as INamedTypeSymbol; current != null; current = current.BaseType)
            if (IsSdk(current, metadataName)) return current;
        return null;
    }

    public static bool DerivesFrom(ITypeSymbol type, string metadataName) =>
        type is INamedTypeSymbol { BaseType: { } parent } && SdkBase(parent, metadataName) != null;

    public static bool Implements(ITypeSymbol type, string metadataName) => type.AllInterfaces.Any(i => IsSdk(i, metadataName));
}
