namespace Novolis.Work;

/// <summary>A workflow run associated with an issue through a referencing commit.</summary>
public sealed record WorkCheckRun(string Name, string Conclusion, string? Url);
