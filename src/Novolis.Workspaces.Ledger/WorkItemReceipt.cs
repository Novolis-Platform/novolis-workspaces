namespace Novolis.Workspaces.Ledger;

/// <summary>A recorded proof command for a work item.</summary>
public sealed class WorkItemReceipt
{
    /// <summary>When the receipt was recorded (UTC).</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Command that was run.</summary>
    public required string Command { get; init; }

    /// <summary>Process exit code.</summary>
    public required int ExitCode { get; init; }

    /// <summary>Optional short summary of the result.</summary>
    public string? Summary { get; init; }
}
