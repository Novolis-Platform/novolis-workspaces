using System.Globalization;
using Novolis.Work;
using Novolis.Work.GitHub;
using TUnit.Core;

namespace Novolis.Workspaces.Unit.Work;

public sealed class GitHubWorkCommitLinkTests
{
    [Test]
    public async Task Apply_follows_github_closing_rules_for_each_case()
    {
        var failures = new List<string>();
        foreach (var item in Cases())
        {
            var id = new WorkIssueId(item.Number.ToString(CultureInfo.InvariantCulture));
            try
            {
                var actual = GitHubWorkCommitLink.Apply(item.Message, id, item.Close, item.Owner, item.RepoName);
                if (!string.Equals(actual, item.Expected, StringComparison.Ordinal))
                    failures.Add($"{item.Label}: expected [{Show(item.Expected)}] but was [{Show(actual)}]");
                var again = GitHubWorkCommitLink.Apply(actual, id, item.Close, item.Owner, item.RepoName);
                if (!string.Equals(again, actual, StringComparison.Ordinal))
                    failures.Add($"{item.Label}: second apply changed [{Show(actual)}] into [{Show(again)}]");
                if (GitHubWorkCommitLink.Closes(actual, id, item.Owner, item.RepoName) != item.ClosesAfter)
                    failures.Add($"{item.Label}: Closes was {GitHubWorkCommitLink.Closes(actual, id, item.Owner, item.RepoName)}");
                if (!GitHubWorkCommitLink.Mentions(actual, id, item.Owner, item.RepoName))
                    failures.Add($"{item.Label}: message does not mention the issue");
            }
            catch (Exception ex)
            {
                failures.Add($"{item.Label}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        await Assert.That(string.Join(Environment.NewLine, failures)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Closes_recognizes_keywords_and_rejects_lookalikes()
    {
        var issue = new WorkIssueId("12");
        await Assert.That(GitHubWorkCommitLink.Closes("This doesn't fix #12", issue)).IsTrue();
        await Assert.That(GitHubWorkCommitLink.Closes("prefixfix #12", issue)).IsFalse();
        await Assert.That(GitHubWorkCommitLink.Closes("resolution #12", issue)).IsFalse();
        await Assert.That(GitHubWorkCommitLink.Closes("Fixes #120", issue)).IsFalse();
        await Assert.That(GitHubWorkCommitLink.Closes("Fixes #12", new WorkIssueId("1"))).IsFalse();
        await Assert.That(GitHubWorkCommitLink.Closes("Fixes#12", issue)).IsFalse();
        await Assert.That(GitHubWorkCommitLink.Mentions("prefixfix #12", issue)).IsTrue();
        await Assert.That(GitHubWorkCommitLink.Mentions("Fixes#12", issue)).IsFalse();
    }

    [Test]
    public async Task Uncheck_rewrites_a_shared_list_so_the_sibling_stays_open()
    {
        var message = GitHubWorkCommitLink.Apply("Fixes #12, #13", new WorkIssueId("12"), close: false);
        await Assert.That(message).IsEqualTo("Refs #12, #13");
        await Assert.That(GitHubWorkCommitLink.Closes(message, new WorkIssueId("12"))).IsFalse();
        await Assert.That(GitHubWorkCommitLink.Closes(message, new WorkIssueId("13"))).IsFalse();
    }

    [Test]
    public async Task Uncheck_leaves_a_separate_closing_keyword_alone()
    {
        var message = GitHubWorkCommitLink.Apply("Fixes #12, fixes #13", new WorkIssueId("12"), close: false);
        await Assert.That(message).IsEqualTo("Refs #12, fixes #13");
        await Assert.That(GitHubWorkCommitLink.Closes(message, new WorkIssueId("12"))).IsFalse();
        await Assert.That(GitHubWorkCommitLink.Closes(message, new WorkIssueId("13"))).IsTrue();
    }

    [Test]
    public async Task Uncheck_does_not_strip_a_closing_keyword_for_another_repository()
    {
        var message = GitHubWorkCommitLink.Apply(
            "Fixes Other/Repo#12",
            new WorkIssueId("12"),
            close: false,
            owner: "Ada",
            name: "Harbor");
        await Assert.That(message).IsEqualTo("Fixes Other/Repo#12\n\n#12");
        await Assert.That(GitHubWorkCommitLink.Closes(message, new WorkIssueId("12"), "Ada", "Harbor")).IsFalse();
        await Assert.That(GitHubWorkCommitLink.Closes(message, new WorkIssueId("12"), "Other", "Repo")).IsTrue();
    }

    [Test]
    public async Task Apply_rejects_ids_that_are_not_positive_issue_numbers()
    {
        foreach (var value in new[] { "nope", "0", "-4", "12abc", "00" })
        {
            var thrown = false;
            try
            {
                GitHubWorkCommitLink.Apply("Hi", new WorkIssueId(value), close: true);
            }
            catch (ArgumentException)
            {
                thrown = true;
            }

            await Assert.That(thrown).IsTrue();
        }
    }

    static string Show(string text) => text.Replace("\n", "\\n", StringComparison.Ordinal).Replace("\t", "\\t", StringComparison.Ordinal);

    static LinkCase[] Cases() =>
    [
        Case("empty", null, 12, false, "#12", false),
        Case("empty-close", null, 12, true, "Fixes #12", true),
        Case("blank", "  \n", 12, false, "#12", false),
        Case("prose", "Chapter", 12, false, "Chapter\n\n#12", false),
        Case("prose-close", "Chapter", 12, true, "Chapter\n\nFixes #12", true),
        Case("crlf", "Chapter\r\n\r\nMore", 12, false, "Chapter\n\nMore\n\n#12", false),
        Case("already", "See #12", 12, false, "See #12", false),
        Case("already-then-close", "See #12", 12, true, "See #12\n\nFixes #12", true),
        Case("fixes", "Fixes #12", 12, true, "Fixes #12", true),
        Case("fixes-lower", "fixes #12", 12, true, "fixes #12", true),
        Case("fixes-colon", "Fixes: #12", 12, true, "Fixes: #12", true),
        Case("fixes-colon-tight", "Fixes:#12", 12, true, "Fixes:#12", true),
        Case("fixes-colon-gap", "Fixes : #12", 12, true, "Fixes : #12", true),
        Case("neutralize", "Fixes #12", 12, false, "Refs #12", false),
        Case("neutralize-colon", "Fixes: #12", 12, false, "Refs: #12", false),
        Case("neutralize-tight", "Fixes:#12", 12, false, "Refs:#12", false),
        Case("neutralize-gap", "Fixes : #12", 12, false, "Refs : #12", false),
        Case("fixed-period", "Fixed #12.", 12, false, "Refs #12.", false),
        Case("resolve", "resolve #12", 12, false, "Refs #12", false),
        Case("resolved", "resolved: #12", 12, false, "Refs: #12", false),
        Case("closed", "closed #12", 12, false, "Refs #12", false),
        Case("closes", "closes #12", 12, false, "Refs #12", false),
        Case("close", "close #12", 12, false, "Refs #12", false),
        Case("does-not", "This doesn't fix #12", 12, false, "This doesn't Refs #12", false),
        Case("sentence", "Please fix #12 now", 12, false, "Please Refs #12 now", false),
        Case("sentence-close", "Please fix #12 now", 12, true, "Please fix #12 now", true),
        Case("prefix", "prefixfix #12", 12, false, "prefixfix #12", false),
        Case("resolution", "resolution #12", 12, false, "resolution #12", false),
        Case("fix-is", "the fix is #12", 12, false, "the fix is #12", false),
        Case("fix-is-close", "the fix is #12", 12, true, "the fix is #12\n\nFixes #12", true),
        Case("comma-gap", "fix, #12", 12, false, "fix, #12", false),
        Case("comma-gap-close", "fix, #12", 12, true, "fix, #12\n\nFixes #12", true),
        Case("other-small", "Fixes #1", 12, false, "Fixes #1\n\n#12", false),
        Case("other-long", "Fixes #123", 12, false, "Fixes #123\n\n#12", false),
        Case("shorter", "Fixes #12", 1, false, "Fixes #12\n\n#1", false),
        Case("hundred-twenty", "See #120", 12, false, "See #120\n\n#12", false),
        Case("leading-zero", "Fixes #012", 12, true, "Fixes #012", true),
        Case("leading-zero-open", "Fixes #012", 12, false, "Refs #012", false),
        Case("no-separator", "Fixes#12", 12, false, "Fixes#12\n\n#12", false),
        Case("duplicate", "#12 #12", 12, false, "#12 #12", false),
        Case("paren", "See (#12)", 12, false, "See (#12)", false),
        Case("semicolon", "Fixes #12;", 12, false, "Refs #12;", false),
        Case("spaces", "Fixes    #12", 12, false, "Refs    #12", false),
        Case("tab", "Fixes\t#12", 12, false, "Refs\t#12", false),
        Case("mixed-case", "FiXeS #12", 12, false, "Refs #12", false),
        Case("newline", "Fixes\n#12", 12, false, "Refs\n#12", false),
        Case("paragraph", "Fixes #12\n\nSee #99", 12, false, "Refs #12\n\nSee #99", false),
        Case("list", "Fixes #12, #13", 12, false, "Refs #12, #13", false),
        Case("list-and", "Fixes #12 and #13", 12, false, "Refs #12 and #13", false),
        Case("list-and-upper", "Fixes #12 AND #13", 12, false, "Refs #12 AND #13", false),
        Case("list-comma-and", "Fixes #12, and #13", 12, false, "Refs #12, and #13", false),
        Case("list-or", "Fixes #12 or #13", 12, false, "Refs #12 or #13", false),
        Case("list-three", "Fix #12, #13, and #14", 12, false, "Refs #12, #13, and #14", false),
        Case("and-also", "Fixes #12 and also #14", 12, false, "Refs #12 and also #14", false),
        Case("second-keyword", "Fixes #12 and fixes #12", 12, false, "Refs #12 and Refs #12", false),
        Case("separate-close", "Fixes #13", 12, true, "Fixes #13\n\nFixes #12", true),
        Case("refs-then-close", "Refs #12", 12, true, "Refs #12\n\nFixes #12", true),
        Case("same-repo", "See Ada/Harbor#12", 12, false, "See Ada/Harbor#12", false, "Ada", "Harbor"),
        Case("other-repo", "See Other/Repo#12", 12, false, "See Other/Repo#12\n\n#12", false, "Ada", "Harbor"),
        Case("qualified-close", "Fixes Ada/Harbor#12", 12, true, "Fixes Ada/Harbor#12", true, "Ada", "Harbor"),
        Case("qualified-open", "Fixes Ada/Harbor#12", 12, false, "Refs Ada/Harbor#12", false, "Ada", "Harbor"),
        Case("qualified-other-close", "Fixes Other/Repo#12", 12, true, "Fixes Other/Repo#12\n\nFixes #12", true, "Ada", "Harbor"),
        Case("qualified-case", "Fixes ada/harbor#12", 12, true, "Fixes ada/harbor#12", true, "Ada", "Harbor"),
        Case("dotted-name", "Fixes Ada/books.writer#12", 12, true, "Fixes Ada/books.writer#12", true, "Ada", "books.writer"),
        Case("hyphen-name", "Fixes Novolis-Platform/novolis-apps#12", 12, true, "Fixes Novolis-Platform/novolis-apps#12", true, "Novolis-Platform", "novolis-apps"),
    ];

    static LinkCase Case(
        string name,
        string? message,
        int number,
        bool close,
        string expected,
        bool closesAfter,
        string? owner = null,
        string? nameRepo = null) =>
        new(name, message, number, close, expected, closesAfter, owner, nameRepo);

    readonly record struct LinkCase(
        string Label,
        string? Message,
        int Number,
        bool Close,
        string Expected,
        bool ClosesAfter,
        string? Owner,
        string? RepoName);
}
