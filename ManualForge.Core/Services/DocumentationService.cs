using System.Security.Cryptography;
using ManualForge.Core.Data;
using ManualForge.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace ManualForge.Core.Services;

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

    // --- Scenarios & Template Scenarios ---

    public async Task<List<Scenario>> GetScenariosAsync(
        int moduleId,
        CancellationToken ct = default
    )
    {
        return await _db
            .Scenarios.AsNoTracking()
            .Include(s => s.BaseTemplateScenario)
            .Include(s => s.Steps)
            .Where(s => s.ModuleId == moduleId)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync(ct);
    }

    public async Task<List<Scenario>> GetTemplateScenariosAsync(
        int moduleId,
        CancellationToken ct = default
    )
    {
        return await _db
            .Scenarios.AsNoTracking()
            .Include(s => s.Steps.OrderBy(st => st.SortOrder).ThenBy(st => st.Id))
            .Where(s => s.ModuleId == moduleId && s.IsTemplate)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Id)
            .ToListAsync(ct);
    }

    public async Task<Scenario> CreateScenarioAsync(
        int moduleId,
        string title,
        string description,
        bool isTemplate = false,
        int? baseTemplateScenarioId = null,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Scenario title is required.", nameof(title));
        }

        if (isTemplate && baseTemplateScenarioId.HasValue)
        {
            throw new InvalidOperationException(
                "A template scenario cannot reference another base template scenario."
            );
        }

        if (baseTemplateScenarioId.HasValue)
        {
            bool templateExists = await _db.Scenarios.AnyAsync(
                s => s.Id == baseTemplateScenarioId.Value && s.ModuleId == moduleId && s.IsTemplate,
                ct
            );

            if (!templateExists)
            {
                throw new InvalidOperationException(
                    $"Selected template scenario {baseTemplateScenarioId.Value} was not found in module {moduleId}."
                );
            }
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
            IsTemplate = isTemplate,
            BaseTemplateScenarioId = isTemplate ? null : baseTemplateScenarioId,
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
        bool isTemplate = false,
        int? baseTemplateScenarioId = null,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Scenario title is required.", nameof(title));
        }

        if (baseTemplateScenarioId == scenarioId)
        {
            throw new InvalidOperationException("A scenario cannot use itself as a template.");
        }

        if (isTemplate && baseTemplateScenarioId.HasValue)
        {
            throw new InvalidOperationException(
                "A template scenario cannot reference another base template scenario."
            );
        }

        var scenario = await _db.Scenarios.FirstOrDefaultAsync(s => s.Id == scenarioId, ct)
            ?? throw new InvalidOperationException($"Scenario {scenarioId} was not found.");

        if (baseTemplateScenarioId.HasValue)
        {
            bool templateExists = await _db.Scenarios.AnyAsync(
                s =>
                    s.Id == baseTemplateScenarioId.Value
                    && s.ModuleId == scenario.ModuleId
                    && s.IsTemplate,
                ct
            );

            if (!templateExists)
            {
                throw new InvalidOperationException(
                    $"Selected template scenario {baseTemplateScenarioId.Value} was not found in this module."
                );
            }
        }

        scenario.Title = title.Trim();
        scenario.Description = description?.Trim() ?? string.Empty;
        scenario.IsTemplate = isTemplate;
        scenario.BaseTemplateScenarioId = isTemplate ? null : baseTemplateScenarioId;

        if (isTemplate)
        {
            // Clear any scenarios that previously pointed to this scenario as a base template
            await _db
                .Scenarios.Where(s => s.BaseTemplateScenarioId == scenarioId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(s => s.BaseTemplateScenarioId, (int?)null),
                    ct
                );
        }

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

    public async Task ReorderScenariosAsync(
        int moduleId,
        IReadOnlyList<int> orderedScenarioIds,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(orderedScenarioIds);

        var scenarios = await _db.Scenarios.Where(s => s.ModuleId == moduleId).ToListAsync(ct);

        var lookup = scenarios.ToDictionary(s => s.Id);
        int sortOrder = 1;

        foreach (int id in orderedScenarioIds)
        {
            if (lookup.Remove(id, out Scenario? scenario))
            {
                scenario.SortOrder = sortOrder++;
            }
        }

        // Append any scenarios not included in orderedScenarioIds in their existing order
        foreach (var remaining in lookup.Values.OrderBy(s => s.SortOrder).ThenBy(s => s.Id))
        {
            remaining.SortOrder = sortOrder++;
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

    public Task<Step> AddStepAsync(
        int scenarioId,
        string instruction,
        string? caption,
        int? screenshotId,
        CancellationToken ct = default
    ) => AddStepAsync(scenarioId, instruction, caption, screenshotId, isTemplate: false, ct);

    public Task<Step> AddTemplateStepAsync(
        int templateId,
        string instruction,
        string? caption,
        int? screenshotId,
        CancellationToken ct = default
    ) => AddStepAsync(templateId, instruction, caption, screenshotId, isTemplate: true, ct);

    private async Task<Step> AddStepAsync(
        int scenarioId,
        string instruction,
        string? caption,
        int? screenshotId,
        bool isTemplate,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(instruction))
        {
            throw new ArgumentException("Step instruction is required.", nameof(instruction));
        }

        Scenario scenario = await _db.Scenarios.FirstOrDefaultAsync(s => s.Id == scenarioId, ct)
            ?? throw new InvalidOperationException($"Scenario {scenarioId} was not found.");

        if (scenario.IsTemplate != isTemplate)
        {
            string expected = isTemplate ? "template scenario" : "regular scenario";
            throw new InvalidOperationException($"Steps can only be added to a {expected} through its editor.");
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

    public Task UpdateScenarioStepAsync(
        int scenarioId,
        int stepId,
        string instruction,
        string? caption,
        int? screenshotId,
        CancellationToken ct = default
    ) => UpdateStepAsync(scenarioId, stepId, isTemplate: false, instruction, caption, screenshotId, ct);

    public Task UpdateTemplateStepAsync(
        int templateId,
        int stepId,
        string instruction,
        string? caption,
        int? screenshotId,
        CancellationToken ct = default
    ) => UpdateStepAsync(templateId, stepId, isTemplate: true, instruction, caption, screenshotId, ct);

    private async Task UpdateStepAsync(
        int scenarioId,
        int stepId,
        bool isTemplate,
        string instruction,
        string? caption,
        int? screenshotId,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(instruction))
        {
            throw new ArgumentException("Step instruction is required.", nameof(instruction));
        }

        Step step = await GetOwnedStepAsync(scenarioId, stepId, isTemplate, ct)
            ?? throw new InvalidOperationException($"Step {stepId} was not found.");

        step.Instruction = instruction.Trim();
        step.Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim();
        step.ScreenshotId = screenshotId;
        await _db.SaveChangesAsync(ct);
    }

    public Task DeleteScenarioStepAsync(int scenarioId, int stepId, CancellationToken ct = default) =>
        DeleteStepAsync(scenarioId, stepId, isTemplate: false, ct);

    public Task DeleteTemplateStepAsync(int templateId, int stepId, CancellationToken ct = default) =>
        DeleteStepAsync(templateId, stepId, isTemplate: true, ct);

    private async Task DeleteStepAsync(
        int scenarioId,
        int stepId,
        bool isTemplate,
        CancellationToken ct
    )
    {
        Step? step = await GetOwnedStepAsync(scenarioId, stepId, isTemplate, ct);
        if (step is null)
        {
            return;
        }

        _db.Steps.Remove(step);
        await _db.SaveChangesAsync(ct);
    }

    public Task MoveScenarioStepAsync(
        int scenarioId,
        int stepId,
        bool moveUp,
        CancellationToken ct = default
    ) => MoveStepAsync(scenarioId, stepId, moveUp, isTemplate: false, ct);

    public Task MoveTemplateStepAsync(
        int templateId,
        int stepId,
        bool moveUp,
        CancellationToken ct = default
    ) => MoveStepAsync(templateId, stepId, moveUp, isTemplate: true, ct);

    private async Task MoveStepAsync(
        int scenarioId,
        int stepId,
        bool moveUp,
        bool isTemplate,
        CancellationToken ct
    )
    {
        Step? step = await GetOwnedStepAsync(scenarioId, stepId, isTemplate, ct);
        if (step is null)
        {
            return;
        }

        var steps = await _db
            .Steps.Where(s => s.ScenarioId == scenarioId)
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

    private async Task<Step?> GetOwnedStepAsync(
        int scenarioId,
        int stepId,
        bool isTemplate,
        CancellationToken ct
    )
    {
        Step? step = await _db.Steps
            .Include(s => s.Scenario)
            .FirstOrDefaultAsync(s => s.Id == stepId, ct);

        if (step is null)
        {
            return null;
        }

        if (step.ScenarioId != scenarioId || step.Scenario.IsTemplate != isTemplate)
        {
            string expected = isTemplate ? "template scenario" : "regular scenario";
            throw new InvalidOperationException(
                $"Step {stepId} does not belong to the selected {expected}."
            );
        }

        return step;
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
