using System.Text.RegularExpressions;
using Novolis.Workspaces.Ledger;

namespace Novolis.Workspaces.Ledger.DotNet;

/// <summary>
/// Builds a dependency graph where an edge from A to B means B references A
/// (changing A impacts B).
/// </summary>
public static class PackageReferenceGraphBuilder
{
    static readonly Regex PackageRefRegex = new(
        """
        <(?:PackageReference|LibraryReference)\s+Include="(?<id>Novolis\.[^"]+)"
        """,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace);

    static readonly Regex ProjectRefRegex = new(
        """
        <ProjectReference\s+Include="(?<path>[^"]+\.csproj)"
        """,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace);

    /// <summary>Creates an impact graph from map entries and their project files.</summary>
    public static MemoryDependencyGraph Build(IReadOnlyList<PackageProjectEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var byId = entries.ToDictionary(e => e.PackageId, StringComparer.OrdinalIgnoreCase);
        var byProjectPath = entries.ToDictionary(
            e => Path.GetFullPath(e.ProjectPath),
            e => e.PackageId,
            StringComparer.OrdinalIgnoreCase);
        var graph = new MemoryDependencyGraph();

        foreach (var entry in entries)
        {
            if (!File.Exists(entry.ProjectPath))
                continue;
            var text = File.ReadAllText(entry.ProjectPath);
            foreach (Match match in PackageRefRegex.Matches(text))
            {
                var dependencyId = match.Groups["id"].Value.Trim();
                if (byId.ContainsKey(dependencyId))
                    graph.AddEdge(dependencyId, entry.PackageId);
            }

            var projectDir = Path.GetDirectoryName(entry.ProjectPath)!;
            foreach (Match match in ProjectRefRegex.Matches(text))
            {
                var relative = match.Groups["path"].Value.Trim().Replace('/', Path.DirectorySeparatorChar);
                var absolute = Path.GetFullPath(Path.Combine(projectDir, relative));
                if (byProjectPath.TryGetValue(absolute, out var dependencyId))
                    graph.AddEdge(dependencyId, entry.PackageId);
            }
        }

        return graph;
    }
}
