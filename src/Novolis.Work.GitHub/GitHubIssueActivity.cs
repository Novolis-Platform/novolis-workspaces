using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Novolis.Work;

namespace Novolis.Work.GitHub;

/// <summary>
/// Workflow runs and releases associated with one issue.
/// A check counts when a commit that references the issue carries that workflow run.
/// A release counts when its notes mention the issue, or its tag commit is one of those commits.
/// </summary>
public static partial class GitHubIssueActivity
{
    /// <summary>Loads activity. Failures and a missing issue return <see cref="WorkIssueActivity.None"/>.</summary>
    public static async Task<WorkIssueActivity> TryLoadAsync(
        HttpClient http,
        string owner,
        string name,
        int number,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (number <= 0 || string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(name))
            return WorkIssueActivity.None;
        try
        {
            var json = await PostAsync(
                http,
                Query(),
                new { owner, name, number },
                cancellationToken).ConfigureAwait(false);
            return Read(json, number, owner, name);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return WorkIssueActivity.None;
        }
    }

    /// <summary>GraphQL query for referencing commits, their workflow runs, and recent releases.</summary>
    public static string Query() =>
        "query($owner:String!,$name:String!,$number:Int!){repository(owner:$owner,name:$name){issue(number:$number){timelineItems(first:25,itemTypes:[REFERENCED_EVENT]){nodes{__typename ... on ReferencedEvent{commit{oid checkSuites(first:8){nodes{status conclusion workflowRun{url workflow{name}}}}}}}}releases(first:20,orderBy:{field:CREATED_AT,direction:DESC}){nodes{name tagName url description isDraft tagCommit{oid}}}}}";

