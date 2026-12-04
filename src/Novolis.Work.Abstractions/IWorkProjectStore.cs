namespace Novolis.Work;

/// <summary>Lists and creates work projects.</summary>
public interface IWorkProjectStore
{
    /// <summary>Lists all projects visible to the session.</summary>
    Task<IReadOnlyList<WorkProject>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets a project by id, or <see langword="null"/> when missing.</summary>
    Task<WorkProject?> GetAsync(WorkProjectId id, CancellationToken cancellationToken = default);

    /// <summary>Creates a project (adapter defines persistence).</summary>
    Task<WorkProject> CreateAsync(
        string title,
        string? description = null,
        IReadOnlyList<string>? membershipLabels = null,
        CancellationToken cancellationToken = default);
}
