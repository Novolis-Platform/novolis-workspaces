namespace Novolis.Work;

/// <summary>
/// Active work item for one editing session. Commit text is prepared here, and the item is closed
/// only after the host reports that the push succeeded and the writer opted in.
/// </summary>
public sealed class WorkTracker
{
    IWorkIssueStore _issues;

    /// <summary>Creates a tracker over an issue store.</summary>
    public WorkTracker(IWorkIssueStore issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        _issues = issues;
    }

    readonly Dictionary<string, WorkIssue> _working = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Issue linked for the next commit, when one is selected.</summary>
    public WorkIssue? Active { get; private set; }

    /// <summary>Issues pinned beside the editor for this writing session (not a GitHub label).</summary>
    public IReadOnlyList<WorkIssue> Working => _working.Values.OrderBy(issue => issue.Id.Value, StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>Whether a successful push should close <see cref="Active"/>.</summary>
    public bool CloseAfterPush { get; set; }

    /// <summary>Project last refreshed or started.</summary>
    public WorkProjectId? ProjectId { get; private set; }

    /// <summary>Swaps the store and drops the active item when the instance changes.</summary>
    public void Attach(IWorkIssueStore issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        if (ReferenceEquals(_issues, issues))
            return;
        _issues = issues;
        ClearAll();
        ProjectId = null;
    }

    /// <summary>Loads open issues. Switching project drops the active item.</summary>
    public async Task<IReadOnlyList<WorkIssue>> RefreshAsync(
        WorkProjectId projectId,
        CancellationToken cancellationToken = default)
    {
        var switching = ProjectId is { } current && current != projectId;
        var issues = await _issues.ListByProjectAsync(projectId, WorkIssueState.Open, cancellationToken)
            .ConfigureAwait(false);
        if (switching)
            ClearAll();
        ProjectId = projectId;
        PruneWorking(issues);
        return issues;
    }

    void PruneWorking(IReadOnlyList<WorkIssue> open)
    {
        var live = open.Select(issue => issue.Id.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var id in _working.Keys.ToArray())
        {
            if (!live.Contains(id))
                _working.Remove(id);
            else
                _working[id] = open.First(issue => issue.Id.Value == id);
        }
    }

    /// <summary>Creates an issue and makes it the active item.</summary>
    public async Task<WorkIssue> StartAsync(
        WorkProjectId projectId,
        string title,
        string? body = null,
        string? templateId = null,
        IReadOnlyList<string>? labels = null,
        CancellationToken cancellationToken = default)
    {
        var created = await _issues.CreateAsync(
                new CreateWorkIssueRequest(projectId, title, body, templateId, labels),
                cancellationToken)
            .ConfigureAwait(false);
        ProjectId = projectId;
        Active = created;
        PinWorking(created);
        return created;
    }

    /// <summary>Selects an issue that belongs to the current project (commit link).</summary>
    public void Select(WorkIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (ProjectId is { } current && current != issue.ProjectId)
            throw new InvalidOperationException("The work item belongs to a different project.");
        ProjectId ??= issue.ProjectId;
        Active = issue;
    }

    /// <summary>Pins an open issue beside the editor for this session.</summary>
    public void PinWorking(WorkIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (issue.State == WorkIssueState.Closed)
            return;
        if (ProjectId is { } current && current != issue.ProjectId)
            throw new InvalidOperationException("The work item belongs to a different project.");
        ProjectId ??= issue.ProjectId;
        _working[issue.Id.Value] = issue;
    }

    /// <summary>Removes an issue from the editor working strip.</summary>
    public void UnpinWorking(WorkIssueId id) => _working.Remove(id.Value);

    /// <summary>Whether <paramref name="id"/> is pinned beside the editor.</summary>
    public bool IsWorking(WorkIssueId id) => _working.ContainsKey(id.Value);

    /// <summary>Drops the commit link and the close choice (keeps working pins).</summary>
    public void Clear()
    {
        Active = null;
        CloseAfterPush = false;
    }

    /// <summary>Drops commit link, close choice, and working pins.</summary>
    public void ClearAll()
    {
        Clear();
        _working.Clear();
    }

    /// <summary>
    /// Returns the commit message. The linker runs only when the active item belongs to
    /// <paramref name="project"/>.
    /// </summary>
    public string PrepareCommit(
        string? message,
        WorkProjectId project,
        Func<string, WorkIssueId, bool, string> link)
    {
        ArgumentNullException.ThrowIfNull(link);
        var text = (message ?? string.Empty).Trim();
        if (Active is null || Active.ProjectId != project)
            return text;
        return link(text, Active.Id, CloseAfterPush);
    }

    /// <summary>
    /// Closes the active item when it belongs to <paramref name="project"/> and
    /// <see cref="CloseAfterPush"/> is set. A store failure leaves the item open.
    /// </summary>
    public async Task<bool> CompletePushAsync(
        WorkProjectId project,
        CancellationToken cancellationToken = default)
    {
        if (Active is null || !CloseAfterPush || Active.ProjectId != project)
            return false;
        var closed = await _issues.SetStateAsync(Active.Id, WorkIssueState.Closed, cancellationToken)
            .ConfigureAwait(false);
        Active = closed;
        CloseAfterPush = false;
        return true;
    }
}
