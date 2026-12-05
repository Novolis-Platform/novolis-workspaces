using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Novolis.Workspaces.DotNet.Slnx;

/// <summary>Merges per-repo SLNX files into Novolis.Platform.slnx and the package map.</summary>
public static class PlatformSlnxGenerator
{
    public static readonly string[] DefaultExcludedRepos =
    [
        ".github",
        "novolis-experimental",
        "novolis-smoketest",
        "novolis-template-dotnet",
        "novolis-reach",
        "merglyph",
    ];

    public static PlatformSlnxResult Generate(
        string workspaceRoot,
        string? outputPath = null,
        IReadOnlyCollection<string>? excludeRepos = null,
        bool validateProjectReferences = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        workspaceRoot = Path.GetFullPath(workspaceRoot);
        outputPath ??= Path.Combine(workspaceRoot, "Novolis.Platform.slnx");
        var excluded = new HashSet<string>(excludeRepos ?? DefaultExcludedRepos, StringComparer.OrdinalIgnoreCase);
        var slnxFiles = DiscoverSlnxFiles(workspaceRoot);
        var repos = SelectIncludedRepos(slnxFiles, excluded);
        var master = new XDocument(new XElement("Solution"));
        var folders = new Dictionary<string, XElement>(StringComparer.Ordinal);
        var warnings = new List<string>();
        var projectsIncluded = MergeReposIntoSolution(
            workspaceRoot,
            repos,
            master,
            folders,
            warnings,
            validateProjectReferences);
        var xmlContent = Serialize(master);
        WriteSolutionOutputs(workspaceRoot, outputPath, xmlContent);
        return CreateResult(workspaceRoot, outputPath, slnxFiles, repos, projectsIncluded, warnings);
    }

    private static PlatformSlnxResult CreateResult(
        string workspaceRoot,
        string outputPath,
        List<FileInfo> slnxFiles,
        (string Name, string Directory, string[] Files)[] repos,
        int projectsIncluded,
        List<string> warnings)
    {
        var mapPath = Path.Combine(workspaceRoot, "novolis-governance", "build", "generated", "Novolis.PackageToProject.props");
        var mapCount = PackageToProjectMapWriter.Write(workspaceRoot, mapPath);
        return new PlatformSlnxResult(
            outputPath,
            mapPath,
            mapCount,
            slnxFiles.Select(f => f.DirectoryName).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            repos.Length,
            projectsIncluded,
            warnings);
    }

    private static List<FileInfo> DiscoverSlnxFiles(string workspaceRoot) =>
        Directory.GetDirectories(workspaceRoot, "novolis-*")
            .SelectMany(dir => Directory.GetFiles(dir, "*.slnx", SearchOption.TopDirectoryOnly))
            .Select(f => new FileInfo(f))
            .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static (string Name, string Directory, string[] Files)[] SelectIncludedRepos(
        List<FileInfo> slnxFiles,
        HashSet<string> excluded)
    {
        if (slnxFiles.Count == 0)
            throw new InvalidOperationException("No .slnx files found in workspace");

        return slnxFiles
            .GroupBy(f => f.DirectoryName!, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Name: Path.GetFileName(g.Key), Directory: g.Key, Files: g.Select(x => x.FullName).ToArray()))
            .Where(r => r.Name.StartsWith("novolis-", StringComparison.OrdinalIgnoreCase) && !excluded.Contains(r.Name))
            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static int MergeReposIntoSolution(
        string workspaceRoot,
        (string Name, string Directory, string[] Files)[] repos,
        XDocument master,
        Dictionary<string, XElement> folders,
        List<string> warnings,
        bool validateProjectReferences)
    {
        var projectsIncluded = 0;
        foreach (var repo in repos)
        {
            foreach (var slnxPath in repo.Files)
            {
                projectsIncluded += MergeSlnxFile(
                    workspaceRoot,
                    repo.Name,
                    slnxPath,
                    master,
                    folders,
                    warnings,
                    validateProjectReferences);
            }
        }

        return projectsIncluded;
    }

