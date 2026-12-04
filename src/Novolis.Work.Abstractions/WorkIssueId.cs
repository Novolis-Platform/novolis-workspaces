namespace Novolis.Work;

/// <summary>Opaque work issue identity.</summary>
public readonly struct WorkIssueId : IEquatable<WorkIssueId>
{
    /// <summary>Creates an issue id.</summary>
    public WorkIssueId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim();
    }

    /// <summary>Underlying string id.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public bool Equals(WorkIssueId other) =>
        string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is WorkIssueId other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    /// <inheritdoc />
    public override string ToString() => Value;

    /// <summary>Equality.</summary>
    public static bool operator ==(WorkIssueId left, WorkIssueId right) => left.Equals(right);

    /// <summary>Inequality.</summary>
    public static bool operator !=(WorkIssueId left, WorkIssueId right) => !left.Equals(right);
}
