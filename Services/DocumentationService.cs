using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using ManualForge.Data;
using ManualForge.Models;
using Microsoft.EntityFrameworkCore;

namespace ManualForge.Services;

public sealed class DocumentationService(ManualForgeDbContext db, StoragePaths storagePaths)
{
    private static readonly HashSet<string> AllowedImageExtensions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ".png",
        ".jpg",
        ".jpeg",
    };

    private readonly ManualForgeDbContext _db = db;
    private readonly StoragePaths _storagePaths = storagePaths;

    // --- Reusable Procedures (System Login + others) ---

    public async Task<Procedure> GetOrCreateSystemLoginProcedureAsync(
        int projectId,
        CancellationToken ct = default
    )
    {
        var existing = await _db
            .Procedures.Include(p => p.Steps.OrderBy(s => s.SortOrder).ThenBy(s => s.Id))
                .ThenInclude(s => s.Screenshot)
            .FirstOrDefaultAsync(p => p.ProjectId == projectId && p.Name == "System Login", ct);

        if (existing is not null)
        {
            return existing;
        }

        var procedure = new Procedure
        {
            ProjectId = projectId,
            Name = "System Login",
            Description =
                "Standard login steps inserted automatically when a scenario enables login instructions.",
        };

        _db.Procedures.Add(procedure);
        await _db.SaveChangesAsync(ct);
        return procedure;
    }

    public async Task<List<Procedure>> GetProceduresAsync(
        int projectId,
        CancellationToken ct = default
    )
    {
        return await _db
            .Procedures.AsNoTracking()
            .Where(p => p.ProjectId == projectId)
            .OrderBy(p => p.Name == "System Login" ? 0 : 1)
            .ThenBy(p => p.Name)
            .ToListAsync(ct);
    }

    public async Task<Procedure> CreateProcedureAsync(
        int projectId,
        string name,
        string description,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Procedure name is required.", nameof(name));
        }

        var procedure = new Procedure
        {
            ProjectId = projectId,
            Name = name.Trim(),
            Description = description?.Trim() ?? string.Empty,
        };

        _db.Procedures.Add(procedure);
        await _db.SaveChangesAsync(ct);
        return procedure;
    }

    public async Task UpdateProcedureAsync(
        int procedureId,
        string name,
        string description,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Procedure name is required.", nameof(name));
        }

        var procedure = await _db.Procedures.FirstOrDefaultAsync(p => p.Id == procedureId, ct)
            ?? throw new InvalidOperationException($"Procedure {procedureId} was not found.");

        procedure.Name = name.Trim();
        procedure.Description = description?.Trim() ?? string.Empty;
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteProcedureAsync(int procedureId, CancellationToken ct = default)
    {
        var procedure = await _db.Procedures.FirstOrDefaultAsync(p => p.Id == procedureId, ct);
        if (procedure is null)
        {
            return;
        }

        _db.Procedures.Remove(procedure);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<List<ProcedureStep>> GetProcedureStepsAsync(
        int procedureId,
        CancellationToken ct = default
    )
    {
        return await _db
            .ProcedureSteps.AsNoTracking()
            .Include(s => s.Screenshot)
            .Where(s => s.ProcedureId == procedureId)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync(ct);
    }

    public async Task<ProcedureStep> AddProcedureStepAsync(
        int procedureId,
        string instruction,
        string? caption,
        int? screenshotId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(instruction))
        {
            throw new ArgumentException("Step instruction is required.", nameof(instruction));
        }

        int nextSort = await _db
            .ProcedureSteps.Where(s => s.ProcedureId == procedureId)
            .Select(s => (int?)s.SortOrder)
            .MaxAsync(ct)
            ?? 0;

        var step = new ProcedureStep
        {
            ProcedureId = procedureId,
            Instruction = instruction.Trim(),
            Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim(),
            ScreenshotId = screenshotId,
            SortOrder = nextSort + 1,
        };

        _db.ProcedureSteps.Add(step);
        await _db.SaveChangesAsync(ct);
        return step;
    }

    public async Task UpdateProcedureStepAsync(
        int stepId,
        string instruction,
        string? caption,
        int? screenshotId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(instruction))
        {
            throw new ArgumentException("Step instruction is required.", nameof(instruction));
        }

        var step = await _db.ProcedureSteps.FirstOrDefaultAsync(s => s.Id == stepId, ct)
            ?? throw new InvalidOperationException($"Procedure step {stepId} was not found.");

        step.Instruction = instruction.Trim();
        step.Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim();
        step.ScreenshotId = screenshotId;
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteProcedureStepAsync(int stepId, CancellationToken ct = default)
    {
        var step = await _db.ProcedureSteps.FirstOrDefaultAsync(s => s.Id == stepId, ct);
        if (step is null)
        {
            return;
        }

        _db.ProcedureSteps.Remove(step);
        await _db.SaveChangesAsync(ct);
    }

    public async Task MoveProcedureStepAsync(
        int stepId,
        bool moveUp,
        CancellationToken ct = default
    )
    {
        var step = await _db.ProcedureSteps.FirstOrDefaultAsync(s => s.Id == stepId, ct);
        if (step is null)
        {
            return;
        }

        var steps = await _db
            .ProcedureSteps.Where(s => s.ProcedureId == step.ProcedureId)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync(ct);

        int idx = steps.FindIndex(s => s.Id == stepId);
        int targetIdx = moveUp ? idx - 1 : idx + 1;
        if (idx < 0 || targetIdx < 0 || targetIdx >= steps.Count)
        {
            return;
        }

        (steps[idx], steps[targetIdx]) = (steps[targetIdx], steps[idx]);
        for (int i = 0; i < steps.Count; i++)
        {
            steps[i].SortOrder = i + 1;
        }

        await _db.SaveChangesAsync(ct);
    }

    // --- Scenarios ---

    public async Task<List<Scenario>> GetScenariosAsync(
        int moduleId,
        CancellationToken ct = default
    )
    {
        return await _db
            .Scenarios.AsNoTracking()
            .Include(s => s.Steps)
            .Where(s => s.ModuleId == moduleId)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync(ct);
    }

    public async Task<Scenario> CreateScenarioAsync(
        int moduleId,
        string title,
        string description,
        bool includeLogin,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Scenario title is required.", nameof(title));
        }

        int nextSort = await _db
            .Scenarios.Where(s => s.ModuleId == moduleId)
            .Select(s => (int?)s.SortOrder)
            .MaxAsync(ct)
            ?? 0;

        var scenario = new Scenario
        {
            ModuleId = moduleId,
            Title = title.Trim(),
            Description = description?.Trim() ?? string.Empty,
            IncludeLogin = includeLogin,
            SortOrder = nextSort + 1,
        };

        _db.Scenarios.Add(scenario);
        await _db.SaveChangesAsync(ct);
        return scenario;
    }

    public async Task UpdateScenarioAsync(
        int scenarioId,
        string title,
        string description,
        bool includeLogin,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Scenario title is required.", nameof(title));
        }

        var scenario = await _db.Scenarios.FirstOrDefaultAsync(s => s.Id == scenarioId, ct)
            ?? throw new InvalidOperationException($"Scenario {scenarioId} was not found.");

        scenario.Title = title.Trim();
        scenario.Description = description?.Trim() ?? string.Empty;
        scenario.IncludeLogin = includeLogin;
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteScenarioAsync(int scenarioId, CancellationToken ct = default)
    {
        var scenario = await _db.Scenarios.FirstOrDefaultAsync(s => s.Id == scenarioId, ct);
        if (scenario is null)
        {
            return;
        }

        _db.Scenarios.Remove(scenario);
        await _db.SaveChangesAsync(ct);
    }

    public async Task MoveScenarioAsync(int scenarioId, bool moveUp, CancellationToken ct = default)
    {
        var scenario = await _db.Scenarios.FirstOrDefaultAsync(s => s.Id == scenarioId, ct);
        if (scenario is null)
        {
            return;
        }

        var scenarios = await _db
            .Scenarios.Where(s => s.ModuleId == scenario.ModuleId)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync(ct);

        int idx = scenarios.FindIndex(s => s.Id == scenarioId);
        int targetIdx = moveUp ? idx - 1 : idx + 1;
        if (idx < 0 || targetIdx < 0 || targetIdx >= scenarios.Count)
        {
            return;
        }

        (scenarios[idx], scenarios[targetIdx]) = (scenarios[targetIdx], scenarios[idx]);
        for (int i = 0; i < scenarios.Count; i++)
        {
            scenarios[i].SortOrder = i + 1;
        }

        await _db.SaveChangesAsync(ct);
    }

    // --- Scenario Steps ---

    public async Task<List<Step>> GetScenarioStepsAsync(
        int scenarioId,
        CancellationToken ct = default
    )
    {
        return await _db
            .Steps.AsNoTracking()
            .Include(s => s.Screenshot)
            .Where(s => s.ScenarioId == scenarioId)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync(ct);
    }

    public async Task<Step> AddStepAsync(
        int scenarioId,
        string instruction,
        string? caption,
        int? screenshotId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(instruction))
        {
            throw new ArgumentException("Step instruction is required.", nameof(instruction));
        }

        int nextSort = await _db
            .Steps.Where(s => s.ScenarioId == scenarioId)
            .Select(s => (int?)s.SortOrder)
            .MaxAsync(ct)
            ?? 0;

        var step = new Step
        {
            ScenarioId = scenarioId,
            Instruction = instruction.Trim(),
            Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim(),
            ScreenshotId = screenshotId,
            SortOrder = nextSort + 1,
        };

        _db.Steps.Add(step);
        await _db.SaveChangesAsync(ct);
        return step;
    }

    public async Task UpdateStepAsync(
        int stepId,
        string instruction,
        string? caption,
        int? screenshotId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(instruction))
        {
            throw new ArgumentException("Step instruction is required.", nameof(instruction));
        }

        var step = await _db.Steps.FirstOrDefaultAsync(s => s.Id == stepId, ct)
            ?? throw new InvalidOperationException($"Step {stepId} was not found.");

        step.Instruction = instruction.Trim();
        step.Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim();
        step.ScreenshotId = screenshotId;
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteStepAsync(int stepId, CancellationToken ct = default)
    {
        var step = await _db.Steps.FirstOrDefaultAsync(s => s.Id == stepId, ct);
        if (step is null)
        {
            return;
        }

        _db.Steps.Remove(step);
        await _db.SaveChangesAsync(ct);
    }

    public async Task MoveStepAsync(int stepId, bool moveUp, CancellationToken ct = default)
    {
        var step = await _db.Steps.FirstOrDefaultAsync(s => s.Id == stepId, ct);
        if (step is null)
        {
            return;
        }

        var steps = await _db
            .Steps.Where(s => s.ScenarioId == step.ScenarioId)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync(ct);

        int idx = steps.FindIndex(s => s.Id == stepId);
        int targetIdx = moveUp ? idx - 1 : idx + 1;
        if (idx < 0 || targetIdx < 0 || targetIdx >= steps.Count)
        {
            return;
        }

        (steps[idx], steps[targetIdx]) = (steps[targetIdx], steps[idx]);
        for (int i = 0; i < steps.Count; i++)
        {
            steps[i].SortOrder = i + 1;
        }

        await _db.SaveChangesAsync(ct);
    }

    // --- Screenshot Assets ---

    public async Task<Asset> ImportScreenshotAsync(
        int projectId,
        string sourceFilePath,
        CancellationToken ct = default
    )
    {
        if (!File.Exists(sourceFilePath))
        {
            throw new FileNotFoundException(
                "Selected screenshot file does not exist.",
                sourceFilePath
            );
        }

        string ext = Path.GetExtension(sourceFilePath);
        if (!AllowedImageExtensions.Contains(ext))
        {
            throw new InvalidDataException(
                "Unsupported image format. Please select a PNG, JPG, or JPEG file."
            );
        }

        var project = await _db.Projects.FirstOrDefaultAsync(p => p.Id == projectId, ct)
            ?? throw new InvalidOperationException($"Project {projectId} was not found.");

        byte[] bytes = await File.ReadAllBytesAsync(sourceFilePath, ct);
        if (bytes.Length == 0)
        {
            throw new InvalidDataException("Selected screenshot file is empty.");
        }

        string sha256Hex = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        string normalizedExt = ext.Equals(".jpeg", StringComparison.InvariantCultureIgnoreCase)
            ? ".jpg"
            : ext.ToLowerInvariant();

        string assetsDir = _storagePaths.GetProjectAssetsDirectory(project.Id, project.Name);
        Directory.CreateDirectory(assetsDir);

        string storedFileName = $"{Guid.NewGuid():N}{normalizedExt}";
        string fullTargetPath = Path.Combine(assetsDir, storedFileName);
        await File.WriteAllBytesAsync(fullTargetPath, bytes, ct);

        string relativePath = Path.Combine("assets", storedFileName).Replace('\\', '/');

        var asset = new Asset
        {
            ProjectId = project.Id,
            FileName = Path.GetFileName(sourceFilePath),
            RelativePath = relativePath,
            Sha256 = sha256Hex,
            CreatedAt = DateTime.UtcNow,
        };

        _db.Assets.Add(asset);
        await _db.SaveChangesAsync(ct);
        return asset;
    }

    public string ResolveAssetFullPath(Project project, Asset asset)
    {
        string osRelative = asset.RelativePath.Replace('/', Path.DirectorySeparatorChar);
        return _storagePaths.ResolveProjectRelativePath(project.Id, project.Name, osRelative);
    }
}
