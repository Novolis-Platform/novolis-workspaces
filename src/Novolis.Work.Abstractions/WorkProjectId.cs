namespace Novolis.Work;

/// <summary>Opaque work project identity.</summary>
public readonly struct WorkProjectId : IEquatable<WorkProjectId>
{
    /// <summary>Creates a project id.</summary>
    public WorkProjectId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim();
    }

    /// <summary>Underlying string id.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public bool Equals(WorkProjectId other) =>
        string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is WorkProjectId other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    /// <inheritdoc />
    public override string ToString() => Value;

    /// <summary>Equality.</summary>
    public static bool operator ==(WorkProjectId left, WorkProjectId right) => left.Equals(right);

    /// <summary>Inequality.</summary>
    public static bool operator !=(WorkProjectId left, WorkProjectId right) => !left.Equals(right);
}
