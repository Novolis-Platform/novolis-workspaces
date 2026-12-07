using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Novolis.Work;

namespace Novolis.Work.GitHub;

/// <summary>
/// Reads and writes GitHub issue statuses (the In progress dropdown) over GraphQL.
/// Status is not stored as a label.
/// </summary>
public static class GitHubIssueStatuses
{
    const int ChunkSize = 40;

    /// <summary>Options and the status attached to each issue number. Null when statuses are unavailable.</summary>
    public static async Task<GitHubIssueStatusSnapshot?> TryLoadAsync(
        HttpClient http,
        string owner,
        string name,
        IReadOnlyList<int> numbers,
        CancellationToken cancellationToken = default,
        Action<string>? report = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        try
        {
            IReadOnlyList<WorkIssueStatus>? options = null;
            var byNumber = new Dictionary<int, WorkIssueStatus>();
            var chunks = numbers.Count == 0
                ? [Array.Empty<int>()]
                : Chunk(numbers);
            foreach (var chunk in chunks)
            {
                var json = await PostAsync(
                    http,
                    Query(chunk, includeOptions: options is null),
                    new { owner, name },
                    cancellationToken).ConfigureAwait(false);
                if (!TryRead(json, out var chunkOptions, out var chunkIssues))
                {
                    report?.Invoke(ErrorMessage(json) ?? "Issue statuses are not available for this repository.");
                    return options is null && byNumber.Count == 0 ? null : new GitHubIssueStatusSnapshot(options ?? [], byNumber);
                }

                options ??= chunkOptions;
                foreach (var pair in chunkIssues)
                    byNumber[pair.Key] = pair.Value;
            }

            return new GitHubIssueStatusSnapshot(options ?? [], byNumber);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            report?.Invoke(ex.Message);
            return null;
        }
    }

    /// <summary>Sets the status of issue <paramref name="number"/>.</summary>
    public static async Task SetAsync(
        HttpClient http,
        string owner,
        string name,
        int number,
        string statusId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentException.ThrowIfNullOrWhiteSpace(statusId);
        var lookup = await PostAsync(
            http,
            "query($owner:String!,$name:String!,$number:Int!){repository(owner:$owner,name:$name){issue(number:$number){id}}}",
            new { owner, name, number },
            cancellationToken).ConfigureAwait(false);
        var nodeId = ReadNodeId(lookup)
            ?? throw new InvalidOperationException(ErrorMessage(lookup) ?? $"Issue #{number} was not found.");
        var updated = await PostAsync(
            http,
            "mutation($issueId:ID!,$statusId:ID!){setIssueStatus(input:{issueId:$issueId,statusId:$statusId}){issue{number state status{id name category{key state}}}}}",
            new { issueId = nodeId, statusId },
            cancellationToken).ConfigureAwait(false);
        if (!TryReadUpdate(updated, out _))
            throw new InvalidOperationException(ErrorMessage(updated) ?? "GitHub did not update the issue status.");
    }

