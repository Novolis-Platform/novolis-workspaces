namespace Novolis.Workspaces.Ledger;

/// <summary>A recorded note or edit attribution on a work item.</summary>
public sealed class WorkItemObservation
{
    /// <summary>When the observation was recorded (UTC).</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Observation kind (for example <c>note</c> or <c>edit</c>).</summary>
    public required string Kind { get; init; }

    /// <summary>Human-readable text.</summary>
    public required string Text { get; init; }

    /// <summary>Optional repository name when the observation is scoped to one checkout.</summary>
    public string? Repo { get; init; }
}
