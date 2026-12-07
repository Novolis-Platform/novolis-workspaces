namespace Novolis.Work;

/// <summary>
/// The issue a book is being written against. GitHub's In progress status is that issue.
/// An explicit choice wins until the writer turns linking off.
/// </summary>
public static class WorkActiveIssue
{
    /// <summary>Whether <paramref name="issue"/> is the open In progress stage.</summary>
    public static bool IsInProgress(WorkIssue issue) =>
        issue.State == WorkIssueState.Open
        && issue.Status is { KeepsOpen: true } status
        && (status.Name.Equals("In progress", StringComparison.OrdinalIgnoreCase)
            || (status.CategoryKey.Equals("started", StringComparison.OrdinalIgnoreCase)
                && status.Name.Contains("progress", StringComparison.OrdinalIgnoreCase)));

    /// <summary>The newest In progress issue, or <see langword="null"/> when none is in progress.</summary>
    public static WorkIssue? Choose(IReadOnlyList<WorkIssue> open)
    {
        ArgumentNullException.ThrowIfNull(open);
        return open
            .Where(IsInProgress)
            .OrderByDescending(issue => issue.UpdatedAt)
            .ThenByDescending(issue => issue.Id.Value, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    /// <summary>
    /// Issue a commit from this book should mention. <paramref name="suppressed"/> leaves the commit unlinked.
    /// <paramref name="chosenId"/> wins when that issue is still open.
    /// </summary>
    public static WorkIssue? ForCommit(IReadOnlyList<WorkIssue> open, string? chosenId, bool suppressed)
    {
        ArgumentNullException.ThrowIfNull(open);
        if (suppressed)
            return null;
        if (!string.IsNullOrWhiteSpace(chosenId))
        {
            var chosen = open.FirstOrDefault(issue =>
                issue.State == WorkIssueState.Open
                && issue.Id.Value.Equals(chosenId, StringComparison.OrdinalIgnoreCase));
            if (chosen is not null)
                return chosen;
        }

        return Choose(open);
    }
}
