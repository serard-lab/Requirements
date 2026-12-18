using RaC.Scaffold.Files;
using RaC.Scaffold.Model;

namespace RaC.Scaffold;

/// <summary>
/// Carries the structure of a product between RaC and one language. C# is the language that models the others: the C#
/// transformer also reads, and what it reads is the model that every transformer projects.
/// </summary>
public interface ITransformer
{
    /// <summary>
    /// The sources of a product that has the model's structure, and whose bodies fail with the operation they leave
    /// out. Paths are relative to the product's folder. When the language lacks a concept of the model, the transformer
    /// writes a class that simulates it.
    /// </summary>
    /// <exception cref="ArgumentException">A name of the model cannot be written in this language.</exception>
    IReadOnlyList<PlannedFile> Project(ProductModel product);
}