    /// <summary>GraphQL query for planning statuses and the given issue numbers.</summary>
    public static string Query(IReadOnlyList<int> numbers, bool includeOptions = true)
    {
        var builder = new StringBuilder();
        builder.Append("query($owner:String!,$name:String!){repository(owner:$owner,name:$name){");
        if (includeOptions)
            builder.Append("planningStatuses(first:30){nodes{id name category{key state}}}");
        foreach (var number in numbers.Distinct())
        {
            builder.Append("issue");
            builder.Append(number.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.Append(":issue(number:");
            builder.Append(number.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.Append("){number id status{id name category{key state}}}");
        }

        builder.Append("}}");
        return builder.ToString();
    }

    /// <summary>Parses a repository status query. False when issue statuses are not available.</summary>
    public static bool TryRead(
        string json,
        out IReadOnlyList<WorkIssueStatus> options,
        out IReadOnlyDictionary<int, WorkIssueStatus> byNumber)
    {
        options = [];
        byNumber = new Dictionary<int, WorkIssueStatus>();
        if (!TryRepository(json, out var repository))
            return false;
        if (!repository.TryGetProperty("planningStatuses", out var planning) || planning.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return false;

        var list = new List<WorkIssueStatus>();
        if (planning.TryGetProperty("nodes", out var nodes) && nodes.ValueKind == JsonValueKind.Array)
        {
            foreach (var node in nodes.EnumerateArray())
            {
                if (ReadStatus(node) is { } status)
                    list.Add(status);
            }
        }

        var map = new Dictionary<int, WorkIssueStatus>();
        foreach (var property in repository.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.Object)
                continue;
            if (!property.Value.TryGetProperty("number", out var numberElement) || numberElement.ValueKind != JsonValueKind.Number)
                continue;
            if (!property.Value.TryGetProperty("status", out var statusElement))
                continue;
            if (ReadStatus(statusElement) is { } status)
                map[numberElement.GetInt32()] = status;
        }

        options = list;
        byNumber = map;
        return true;
    }

    /// <summary>Parses a <c>setIssueStatus</c> payload.</summary>
    public static bool TryReadUpdate(string json, out WorkIssueStatus? status)
    {
        status = null;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                return false;
            if (!data.TryGetProperty("setIssueStatus", out var mutation) || mutation.ValueKind != JsonValueKind.Object)
                return false;
            if (!mutation.TryGetProperty("issue", out var issue) || issue.ValueKind != JsonValueKind.Object)
                return false;
            if (issue.TryGetProperty("status", out var statusElement))
                status = ReadStatus(statusElement);
            return status is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    static async Task<string> PostAsync(HttpClient http, string query, object variables, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(new { query, variables });
        using var response = await http.PostAsync(
            "https://api.github.com/graphql",
            new StringContent(payload, Encoding.UTF8, "application/json"),
            cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"GitHub status request failed ({(int)response.StatusCode}). {ErrorMessage(body)}");
        return body;
    }

    static bool TryRepository(string json, out JsonElement repository)
    {
        repository = default;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                return false;
            if (!data.TryGetProperty("repository", out var repo) || repo.ValueKind != JsonValueKind.Object)
                return false;
            repository = repo.Clone();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    static WorkIssueStatus? ReadStatus(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return null;
        if (!element.TryGetProperty("id", out var idElement) || !element.TryGetProperty("name", out var nameElement))
            return null;
        var id = idElement.GetString();
        var name = nameElement.GetString();
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
            return null;
        var categoryKey = "";
        var keepsOpen = true;
        if (element.TryGetProperty("category", out var category) && category.ValueKind == JsonValueKind.Object)
        {
            if (category.TryGetProperty("key", out var key))
                categoryKey = key.GetString() ?? "";
            if (category.TryGetProperty("state", out var state))
                keepsOpen = !string.Equals(state.GetString(), "CLOSED", StringComparison.OrdinalIgnoreCase);
        }

        return new WorkIssueStatus(id, name, categoryKey, keepsOpen);
    }

    static string? ReadNodeId(string json)
    {
        if (!TryRepository(json, out var repository))
            return null;
        if (!repository.TryGetProperty("issue", out var issue) || issue.ValueKind != JsonValueKind.Object)
            return null;
        return issue.TryGetProperty("id", out var id) ? id.GetString() : null;
    }

    static string? ErrorMessage(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("errors", out var errors) || errors.ValueKind != JsonValueKind.Array)
                return null;
            foreach (var error in errors.EnumerateArray())
            {
                if (error.TryGetProperty("message", out var message))
                    return message.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    static List<int[]> Chunk(IReadOnlyList<int> numbers)
    {
        var chunks = new List<int[]>();
        for (var index = 0; index < numbers.Count; index += ChunkSize)
        {
            var take = Math.Min(ChunkSize, numbers.Count - index);
            var chunk = new int[take];
            for (var offset = 0; offset < take; offset++)
                chunk[offset] = numbers[index + offset];
            chunks.Add(chunk);
        }

        return chunks;
    }

    /// <summary>Creates a client that can call the status API with a bearer token.</summary>
    public static HttpClient CreateClient(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Novolis.Work.GitHub");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        return http;
    }
}
