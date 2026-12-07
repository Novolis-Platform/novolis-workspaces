namespace Novolis.Work;

/// <summary>A discrete unit of work intent inside a project.</summary>
public sealed class WorkIssue
{
    /// <summary>Creates a work issue.</summary>
    public WorkIssue(
        WorkIssueId id,
        WorkProjectId projectId,
        string title,
        string? body = null,
        WorkIssueState state = WorkIssueState.Open,
        IReadOnlyList<string>? labels = null,
        DateTimeOffset? updatedAt = null,
        WorkIssueStatus? status = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Id = id;
        ProjectId = projectId;
        Title = title.Trim();
        Body = string.IsNullOrWhiteSpace(body) ? null : body;
        State = state;
        Labels = labels is null
            ? []
            : labels.Where(static l => !string.IsNullOrWhiteSpace(l))
                .Select(static l => l.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        UpdatedAt = updatedAt ?? DateTimeOffset.UtcNow;
        Status = status;
    }

    /// <summary>Issue id.</summary>
    public WorkIssueId Id { get; }

    /// <summary>Owning project id.</summary>
    public WorkProjectId ProjectId { get; }

    /// <summary>Title.</summary>
    public string Title { get; }

    /// <summary>Body text.</summary>
    public string? Body { get; }

    /// <summary>Open or closed.</summary>
    public WorkIssueState State { get; }

    /// <summary>Label names on the issue.</summary>
    public IReadOnlyList<string> Labels { get; }

    /// <summary>Last update time (UTC).</summary>
    public DateTimeOffset UpdatedAt { get; }

    /// <summary>GitHub issue status, when the repository has one. Never encoded as a label.</summary>
    public WorkIssueStatus? Status { get; }

    /// <summary>Returns a copy with <paramref name="status"/> attached. Labels are unchanged.</summary>
    public WorkIssue WithStatus(WorkIssueStatus? status) =>
        new(Id, ProjectId, Title, Body, State, Labels, UpdatedAt, status);
}
