using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DocumentFormat.OpenXml.Packaging;
using ManualForge.Data;
using ManualForge.Models;
using Microsoft.EntityFrameworkCore;

namespace ManualForge.Services;

public sealed class ManualWorkspaceService(ManualForgeDbContext db, StoragePaths storagePaths)
{
    private readonly ManualForgeDbContext _db = db;
    private readonly StoragePaths _storagePaths = storagePaths;

    public async Task<List<Project>> GetProjectsAsync(CancellationToken ct = default)
    {
        return await _db
            .Projects.AsNoTracking()
            .OrderByDescending(p => p.UpdatedAt)
            .ThenBy(p => p.Name)
            .ToListAsync(ct);
    }

    public async Task<Project?> GetProjectByIdAsync(int projectId, CancellationToken ct = default)
    {
        return await _db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId, ct);
    }

    public async Task<Project> CreateProjectAsync(
        string name,
        string description,
        string version,
        string? sourceTemplatePath,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Project name is required.", nameof(name));
        }

        string cleanName = name.Trim();
        string cleanVersion = string.IsNullOrWhiteSpace(version) ? "1.0" : version.Trim();

        var project = new Project
        {
            Name = cleanName,
            Description = description?.Trim() ?? string.Empty,
            Version = cleanVersion,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        _db.Projects.Add(project);
        await _db.SaveChangesAsync(ct);

        string projectDir = _storagePaths.GetProjectDirectory(project.Id, project.Name);
        Directory.CreateDirectory(projectDir);
        Directory.CreateDirectory(
            _storagePaths.GetProjectAssetsDirectory(project.Id, project.Name)
        );
        Directory.CreateDirectory(
            _storagePaths.GetProjectGeneratedDirectory(project.Id, project.Name)
        );

        if (!string.IsNullOrWhiteSpace(sourceTemplatePath))
        {
            project.TemplateRelativePath = await ImportTemplateAsync(
                project,
                sourceTemplatePath,
                ct
            );
            project.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        return project;
    }

    public async Task<Project> UpdateProjectAsync(
        int projectId,
        string name,
        string description,
        string version,
        string? newSourceTemplatePath,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Project name is required.", nameof(name));
        }

        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct)
            ?? throw new InvalidOperationException($"Project {projectId} was not found.");

        project.Name = name.Trim();
        project.Description = description?.Trim() ?? string.Empty;
        project.Version = string.IsNullOrWhiteSpace(version) ? project.Version : version.Trim();

        if (!string.IsNullOrWhiteSpace(newSourceTemplatePath))
        {
            project.TemplateRelativePath = await ImportTemplateAsync(
                project,
                newSourceTemplatePath,
                ct
            );
        }

        project.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return project;
    }

    public async Task DeleteProjectAsync(int projectId, CancellationToken ct = default)
    {
        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct);
        if (project is null)
        {
            return;
        }

        string projectDir = _storagePaths.GetProjectDirectory(project.Id, project.Name);

        _db.Projects.Remove(project);
        await _db.SaveChangesAsync(ct);

        if (Directory.Exists(projectDir))
        {
            Directory.Delete(projectDir, recursive: true);
        }
    }

    public async Task<string> ImportTemplateAsync(
        Project project,
        string sourceFilePath,
        CancellationToken ct = default
    )
    {
        if (!File.Exists(sourceFilePath))
        {
            throw new FileNotFoundException(
                "Selected DOCX template file does not exist.",
                sourceFilePath
            );
        }

        if (
            !string.Equals(
                Path.GetExtension(sourceFilePath),
                ".docx",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            throw new InvalidDataException("Template file must be a .docx document.");
        }

        ValidateDocxFile(sourceFilePath);

        string projectDir = _storagePaths.GetProjectDirectory(project.Id, project.Name);
        Directory.CreateDirectory(projectDir);

        const string targetFileName = "template.docx";
        string destinationPath = Path.Combine(projectDir, targetFileName);

        await using var sourceStream = new FileStream(
            sourceFilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read
        );
        await using var destStream = new FileStream(
            destinationPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None
        );
        await sourceStream.CopyToAsync(destStream, ct);

        return targetFileName;
    }

    private static void ValidateDocxFile(string docxPath)
    {
        try
        {
            using var doc = WordprocessingDocument.Open(docxPath, isEditable: false);
            if (doc.MainDocumentPart?.Document?.Body is null)
            {
                throw new InvalidDataException(
                    "The selected DOCX file has no valid document body."
                );
            }
        }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException(
                "The selected file is not a valid or readable DOCX document.",
                ex
            );
        }
    }

    public async Task<List<Module>> GetModulesAsync(int projectId, CancellationToken ct = default)
    {
        return await _db
            .Modules.AsNoTracking()
            .Where(m => m.ProjectId == projectId)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Id)
            .ToListAsync(ct);
    }

    public async Task<Module> CreateModuleAsync(
        int projectId,
        string name,
        string description,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Module name is required.", nameof(name));
        }

        int nextSortOrder = await _db
            .Modules.Where(m => m.ProjectId == projectId)
            .Select(m => (int?)m.SortOrder)
            .MaxAsync(ct)
            ?? 0;

        var module = new Module
        {
            ProjectId = projectId,
            Name = name.Trim(),
            Description = description?.Trim() ?? string.Empty,
            SortOrder = nextSortOrder + 1,
        };

        _db.Modules.Add(module);
        await _db.SaveChangesAsync(ct);
        return module;
    }

    public async Task UpdateModuleAsync(
        int moduleId,
        string name,
        string description,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Module name is required.", nameof(name));
        }

        var module = await _db.Modules.FirstOrDefaultAsync(m => m.Id == moduleId, ct)
            ?? throw new InvalidOperationException($"Module {moduleId} was not found.");

        module.Name = name.Trim();
        module.Description = description?.Trim() ?? string.Empty;
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteModuleAsync(int moduleId, CancellationToken ct = default)
    {
        var module = await _db.Modules.FirstOrDefaultAsync(m => m.Id == moduleId, ct);
        if (module is null)
        {
            return;
        }

        _db.Modules.Remove(module);
        await _db.SaveChangesAsync(ct);
    }

    public async Task MoveModuleAsync(int moduleId, bool moveUp, CancellationToken ct = default)
    {
        var module = await _db.Modules.FirstOrDefaultAsync(m => m.Id == moduleId, ct);
        if (module is null)
        {
            return;
        }

        var siblings = await _db
            .Modules.Where(m => m.ProjectId == module.ProjectId)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Id)
            .ToListAsync(ct);

        int index = siblings.FindIndex(m => m.Id == moduleId);
        int targetIndex = moveUp ? index - 1 : index + 1;

        if (index < 0 || targetIndex < 0 || targetIndex >= siblings.Count)
        {
            return;
        }

        (siblings[index], siblings[targetIndex]) = (siblings[targetIndex], siblings[index]);

        for (int i = 0; i < siblings.Count; i++)
        {
            siblings[i].SortOrder = i + 1;
        }

        await _db.SaveChangesAsync(ct);
    }
}
