namespace Novolis.Work;

/// <summary>Catalog of issue templates offered when creating issues.</summary>
public interface IIssueTemplateCatalog
{
    /// <summary>Lists templates.</summary>
    Task<IReadOnlyList<IssueTemplate>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Gets a template by id, or <see langword="null"/> when missing.</summary>
    Task<IssueTemplate?> GetAsync(string id, CancellationToken cancellationToken = default);
}
