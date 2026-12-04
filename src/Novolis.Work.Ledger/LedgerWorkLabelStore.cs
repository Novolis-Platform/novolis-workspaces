using Novolis.Work;

namespace Novolis.Work.Ledger;

/// <summary>No-op label store for the file ledger.</summary>
public sealed class LedgerWorkLabelStore : IWorkLabelStore
{
    /// <inheritdoc />
    public Task<IReadOnlyList<WorkLabel>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<WorkLabel>>([new WorkLabel("ledger")]);
    }

    /// <inheritdoc />
    public Task<WorkLabel> EnsureAsync(
        string name,
        string? color = null,
        string? description = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new WorkLabel(name, color, description));
    }
}
