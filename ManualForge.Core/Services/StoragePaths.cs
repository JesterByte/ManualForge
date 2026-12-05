using System.Text.RegularExpressions;
using ManualForge.Core.Models;
using Windows.Storage;

namespace ManualForge.Core.Services;

public sealed partial class StoragePaths
{
    public string RootDirectory { get; }
    public string DatabasePath { get; }
    public string ProjectsDirectory { get; }

    public StoragePaths()
    {
        RootDirectory = ResolveAppDataRoot();
        DatabasePath = Path.Combine(RootDirectory, "manualforge.db");
        ProjectsDirectory = Path.Combine(RootDirectory, "Projects");
    }

    internal StoragePaths(string rootDirectory)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
        {
            throw new ArgumentException(
                "Root directory cannot be null or whitespace.",
                nameof(rootDirectory)
            );
        }

        RootDirectory = rootDirectory;
        DatabasePath = Path.Combine(RootDirectory, "manualforge.db");
        ProjectsDirectory = Path.Combine(RootDirectory, "Projects");
    }

    private static string ResolveAppDataRoot()
    {
        try
        {
            string packagedLocalPath = ApplicationData.Current.LocalFolder.Path;
            if (!string.IsNullOrWhiteSpace(packagedLocalPath))
            {
                return packagedLocalPath;
            }
        }
        catch
        {
            // Fall back if running unpackaged or outside package context
        }

        string localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData
        );
        return Path.Combine(localAppData, "ManualForge");
    }

    public void EnsureRootDirectoriesCreated()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(ProjectsDirectory);
    }

    public static string GetProjectFolderName(int projectId, string projectName)
    {
        string slug = NonSlugCharacterRegex()
            .Replace(projectName.ToLowerInvariant(), "-")
            .Trim('-');
        if (string.IsNullOrWhiteSpace(slug))
        {
            slug = "project";
        }

        if (slug.Length > 40)
        {
            slug = slug[..40].Trim('-');
        }

        return $"{projectId}-{slug}";
    }

    public string GetProjectDirectory(int projectId, string projectName)
    {
        return Path.Combine(ProjectsDirectory, GetProjectFolderName(projectId, projectName));
    }

    public string GetProjectAssetsDirectory(int projectId, string projectName)
    {
        return Path.Combine(GetProjectDirectory(projectId, projectName), "assets");
    }

    public string GetProjectGeneratedDirectory(int projectId, string projectName)
    {
        return Path.Combine(GetProjectDirectory(projectId, projectName), "generated");
    }

    public string ResolveProjectRelativePath(int projectId, string projectName, string relativePath)
    {
        string projectDir = Path.GetFullPath(GetProjectDirectory(projectId, projectName));
        string fullPath = Path.GetFullPath(Path.Combine(projectDir, relativePath));

        if (
            !fullPath.StartsWith(
                projectDir + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            throw new InvalidOperationException("Resolved path escapes the project directory.");
        }

        return fullPath;
    }

    public string GetDefaultOutputPath(Project project, Module module)
    {
        string documentsDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string manualsRootDir = Path.Combine(documentsDir, "ManualForge", "Manuals");

        string safeProjectName = SanitizeSegment(project.Name, "Project");
        string safeVersion = SanitizeSegment(project.Version, "v1.0");
        string safeFileName = SanitizeSegment(module.Name, "Manual");

        return Path.Combine(manualsRootDir, safeProjectName, safeVersion, $"{safeFileName}.docx");
    }

    private static string SanitizeSegment(string? raw, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return fallback;
        }

        char[] invalidChars = Path.GetInvalidFileNameChars();
        string cleaned = string.Concat(raw.Where(c => !invalidChars.Contains(c)))
            .Trim()
            .TrimEnd('.');

        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonSlugCharacterRegex();
}
