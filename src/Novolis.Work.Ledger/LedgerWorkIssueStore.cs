using Novolis.Work;
using Novolis.Workspaces.Ledger;

namespace Novolis.Work.Ledger;

/// <summary>Maps ledger documents to work issues.</summary>
public sealed class LedgerWorkIssueStore : IWorkIssueStore
{
    readonly WorkLedger _ledger;

    /// <summary>Creates an issue store over a ledger.</summary>
    public LedgerWorkIssueStore(WorkLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        _ledger = ledger;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<WorkIssue>> ListByProjectAsync(
        WorkProjectId projectId,
        WorkIssueState? state = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (projectId != LedgerWorkConstants.ProjectId)
            return Task.FromResult<IReadOnlyList<WorkIssue>>([]);

        var issues = _ledger.ListIds()
            .Select(_ledger.Load)
            .Select(ToIssue)
            .Where(i => state is null || i.State == state)
            .OrderByDescending(i => i.UpdatedAt)
            .ToArray();
        return Task.FromResult<IReadOnlyList<WorkIssue>>(issues);
    }

    /// <inheritdoc />
    public Task<WorkIssue?> GetAsync(WorkIssueId id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return Task.FromResult<WorkIssue?>(ToIssue(_ledger.Load(id.Value)));
        }
        catch (FileNotFoundException)
        {
            return Task.FromResult<WorkIssue?>(null);
        }
    }

    /// <inheritdoc />
    public Task<WorkIssue> CreateAsync(
        CreateWorkIssueRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.ProjectId != LedgerWorkConstants.ProjectId)
            throw new InvalidOperationException("Ledger issues must target the ledger project.");

        var id = _ledger.NextId();
        var slug = Slugify(request.Title);
        var document = _ledger.Create(
            id,
            slug,
            request.Title,
            request.Body ?? request.Title);
        return Task.FromResult(ToIssue(document));
    }

    /// <inheritdoc />
    public Task<WorkIssue> SetStateAsync(
        WorkIssueId id,
        WorkIssueState state,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var document = state == WorkIssueState.Closed
            ? _ledger.Close(id.Value)
            : Reopen(id.Value);
        return Task.FromResult(ToIssue(document));
    }

    /// <inheritdoc />
    public Task<WorkIssue> SetLabelsAsync(
        WorkIssueId id,
        IReadOnlyList<string> labels,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Ledger has no labels; return the issue unchanged.
        return GetRequiredAsync(id);
    }

    /// <inheritdoc />
    public Task<WorkComment> AddCommentAsync(
        WorkIssueId id,
        string body,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var document = _ledger.AppendObservation(id.Value, "comment", body);
        var last = document.Observations[^1];
        var index = document.Observations.Count - 1;
        return Task.FromResult(new WorkComment($"{id.Value}:{index}", last.Text, last.At));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<WorkComment>> ListCommentsAsync(
        WorkIssueId id,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var document = _ledger.Load(id.Value);
        var comments = document.Observations
            .Select((o, i) => new WorkComment($"{id.Value}:{i}", o.Text, o.At))
            .ToArray();
        return Task.FromResult<IReadOnlyList<WorkComment>>(comments);
    }

    WorkItemDocument Reopen(string id)
    {
        var document = _ledger.Load(id);
        document.ClosedAt = null;
        _ledger.Save(document);
        return document;
    }

    Task<WorkIssue> GetRequiredAsync(WorkIssueId id)
    {
        var issue = ToIssue(_ledger.Load(id.Value));
        return Task.FromResult(issue);
    }

    static WorkIssue ToIssue(WorkItemDocument document) =>
        new(
            new WorkIssueId(document.Id),
            LedgerWorkConstants.ProjectId,
            document.Title,
            document.Outcome,
            document.ClosedAt is null ? WorkIssueState.Open : WorkIssueState.Closed,
            ["ledger"],
            document.ClosedAt ?? document.OpenedAt);

    static string Slugify(string title)
    {
        var chars = title.ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : '-')
            .ToArray();
        var slug = new string(chars);
        while (slug.Contains("--", StringComparison.Ordinal))
            slug = slug.Replace("--", "-", StringComparison.Ordinal);
        slug = slug.Trim('-');
        return string.IsNullOrWhiteSpace(slug) ? "item" : slug;
    }
}
