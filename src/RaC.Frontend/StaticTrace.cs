using RaC.Graph;

namespace RaC.Frontend;

/// <summary>The trace that the sources alone give: structure and navigation sites, no evidence.</summary>
public static class StaticTrace
{
    /// <summary>Reads the build of one configuration and framework under the root, and exports its structure.</summary>
    /// <param name="verify">Refuse sources that changed since the build and any compilation error, as the trace does.</param>
    public static async Task<(Snapshot Snapshot, StaticModel Model)> ReadAsync(string root, string configuration, string framework, bool verify,
        CancellationToken cancel = default)
    {
        var manifests = Manifest.ForSpecifications(Manifest.Discover(root, configuration, framework));
        if (manifests.Count == 0)
            throw new InvalidDataException($"No {Manifest.FileName} for {configuration} {framework} under {root}. Build first: dotnet build -c {configuration} -f {framework}.");
        using var workspace = ManifestWorkspace.Load(root, manifests, verify);
        var model = await StaticReader.ReadAsync(workspace, verify, cancel: cancel);
        if (verify && model.HasErrors)
            throw new InvalidDataException(string.Join(Environment.NewLine, model.Diagnostics.Select(d => $"{d.File}:{d.Line + 1}:{d.Column + 1}: {d.Id} {d.Message}")));
        return (model.Graph.Export(framework, DateTimeOffset.UtcNow, model.Sources, model.Sites.ToArray()), model);
    }
}
