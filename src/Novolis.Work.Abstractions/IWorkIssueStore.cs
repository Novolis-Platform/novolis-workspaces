namespace Novolis.Work;

/// <summary>CRUD-ish operations for work issues inside a project.</summary>
public interface IWorkIssueStore
{
    /// <summary>Lists issues for a project.</summary>
    Task<IReadOnlyList<WorkIssue>> ListByProjectAsync(
        WorkProjectId projectId,
        WorkIssueState? state = null,
        CancellationToken cancellationToken = default);

    /// <summary>Gets an issue by id, or <see langword="null"/> when missing.</summary>
    Task<WorkIssue?> GetAsync(WorkIssueId id, CancellationToken cancellationToken = default);

    /// <summary>Creates an issue, optionally from a template.</summary>
    Task<WorkIssue> CreateAsync(
        CreateWorkIssueRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Updates issue state.</summary>
    Task<WorkIssue> SetStateAsync(
        WorkIssueId id,
        WorkIssueState state,
        CancellationToken cancellationToken = default);

    /// <summary>Replaces issue labels.</summary>
    Task<WorkIssue> SetLabelsAsync(
        WorkIssueId id,
        IReadOnlyList<string> labels,
        CancellationToken cancellationToken = default);

    /// <summary>Adds a comment to an issue.</summary>
    Task<WorkComment> AddCommentAsync(
        WorkIssueId id,
        string body,
        CancellationToken cancellationToken = default);

    /// <summary>Lists comments on an issue.</summary>
    Task<IReadOnlyList<WorkComment>> ListCommentsAsync(
        WorkIssueId id,
        CancellationToken cancellationToken = default);

    /// <summary>GitHub issue statuses in display order. Empty when this store has none.</summary>
    Task<IReadOnlyList<WorkIssueStatus>> ListStatusesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WorkIssueStatus>>([]);

    /// <summary>Sets the GitHub issue status. Stores without issue statuses throw.</summary>
    Task<WorkIssue> SetStatusAsync(
        WorkIssueId id,
        string statusId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This work store does not set issue status.");

    /// <summary>Workflow runs and releases associated with the issue. Empty when this store has none.</summary>
    Task<WorkIssueActivity> ActivityAsync(WorkIssueId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(WorkIssueActivity.None);
}
