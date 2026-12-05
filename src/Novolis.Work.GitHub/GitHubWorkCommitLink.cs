using System.Globalization;
using System.Text.RegularExpressions;
using Novolis.Work;

namespace Novolis.Work.GitHub;

/// <summary>
/// GitHub commit-message linking. Closing keywords are <c>close</c>, <c>fix</c>, <c>resolve</c>
/// and their standard inflections. A bare <c>#n</c> refers to the repository that receives the
/// commit. A qualified <c>owner/name#n</c> refers to that repository only when the supplied owner
/// and name match it.
/// </summary>
public static class GitHubWorkCommitLink
{
    private static readonly Regex ClosingListRegex = new(
        @"\b(?<kw>close[sd]?|fix(?:e[sd])?|resolve[sd]?)\b(?<sep>\s*:|\s+)\s*(?<list>(?:[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)?#[0-9]+\b(?:(?:\s*,\s*(?:and\s+|or\s+)?|\s+(?:and|or)\s+)(?:[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)?#[0-9]+\b)*)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex IssueMentionRegex = new(
        @"(?<![A-Za-z0-9_])(?<repo>[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)?#(?<num>[0-9]+)(?![A-Za-z0-9_])",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    /// <summary>
    /// Links <paramref name="issue"/> from <paramref name="message"/>. When <paramref name="close"/>
    /// is false, a closing keyword that would close this item is rewritten to <c>Refs</c> so GitHub
    /// leaves it open. When true, a closing reference is added if the message does not already close it.
    /// </summary>
    /// <param name="message">Commit message, or <see langword="null"/> when the writer left it empty.</param>
    /// <param name="issue">Work item id. GitHub ids are positive issue numbers.</param>
    /// <param name="close">Whether the commit should close the item.</param>
    /// <param name="owner">Repository owner, when a qualified reference should count as this repo.</param>
    /// <param name="name">Repository name, when a qualified reference should count as this repo.</param>
    public static string Apply(
        string? message,
        WorkIssueId issue,
        bool close,
        string? owner = null,
        string? name = null)
    {
        var number = RequireNumber(issue);
        var text = (message ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        if (!close)
            text = Neutralize(text, number, owner, name);
        if (close)
        {
            if (!ClosesNumber(text, number, owner, name))
                text = Append(text, "Fixes #" + number.ToString(CultureInfo.InvariantCulture));
        }
        else if (!MentionsNumber(text, number, owner, name))
        {
            text = Append(text, "#" + number.ToString(CultureInfo.InvariantCulture));
        }

        return text;
    }

    /// <summary>Whether the message would close this issue in the commit's repository.</summary>
    /// <param name="message">Commit message.</param>
    /// <param name="issue">Work item id.</param>
    /// <param name="owner">Repository owner for qualified references.</param>
    /// <param name="name">Repository name for qualified references.</param>
    public static bool Closes(string? message, WorkIssueId issue, string? owner = null, string? name = null) =>
        ClosesNumber(message ?? string.Empty, RequireNumber(issue), owner, name);

    /// <summary>Whether the message already references this issue in the commit's repository.</summary>
    /// <param name="message">Commit message.</param>
    /// <param name="issue">Work item id.</param>
    /// <param name="owner">Repository owner for qualified references.</param>
    /// <param name="name">Repository name for qualified references.</param>
    public static bool Mentions(string? message, WorkIssueId issue, string? owner = null, string? name = null) =>
        MentionsNumber(message ?? string.Empty, RequireNumber(issue), owner, name);

    static string Neutralize(string text, int number, string? owner, string? name) =>
        ClosingListRegex.Replace(text, match =>
        {
            if (!MatchRefers(match.Value, number, owner, name))
                return match.Value;
            var keyword = match.Groups["kw"];
            var cut = keyword.Index - match.Index + keyword.Length;
            return string.Concat("Refs", match.Value.AsSpan(cut));
        });

    static bool ClosesNumber(string text, int number, string? owner, string? name)
    {
        foreach (Match match in ClosingListRegex.Matches(text))
        {
            if (MatchRefers(match.Value, number, owner, name))
                return true;
        }

        return false;
    }

    static bool MentionsNumber(string text, int number, string? owner, string? name) =>
        MatchRefers(text, number, owner, name);

    static bool MatchRefers(string text, int number, string? owner, string? name)
    {
        foreach (Match match in IssueMentionRegex.Matches(text))
        {
            if (RefersTo(match, number, owner, name))
                return true;
        }

        return false;
    }

    static bool RefersTo(Match match, int number, string? owner, string? name)
    {
        if (!int.TryParse(match.Groups["num"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            return false;
        if (parsed != number)
            return false;
        var repo = match.Groups["repo"];
        if (!repo.Success || repo.Length == 0)
            return true;
        if (string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(name))
            return false;
        var slash = repo.Value.IndexOf('/');
        if (slash <= 0 || slash >= repo.Value.Length - 1)
            return false;
        return repo.Value[..slash].Equals(owner.Trim(), StringComparison.OrdinalIgnoreCase)
            && repo.Value[(slash + 1)..].Equals(name.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    static int RequireNumber(WorkIssueId issue)
    {
        if (!int.TryParse(issue.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number <= 0)
            throw new ArgumentException("GitHub work item ids are positive issue numbers.", nameof(issue));
        return number;
    }

    static string Append(string text, string trailer) =>
        text.Length == 0 ? trailer : text + "\n\n" + trailer;
}
