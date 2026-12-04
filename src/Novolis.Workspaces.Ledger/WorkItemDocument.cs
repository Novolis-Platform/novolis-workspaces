namespace Novolis.Workspaces.Ledger;

/// <summary>Persisted work item: intent against a whole multi-repo checkout.</summary>
public sealed class WorkItemDocument
{
    /// <summary>Stable id (for example <c>0001</c>).</summary>
    public required string Id { get; init; }

    /// <summary>Filename-friendly slug.</summary>
    public required string Slug { get; init; }

    /// <summary>Short title.</summary>
    public required string Title { get; init; }

    /// <summary>Definition of done in plain language.</summary>
    public required string Outcome { get; init; }

    /// <summary>When the item was opened (UTC).</summary>
    public required DateTimeOffset OpenedAt { get; init; }

    /// <summary>When the item was closed, if closed.</summary>
    public DateTimeOffset? ClosedAt { get; set; }

    /// <summary>Repository name to HEAD SHA at open time.</summary>
    public Dictionary<string, string> BaseShas { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Attributed notes and edits.</summary>
    public List<WorkItemObservation> Observations { get; init; } = [];

    /// <summary>Recorded proof commands.</summary>
    public List<WorkItemReceipt> Receipts { get; init; } = [];

    /// <summary>Explicit impact waivers.</summary>
    public List<WorkItemWaive> Waives { get; init; } = [];
}
