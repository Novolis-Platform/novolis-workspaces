using System.Text.Json;

namespace Novolis.Workspaces.Ledger;

/// <summary>
/// File-backed work ledger rooted at a directory with <c>items/</c> and <c>active.json</c>.
/// </summary>
public sealed class WorkLedger
{
    readonly string _root;
    readonly string _itemsDirectory;
    readonly string _activePath;

    WorkLedger(string root)
    {
        _root = Path.GetFullPath(root);
        _itemsDirectory = Path.Combine(_root, "items");
        _activePath = Path.Combine(_root, "active.json");
        Directory.CreateDirectory(_itemsDirectory);
    }

    /// <summary>Opens or creates a ledger directory.</summary>
    public static WorkLedger Open(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        return new WorkLedger(root);
    }

    /// <summary>Absolute ledger root.</summary>
    public string Root => _root;

    /// <summary>Loads a work item by id.</summary>
    public WorkItemDocument Load(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var path = FindItemPath(id)
            ?? throw new FileNotFoundException($"Work item '{id}' was not found under {_itemsDirectory}.");
        return ReadDocument(path);
    }

    /// <summary>Tries to load the active work item.</summary>
    public WorkItemDocument? TryGetActive()
    {
        if (!File.Exists(_activePath))
            return null;
        var pointer = JsonSerializer.Deserialize<ActiveWorkPointer>(
            File.ReadAllText(_activePath),
            WorkLedgerJson.Options);
        if (pointer is null || string.IsNullOrWhiteSpace(pointer.Id))
            return null;
        var path = FindItemPath(pointer.Id);
        return path is null ? null : ReadDocument(path);
    }

    /// <summary>Sets the active work item. Rejects when another item is already active and different.</summary>
    public void SetActive(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _ = Load(id);
        var current = TryGetActive();
        if (current is not null
            && !string.Equals(current.Id, id, StringComparison.OrdinalIgnoreCase)
            && current.ClosedAt is null)
        {
            throw new InvalidOperationException(
                $"Work item '{current.Id}' is already active. Close it or clear the pointer before activating '{id}'.");
        }

        WriteActive(id);
    }

    /// <summary>Clears the active pointer without closing the item.</summary>
    public void ClearActive()
    {
        if (File.Exists(_activePath))
            File.Delete(_activePath);
    }

    /// <summary>Creates a new work item document and writes it.</summary>
    public WorkItemDocument Create(
        string id,
        string slug,
        string title,
        string outcome,
        IReadOnlyDictionary<string, string>? baseShas = null,
        DateTimeOffset? openedAt = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(slug);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(outcome);
        if (FindItemPath(id) is not null)
            throw new InvalidOperationException($"Work item '{id}' already exists.");

        var document = new WorkItemDocument
        {
            Id = id,
            Slug = slug,
            Title = title,
            Outcome = outcome,
            OpenedAt = openedAt ?? DateTimeOffset.UtcNow,
            BaseShas = baseShas is null
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(baseShas, StringComparer.OrdinalIgnoreCase),
        };
        Save(document);
        return document;
    }

