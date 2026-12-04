namespace Novolis.Work;

/// <summary>Named prefills for creating a new issue.</summary>
public sealed class IssueTemplate
{
    /// <summary>Creates a template.</summary>
    public IssueTemplate(
        string id,
        string name,
        string? title = null,
        string? body = null,
        IReadOnlyList<string>? defaultLabels = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id.Trim();
        Name = name.Trim();
        Title = string.IsNullOrWhiteSpace(title) ? null : title.Trim();
        Body = string.IsNullOrWhiteSpace(body) ? null : body;
        DefaultLabels = defaultLabels is null
            ? []
            : defaultLabels.Where(static l => !string.IsNullOrWhiteSpace(l))
                .Select(static l => l.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
    }

    /// <summary>Template id.</summary>
    public string Id { get; }

    /// <summary>Display name.</summary>
    public string Name { get; }

    /// <summary>Optional title prefills.</summary>
    public string? Title { get; }

    /// <summary>Optional body prefills.</summary>
    public string? Body { get; }

    /// <summary>Labels applied when creating from this template.</summary>
    public IReadOnlyList<string> DefaultLabels { get; }
}
