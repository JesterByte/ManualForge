using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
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
    public async Task GenerateModuleManualAsync_ReplacesPlaceholdersAndPrependsSystemLogin()
    {
        string dbPath = Path.Combine(_tempRoot, "test.db");
        //string templatePath = Path.Combine(_tempRoot, "template.docx");
        string outputPath = Path.Combine(_tempRoot, "out", "Manual.docx");

        //CreateMinimalTemplate(templatePath);

        var options = new DbContextOptionsBuilder<ManualForgeDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;

        await using var db = new ManualForgeDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var project = new Project
        {
            Name = "Alpha Portal",
            Version = "2.1",
            //TemplateRelativePath = templatePath,
        };
        db.Projects.Add(project);
        await db.SaveChangesAsync();

        string projectDir = _paths.GetProjectDirectory(project.Id, project.Name);
        Directory.CreateDirectory(projectDir);

        string templatePath = Path.Combine(projectDir, "template.docx");
        CreateMinimalTemplate(templatePath);

        project.TemplateRelativePath = "template.docx";
        await db.SaveChangesAsync();

        var loginProc = new Procedure { ProjectId = project.Id, Name = "System Login" };
        db.Procedures.Add(loginProc);
        await db.SaveChangesAsync();

        db.ProcedureSteps.Add(
            new ProcedureStep
            {
                ProcedureId = loginProc.Id,
                SortOrder = 1,
                Instruction = "Enter valid credentials and click Sign In.",
            }
        );

        var module = new Module { ProjectId = project.Id, Name = "Inventory" };
        db.Modules.Add(module);
        await db.SaveChangesAsync();

        var scenario = new Scenario
        {
            ModuleId = module.Id,
            Title = "Create Stock Item",
            SortOrder = 1,
            IncludeLogin = true,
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

        int loginIndex = bodyText.IndexOf(
            "Enter valid credentials and click Sign In.",
            StringComparison.Ordinal
        );
        int scenarioStepIndex = bodyText.IndexOf(
            "Navigate to Items and click New.",
            StringComparison.Ordinal
        );

        Assert.True(
            loginIndex >= 0 && scenarioStepIndex > loginIndex,
            "System Login step should precede scenario step."
        );

        await db.DisposeAsync();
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
