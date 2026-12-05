using System.Text.RegularExpressions;

namespace Novolis.Work.GitHub;

/// <summary>Parses a GitHub origin URL into an owner and repository name.</summary>
public static class GitHubRepositoryAddress
{
    private static readonly Regex RemoteRegex = new(
        @"^(?:https?://(?:www\.)?github\.com/|git@github\.com:|ssh://(?:git@)?github\.com/|git://github\.com/)(?<owner>[A-Za-z0-9_.-]+)/(?<name>[A-Za-z0-9_.-]+?)(?:\.git)?(?:[/?#].*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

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
        var match = RemoteRegex.Match(remote.Trim());
        if (!match.Success)
            return false;
        owner = match.Groups["owner"].Value;
        name = StripGitSuffix(match.Groups["name"].Value);
        return owner.Length > 0 && name.Length > 0;
    }

    private static string StripGitSuffix(string name) =>
        name.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
}