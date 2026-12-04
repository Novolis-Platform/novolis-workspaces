namespace Novolis.Workspaces.Ledger;

/// <summary>Pointer to the currently active work item id.</summary>
public sealed class ActiveWorkPointer
{
    /// <summary>Active work item id.</summary>
    public required string Id { get; init; }
}
