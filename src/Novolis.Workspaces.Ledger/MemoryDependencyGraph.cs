namespace Novolis.Workspaces.Ledger;

/// <summary>In-memory adjacency list for unit tests and hand-built graphs.</summary>
public sealed class MemoryDependencyGraph : IDependencyGraph
{
    readonly Dictionary<string, List<string>> _edges =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Adds a directed edge from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public MemoryDependencyGraph AddEdge(string from, string to)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(from);
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        if (!_edges.TryGetValue(from, out var list))
        {
            list = [];
            _edges[from] = list;
        }

        if (!list.Contains(to, StringComparer.OrdinalIgnoreCase))
            list.Add(to);
        return this;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetDownstream(string nodeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();
        queue.Enqueue(nodeId);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!seen.Add(current))
                continue;
            if (!_edges.TryGetValue(current, out var next))
                continue;
            foreach (var child in next)
                queue.Enqueue(child);
        }

        return seen.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
