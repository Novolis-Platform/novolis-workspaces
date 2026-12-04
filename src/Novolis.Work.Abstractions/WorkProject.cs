namespace Novolis.Work;

/// <summary>A named collection of issues.</summary>
public sealed class WorkProject
{
    /// <summary>Creates a work project.</summary>
    public WorkProject(
        WorkProjectId id,
        string title,
        string? description = null,
        IReadOnlyList<string>? membershipLabels = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Id = id;
        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        MembershipLabels = membershipLabels is null
            ? []
            : membershipLabels.Where(static l => !string.IsNullOrWhiteSpace(l))
                .Select(static l => l.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
    }

    /// <summary>Project id.</summary>
    public WorkProjectId Id { get; }

    /// <summary>Display title.</summary>
    public string Title { get; }

    /// <summary>Optional description.</summary>
    public string? Description { get; }

    /// <summary>Label names that mark issue membership in this project.</summary>
    public IReadOnlyList<string> MembershipLabels { get; }
}
