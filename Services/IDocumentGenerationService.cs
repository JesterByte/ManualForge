using System.Threading;
using System.Threading.Tasks;

namespace ManualForge.Services;

public interface IDocumentGenerationService
{
    Task<string> GenerateModuleManualAsync(
        int moduleId,
        string outputPath,
        CancellationToken ct = default
    );
}
