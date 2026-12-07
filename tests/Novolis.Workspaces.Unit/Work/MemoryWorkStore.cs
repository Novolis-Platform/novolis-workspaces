using Novolis.Work;

namespace Novolis.Workspaces.Unit.Work;

/// <summary>In-memory work stores for unit tests (not a shipped package).</summary>
internal sealed class MemoryWorkStore :
    IWorkSession,
    IWorkProjectStore,
    IWorkIssueStore,
    IWorkLabelStore,
    IIssueTemplateCatalog
{
    readonly Dictionary<string, WorkProject> _projects = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, WorkIssue> _issues = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<WorkComment>> _comments = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, WorkLabel> _labels = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, IssueTemplate> _templates = new(StringComparer.OrdinalIgnoreCase);
    int _issueSeq;
    int _commentSeq;

    public bool IsAuthenticated => true;

    public string? DisplayName => "memory";

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    async Task<IReadOnlyList<WorkProject>> IWorkProjectStore.ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.CompletedTask.ConfigureAwait(false);
        return _projects.Values.OrderBy(p => p.Title, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public Task<WorkProject?> GetAsync(WorkProjectId id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _projects.TryGetValue(id.Value, out var project);
        return Task.FromResult(project);
    }

    public Task<WorkProject> CreateAsync(
        string title,
        string? description = null,
        IReadOnlyList<string>? membershipLabels = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var id = new WorkProjectId(Guid.NewGuid().ToString("N"));
        var labels = membershipLabels is { Count: > 0 }
            ? membershipLabels
            : new[] { id.Value };
        var project = new WorkProject(id, title, description, labels);
        _projects[id.Value] = project;
        foreach (var label in project.MembershipLabels)
            _labels[label] = new WorkLabel(label);
        return Task.FromResult(project);
    }

    public Task<IReadOnlyList<WorkIssue>> ListByProjectAsync(
        WorkProjectId projectId,
        WorkIssueState? state = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var list = _issues.Values
            .Where(i => i.ProjectId == projectId)
            .Where(i => state is null || i.State == state)
            .OrderByDescending(i => i.UpdatedAt)
            .ToArray();
        return Task.FromResult<IReadOnlyList<WorkIssue>>(list);
    }

    public void Seed(WorkIssue issue) => _issues[issue.Id.Value] = issue;

    public WorkIssue Seeded(string id) => _issues[id];

    public Task<WorkIssue?> GetAsync(WorkIssueId id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _issues.TryGetValue(id.Value, out var issue);
        return Task.FromResult(issue);
    }

    public Task<WorkIssue> CreateAsync(
        CreateWorkIssueRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_projects.TryGetValue(request.ProjectId.Value, out var project))
            throw new InvalidOperationException($"Project '{request.ProjectId}' was not found.");

        var title = request.Title;
        var body = request.Body;
        var labels = request.Labels.ToList();
        if (request.TemplateId is not null
            && _templates.TryGetValue(request.TemplateId, out var template))
        {
            if (string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(template.Title))
                title = template.Title!;
            body ??= template.Body;
            labels.AddRange(template.DefaultLabels);
        }

        foreach (var membership in project.MembershipLabels)
            labels.Add(membership);

        var id = new WorkIssueId((++_issueSeq).ToString());
        var issue = new WorkIssue(
            id,
            request.ProjectId,
            string.IsNullOrWhiteSpace(title) ? "(untitled)" : title,
            body,
            WorkIssueState.Open,
            labels);
        _issues[id.Value] = issue;
        _comments[id.Value] = [];
        return Task.FromResult(issue);
    }

    public Task<WorkIssue> SetStateAsync(
        WorkIssueId id,
        WorkIssueState state,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_issues.TryGetValue(id.Value, out var existing))
            throw new InvalidOperationException($"Issue '{id}' was not found.");
        var updated = new WorkIssue(
            existing.Id,
            existing.ProjectId,
            existing.Title,
            existing.Body,
            state,
            existing.Labels,
            DateTimeOffset.UtcNow);
        _issues[id.Value] = updated;
        return Task.FromResult(updated);
    }

    public Task<WorkIssue> SetLabelsAsync(
        WorkIssueId id,
        IReadOnlyList<string> labels,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_issues.TryGetValue(id.Value, out var existing))
            throw new InvalidOperationException($"Issue '{id}' was not found.");
        var updated = new WorkIssue(
            existing.Id,
            existing.ProjectId,
            existing.Title,
            existing.Body,
            existing.State,
            labels,
            DateTimeOffset.UtcNow);
        _issues[id.Value] = updated;
        return Task.FromResult(updated);
    }

    public Task<WorkComment> AddCommentAsync(
        WorkIssueId id,
        string body,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_issues.ContainsKey(id.Value))
            throw new InvalidOperationException($"Issue '{id}' was not found.");
        var comment = new WorkComment((++_commentSeq).ToString(), body);
        if (!_comments.TryGetValue(id.Value, out var list))
        {
            list = [];
            _comments[id.Value] = list;
        }

        list.Add(comment);
        return Task.FromResult(comment);
    }

    public Task<IReadOnlyList<WorkComment>> ListCommentsAsync(
        WorkIssueId id,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_comments.TryGetValue(id.Value, out var list))
            return Task.FromResult<IReadOnlyList<WorkComment>>([]);
        return Task.FromResult<IReadOnlyList<WorkComment>>(list.ToArray());
    }

    async Task<IReadOnlyList<WorkLabel>> IWorkLabelStore.ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.CompletedTask.ConfigureAwait(false);
        return _labels.Values.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public Task<WorkLabel> EnsureAsync(
        string name,
        string? color = null,
        string? description = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (_labels.TryGetValue(name, out var existing))
            return Task.FromResult(existing);
        var label = new WorkLabel(name, color, description);
        _labels[name] = label;
        return Task.FromResult(label);
    }

    async Task<IReadOnlyList<IssueTemplate>> IIssueTemplateCatalog.ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.CompletedTask.ConfigureAwait(false);
        return _templates.Values.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public Task<IssueTemplate?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _templates.TryGetValue(id, out var template);
        return Task.FromResult(template);
    }

    public void AddTemplate(IssueTemplate template) => _templates[template.Id] = template;
}
