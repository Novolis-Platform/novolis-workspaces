namespace Novolis.Work;

/// <summary>A tag that can be applied to issues.</summary>
public sealed class WorkLabel
{
    /// <summary>Creates a label.</summary>
    public WorkLabel(string name, string? color = null, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
        Color = string.IsNullOrWhiteSpace(color) ? null : color.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    /// <summary>Label name.</summary>
    public string Name { get; }

    /// <summary>Optional color (provider-specific encoding).</summary>
    public string? Color { get; }

    /// <summary>Optional description.</summary>
    public string? Description { get; }
}
