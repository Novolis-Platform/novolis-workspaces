namespace Novolis.Work;

/// <summary>Lists and ensures labels exist in the backing store.</summary>
public interface IWorkLabelStore
{
    /// <summary>Lists all labels.</summary>
    Task<IReadOnlyList<WorkLabel>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Ensures a label exists; returns the stored label.</summary>
    Task<WorkLabel> EnsureAsync(
        string name,
        string? color = null,
        string? description = null,
        CancellationToken cancellationToken = default);
}
