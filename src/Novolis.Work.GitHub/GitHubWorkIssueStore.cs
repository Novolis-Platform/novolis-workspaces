using System.Net.Http.Headers;
using Novolis.Work;
using Octokit;

namespace Novolis.Work.GitHub;

/// <summary>GitHub Issues filtered by project membership labels.</summary>
public sealed class GitHubWorkIssueStore : IWorkIssueStore
{
    readonly GitHubWorkSession _session;
    readonly GitHubWorkOptions _options;
    readonly GitHubWorkProjectStore _projects;
    readonly IIssueTemplateCatalog _templates;
    readonly GitHubWorkLabelStore _labels;
    readonly HttpClient _graph = new();
    IReadOnlyList<WorkIssueStatus> _statusOptions = [];

    /// <summary>Creates an issue store.</summary>
    public GitHubWorkIssueStore(
        GitHubWorkSession session,
        GitHubWorkOptions options,
        GitHubWorkProjectStore projects,
        IIssueTemplateCatalog templates,
        GitHubWorkLabelStore labels)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(projects);
        ArgumentNullException.ThrowIfNull(templates);
        ArgumentNullException.ThrowIfNull(labels);
        _session = session;
        _options = options;
        _projects = projects;
        _templates = templates;
        _labels = labels;
        _graph.DefaultRequestHeaders.UserAgent.ParseAdd("Novolis.Work.GitHub");
        _graph.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WorkIssue>> ListByProjectAsync(
        WorkProjectId projectId,
        WorkIssueState? state = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureAuth();
        var project = await RequireProjectAsync(projectId, cancellationToken).ConfigureAwait(false);
        var request = new RepositoryIssueRequest
        {
            Filter = IssueFilter.All,
            State = state switch
            {
                WorkIssueState.Open => ItemStateFilter.Open,
                WorkIssueState.Closed => ItemStateFilter.Closed,
                _ => ItemStateFilter.All,
            },
        };
        var issues = await _session.Client.Issue
            .GetAllForRepository(_options.Owner, _options.Name, request)
            .ConfigureAwait(false);
        var listed = issues
            .Where(static i => i.PullRequest is null)
            .Where(issue => GitHubIssueMembership.Belongs(
                issue.Title,
                issue.Labels.Select(label => label.Name),
                project.Id.Value,
                project.Title,
                project.MembershipLabels))
            .Select(i => ToIssue(i, projectId))
            .ToArray();
        return await AttachStatusesAsync(listed, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<WorkIssue?> GetAsync(WorkIssueId id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureAuth();
        if (!int.TryParse(id.Value, out var number))
            return null;
        try
        {
            var issue = await _session.Client.Issue
                .Get(_options.Owner, _options.Name, number)
                .ConfigureAwait(false);
            if (issue.PullRequest is not null)
                return null;
            var projectId = await ResolveProjectIdAsync(issue, cancellationToken).ConfigureAwait(false);
            if (projectId is null)
                return null;
            var attached = await AttachStatusesAsync([ToIssue(issue, projectId.Value)], cancellationToken)
                .ConfigureAwait(false);
            return attached[0];
        }
        catch (NotFoundException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<WorkIssue> CreateAsync(
        CreateWorkIssueRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureAuth();
        var project = await RequireProjectAsync(request.ProjectId, cancellationToken).ConfigureAwait(false);
        var (title, body, labelNames) = await ResolveCreateFieldsAsync(request, project, cancellationToken)
            .ConfigureAwait(false);
        await EnsureLabelsAsync(labelNames, cancellationToken).ConfigureAwait(false);

        var newIssue = new NewIssue(string.IsNullOrWhiteSpace(title) ? "(untitled)" : title)
        {
            Body = body,
        };
        foreach (var label in labelNames)
            newIssue.Labels.Add(label);
        var created = await _session.Client.Issue
            .Create(_options.Owner, _options.Name, newIssue)
            .ConfigureAwait(false);
        var attached = await AttachStatusesAsync([ToIssue(created, request.ProjectId)], cancellationToken)
            .ConfigureAwait(false);
        return attached[0];
    }

    async Task<(string Title, string? Body, List<string> Labels)> ResolveCreateFieldsAsync(
        CreateWorkIssueRequest request,
        WorkProject project,
        CancellationToken cancellationToken)
    {
        var title = request.Title;
        var body = request.Body;
        var labelNames = request.Labels.ToList();
        if (request.TemplateId is not null)
        {
            var template = await _templates.GetAsync(request.TemplateId, cancellationToken)
                .ConfigureAwait(false);
            if (template is not null)
            {
                if (string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(template.Title))
                    title = template.Title!;
                body ??= template.Body;
                labelNames.AddRange(template.DefaultLabels);
            }
        }

        labelNames.AddRange(project.MembershipLabels);
        return (
            title,
            body,
            labelNames.Distinct(StringComparer.OrdinalIgnoreCase).ToList());
    }

    async Task EnsureLabelsAsync(IEnumerable<string> labelNames, CancellationToken cancellationToken)
    {
        foreach (var label in labelNames)
            await _labels.EnsureAsync(label, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<WorkIssue> SetStateAsync(
        WorkIssueId id,
        WorkIssueState state,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureAuth();
        var number = ParseNumber(id);
        var updated = await _session.Client.Issue
            .Update(_options.Owner, _options.Name, number, new IssueUpdate
            {
                State = state == WorkIssueState.Closed ? ItemState.Closed : ItemState.Open,
            })
            .ConfigureAwait(false);
        var projectId = await ResolveProjectIdAsync(updated, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Issue '{id}' is not a member of a registered project.");
        var attached = await AttachStatusesAsync([ToIssue(updated, projectId)], cancellationToken)
            .ConfigureAwait(false);
        return attached[0];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WorkIssueStatus>> ListStatusesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_statusOptions.Count > 0)
            return _statusOptions;
        if (!await AuthorizeGraphAsync(cancellationToken).ConfigureAwait(false))
            return [];
        var snapshot = await GitHubIssueStatuses.TryLoadAsync(
            _graph,
            _options.Owner,
            _options.Name,
            [],
            cancellationToken).ConfigureAwait(false);
        _statusOptions = snapshot?.Options ?? [];
        return _statusOptions;
    }

    /// <inheritdoc />
    public async Task<WorkIssue> SetStatusAsync(
        WorkIssueId id,
        string statusId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureAuth();
        if (!await AuthorizeGraphAsync(cancellationToken).ConfigureAwait(false))
            throw new InvalidOperationException("GitHub work session is not authenticated.");
        await GitHubIssueStatuses.SetAsync(
            _graph,
            _options.Owner,
            _options.Name,
            ParseNumber(id),
            statusId,
            cancellationToken).ConfigureAwait(false);
        return await GetAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Issue '{id}' was not found.");
    }

    /// <inheritdoc />
    public async Task<WorkIssue> SetLabelsAsync(
        WorkIssueId id,
        IReadOnlyList<string> labels,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureAuth();
        var number = ParseNumber(id);
        foreach (var label in labels)
            await _labels.EnsureAsync(label, cancellationToken: cancellationToken).ConfigureAwait(false);
        var update = new IssueUpdate();
        foreach (var label in labels.Distinct(StringComparer.OrdinalIgnoreCase))
            update.Labels.Add(label);
        var updated = await _session.Client.Issue
            .Update(_options.Owner, _options.Name, number, update)
            .ConfigureAwait(false);
        var projectId = await ResolveProjectIdAsync(updated, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Issue '{id}' is not a member of a registered project.");
        var attached = await AttachStatusesAsync([ToIssue(updated, projectId)], cancellationToken)
            .ConfigureAwait(false);
        return attached[0];
    }

    /// <inheritdoc />
    public async Task<WorkComment> AddCommentAsync(
        WorkIssueId id,
        string body,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        EnsureAuth();
        var number = ParseNumber(id);
        var comment = await _session.Client.Issue.Comment
            .Create(_options.Owner, _options.Name, number, body)
            .ConfigureAwait(false);
        return new WorkComment(comment.Id.ToString(), comment.Body, comment.CreatedAt);
    }

    /// <inheritdoc />
    public async Task<WorkIssueActivity> ActivityAsync(WorkIssueId id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!int.TryParse(id.Value, out var number) || !await AuthorizeGraphAsync(cancellationToken).ConfigureAwait(false))
            return WorkIssueActivity.None;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            return await GitHubIssueActivity.TryLoadAsync(_graph, _options.Owner, _options.Name, number, limit.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return WorkIssueActivity.None;
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WorkComment>> ListCommentsAsync(
        WorkIssueId id,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureAuth();
        var number = ParseNumber(id);
        var comments = await _session.Client.Issue.Comment
            .GetAllForIssue(_options.Owner, _options.Name, number)
            .ConfigureAwait(false);
        return comments
            .Select(c => new WorkComment(c.Id.ToString(), c.Body ?? "", c.CreatedAt))
            .ToArray();
    }

    async Task<WorkProject> RequireProjectAsync(WorkProjectId id, CancellationToken cancellationToken)
    {
        var project = await _projects.GetAsync(id, cancellationToken).ConfigureAwait(false);
        return project ?? throw new InvalidOperationException($"Project '{id}' was not found.");
    }

    async Task<WorkProjectId?> ResolveProjectIdAsync(Issue issue, CancellationToken cancellationToken)
    {
        var projects = await _projects.ListAsync(cancellationToken).ConfigureAwait(false);
        var names = issue.Labels.Select(l => l.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var project in projects)
        {
            if (project.MembershipLabels.Any(names.Contains))
                return project.Id;
        }

        return null;
    }

    static WorkIssue ToIssue(Issue issue, WorkProjectId projectId) =>
        new(
            new WorkIssueId(issue.Number.ToString()),
            projectId,
            issue.Title,
            issue.Body,
            issue.State.Value == ItemState.Closed ? WorkIssueState.Closed : WorkIssueState.Open,
            issue.Labels.Select(l => l.Name).ToArray(),
            issue.UpdatedAt ?? issue.CreatedAt);

    static int ParseNumber(WorkIssueId id) =>
        int.TryParse(id.Value, out var number)
            ? number
            : throw new InvalidOperationException($"Issue id '{id}' is not a GitHub issue number.");

    void EnsureAuth()
    {
        if (!_session.IsAuthenticated)
            throw new InvalidOperationException("GitHub work session is not authenticated.");
    }

    async Task<bool> AuthorizeGraphAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Credentials credentials;
        try
        {
            credentials = await _session.Client.Connection.CredentialStore.GetCredentials().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(credentials.Password))
            return false;
        _graph.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credentials.Password);
        return true;
    }

    async Task<IReadOnlyList<WorkIssue>> AttachStatusesAsync(
        IReadOnlyList<WorkIssue> issues,
        CancellationToken cancellationToken)
    {
        if (issues.Count == 0 || !await AuthorizeGraphAsync(cancellationToken).ConfigureAwait(false))
            return issues;
        var numbers = new List<int>(issues.Count);
        foreach (var issue in issues)
        {
            if (int.TryParse(issue.Id.Value, out var number))
                numbers.Add(number);
        }

        var snapshot = await GitHubIssueStatuses.TryLoadAsync(
            _graph,
            _options.Owner,
            _options.Name,
            numbers,
            cancellationToken).ConfigureAwait(false);
        if (snapshot is null)
            return issues;
        _statusOptions = snapshot.Options;
        return issues
            .Select(issue => int.TryParse(issue.Id.Value, out var number) && snapshot.ByNumber.TryGetValue(number, out var status)
                ? issue.WithStatus(status)
                : issue)
            .ToArray();
    }
}