    /// <summary>Parses an activity query. Unreadable payloads return <see cref="WorkIssueActivity.None"/>.</summary>
    public static WorkIssueActivity Read(string json, int number, string owner, string name)
    {
        if (number <= 0 || string.IsNullOrWhiteSpace(json))
            return WorkIssueActivity.None;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                return WorkIssueActivity.None;
            if (!data.TryGetProperty("repository", out var repository) || repository.ValueKind != JsonValueKind.Object)
                return WorkIssueActivity.None;

            var commits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var checks = new List<WorkCheckRun>();
            var seenChecks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (repository.TryGetProperty("issue", out var issue)
                && issue.ValueKind == JsonValueKind.Object
                && issue.TryGetProperty("timelineItems", out var timeline)
                && timeline.TryGetProperty("nodes", out var nodes)
                && nodes.ValueKind == JsonValueKind.Array)
            {
                foreach (var node in nodes.EnumerateArray())
                    ReadCommit(node, commits, checks, seenChecks);
            }

            var releases = new List<WorkReleaseNote>();
            if (repository.TryGetProperty("releases", out var releaseRoot)
                && releaseRoot.TryGetProperty("nodes", out var releaseNodes)
                && releaseNodes.ValueKind == JsonValueKind.Array)
            {
                foreach (var node in releaseNodes.EnumerateArray())
                {
                    if (ReadRelease(node, number, owner, name, commits) is { } release)
                        releases.Add(release);
                    if (releases.Count == 8)
                        break;
                }
            }

            return new WorkIssueActivity(checks, releases);
        }
        catch (JsonException)
        {
            return WorkIssueActivity.None;
        }
    }

    static void ReadCommit(JsonElement node, HashSet<string> commits, List<WorkCheckRun> checks, HashSet<string> seen)
    {
        if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty("commit", out var commit) || commit.ValueKind != JsonValueKind.Object)
            return;
        if (commit.TryGetProperty("oid", out var oid) && oid.GetString() is { Length: > 0 } sha)
            commits.Add(sha);
        if (!commit.TryGetProperty("checkSuites", out var suites) || !suites.TryGetProperty("nodes", out var suiteNodes) || suiteNodes.ValueKind != JsonValueKind.Array)
            return;
        foreach (var suite in suiteNodes.EnumerateArray())
        {
            if (checks.Count == 8)
                return;
            if (!suite.TryGetProperty("workflowRun", out var run) || run.ValueKind != JsonValueKind.Object)
                continue;
            var workflowName = "Workflow";
            if (run.TryGetProperty("workflow", out var workflow)
                && workflow.ValueKind == JsonValueKind.Object
                && workflow.TryGetProperty("name", out var nameElement)
                && nameElement.GetString() is { Length: > 0 } parsed)
                workflowName = parsed;
            if (!seen.Add(workflowName))
                continue;
            var url = run.TryGetProperty("url", out var urlElement) ? urlElement.GetString() : null;
            var conclusion = suite.TryGetProperty("conclusion", out var conclusionElement) ? conclusionElement.GetString() : null;
            var status = suite.TryGetProperty("status", out var statusElement) ? statusElement.GetString() : null;
            checks.Add(new WorkCheckRun(workflowName, Describe(conclusion, status), string.IsNullOrWhiteSpace(url) ? null : url));
        }
    }

    static WorkReleaseNote? ReadRelease(JsonElement node, int number, string owner, string name, HashSet<string> commits)
    {
        if (node.ValueKind != JsonValueKind.Object)
            return null;
        if (node.TryGetProperty("isDraft", out var draft) && draft.ValueKind == JsonValueKind.True)
            return null;
        var oid = node.TryGetProperty("tagCommit", out var tag) && tag.ValueKind == JsonValueKind.Object && tag.TryGetProperty("oid", out var oidElement)
            ? oidElement.GetString()
            : null;
        var description = node.TryGetProperty("description", out var descriptionElement) ? descriptionElement.GetString() : null;
        var mentioned = Mentions(description, number, owner, name);
        var shipped = !string.IsNullOrWhiteSpace(oid) && commits.Contains(oid);
        if (!mentioned && !shipped)
            return null;
        var title = node.TryGetProperty("name", out var titleElement) ? titleElement.GetString() : null;
        if (string.IsNullOrWhiteSpace(title) && node.TryGetProperty("tagName", out var tagName))
            title = tagName.GetString();
        if (string.IsNullOrWhiteSpace(title))
            title = "Release";
        var url = node.TryGetProperty("url", out var urlElement) ? urlElement.GetString() : null;
        return new WorkReleaseNote(title, string.IsNullOrWhiteSpace(url) ? null : url);
    }

    static bool Mentions(string? text, int number, string owner, string repo)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;
        foreach (Match match in MentionPattern().Matches(text))
        {
            if (!int.TryParse(match.Groups["num"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed != number)
                continue;
            var qualified = match.Groups["repo"];
            if (!qualified.Success || qualified.Length == 0)
                return true;
            var slash = qualified.Value.IndexOf('/');
            if (slash <= 0)
                continue;
            if (qualified.Value[..slash].Equals(owner.Trim(), StringComparison.OrdinalIgnoreCase)
                && qualified.Value[(slash + 1)..].Equals(repo.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    static string Describe(string? conclusion, string? status)
    {
        if (!string.IsNullOrWhiteSpace(conclusion))
        {
            return conclusion.ToUpperInvariant() switch
            {
                "SUCCESS" => "succeeded",
                "FAILURE" => "failed",
                "CANCELLED" => "cancelled",
                "SKIPPED" => "skipped",
                "TIMED_OUT" => "timed out",
                "NEUTRAL" => "neutral",
                "ACTION_REQUIRED" => "waiting",
                _ => conclusion.ToLowerInvariant(),
            };
        }

        return (status ?? "").ToUpperInvariant() switch
        {
            "IN_PROGRESS" => "running",
            "QUEUED" or "PENDING" or "WAITING" or "REQUESTED" => "queued",
            "COMPLETED" => "completed",
            _ => "pending",
        };
    }

    static async Task<string> PostAsync(HttpClient http, string query, object variables, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(new { query, variables });
        using var response = await http.PostAsync(
            "https://api.github.com/graphql",
            new StringContent(payload, Encoding.UTF8, "application/json"),
            cancellationToken).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    [GeneratedRegex(@"(?<![A-Za-z0-9_])(?<repo>[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+)?#(?<num>[0-9]+)(?![0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex MentionPattern();
}
