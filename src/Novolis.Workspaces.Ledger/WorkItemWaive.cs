namespace Novolis.Workspaces.Ledger;

/// <summary>An explicit waiver for part of a work item's impact set.</summary>
public sealed class WorkItemWaive
{
    /// <summary>When the waive was recorded (UTC).</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Impact node or host being waived.</summary>
    public required string Target { get; init; }

    /// <summary>Why the target is waived.</summary>
    public required string Reason { get; init; }
}