    /// <summary>Writes a work item document to disk.</summary>
    public void Save(WorkItemDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var path = Path.Combine(_itemsDirectory, $"{document.Id}-{document.Slug}.json");
        var existing = FindItemPath(document.Id);
        if (existing is not null
            && !string.Equals(existing, path, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(existing);
        }

        var json = JsonSerializer.Serialize(document, WorkLedgerJson.Options);
        File.WriteAllText(path, json + Environment.NewLine);
    }

    /// <summary>Appends an observation and saves.</summary>
    public WorkItemDocument AppendObservation(
        string id,
        string kind,
        string text,
        string? repo = null,
        DateTimeOffset? at = null)
    {
        var document = Load(id);
        document.Observations.Add(new WorkItemObservation
        {
            At = at ?? DateTimeOffset.UtcNow,
            Kind = kind,
            Text = text,
            Repo = repo,
        });
        Save(document);
        return document;
    }

    /// <summary>Appends a receipt and saves.</summary>
    public WorkItemDocument AppendReceipt(
        string id,
        string command,
        int exitCode,
        string? summary = null,
        DateTimeOffset? at = null)
    {
        var document = Load(id);
        document.Receipts.Add(new WorkItemReceipt
        {
            At = at ?? DateTimeOffset.UtcNow,
            Command = command,
            ExitCode = exitCode,
            Summary = summary,
        });
        Save(document);
        return document;
    }

    /// <summary>Appends a waive and saves.</summary>
    public WorkItemDocument AppendWaive(
        string id,
        string target,
        string reason,
        DateTimeOffset? at = null)
    {
        var document = Load(id);
        document.Waives.Add(new WorkItemWaive
        {
            At = at ?? DateTimeOffset.UtcNow,
            Target = target,
            Reason = reason,
        });
        Save(document);
        return document;
    }

    /// <summary>Marks a work item closed and clears the active pointer when it matches.</summary>
    public WorkItemDocument Close(string id, DateTimeOffset? closedAt = null)
    {
        var document = Load(id);
        document.ClosedAt = closedAt ?? DateTimeOffset.UtcNow;
        Save(document);
        var active = TryGetActive();
        if (active is not null && string.Equals(active.Id, id, StringComparison.OrdinalIgnoreCase))
            ClearActive();
        return document;
    }

    /// <summary>
    /// Computes the footprint: repos whose current SHA differs from the base snapshot,
    /// plus any explicitly dirty repos.
    /// </summary>
    public static WorkItemFootprint ComputeFootprint(
        WorkItemDocument item,
        IReadOnlyDictionary<string, string> currentShas,
        IEnumerable<string>? dirtyRepos = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(currentShas);

        var changed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (repo, sha) in currentShas)
        {
            if (!item.BaseShas.TryGetValue(repo, out var baseline)
                || !string.Equals(baseline, sha, StringComparison.OrdinalIgnoreCase))
            {
                changed.Add(repo);
            }
        }

        foreach (var (repo, _) in item.BaseShas)
        {
            if (!currentShas.ContainsKey(repo))
                changed.Add(repo);
        }

        if (dirtyRepos is not null)
        {
            foreach (var repo in dirtyRepos)
            {
                if (!string.IsNullOrWhiteSpace(repo))
                    changed.Add(repo);
            }
        }

        return new WorkItemFootprint(
            changed.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    /// <summary>
    /// Expands a footprint through <paramref name="graph"/> using
    /// <paramref name="repoToNodes"/> to map each repo to graph entry nodes.
    /// </summary>
    public static WorkItemImpact ComputeImpact(
        WorkItemFootprint footprint,
        IDependencyGraph graph,
        Func<string, IEnumerable<string>> repoToNodes)
    {
        ArgumentNullException.ThrowIfNull(footprint);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(repoToNodes);

        var nodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var repo in footprint.ChangedRepos)
        {
            foreach (var entry in repoToNodes(repo))
            {
                foreach (var downstream in graph.GetDownstream(entry))
                    nodes.Add(downstream);
            }
        }

        return new WorkItemImpact(nodes.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    /// <summary>
    /// Returns true when a green receipt covers the whole impact, or every impact node is waived.
    /// </summary>
    public static bool IsImpactCovered(WorkItemDocument item, WorkItemImpact impact)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(impact);
        if (item.Receipts.Any(r => r.ExitCode == 0))
            return true;
        if (impact.Nodes.Count == 0)
            return false;

        var waived = new HashSet<string>(
            item.Waives.Select(w => w.Target),
            StringComparer.OrdinalIgnoreCase);
        return impact.Nodes.All(node => waived.Contains(node));
    }

    /// <summary>Lists all work item ids under the ledger.</summary>
    public IReadOnlyList<string> ListIds()
    {
        return Directory.EnumerateFiles(_itemsDirectory, "*.json")
            .Select(path => Path.GetFileName(path)!)
            .Select(name => name.Split('-', 2)[0])
            .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>Allocates the next numeric id as a four-digit string.</summary>
    public string NextId()
    {
        var max = 0;
        foreach (var id in ListIds())
        {
            if (int.TryParse(id, out var n) && n > max)
                max = n;
        }

        return (max + 1).ToString("D4");
    }

    void WriteActive(string id)
    {
        var json = JsonSerializer.Serialize(new ActiveWorkPointer { Id = id }, WorkLedgerJson.Options);
        File.WriteAllText(_activePath, json + Environment.NewLine);
    }

    string? FindItemPath(string id)
    {
        foreach (var path in Directory.EnumerateFiles(_itemsDirectory, id + "-*.json"))
            return path;
        var exact = Path.Combine(_itemsDirectory, id + ".json");
        return File.Exists(exact) ? exact : null;
    }

    static WorkItemDocument ReadDocument(string path)
    {
        var document = JsonSerializer.Deserialize<WorkItemDocument>(
            File.ReadAllText(path),
            WorkLedgerJson.Options);
        return document
            ?? throw new InvalidOperationException($"Failed to deserialize work item at {path}.");
    }
}
