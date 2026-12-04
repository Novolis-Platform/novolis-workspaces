using Novolis.Work;

namespace Novolis.Work.Ledger;

/// <summary>Local session for a file ledger (always authenticated).</summary>
public sealed class LedgerWorkSession : IWorkSession
{
    /// <summary>Creates a ledger session.</summary>
    public LedgerWorkSession(string? displayName = null) =>
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? "ledger" : displayName.Trim();

    /// <inheritdoc />
    public bool IsAuthenticated => true;

    /// <inheritdoc />
    public string? DisplayName { get; }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
