using System.Runtime.InteropServices.WindowsRuntime;
using System.Security.Cryptography;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using ManualForge.Core.Data;
using ManualForge.Core.Models;
using Microsoft.EntityFrameworkCore;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace ManualForge.Core.Services;

public sealed class DocumentGenerationService(ManualForgeDbContext db, StoragePaths storagePaths)
    : IDocumentGenerationService
{
    private const long MaxImageWidthEmu = 5_943_600L; // 6.5 inches
    private const long EmusPerInch = 914_400L;

    private readonly ManualForgeDbContext _db = db;
    private readonly StoragePaths _storagePaths = storagePaths;

    public async Task<string> GenerateModuleManualAsync(
        int moduleId,
        string outputPath,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("Output file path is required.", nameof(outputPath));
        }

        var module = await _db
            .Modules.AsNoTracking()
            .Include(m => m.Project)
            .Include(m => m.Scenarios.OrderBy(s => s.SortOrder).ThenBy(s => s.Id))
                .ThenInclude(s => s.BaseTemplateScenario!)
                    .ThenInclude(t => t.Steps.OrderBy(st => st.SortOrder).ThenBy(st => st.Id))
                        .ThenInclude(st => st.Screenshot)
            .Include(m => m.Scenarios)
                .ThenInclude(s => s.Steps.OrderBy(st => st.SortOrder).ThenBy(st => st.Id))
                    .ThenInclude(st => st.Screenshot)
            .FirstOrDefaultAsync(m => m.Id == moduleId, ct)
            ?? throw new InvalidOperationException($"Module {moduleId} was not found.");

        Project project = module.Project;

        if (string.IsNullOrWhiteSpace(project.TemplateRelativePath))
        {
            throw new InvalidOperationException(
                $"Project '{project.Name}' does not have a DOCX template uploaded."
            );
        }

        string templateFullPath = _storagePaths.ResolveProjectRelativePath(
            project.Id,
            project.Name,
            project.TemplateRelativePath.Replace('/', System.IO.Path.DirectorySeparatorChar)
        );

        if (!File.Exists(templateFullPath))
        {
            throw new FileNotFoundException(
                $"Template file was not found on disk: {templateFullPath}",
                templateFullPath
            );
        }

        List<Scenario> scenariosToGenerate = module.Scenarios.Where(s => !s.IsTemplate).ToList();

        if (scenariosToGenerate.Count == 0)
        {
            throw new InvalidOperationException(
                $"Module '{module.Name}' has no non-template scenarios to generate."
            );
        }

        var allSteps = new List<(string Instruction, string? Caption, Asset? Screenshot)>();
        foreach (var scenario in scenariosToGenerate)
        {
            foreach (var step in GetEffectiveSteps(scenario))
            {
                allSteps.Add((step.Instruction, step.Caption, step.Screenshot));
            }
        }

        foreach (var step in allSteps)
        {
            if (step.Screenshot is not null)
            {
                string assetPath = ResolveAssetPath(project, step.Screenshot);
                if (!File.Exists(assetPath))
                {
                    throw new FileNotFoundException(
                        $"Referenced screenshot file is missing on disk: {step.Screenshot.FileName}",
                        assetPath
                    );
                }
            }
        }

        //foreach (var item in allSteps)
        //{
        //    if (item.Screenshot is not null)
        //    {
        //        string assetPath = ResolveAssetPath(project, item.Screenshot);
        //        if (!File.Exists(assetPath))
        //        {
        //            throw new FileNotFoundException(
        //                $"Referenced screenshot file is missing on disk: {item.Screenshot.FileName}",
        //                assetPath
        //            );
        //        }
        //    }
        //}

        string normalizedOutputPath = outputPath.EndsWith(
            ".docx",
            StringComparison.OrdinalIgnoreCase
        )
            ? outputPath
            : outputPath + ".docx";

        string? outputDir = System.IO.Path.GetDirectoryName(
            System.IO.Path.GetFullPath(normalizedOutputPath)
        );
        if (string.IsNullOrWhiteSpace(outputDir))
        {
            throw new InvalidOperationException("Invalid output directory.");
        }

        Directory.CreateDirectory(outputDir);

        await using (
            var src = new FileStream(
                templateFullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read
            )
        )
        await using (
            var dst = new FileStream(
                normalizedOutputPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None
            )
        )
        {
            await src.CopyToAsync(dst, ct);
        }

        try
        {
            using var doc = WordprocessingDocument.Open(normalizedOutputPath, isEditable: true);
            MainDocumentPart mainPart = doc.MainDocumentPart
                ?? throw new InvalidDataException("DOCX template is missing MainDocumentPart.");

            W.Body body = mainPart.Document?.Body
                ?? throw new InvalidDataException("DOCX template is missing Document Body.");

            string formattedDate = DateTime.Now.ToString("MMMM d, yyyy");
            string formattedUpperDate = formattedDate.ToUpperInvariant();

            // Replace cover page text in-place while preserving green bar, logo, and shapes
            ApplyCoverPageMetadataInPlace(
                mainPart,
                project,
                module,
                formattedDate,
                formattedUpperDate
            );

            HashSet<string> availableStyles = GetAvailableStyleIds(mainPart);
            W.SectionProperties? trailingSectionProps = body.Elements<W.SectionProperties>()
                .LastOrDefault();

            uint nextDocPrId = 1;
            var imageRelIdByHash = new Dictionary<string, string>(StringComparer.Ordinal);

            // Start module scenario content cleanly after the cover page
            InsertBeforeSection(body, trailingSectionProps, CreatePageBreakParagraph());

            for (int sIdx = 0; sIdx < scenariosToGenerate.Count; sIdx++)
            {
                ct.ThrowIfCancellationRequested();
                Scenario scenario = scenariosToGenerate[sIdx];

                if (sIdx > 0)
                {
                    InsertBeforeSection(body, trailingSectionProps, CreatePageBreakParagraph());
                }

                string headingText = $"{sIdx + 1}. {scenario.Title.ToUpperInvariant()}";
                InsertBeforeSection(
                    body,
                    trailingSectionProps,
                    CreateStyledParagraph(headingText, "Heading1", availableStyles)
                );

                if (!string.IsNullOrWhiteSpace(scenario.Description))
                {
                    InsertBeforeSection(
                        body,
                        trailingSectionProps,
                        CreateStyledParagraph(scenario.Description, "Normal", availableStyles)
                    );
                }

                int stepNumber = 1;

                foreach (var step in GetEffectiveSteps(scenario))
                {
                    await AppendInstructionStepAsync(
                        mainPart,
                        body,
                        trailingSectionProps,
                        project,
                        stepNumber++,
                        step.Instruction,
                        step.Caption,
                        step.Screenshot,
                        availableStyles,
                        () => nextDocPrId++,
                        imageRelIdByHash,
                        ct
                    );
                }

            }

            mainPart.Document.Save();
            doc.Save();
        }
        catch
        {
            if (File.Exists(normalizedOutputPath))
            {
                try
                {
                    File.Delete(normalizedOutputPath);
                }
                catch
                { /* ignore cleanup failure */
                }
            }
            throw;
        }

        return normalizedOutputPath;
    }

    private static IEnumerable<Step> GetEffectiveSteps(Scenario scenario)
    {
        if (scenario.BaseTemplateScenario is not null)
        {
            foreach (
                var templateStep in scenario
                    .BaseTemplateScenario.Steps.OrderBy(st => st.SortOrder)
                    .ThenBy(st => st.Id)
            )
            {
                yield return templateStep;
            }
        }

        foreach (var step in scenario.Steps.OrderBy(st => st.SortOrder).ThenBy(st => st.Id))
        {
            yield return step;
        }
    }

    private static void ApplyCoverPageMetadataInPlace(
        MainDocumentPart mainPart,
        Project project,
        Module module,
        string formattedDate,
        string formattedUpperDate
    )
    {
        string projectUpper = project.Name.ToUpperInvariant();
        string moduleUpper = module.Name.ToUpperInvariant();
        string moduleManualTitle = $"{moduleUpper} OPERATIONAL MANUAL";
        string metadataSummary =
            $"System: {project.Name} | Module: {module.Name} | Version: {project.Version} | Date: {formattedDate}"
            + (
                !string.IsNullOrWhiteSpace(module.Description)
                    ? $" | {module.Description}"
                    : string.Empty
            );

        var tokenReplacements = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["{{PROJECT_NAME}}"] = projectUpper,
            ["{{MODULE_TITLE}}"] = moduleManualTitle,
            ["{{MODULE_NAME}}"] = moduleUpper,
            ["{{PROJECT_VERSION}}"] = project.Version,
            ["{{GENERATION_DATE}}"] = formattedUpperDate,
            // Backwards-compatible aliases
            ["{{ProjectName}}"] = projectUpper,
            ["{{ModuleName}}"] = moduleUpper,
            ["{{ProjectVersion}}"] = project.Version,
            ["{{GenerationDate}}"] = formattedUpperDate,
            ["{{ManualTitle}}"] = moduleManualTitle,
            ["{{MetadataSummary}}"] = metadataSummary,
        };

        var containers = new List<OpenXmlElement>();
        if (mainPart.Document?.Body is not null)
        {
            containers.Add(mainPart.Document.Body);
        }

        foreach (var headerPart in mainPart.HeaderParts)
        {
            if (
                headerPart.Header is not null
                && ReplaceTokensInContainer(headerPart.Header, tokenReplacements)
            )
            {
                headerPart.Header.Save();
            }
        }

        foreach (var footerPart in mainPart.FooterParts)
        {
            if (
                footerPart.Footer is not null
                && ReplaceTokensInContainer(footerPart.Footer, tokenReplacements)
            )
            {
                footerPart.Footer.Save();
            }
        }

        if (mainPart.Document?.Body is not null)
        {
            ReplaceTokensInContainer(mainPart.Document.Body, tokenReplacements);
        }

        foreach (var root in containers)
        {
            foreach (var para in root.Descendants<W.Paragraph>())
            {
                foreach (var textElement in para.Descendants<W.Text>())
                {
                    string current = textElement.Text;
                    if (string.IsNullOrEmpty(current))
                    {
                        continue;
                    }

                    string updated = current;
                    foreach (var token in tokenReplacements)
                    {
                        if (updated.Contains(token.Key, StringComparison.OrdinalIgnoreCase))
                        {
                            updated = updated.Replace(
                                token.Key,
                                token.Value,
                                StringComparison.OrdinalIgnoreCase
                            );
                        }
                    }

                    if (!string.Equals(current, updated, StringComparison.Ordinal))
                    {
                        textElement.Text = updated;
                        textElement.Space = SpaceProcessingModeValues.Preserve;
                    }
                }
            }
        }
    }

    private static bool ReplaceTokensInContainer(
        OpenXmlElement root,
        Dictionary<string, string> tokenReplacements
    )
    {
        bool modified = false;

        foreach (var para in root.Descendants<W.Paragraph>())
        {
            foreach (var textElement in para.Descendants<W.Text>())
            {
                string current = textElement.Text;
                if (string.IsNullOrEmpty(current))
                {
                    continue;
                }

                string updated = current;
                foreach (var token in tokenReplacements)
                {
                    if (updated.Contains(token.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        updated = updated.Replace(
                            token.Key,
                            token.Value,
                            StringComparison.OrdinalIgnoreCase
                        );
                    }
                }

                if (!string.Equals(current, updated, StringComparison.Ordinal))
                {
                    textElement.Text = updated;
                    textElement.Space = SpaceProcessingModeValues.Preserve;
                    modified = true;
                }
            }
        }

        return modified;
    }

    private async Task AppendInstructionStepAsync(
        MainDocumentPart mainPart,
        W.Body body,
        W.SectionProperties? trailingSectionProps,
        Project project,
        int stepNumber,
        string instruction,
        string? caption,
        Asset? screenshot,
        HashSet<string> availableStyles,
        Func<uint> allocateId,
        Dictionary<string, string> imageRelIdByHash,
        CancellationToken ct
    )
    {
        W.Paragraph stepPara = CreateStepParagraph(stepNumber, instruction, availableStyles);
        InsertBeforeSection(body, trailingSectionProps, stepPara);

        if (screenshot is not null)
        {
            string assetPath = ResolveAssetPath(project, screenshot);
            byte[] imageBytes = await File.ReadAllBytesAsync(assetPath, ct);
            (uint pixelWidth, uint pixelHeight) = await GetImagePixelDimensionsAsync(imageBytes);

            (long widthEmu, long heightEmu) = CalculateScaledEmuSize(pixelWidth, pixelHeight);

            string imageHash = Convert.ToHexString(SHA256.HashData(imageBytes));
            if (!imageRelIdByHash.TryGetValue(imageHash, out string? relId))
            {
                PartTypeInfo partType = GetImagePartType(assetPath);
                ImagePart imagePart = mainPart.AddImagePart(partType);
                await using (var ms = new MemoryStream(imageBytes))
                {
                    imagePart.FeedData(ms);
                }

                relId = mainPart.GetIdOfPart(imagePart);
                imageRelIdByHash[imageHash] = relId;
            }

            uint docPrId = allocateId();
            bool hasCaption = !string.IsNullOrWhiteSpace(caption);

            W.Paragraph imagePara = CreateImageParagraph(
                relId,
                docPrId,
                screenshot.FileName,
                widthEmu,
                heightEmu,
                keepWithNext: hasCaption
            );

            InsertBeforeSection(body, trailingSectionProps, imagePara);

            if (hasCaption)
            {
                InsertBeforeSection(
                    body,
                    trailingSectionProps,
                    CreateCaptionParagraph(caption!.Trim(), availableStyles)
                );
            }
        }
    }

    private string ResolveAssetPath(Project project, Asset asset)
    {
        string osRel = asset.RelativePath.Replace('/', System.IO.Path.DirectorySeparatorChar);
        return _storagePaths.ResolveProjectRelativePath(project.Id, project.Name, osRel);
    }

    private static void InsertBeforeSection(
        W.Body body,
        W.SectionProperties? trailingSectionProps,
        OpenXmlElement element
    )
    {
        if (trailingSectionProps is not null)
        {
            body.InsertBefore(element, trailingSectionProps);
        }
        else
        {
            body.AppendChild(element);
        }
    }

    private static HashSet<string> GetAvailableStyleIds(MainDocumentPart mainPart)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var styles = mainPart.StyleDefinitionsPart?.Styles;
        if (styles is not null)
        {
            foreach (var style in styles.Elements<W.Style>())
            {
                if (!string.IsNullOrWhiteSpace(style.StyleId?.Value))
                {
                    ids.Add(style.StyleId.Value!);
                }
            }
        }
        return ids;
    }

    private static W.Paragraph CreateStyledParagraph(
        string text,
        string preferredStyleId,
        HashSet<string> availableStyles
    )
    {
        var para = new W.Paragraph();
        var pPr = new W.ParagraphProperties();

        if (availableStyles.Contains(preferredStyleId))
        {
            pPr.ParagraphStyleId = new W.ParagraphStyleId { Val = preferredStyleId };
        }
        else if (preferredStyleId == "Heading1" && availableStyles.Contains("Heading 1"))
        {
            pPr.ParagraphStyleId = new W.ParagraphStyleId { Val = "Heading 1" };
        }

        if (pPr.HasChildren)
        {
            para.AppendChild(pPr);
        }

        AppendMultilineTextRuns(para, text, boldPrefix: null, italic: false);
        return para;
    }

    private static W.Paragraph CreateStepParagraph(
        int stepNumber,
        string instruction,
        HashSet<string> availableStyles
    )
    {
        var para = new W.Paragraph();
        var pPr = new W.ParagraphProperties();
        if (availableStyles.Contains("Normal"))
        {
            pPr.ParagraphStyleId = new W.ParagraphStyleId { Val = "Normal" };
        }
        para.AppendChild(pPr);

        string[] lines = instruction.Replace("\r\n", "\n").Split('\n');
        string firstLine = lines.Length > 0 ? lines[0] : string.Empty;

        var prefixRun = new W.Run(
            new W.RunProperties(new W.Bold()),
            new W.Text($"Step {stepNumber}: ") { Space = SpaceProcessingModeValues.Preserve }
        );

        var firstTextRun = new W.Run(
            new W.Text(firstLine) { Space = SpaceProcessingModeValues.Preserve }
        );

        para.AppendChild(prefixRun);
        para.AppendChild(firstTextRun);

        for (int i = 1; i < lines.Length; i++)
        {
            var lineRun = new W.Run(
                new W.Break(),
                new W.Text(lines[i]) { Space = SpaceProcessingModeValues.Preserve }
            );
            para.AppendChild(lineRun);
        }

        return para;
    }

    private static W.Paragraph CreateCaptionParagraph(
        string captionText,
        HashSet<string> availableStyles
    )
    {
        var para = new W.Paragraph();
        var pPr = new W.ParagraphProperties();
        if (availableStyles.Contains("Caption"))
        {
            pPr.ParagraphStyleId = new W.ParagraphStyleId { Val = "Caption" };
        }
        para.AppendChild(pPr);

        var run = new W.Run(
            new W.RunProperties(new W.Italic()),
            new W.Text(captionText) { Space = SpaceProcessingModeValues.Preserve }
        );

        para.AppendChild(run);
        return para;
    }

    private static W.Paragraph CreatePageBreakParagraph()
    {
        return new W.Paragraph(new W.Run(new W.Break { Type = BreakValues.Page }));
    }

    private static void AppendMultilineTextRuns(
        W.Paragraph para,
        string text,
        string? boldPrefix,
        bool italic
    )
    {
        if (!string.IsNullOrWhiteSpace(boldPrefix))
        {
            para.AppendChild(
                new W.Run(
                    new W.RunProperties(new W.Bold()),
                    new W.Text(boldPrefix) { Space = SpaceProcessingModeValues.Preserve }
                )
            );
        }

        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var runProps = new W.RunProperties();
            if (italic)
            {
                runProps.AppendChild(new W.Italic());
            }

            var run = new W.Run();
            if (runProps.HasChildren)
            {
                run.AppendChild(runProps);
            }
            if (i > 0)
            {
                run.AppendChild(new W.Break());
            }
            run.AppendChild(new W.Text(lines[i]) { Space = SpaceProcessingModeValues.Preserve });
            para.AppendChild(run);
        }
    }

    private static async Task<(uint Width, uint Height)> GetImagePixelDimensionsAsync(
        byte[] imageBytes
    )
    {
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(imageBytes.AsBuffer());
        stream.Seek(0);

        BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);
        if (decoder.PixelWidth == 0 || decoder.PixelHeight == 0)
        {
            throw new InvalidDataException("Screenshot has invalid pixel dimensions.");
        }

        return (decoder.PixelWidth, decoder.PixelHeight);
    }

    private static (long WidthEmu, long HeightEmu) CalculateScaledEmuSize(
        uint pixelWidth,
        uint pixelHeight
    )
    {
        double rawWidthEmu = pixelWidth * (EmusPerInch / 96.0);
        double rawHeightEmu = pixelHeight * (EmusPerInch / 96.0);

        if (rawWidthEmu <= 0 || rawHeightEmu <= 0)
        {
            return (MaxImageWidthEmu, MaxImageWidthEmu * 3 / 4);
        }

        if (rawWidthEmu > MaxImageWidthEmu)
        {
            double scale = MaxImageWidthEmu / rawWidthEmu;
            rawWidthEmu = MaxImageWidthEmu;
            rawHeightEmu *= scale;
        }

        return ((long)Math.Round(rawWidthEmu), (long)Math.Round(rawHeightEmu));
    }

    private static PartTypeInfo GetImagePartType(string filePath)
    {
        string ext = System.IO.Path.GetExtension(filePath).ToLowerInvariant();
        return ext switch
        {
            ".png" => ImagePartType.Png,
            ".jpg" or ".jpeg" => ImagePartType.Jpeg,
            _ => throw new InvalidDataException($"Unsupported image extension '{ext}'."),
        };
    }

    private static W.Paragraph CreateImageParagraph(
        string relationshipId,
        uint docPrId,
        string fileName,
        long widthEmu,
        long heightEmu,
        bool keepWithNext
    )
    {
        var pPr = new W.ParagraphProperties();
        if (keepWithNext)
        {
            pPr.AppendChild(new W.KeepNext());
        }

        var drawing = new W.Drawing(
            new DW.Inline(
                new DW.Extent { Cx = widthEmu, Cy = heightEmu },
                new DW.EffectExtent
                {
                    LeftEdge = 0L,
                    TopEdge = 0L,
                    RightEdge = 0L,
                    BottomEdge = 0L,
                },
                new DW.DocProperties { Id = docPrId, Name = fileName },
                new DW.NonVisualGraphicFrameDrawingProperties(
                    new A.GraphicFrameLocks { NoChangeAspect = true }
                ),
                new A.Graphic(
                    new A.GraphicData(
                        new PIC.Picture(
                            new PIC.NonVisualPictureProperties(
                                new PIC.NonVisualDrawingProperties
                                {
                                    Id = docPrId,
                                    Name = fileName,
                                },
                                new PIC.NonVisualPictureDrawingProperties()
                            ),
                            new PIC.BlipFill(
                                new A.Blip { Embed = relationshipId },
                                new A.Stretch(new A.FillRectangle())
                            ),
                            new PIC.ShapeProperties(
                                new A.Transform2D(
                                    new A.Offset { X = 0L, Y = 0L },
                                    new A.Extents { Cx = widthEmu, Cy = heightEmu }
                                ),
                                new A.PresetGeometry(new A.AdjustValueList())
                                {
                                    Preset = A.ShapeTypeValues.Rectangle,
                                }
                            )
                        )
                    )
                    {
                        Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture",
                    }
                )
            )
            {
                DistanceFromTop = 0U,
                DistanceFromBottom = 0U,
                DistanceFromLeft = 0U,
                DistanceFromRight = 0U,
            }
        );

        var para = new W.Paragraph();
        if (pPr.HasChildren)
        {
            para.AppendChild(pPr);
        }
        para.AppendChild(new W.Run(drawing));
        return para;
    }
}
