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

    /// <summary>Issue the writer is working on, when one is selected.</summary>
    public WorkIssue? Active { get; private set; }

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
        Clear();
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
            Clear();
        ProjectId = projectId;
        return issues;
    }

    /// <summary>Creates an issue and makes it the active item.</summary>
    public async Task<WorkIssue> StartAsync(
        WorkProjectId projectId,
        string title,
        string? body = null,
        string? templateId = null,
        CancellationToken cancellationToken = default)
    {
        var created = await _issues.CreateAsync(
                new CreateWorkIssueRequest(projectId, title, body, templateId),
                cancellationToken)
            .ConfigureAwait(false);
        ProjectId = projectId;
        Active = created;
        return created;
    }

    /// <summary>Selects an issue that belongs to the current project.</summary>
    public void Select(WorkIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (ProjectId is { } current && current != issue.ProjectId)
            throw new InvalidOperationException("The work item belongs to a different project.");
        ProjectId ??= issue.ProjectId;
        Active = issue;
    }

    /// <summary>Drops the active item and the close choice.</summary>
    public void Clear()
    {
        Active = null;
        CloseAfterPush = false;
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