    private static int MergeSlnxFile(
        string workspaceRoot,
        string repoName,
        string slnxPath,
        XDocument master,
        Dictionary<string, XElement> folders,
        List<string> warnings,
        bool validateProjectReferences)
    {
        var projectsIncluded = 0;
        var repoSlnx = XDocument.Load(slnxPath);
        foreach (var sourceFolder in repoSlnx.Root?.Elements().Where(e => e.Name.LocalName == "Folder") ?? [])
        {
            var masterFolder = GetOrCreateFolder(repoName, sourceFolder, master, folders);
            foreach (var sourceProject in sourceFolder.Elements().Where(e => e.Name.LocalName == "Project"))
            {
                if (TryAddProject(
                        workspaceRoot,
                        repoName,
                        sourceProject,
                        masterFolder,
                        warnings,
                        validateProjectReferences))
                    projectsIncluded++;
            }
        }

        return projectsIncluded;
    }

    private static XElement GetOrCreateFolder(
        string repoName,
        XElement sourceFolder,
        XDocument master,
        Dictionary<string, XElement> folders)
    {
        var folderName = (string?)sourceFolder.Attribute("Name") ?? "";
        var combined = $"/{repoName}{folderName}";
        if (folders.TryGetValue(combined, out var masterFolder))
            return masterFolder;

        masterFolder = new XElement("Folder", new XAttribute("Name", combined));
        master.Root!.Add(masterFolder);
        folders[combined] = masterFolder;
        return masterFolder;
    }

    private static bool TryAddProject(
        string workspaceRoot,
        string repoName,
        XElement sourceProject,
        XElement masterFolder,
        List<string> warnings,
        bool validateProjectReferences)
    {
        var projectPath = ((string?)sourceProject.Attribute("Path") ?? "").Replace('\\', '/').TrimStart('/');
        if (projectPath.Length == 0)
            return false;
        var solutionProjectPath = repoName + "\\" + projectPath.Replace('/', '\\');
        if (masterFolder.Elements("Project").Any(p =>
                string.Equals((string?)p.Attribute("Path"), solutionProjectPath, StringComparison.OrdinalIgnoreCase)))
            return false;
        if (ShouldSkipProject(solutionProjectPath))
            return false;
        if (validateProjectReferences && !ProjectFileExists(workspaceRoot, repoName, projectPath, solutionProjectPath, warnings))
            return false;

        masterFolder.Add(new XElement("Project", new XAttribute("Path", solutionProjectPath)));
        return true;
    }

    private static bool ShouldSkipProject(string solutionProjectPath) =>
        Regex.IsMatch(solutionProjectPath, @"(?i)(^|[\\/])Android([\\/]|$)|\.Android\.csproj$")
        || Regex.IsMatch(solutionProjectPath, @"(?i)Novolis\.Agent\.Unit\.csproj$");

    private static bool ProjectFileExists(
        string workspaceRoot,
        string repoName,
        string projectPath,
        string solutionProjectPath,
        List<string> warnings)
    {
        var full = Path.Combine(workspaceRoot, repoName, projectPath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(full))
            return true;

        warnings.Add($"Missing project file: {solutionProjectPath}");
        return false;
    }

    private static void WriteSolutionOutputs(string workspaceRoot, string outputPath, string xmlContent)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        File.WriteAllText(outputPath, xmlContent, Encoding.Unicode);
        var governanceSlnx = Path.Combine(workspaceRoot, "novolis-governance", "build", "Novolis.Platform.slnx");
        var governanceContent = Regex.Replace(
            xmlContent,
            @"Project Path=""(?!\.\.[\\/]\.\.[\\/])([^""]+)""",
            @"Project Path=""..\..\$1""");
        File.WriteAllText(governanceSlnx, governanceContent, Encoding.Unicode);
    }

    private static string Serialize(XDocument document)
    {
        var settings = new System.Xml.XmlWriterSettings
        {
            Indent = true,
            IndentChars = "  ",
            Encoding = Encoding.UTF8,
            OmitXmlDeclaration = false,
        };
        using var sw = new StringWriter();
        using var xw = System.Xml.XmlWriter.Create(sw, settings);
        document.Save(xw);
        xw.Flush();
        return sw.ToString();
    }
}
