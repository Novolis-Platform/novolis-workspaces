namespace Novolis.Workspaces.Ledger;

/// <summary>Directed dependency graph used to expand a footprint into impact.</summary>
public interface IDependencyGraph
{
    /// <summary>Returns every node reachable downstream from <paramref name="nodeId"/>, including itself.</summary>
    IReadOnlyList<string> GetDownstream(string nodeId);
}
