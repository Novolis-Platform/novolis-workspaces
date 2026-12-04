using Novolis.Work;

namespace Novolis.Work.Ledger;

/// <summary>Empty template catalog for the file ledger.</summary>
public sealed class LedgerIssueTemplateCatalog : IIssueTemplateCatalog
{
    /// <inheritdoc />
    public Task<IReadOnlyList<IssueTemplate>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<IssueTemplate>>([]);
    }

    /// <inheritdoc />
    public Task<IssueTemplate?> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IssueTemplate?>(null);
    }
}
