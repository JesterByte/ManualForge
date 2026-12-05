namespace ManualForge.Core.Services;

public interface IDocumentGenerationService
{
    Task<string> GenerateModuleManualAsync(
        int moduleId,
        string outputPath,
        CancellationToken ct = default
    );
}
