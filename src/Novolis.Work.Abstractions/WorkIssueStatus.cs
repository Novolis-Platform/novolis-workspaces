namespace Novolis.Work;

/// <summary>A GitHub issue status (Backlog, Todo, In progress, and the rest of that dropdown).</summary>
public sealed record WorkIssueStatus
{
    /// <summary>Creates a status. <paramref name="keepsOpen"/> is false for Done, Not planned, and Duplicate.</summary>
    public WorkIssueStatus(string id, string name, string categoryKey, bool keepsOpen)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id.Trim();
        Name = name.Trim();
        CategoryKey = string.IsNullOrWhiteSpace(categoryKey) ? "" : categoryKey.Trim();
        KeepsOpen = keepsOpen;
    }

    /// <summary>GitHub node id of the status.</summary>
    public string Id { get; }

    /// <summary>Display name, such as In progress.</summary>
    public string Name { get; }

    /// <summary>Category key, such as started or planned.</summary>
    public string CategoryKey { get; }

    /// <summary>Whether an issue in this status stays open.</summary>
    public bool KeepsOpen { get; }
}
