namespace Novolis.Work;

/// <summary>CI runs and releases that mention an issue or include a commit that references it.</summary>
public sealed record WorkIssueActivity(
    IReadOnlyList<WorkCheckRun> Checks,
    IReadOnlyList<WorkReleaseNote> Releases)
{
    /// <summary>No associated runs or releases.</summary>
    public static WorkIssueActivity None { get; } = new([], []);
}
