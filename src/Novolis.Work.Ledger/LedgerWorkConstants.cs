using Novolis.Work;

namespace Novolis.Work.Ledger;

/// <summary>Well-known ids for the file-ledger work adapter.</summary>
public static class LedgerWorkConstants
{
    /// <summary>Single project that contains all ledger documents as issues.</summary>
    public static WorkProjectId ProjectId { get; } = new("ledger");

    /// <summary>Display title for the ledger project.</summary>
    public const string ProjectTitle = "Work ledger";
}
