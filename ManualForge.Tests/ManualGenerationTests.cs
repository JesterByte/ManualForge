using System.IO.Compression;
using System.Security.Cryptography;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using ManualForge.Core.Data;
using ManualForge.Core.Models;
using ManualForge.Core.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ManualForge.Tests;

public sealed partial class ManualGenerationTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly StoragePaths _paths;

    public ManualGenerationTests()
    {
        _tempRoot = Path.Combine(
            Path.GetTempPath(),
            "ManualForgeTests",
            Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(_tempRoot);
        _paths = new StoragePaths(_tempRoot);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();

        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void GetDefaultOutputPath_SanitizesInvalidCharactersAndBuildsHierarchy()
    {
        var project = new Project { Name = "Acme: Core/ERP*", Version = "1.0." };
        var module = new Module { Name = "Sales & Billing?" };

        string result = _paths.GetDefaultOutputPath(project, module);
        string expectedSuffix = Path.Combine(
            "ManualForge",
            "Manuals",
            "Acme CoreERP",
            "1.0",
            "Sales & Billing.docx"
        );

        Assert.EndsWith(expectedSuffix, result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GenerateModuleManualAsync_ReplacesPlaceholdersAndPrependsTemplateSteps()
    {
        string dbPath = Path.Combine(_tempRoot, "test.db");
        string outputPath = Path.Combine(_tempRoot, "out", "Manual.docx");

        var options = new DbContextOptionsBuilder<ManualForgeDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;

        await using var db = new ManualForgeDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var project = new Project
        {
            Name = "Alpha Portal",
            Version = "2.1",
        };
        db.Projects.Add(project);
        await db.SaveChangesAsync();

        string projectDir = _paths.GetProjectDirectory(project.Id, project.Name);
        Directory.CreateDirectory(projectDir);

        string templatePath = Path.Combine(projectDir, "template.docx");
        CreateMinimalTemplate(templatePath);

        project.TemplateRelativePath = "template.docx";
        await db.SaveChangesAsync();

        var module = new Module { ProjectId = project.Id, Name = "Inventory" };
        db.Modules.Add(module);
        await db.SaveChangesAsync();

        var template = new Scenario
        {
            ModuleId = module.Id,
            Title = "Common Setup",
            IsTemplate = true,
            SortOrder = 1,
        };
        db.Scenarios.Add(template);
        await db.SaveChangesAsync();

        db.Steps.Add(
            new Step
            {
                ScenarioId = template.Id,
                SortOrder = 1,
                Instruction = "Open the application and verify the dashboard.",
            }
        );
        await db.SaveChangesAsync();

        var scenario = new Scenario
        {
            ModuleId = module.Id,
            Title = "Create Stock Item",
            BaseTemplateScenarioId = template.Id,
            SortOrder = 2,
        };
        db.Scenarios.Add(scenario);
        await db.SaveChangesAsync();

        db.Steps.Add(
            new Step
            {
                ScenarioId = scenario.Id,
                SortOrder = 1,
                Instruction = "Navigate to Items and click New.",
            }
        );
        await db.SaveChangesAsync();

        var generator = new DocumentGenerationService(db, _paths);
        string generated = await generator.GenerateModuleManualAsync(module.Id, outputPath);

        Assert.True(File.Exists(generated));

        using var wordDoc = WordprocessingDocument.Open(generated, isEditable: false);

        Assert.NotNull(wordDoc.MainDocumentPart);
        Assert.NotNull(wordDoc.MainDocumentPart.Document?.Body);

        string bodyText = wordDoc.MainDocumentPart!.Document.Body!.InnerText;

        Assert.Contains("ALPHA PORTAL", bodyText);
        Assert.Contains("INVENTORY OPERATIONAL MANUAL", bodyText);
        Assert.DoesNotContain("{{PROJECT_NAME}}", bodyText);
        Assert.DoesNotContain("{{MODULE_TITLE}}", bodyText);
        Assert.DoesNotContain("COMMON SETUP", bodyText);

        var validationErrors = new OpenXmlValidator(FileFormatVersions.Microsoft365)
            .Validate(wordDoc)
            .ToList();
        Assert.Empty(validationErrors);

        int templateIndex = bodyText.IndexOf(
            "Open the application and verify the dashboard.",
            StringComparison.Ordinal
        );
        int scenarioStepIndex = bodyText.IndexOf(
            "Navigate to Items and click New.",
            StringComparison.Ordinal
        );

        Assert.True(
            templateIndex >= 0 && scenarioStepIndex > templateIndex,
            "Template scenario step should precede scenario step."
        );

        await db.DisposeAsync();
    }

    [Fact]
    public async Task DocumentationService_RestrictsStepMutationsToTheOwningScenarioEditor()
    {
        string dbPath = Path.Combine(_tempRoot, "scenario-step-ownership.db");
        var options = new DbContextOptionsBuilder<ManualForgeDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;

        await using var db = new ManualForgeDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var project = new Project { Name = "Step Ownership", Version = "1.0" };
        db.Projects.Add(project);
        await db.SaveChangesAsync();

        var module = new Module { ProjectId = project.Id, Name = "Module" };
        db.Modules.Add(module);
        await db.SaveChangesAsync();

        var template = new Scenario
        {
            ModuleId = module.Id,
            Title = "Template",
            IsTemplate = true,
        };
        var scenario = new Scenario { ModuleId = module.Id, Title = "Scenario" };
        db.Scenarios.AddRange(template, scenario);
        await db.SaveChangesAsync();

        var service = new DocumentationService(db, _paths);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.AddStepAsync(template.Id, "Wrong target", null, null)
        );

        Step templateStep = await service.AddTemplateStepAsync(
            template.Id,
            "Template-owned step",
            null,
            null
        );
        await service.AddTemplateStepAsync(template.Id, "Second template step", null, null);
        Step scenarioStep = await service.AddStepAsync(scenario.Id, "Scenario-owned step", null, null);
        await service.AddStepAsync(scenario.Id, "Second scenario step", null, null);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateScenarioStepAsync(scenario.Id, templateStep.Id, "Changed", null, null)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateTemplateStepAsync(template.Id, scenarioStep.Id, "Changed", null, null)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DeleteScenarioStepAsync(scenario.Id, templateStep.Id)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DeleteTemplateStepAsync(template.Id, scenarioStep.Id)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.MoveScenarioStepAsync(scenario.Id, templateStep.Id, moveUp: false)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.MoveTemplateStepAsync(template.Id, scenarioStep.Id, moveUp: false)
        );

        Assert.Equal("Template-owned step", templateStep.Instruction);
        Assert.Equal("Scenario-owned step", scenarioStep.Instruction);
        Assert.Equal(2, await db.Steps.CountAsync(s => s.ScenarioId == template.Id));
        Assert.Equal(2, await db.Steps.CountAsync(s => s.ScenarioId == scenario.Id));
    }

    [Fact]
    public async Task DocumentationService_PersistsTemplateStepsAndCleansUpOnTemplateDeletion()
    {
        string dbPath = Path.Combine(_tempRoot, "template-persistence.db");
        var options = new DbContextOptionsBuilder<ManualForgeDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;

        int templateId;
        int derivedScenarioId;
        await using (var db = new ManualForgeDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();

            var project = new Project { Name = "Template Persistence", Version = "1.0" };
            db.Projects.Add(project);
            await db.SaveChangesAsync();

            var module = new Module { ProjectId = project.Id, Name = "Module" };
            db.Modules.Add(module);
            await db.SaveChangesAsync();

            var service = new DocumentationService(db, _paths);
            Scenario template = await service.CreateScenarioAsync(
                module.Id,
                "Reusable template",
                "Shared instructions",
                isTemplate: true
            );
            templateId = template.Id;
            await service.AddTemplateStepAsync(template.Id, "Persisted template step", null, null);

            Scenario derivedScenario = await service.CreateScenarioAsync(
                module.Id,
                "Derived scenario",
                string.Empty,
                baseTemplateScenarioId: template.Id
            );
            derivedScenarioId = derivedScenario.Id;
        }

        await using (var db = new ManualForgeDbContext(options))
        {
            var service = new DocumentationService(db, _paths);
            Scenario template = await db.Scenarios.SingleAsync(s => s.Id == templateId);
            List<Step> templateSteps = await service.GetScenarioStepsAsync(templateId);
            Scenario derivedScenario = await db.Scenarios.SingleAsync(s => s.Id == derivedScenarioId);

            Assert.True(template.IsTemplate);
            Assert.Equal("Persisted template step", Assert.Single(templateSteps).Instruction);
            Assert.Equal(templateId, derivedScenario.BaseTemplateScenarioId);

            await service.DeleteScenarioAsync(templateId);

            Assert.Empty(await service.GetScenarioStepsAsync(templateId));
            Assert.Null(
                await db.Scenarios
                    .Where(s => s.Id == derivedScenarioId)
                    .Select(s => s.BaseTemplateScenarioId)
                    .SingleAsync()
            );
        }
    }

    [Fact]
    public async Task GenerateModuleManualAsync_ReusesImagePartForRepeatedScreenshot()
    {
        string dbPath = Path.Combine(_tempRoot, "dedup-test.db");
        string outputPath = Path.Combine(_tempRoot, "out", "Deduplicated.docx");

        var options = new DbContextOptionsBuilder<ManualForgeDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;

        await using var db = new ManualForgeDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var project = new Project { Name = "Dedup Project", Version = "1.0" };
        db.Projects.Add(project);
        await db.SaveChangesAsync();

        string projectDir = _paths.GetProjectDirectory(project.Id, project.Name);
        string assetsDir = _paths.GetProjectAssetsDirectory(project.Id, project.Name);
        Directory.CreateDirectory(projectDir);
        Directory.CreateDirectory(assetsDir);

        string templatePath = Path.Combine(projectDir, "template.docx");
        CreateMinimalTemplate(templatePath);
        project.TemplateRelativePath = "template.docx";

        var module = new Module { ProjectId = project.Id, Name = "Dedup Module" };
        db.Modules.Add(module);
        await db.SaveChangesAsync();

        var scenario = new Scenario
        {
            ModuleId = module.Id,
            Title = "Repeated Screenshot",
            SortOrder = 1,
        };
        db.Scenarios.Add(scenario);
        await db.SaveChangesAsync();

        string assetPath = Path.Combine(assetsDir, "same.png");
        CreateSmallPng(assetPath);
        byte[] assetBytes = await File.ReadAllBytesAsync(assetPath);

        var asset = new Asset
        {
            ProjectId = project.Id,
            FileName = "same.png",
            RelativePath = "assets/same.png",
            Sha256 = Convert.ToHexString(SHA256.HashData(assetBytes)),
        };
        db.Assets.Add(asset);
        await db.SaveChangesAsync();

        db.Steps.Add(
            new Step
            {
                ScenarioId = scenario.Id,
                SortOrder = 1,
                Instruction = "First repeated view.",
                ScreenshotId = asset.Id,
            }
        );
        db.Steps.Add(
            new Step
            {
                ScenarioId = scenario.Id,
                SortOrder = 2,
                Instruction = "Second repeated view.",
                ScreenshotId = asset.Id,
            }
        );
        await db.SaveChangesAsync();

        var generator = new DocumentGenerationService(db, _paths);
        string generated = await generator.GenerateModuleManualAsync(module.Id, outputPath);

        using var wordDoc = WordprocessingDocument.Open(generated, isEditable: false);
        Assert.NotNull(wordDoc.MainDocumentPart);
        Assert.Single(wordDoc.MainDocumentPart.ImageParts);

        int drawingCount = wordDoc.MainDocumentPart.Document
            .Descendants<Drawing>()
            .Count();
        Assert.Equal(2, drawingCount);

        var validationErrors = new OpenXmlValidator(FileFormatVersions.Microsoft365)
            .Validate(wordDoc)
            .ToList();
        Assert.Empty(validationErrors);

        await db.DisposeAsync();
    }

    [Fact]
    public async Task GenerateModuleManualAsync_CreatesDocumentOver200Megabytes()
    {
        string dbPath = Path.Combine(_tempRoot, "large-test.db");
        string outputPath = Path.Combine(_tempRoot, "out", "LargeManual.docx");

        var options = new DbContextOptionsBuilder<ManualForgeDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;

        await using var db = new ManualForgeDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var project = new Project
        {
            Name = "Large Document Test",
            Version = "1.0",
        };
        db.Projects.Add(project);
        await db.SaveChangesAsync();

        string projectDir = _paths.GetProjectDirectory(project.Id, project.Name);
        string assetsDir = _paths.GetProjectAssetsDirectory(project.Id, project.Name);
        Directory.CreateDirectory(projectDir);
        Directory.CreateDirectory(assetsDir);

        string templatePath = Path.Combine(projectDir, "template.docx");
        CreateMinimalTemplate(templatePath);

        project.TemplateRelativePath = "template.docx";

        var module = new Module { ProjectId = project.Id, Name = "Large Manual" };
        db.Modules.Add(module);
        await db.SaveChangesAsync();

        var scenario = new Scenario
        {
            ModuleId = module.Id,
            Title = "Large Screenshot Scenario",
            SortOrder = 1,
        };
        db.Scenarios.Add(scenario);
        await db.SaveChangesAsync();

        for (int i = 1; i <= 7; i++)
        {
            string relativePath = $"assets/large-{i}.png";
            string assetPath = Path.Combine(assetsDir, $"large-{i}.png");
            CreateLargePng(assetPath, i);

            var asset = new Asset
            {
                ProjectId = project.Id,
                FileName = $"large-{i}.png",
                RelativePath = relativePath,
                Sha256 = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(assetPath))),
            };
            db.Assets.Add(asset);
            await db.SaveChangesAsync();

            db.Steps.Add(
                new Step
                {
                    ScenarioId = scenario.Id,
                    SortOrder = i,
                    Instruction = $"View large screenshot {i}.",
                    ScreenshotId = asset.Id,
                }
            );
            await db.SaveChangesAsync();
        }

        await db.SaveChangesAsync();

        var generator = new DocumentGenerationService(db, _paths);
        string generated = await generator.GenerateModuleManualAsync(module.Id, outputPath);

        var file = new FileInfo(generated);
        Assert.True(file.Exists);
        Assert.True(file.Length >= 200L * 1024L * 1024L,
            $"Expected at least 200 MB, generated {file.Length / 1024.0 / 1024.0:F2} MB.");

        using var wordDoc = WordprocessingDocument.Open(generated, isEditable: false);
        Assert.NotNull(wordDoc.MainDocumentPart);
        Assert.NotNull(wordDoc.MainDocumentPart.Document?.Body);

        await db.DisposeAsync();
    }

    private static void CreateSmallPng(string path)
    {
        byte[] png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M/wHwAF/gJ+4QOXAAAAAABJRU5ErkJggg=="
        );
        File.WriteAllBytes(path, png);
    }

    private static void CreateLargePng(string path, int seed)
    {
        const int width = 4000;
        const int height = 2500;

        using var raw = new MemoryStream(width * height * 3 + height);
        var random = new Random(seed);
        var row = new byte[width * 3];

        for (int y = 0; y < height; y++)
        {
            random.NextBytes(row);
            raw.WriteByte(0);
            raw.Write(row, 0, row.Length);
        }

        byte[] deflated;
        using (var compressed = new MemoryStream())
        {
            using (var deflate = new DeflateStream(compressed, CompressionLevel.NoCompression, leaveOpen: true))
            {
                deflate.Write(raw.GetBuffer(), 0, (int)raw.Length);
            }

            deflated = compressed.ToArray();
        }

        byte[] zlibData = new byte[2 + deflated.Length + 4];
        zlibData[0] = 0x78;
        zlibData[1] = 0x01;
        Buffer.BlockCopy(deflated, 0, zlibData, 2, deflated.Length);

        uint adler = CalculateAdler32(raw.GetBuffer(), 0, (int)raw.Length);
        zlibData[zlibData.Length - 4] = (byte)(adler >> 24);
        zlibData[zlibData.Length - 3] = (byte)(adler >> 16);
        zlibData[zlibData.Length - 2] = (byte)(adler >> 8);
        zlibData[zlibData.Length - 1] = (byte)adler;

        using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        WritePngChunk(file, "IHDR", CreateIhdr(width, height));
        WritePngChunk(file, "IDAT", zlibData);
        WritePngChunk(file, "IEND", Array.Empty<byte>());
    }

    private static byte[] CreateIhdr(int width, int height)
    {
        var ihdr = new byte[13];
        WriteUInt32BigEndian(ihdr, 0, (uint)width);
        WriteUInt32BigEndian(ihdr, 4, (uint)height);
        ihdr[8] = 8;
        ihdr[9] = 2;
        ihdr[10] = 0;
        ihdr[11] = 0;
        ihdr[12] = 0;
        return ihdr;
    }

    private static void WritePngChunk(Stream stream, string type, byte[] data)
    {
        byte[] length = new byte[4];
        WriteUInt32BigEndian(length, 0, (uint)data.Length);
        stream.Write(length);

        byte[] typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        stream.Write(typeBytes);
        stream.Write(data);

        uint crc = 0xffffffff;
        crc = UpdateCrc(crc, typeBytes);
        crc = UpdateCrc(crc, data);
        crc ^= 0xffffffff;

        byte[] crcBytes = new byte[4];
        WriteUInt32BigEndian(crcBytes, 0, crc);
        stream.Write(crcBytes);
    }

    private static void WriteUInt32BigEndian(byte[] buffer, int offset, uint value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static uint UpdateCrc(uint crc, byte[] data)
    {
        foreach (byte value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0
                    ? (crc >> 1) ^ 0xedb88320
                    : crc >> 1;
            }
        }
        return crc;
    }

    private static uint CalculateAdler32(byte[] data, int offset, int length)
    {
        const uint modulus = 65521;
        uint a = 1;
        uint b = 0;

        for (int i = offset; i < offset + length; i++)
        {
            a = (a + data[i]) % modulus;
            b = (b + a) % modulus;
        }

        return (b << 16) | a;
    }

    private static void CreateMinimalTemplate(string path)
    {
        using var doc = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var mainPart = doc.AddMainDocumentPart();
        mainPart.Document = new Document(
            new Body(
                new Paragraph(new Run(new Text("{{PROJECT_NAME}}"))),
                new Paragraph(new Run(new Text("{{MODULE_TITLE}}")))
            )
        );
        mainPart.Document.Save();
    }
}
