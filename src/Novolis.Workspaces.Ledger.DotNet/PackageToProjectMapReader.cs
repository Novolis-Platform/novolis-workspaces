using System.Text.RegularExpressions;

namespace Novolis.Workspaces.Ledger.DotNet;

/// <summary>Reads a generated PackageId → project path props file.</summary>
public static class PackageToProjectMapReader
{
    static readonly Regex EntryRegex = new(
        """
        <NovolisPackageProject\s+Include="(?<id>[^"]+)">\s*
        <ProjectPath>\s*(?<path>[^<]+?)\s*</ProjectPath>
        """,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace);

    /// <summary>
    /// Loads map entries, resolving <c>$(NovolisLibraryRoot)</c> against <paramref name="checkoutRoot"/>.
    /// </summary>
    public static IReadOnlyList<PackageProjectEntry> Read(string mapPath, string checkoutRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(checkoutRoot);
        checkoutRoot = Path.GetFullPath(checkoutRoot);
        var text = File.ReadAllText(mapPath);
        var entries = new List<PackageProjectEntry>();
        foreach (Match match in EntryRegex.Matches(text))
        {
            var id = match.Groups["id"].Value.Trim();
            var raw = match.Groups["path"].Value.Trim()
                .Replace("$(NovolisLibraryRoot)", checkoutRoot, StringComparison.OrdinalIgnoreCase)
                .Replace('/', Path.DirectorySeparatorChar);
            var projectPath = Path.GetFullPath(raw);
            var relative = Path.GetRelativePath(checkoutRoot, projectPath);
            var repo = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
            entries.Add(new PackageProjectEntry(id, projectPath, repo));
        }

        return entries;
    }
}
