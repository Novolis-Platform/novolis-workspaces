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
        DateTimeOffset? updatedAt = null)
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
}
