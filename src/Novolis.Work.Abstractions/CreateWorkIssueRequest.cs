namespace Novolis.Work;

/// <summary>Input for creating a work issue.</summary>
public sealed class CreateWorkIssueRequest
{
    /// <summary>Creates a request.</summary>
    public CreateWorkIssueRequest(
        WorkProjectId projectId,
        string title,
        string? body = null,
        string? templateId = null,
        IReadOnlyList<string>? labels = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ProjectId = projectId;
        Title = title.Trim();
        Body = string.IsNullOrWhiteSpace(body) ? null : body;
        TemplateId = string.IsNullOrWhiteSpace(templateId) ? null : templateId.Trim();
        Labels = labels is null
            ? []
            : labels.Where(static l => !string.IsNullOrWhiteSpace(l))
                .Select(static l => l.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
    }

    /// <summary>Target project.</summary>
    public WorkProjectId ProjectId { get; }

    /// <summary>Issue title (may be overridden by a template title when empty after merge).</summary>
    public string Title { get; }

    /// <summary>Issue body.</summary>
    public string? Body { get; }

    /// <summary>Optional template id from <see cref="IIssueTemplateCatalog"/>.</summary>
    public string? TemplateId { get; }

    /// <summary>Extra labels to apply.</summary>
    public IReadOnlyList<string> Labels { get; }
}
