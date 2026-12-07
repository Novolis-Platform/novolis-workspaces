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
    readonly Dictionary<string, LinkMemory> _links = new(StringComparer.OrdinalIgnoreCase);
    bool _choicePinned;

    /// <summary>Issue linked for the next commit, when one is selected.</summary>
    public WorkIssue? Active { get; private set; }

    /// <summary>Issues pinned beside the editor for this writing session (not a GitHub label).</summary>
    public IReadOnlyList<WorkIssue> Working => _working.Values.OrderBy(issue => issue.Id.Value, StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>Whether a successful push should close <see cref="Active"/>.</summary>
    public bool CloseAfterPush { get; set; }

    /// <summary>The writer turned off commit linking for the current project.</summary>
    public bool LinkSuppressed { get; private set; }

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

    /// <summary>
    /// Loads open issues. Each project keeps its commit link: an explicit choice, otherwise the
    /// In progress issue. Switching project restores that project's link.
    /// </summary>
    public async Task<IReadOnlyList<WorkIssue>> RefreshAsync(
        WorkProjectId projectId,
        CancellationToken cancellationToken = default)
    {
        var switching = ProjectId is { } current && current != projectId;
        if (ProjectId is { } previous)
            Remember(previous);
        var issues = await _issues.ListByProjectAsync(projectId, WorkIssueState.Open, cancellationToken)
            .ConfigureAwait(false);
        if (switching)
        {
            _working.Clear();
            Active = null;
            CloseAfterPush = false;
            LinkSuppressed = false;
            _choicePinned = false;
        }

        ProjectId = projectId;
        PruneWorking(issues);
        Apply(projectId, issues);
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
        CloseAfterPush = false;
        LinkSuppressed = false;
        _choicePinned = true;
        Remember(projectId);
        PinWorking(created);
        return created;
    }

    /// <summary>Selects an issue that belongs to the current project (commit link).</summary>
    public void Select(WorkIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (ProjectId is { } current && current != issue.ProjectId)
            throw new InvalidOperationException("The work item belongs to a different project.");
        if (Active?.Id != issue.Id)
            CloseAfterPush = false;
        ProjectId ??= issue.ProjectId;
        Active = issue;
        LinkSuppressed = false;
        _choicePinned = true;
        Remember(issue.ProjectId);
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

    /// <summary>Drops the commit link for the current project and leaves later commits unlinked.</summary>
    public void Clear()
    {
        Active = null;
        CloseAfterPush = false;
        LinkSuppressed = true;
        _choicePinned = false;
        if (ProjectId is { } project)
            Remember(project);
    }

    /// <summary>Drops commit link, close choice, working pins, and per-project link memory.</summary>
    public void ClearAll()
    {
        Active = null;
        CloseAfterPush = false;
        LinkSuppressed = false;
        _choicePinned = false;
        _working.Clear();
        _links.Clear();
        ProjectId = null;
    }

    void Remember(WorkProjectId project)
    {
        _links[project.Value] = new LinkMemory(
            Active is { } active && active.ProjectId == project ? active : null,
            LinkSuppressed,
            _choicePinned,
            CloseAfterPush);
    }

    void Apply(WorkProjectId project, IReadOnlyList<WorkIssue> open)
    {
        if (_links.TryGetValue(project.Value, out var memory) && memory.Suppressed)
        {
            Active = null;
            LinkSuppressed = true;
            _choicePinned = false;
            CloseAfterPush = false;
            return;
        }

        if (_links.TryGetValue(project.Value, out memory) && memory.ChoicePinned && memory.Issue is not null)
        {
            var fresh = open.FirstOrDefault(issue => issue.Id == memory.Issue.Id);
            Active = fresh ?? memory.Issue;
            LinkSuppressed = false;
            _choicePinned = true;
            CloseAfterPush = memory.CloseAfterPush;
            return;
        }

        var chosen = WorkActiveIssue.Choose(open);
        if (chosen is null)
        {
            if (!_choicePinned)
            {
                Active = null;
                CloseAfterPush = false;
            }

            LinkSuppressed = false;
            return;
        }

        var same = Active?.Id == chosen.Id;
        Active = chosen;
        LinkSuppressed = false;
        _choicePinned = false;
        if (!same)
            CloseAfterPush = false;
    }

    sealed record LinkMemory(WorkIssue? Issue, bool Suppressed, bool ChoicePinned, bool CloseAfterPush);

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
