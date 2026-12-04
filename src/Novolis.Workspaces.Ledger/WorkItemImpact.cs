namespace Novolis.Workspaces.Ledger;

/// <summary>Downstream graph nodes reached from a footprint.</summary>
public sealed class WorkItemImpact
{
    /// <summary>Creates an impact set from the given node ids.</summary>
    public WorkItemImpact(IReadOnlyList<string> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        Nodes = nodes;
    }

    /// <summary>Package or host node ids.</summary>
    public IReadOnlyList<string> Nodes { get; }
}
