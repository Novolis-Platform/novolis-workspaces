namespace Novolis.Work;

/// <summary>A comment on a work issue.</summary>
public sealed class WorkComment
{
    /// <summary>Creates a comment.</summary>
    public WorkComment(string id, string body, DateTimeOffset? createdAt = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        Id = id.Trim();
        Body = body;
        CreatedAt = createdAt ?? DateTimeOffset.UtcNow;
    }

    /// <summary>Comment id.</summary>
    public string Id { get; }

    /// <summary>Comment body.</summary>
    public string Body { get; }

    /// <summary>Created time (UTC).</summary>
    public DateTimeOffset CreatedAt { get; }
}
