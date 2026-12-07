namespace Novolis.Work.GitHub;

/// <summary>
/// Which issues belong to a book. Matches the studio rule: the project's membership label,
/// a legacy <c>novel:</c> label, a <c>Book</c> hierarchy label for the title, or an issue
/// title that starts with the book title and a colon.
/// </summary>
public static class GitHubIssueMembership
{
    /// <summary>Whether this issue is part of the book.</summary>
    public static bool Belongs(
        string? issueTitle,
        IEnumerable<string> labels,
        string projectId,
        string projectTitle,
        IEnumerable<string> membershipLabels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentNullException.ThrowIfNull(membershipLabels);
        var names = labels.Where(label => !string.IsNullOrWhiteSpace(label)).Select(label => label.Trim()).ToArray();
        if (membershipLabels.Any(label =>
                !string.IsNullOrWhiteSpace(label)
                && names.Contains(label.Trim(), StringComparer.OrdinalIgnoreCase)))
            return true;
        if (names.Any(label => label.Equals("novel:" + projectId.Trim(), StringComparison.OrdinalIgnoreCase)))
            return true;
        var title = projectTitle.Trim();
        if (title.Length > 0 && names.Any(label => BookLabel(label, title)))
            return true;
        var issue = issueTitle?.Trim() ?? "";
        return title.Length > 0 && issue.StartsWith(title + ":", StringComparison.OrdinalIgnoreCase);
    }

    static bool BookLabel(string label, string title)
    {
        if (!label.StartsWith("Book", StringComparison.OrdinalIgnoreCase))
            return false;
        var colon = label.IndexOf(':');
        if (colon < 0 || colon >= label.Length - 1)
            return false;
        return label[(colon + 1)..].Trim().Equals(title, StringComparison.OrdinalIgnoreCase);
    }
}
