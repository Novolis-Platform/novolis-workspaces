using Novolis.IO.Git;

namespace Novolis.Workspaces.Ledger.Git;

/// <summary>Status matrix plus SHA and dirty projections for a rooted git forest.</summary>
public sealed class GitForestSnapshot
{
    GitForestSnapshot(
        string checkoutRoot,
        GitStatusMatrix matrix,
        IReadOnlyDictionary<string, string> currentShas,
        IReadOnlyList<string> dirtyRepos)
    {
        CheckoutRoot = checkoutRoot;
        Matrix = matrix;
        CurrentShas = currentShas;
        DirtyRepos = dirtyRepos;
    }

    /// <summary>Checkout parent that contains the git children.</summary>
    public string CheckoutRoot { get; }

    /// <summary>Full status matrix.</summary>
    public GitStatusMatrix Matrix { get; }

    /// <summary>Repository name to HEAD SHA for repos that reported a commit.</summary>
    public IReadOnlyDictionary<string, string> CurrentShas { get; }

    /// <summary>Repository names with a dirty work tree.</summary>
    public IReadOnlyList<string> DirtyRepos { get; }

    /// <summary>
    /// Discovers the forest under <paramref name="checkoutRoot"/> (or <see cref="Novolis.IO.Paths.CheckoutRoot.Resolve"/>)
    /// and builds a status matrix.
    /// </summary>
    public static GitForestSnapshot Capture(
        string? checkoutRoot = null,
        GitDiscover discover = GitDiscover.GitChildren,
        int parallel = 8)
    {
        var root = Novolis.IO.Paths.CheckoutRoot.Resolve(checkoutRoot);
        var forest = MultiGitRepositoryWorkspace.Discover(root, discover);
        var service = new GitRepositoryService();
        // Full status so LastCommitSha is populated for base SHA snapshots.
        var matrix = service.GetStatusMatrixAsync(
                forest,
                includeStashCount: false,
                parallel: parallel,
                liteStatus: false)
            .ConfigureAwait(false)
            .GetAwaiter()
            .GetResult();
        var shas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var dirty = new List<string>();
        foreach (var row in matrix.Repos)
        {
            var name = row.Repo.RepositoryName;
            if (row.Status?.LastCommitSha is { Length: > 0 } sha)
                shas[name] = sha;
            if (row.Status?.Dirty == true)
                dirty.Add(name);
        }

        dirty.Sort(StringComparer.OrdinalIgnoreCase);
        return new GitForestSnapshot(root, matrix, shas, dirty);
    }

    /// <summary>Computes the active item footprint against this snapshot.</summary>
    public WorkItemFootprint Footprint(WorkItemDocument item) =>
        WorkLedger.ComputeFootprint(item, CurrentShas, DirtyRepos);
}
