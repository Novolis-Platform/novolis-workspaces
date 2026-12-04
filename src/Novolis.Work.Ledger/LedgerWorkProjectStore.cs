using Novolis.Work;
using Novolis.Workspaces.Ledger;

namespace Novolis.Work.Ledger;

/// <summary>Exposes the single synthetic ledger project.</summary>
public sealed class LedgerWorkProjectStore : IWorkProjectStore
{
    readonly WorkLedger _ledger;

    /// <summary>Creates a project store over a ledger.</summary>
    public LedgerWorkProjectStore(WorkLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        _ledger = ledger;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<WorkProject>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<WorkProject>>([CreateProject()]);
    }

    /// <inheritdoc />
    public Task<WorkProject?> GetAsync(WorkProjectId id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (id != LedgerWorkConstants.ProjectId)
            return Task.FromResult<WorkProject?>(null);
        return Task.FromResult<WorkProject?>(CreateProject());
    }

    /// <inheritdoc />
    public Task<WorkProject> CreateAsync(
        string title,
        string? description = null,
        IReadOnlyList<string>? membershipLabels = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        throw new NotSupportedException(
            "The file ledger exposes a single fixed project. Create issues (ledger documents) instead.");
    }

    WorkProject CreateProject() =>
        new(
            LedgerWorkConstants.ProjectId,
            LedgerWorkConstants.ProjectTitle,
            $"File ledger at {_ledger.Root}",
            ["ledger"]);
}
