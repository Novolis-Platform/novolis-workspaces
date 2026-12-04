namespace Novolis.Workspaces.Ledger;

/// <summary>Repos that changed after a work item was opened.</summary>
public sealed class WorkItemFootprint
{
    /// <summary>Creates a footprint from the given repository names.</summary>
    public WorkItemFootprint(IReadOnlyList<string> changedRepos)
    {
        ArgumentNullException.ThrowIfNull(changedRepos);
        ChangedRepos = changedRepos;
    }

    /// <summary>Repository names in the footprint.</summary>
    public IReadOnlyList<string> ChangedRepos { get; }
}
