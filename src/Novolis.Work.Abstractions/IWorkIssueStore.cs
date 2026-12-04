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
}
