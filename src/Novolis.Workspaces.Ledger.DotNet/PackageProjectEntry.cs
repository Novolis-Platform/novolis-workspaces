namespace Novolis.Workspaces.Ledger.DotNet;

/// <summary>One packable project located under a checkout.</summary>
public sealed class PackageProjectEntry
{
    /// <summary>Creates a map entry.</summary>
    public PackageProjectEntry(string packageId, string projectPath, string repositoryName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryName);
        PackageId = packageId;
        ProjectPath = projectPath;
        RepositoryName = repositoryName;
    }

    /// <summary>NuGet package id.</summary>
    public string PackageId { get; }

    /// <summary>Absolute path to the .csproj.</summary>
    public string ProjectPath { get; }

    /// <summary>Git repository folder name that owns the project.</summary>
    public string RepositoryName { get; }
}
