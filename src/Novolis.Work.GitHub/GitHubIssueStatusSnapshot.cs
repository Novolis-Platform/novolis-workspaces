using Novolis.Work;

namespace Novolis.Work.GitHub;

/// <summary>Planning statuses for a repository and the status currently on each issue.</summary>
public sealed class GitHubIssueStatusSnapshot
{
    /// <summary>Creates a snapshot.</summary>
    public GitHubIssueStatusSnapshot(
        IReadOnlyList<WorkIssueStatus> options,
        IReadOnlyDictionary<int, WorkIssueStatus> byNumber)
    {
        Options = options;
        ByNumber = byNumber;
    }

    /// <summary>Statuses in GitHub display order.</summary>
    public IReadOnlyList<WorkIssueStatus> Options { get; }

    /// <summary>Status by issue number. Issues with no status are absent.</summary>
    public IReadOnlyDictionary<int, WorkIssueStatus> ByNumber { get; }
}
