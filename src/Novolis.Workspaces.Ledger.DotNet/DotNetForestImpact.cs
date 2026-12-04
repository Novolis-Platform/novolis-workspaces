using Novolis.Workspaces.Ledger;

namespace Novolis.Workspaces.Ledger.DotNet;

/// <summary>Expands a footprint through the package map into packages and repositories.</summary>
public static class DotNetForestImpact
{
    /// <summary>
    /// Computes impact nodes (package ids and repository names) for the given footprint.
    /// </summary>
    public static WorkItemImpact Compute(
        WorkItemFootprint footprint,
        string checkoutRoot,
        string? packageMapPath = null)
    {
        ArgumentNullException.ThrowIfNull(footprint);
        ArgumentException.ThrowIfNullOrWhiteSpace(checkoutRoot);
        checkoutRoot = Path.GetFullPath(checkoutRoot);
        packageMapPath ??= Path.Combine(
            checkoutRoot,
            "novolis-governance",
            "build",
            "generated",
            "Novolis.PackageToProject.props");

        var entries = PackageToProjectMapReader.Read(packageMapPath, checkoutRoot);
        var graph = PackageReferenceGraphBuilder.Build(entries);
        var packagesByRepo = entries
            .GroupBy(e => e.RepositoryName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(e => e.PackageId).ToArray(), StringComparer.OrdinalIgnoreCase);
        var repoByPackage = entries.ToDictionary(
            e => e.PackageId,
            e => e.RepositoryName,
            StringComparer.OrdinalIgnoreCase);

        var nodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var repo in footprint.ChangedRepos)
        {
            nodes.Add(repo);
            if (!packagesByRepo.TryGetValue(repo, out var packageIds))
                continue;
            foreach (var packageId in packageIds)
            {
                foreach (var downstream in graph.GetDownstream(packageId))
                {
                    nodes.Add(downstream);
                    if (repoByPackage.TryGetValue(downstream, out var downstreamRepo))
                        nodes.Add(downstreamRepo);
                }
            }
        }

        return new WorkItemImpact(nodes.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray());
    }
}
