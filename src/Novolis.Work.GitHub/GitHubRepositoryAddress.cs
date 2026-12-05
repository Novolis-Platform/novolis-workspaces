using System.Text.RegularExpressions;

namespace Novolis.Work.GitHub;

/// <summary>Parses a GitHub origin URL into an owner and repository name.</summary>
public static partial class GitHubRepositoryAddress
{
    /// <summary>Reads <paramref name="remote"/> when it points at a GitHub repository.</summary>
    /// <param name="remote">Origin URL or <c>git@github.com:owner/name.git</c> path.</param>
    /// <param name="owner">Repository owner when the method returns true.</param>
    /// <param name="name">Repository name when the method returns true.</param>
    public static bool TryParse(string? remote, out string owner, out string name)
    {
        owner = string.Empty;
        name = string.Empty;
        if (string.IsNullOrWhiteSpace(remote))
            return false;
        var match = Remote().Match(remote.Trim());
        if (!match.Success)
            return false;
        owner = match.Groups["owner"].Value;
        name = match.Groups["name"].Value;
        if (name.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];
        return owner.Length > 0 && name.Length > 0;
    }

    [GeneratedRegex(
        @"^(?:https?://(?:www\.)?github\.com/|git@github\.com:|ssh://(?:git@)?github\.com/|git://github\.com/)(?<owner>[A-Za-z0-9_.-]+)/(?<name>[A-Za-z0-9_.-]+?)(?:\.git)?(?:[/?#].*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Remote();
}
