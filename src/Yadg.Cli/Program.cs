using System.CommandLine;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
using Markdig;
using Markdig.Syntax;
using Yadg.Core;
using Yadg.Core.Graphics;
using Yadg.Presentation;
using Yadg.Renderer;
using Yadg.Word;
using Yadg.WordRenderer;
using WordRendererEngine = Yadg.WordRenderer.WordRenderer;

namespace Yadg.Cli;

[SupportedOSPlatform("windows")]
public static class Program
{
    // Exit classes from docs/specs/CLI-CONTRACT.md. Parser/usage failures are 1; operation failures are 2; acknowledged interruption is 130.
    internal const int SuccessExitCode = 0;
    internal const int InvalidInvocationExitCode = 1;
    internal const int OperationFailureExitCode = 2;
    internal const int CancelledExitCode = 130;

    // Set by the first failure of one invocation; reset at the start of every Main call.
    private static int? _operationExitCode;

    private static void Fail() => _operationExitCode ??= OperationFailureExitCode;

    private static void Usage() => _operationExitCode ??= InvalidInvocationExitCode;

    // Missing required command-line inputs are invalid invocations (1); unreadable or invalid explicit inputs are operation failures (2).
    private static void FailOrUsage(IEnumerable<Diagnostic> diagnostics, Action fail)
    {
        if (diagnostics.Any(
            diagnostic => diagnostic.IsError && diagnostic.Code is "YADG-DOC-CLI-001" or "YADG-PPT-CLI-001"
        ))
        {
            Usage();
        }
        else
        {
            fail();
        }
    }

    public static int Main(string[] args)
    {
        if (args.Length == 1
            && (args[0] == "--version" || args[0] == "-v"))
        {
            Console.WriteLine(ProductVersion());
            return SuccessExitCode;
        }

        _operationExitCode = null;
        // A request acknowledged by an earlier in-process invocation must not cancel this one.
        OperationCancellation.Reset();

        ConsoleCancelEventHandler interruption = (_, eventArgs) =>
        {
            // The first request is cooperative; a second request uses the default process termination.
            if (OperationCancellation.IsRequested)
            {
                return;
            }

            eventArgs.Cancel = true;
            OperationCancellation.Request();
        };

        Console.CancelKeyPress += interruption;

        try
        {
            RootCommand root = new("YADG — template-first document authoring");

            root.Add(CreateInitCommand(Fail));
            root.Add(CreateCheckCommand(Fail));
            root.Add(CreateBuildCommand(Fail));
            root.Add(CreateDocumentRenderCommand(Fail, exposeSelection: false, exposeOutput: false));
            root.Add(CreatePublishCommand(Fail));
            root.Add(CreateDocumentCommand(Fail));
            root.Add(CreatePresentationCommand(Fail));
            root.Add(CreateTemplateCommand(Fail));
            root.Add(CreateGraphicsCommand(Fail));
            root.Add(CreateDebugCommand(Fail));

            if (args.Length == 0)
            {
                Console.Error.WriteLine(
                    "error YADG-CLI-002: a command is required. Run 'yadg --help' for the supported commands and options."
                );

                return InvalidInvocationExitCode;
            }

            var parseResult = root.Parse(args);

            if (parseResult.Errors.Count > 0)
            {
                // Invalid invocations never print to stdout; help that accompanies them is only a pointer to 'yadg --help'.
                foreach (var error in parseResult.Errors)
                {
                    Console.Error.WriteLine($"error YADG-CLI-002: {error.Message}");
                }

                Console.Error.WriteLine("Run 'yadg --help' for the supported commands and options.");
                return InvalidInvocationExitCode;
            }

            // Exceptions reach the boundary below so they map to exit 130 (cancellation) or 2 (operation failure), not the parser default.
            var commandExitCode = parseResult.Invoke(
                new InvocationConfiguration { EnableDefaultExceptionHandler = false }
            );

            return _operationExitCode ?? commandExitCode;
        }
        catch (OperationCancelledException ex)
        {
            // Work that finished and committed before this boundary in this invocation is kept; the unit at the boundary was not committed.
            Console.Error.WriteLine(
                $"cancelled: interruption acknowledged at safe boundary '{ex.Boundary}'; no further work was started and the output at that boundary was not committed. Outputs committed earlier in this invocation are retained; all other outputs are unchanged."
            );

            return CancelledExitCode;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error YADG-CLI-001: unexpected failure: {ex.Message}");
            return OperationFailureExitCode;
        }
        finally
        {
            Console.CancelKeyPress -= interruption;
        }
    }

    private static Command CreateTemplateCommand(Action fail)
    {
        Command template = new("template", "Inspect and explicitly repair template structure.");

        Command repair = new(
            "repair",
            "Add selected missing native structures to one DOCX or PPTX without modifying the input."
        );

        Argument<FileInfo?> input = new("path")
        {
            Description = "One existing local .docx or .pptx template; may come from --config."
        };

        input.Arity = ArgumentArity.ZeroOrOne;

        Option<FileInfo?> repairConfig = new("--config")
        {
            Description = "Explicit version 2 JSON repair settings."
        };

        Option<FileInfo?> output = new("--output")
        {
            Description = "New output path; defaults to a sibling named <stem>.repaired.<extension>."
        };

        Option<bool> dryRun = new("--dry-run")
        {
            Description = "Run the same repair plan and validation without publishing an output."
        };

        Option<string?> component = new("--component")
        {
            Description = "Repair one role or component; omitted means the format-specific default selection."
        };

        Option<string?> layout = new("--layout")
        {
            Description = "Select one PPTX layout; if missing, --layout alone creates its complete standard prototype."
        };

        Option<int?> columns = new("--columns")
        {
            Description = "Native table column count (1–8) when creating a table-bearing PPTX layout."
        };

        repair.Add(input);
        repair.Add(repairConfig);
        repair.Add(output);
        repair.Add(dryRun);
        repair.Add(component);
        repair.Add(layout);
        repair.Add(columns);

        repair.SetAction(
            parse =>
            {
                List<Diagnostic> configDiagnostics = new();
                var configFile = parse.GetValue(repairConfig);

                var configValues = configFile is null
                    ? WorkspaceValues.Empty
                    : WorkspaceValuesParser.ParseUtilityConfig(configFile.FullName, "templateRepair", configDiagnostics);

                var settings = configValues.UtilityOperation("templateRepair");

                if (configDiagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    PrintDiagnostics(configDiagnostics);
                    fail();
                    return;
                }

                var configDirectory = configFile?.DirectoryName ?? Directory.GetCurrentDirectory();
                var configuredPath = OperationString(settings, "path");

                var sourceValue = parse.GetValue(input)?.FullName ?? (configuredPath is null
                    ? null
                    : Path.GetFullPath(Path.Combine(configDirectory, configuredPath)));

                var source = sourceValue;
                var configuredOutput = OperationString(settings, "output");

                var requestedOutput = parse.GetValue(output)?.FullName
                    ?? (configuredOutput is null
                        ? null
                        : Path.GetFullPath(Path.Combine(configDirectory, configuredOutput)));

                var isDryRun = parse.GetResult(dryRun)?.Implicit == false
                    ? parse.GetValue(dryRun)
                    : OperationBoolean(settings, "dryRun") ?? false;

                var selectedComponent = parse.GetResult(component)?.Implicit == false
                    ? parse.GetValue(component)
                    : OperationString(settings, "component");

                var selectedLayout = parse.GetResult(layout)?.Implicit == false
                    ? parse.GetValue(layout)
                    : OperationString(settings, "layout");

                var selectedColumns = parse.GetResult(columns)?.Implicit == false
                    ? parse.GetValue(columns)
                    : OperationInteger(settings, "columns");

                if (source is null)
                {
                    Usage();
                    return;
                }

                if (isDryRun && requestedOutput is not null)
                {
                    Console.Error.WriteLine(
                        "error YADG-TEMPLATE-REPAIR-001: --output cannot be combined with --dry-run."
                    );

                    Usage();
                    return;
                }

                var extension = Path.GetExtension(source);
                var isDocx = extension.Equals(".docx", StringComparison.OrdinalIgnoreCase);
                var isPptx = extension.Equals(".pptx", StringComparison.OrdinalIgnoreCase);

                if (!isDocx && !isPptx)
                {
                    Console.Error.WriteLine(
                        "error YADG-TEMPLATE-REPAIR-001: template path must name a .docx or .pptx file."
                    );

                    Usage();
                    return;
                }

                HashSet<string> docxRoles = new(StringComparer.Ordinal)
                {
                    "heading1",
                    "heading2",
                    "heading3",
                    "heading4",
                    "heading5",
                    "heading6",
                    "heading7",
                    "heading8",
                    "heading9",
                    "unordered",
                    "ordered",
                    "caption",
                    "generatedTable",
                    "codeInline",
                    "blockquote",
                    "codeBlock"
                };

                HashSet<string> pptxComponents = new(StringComparer.Ordinal)
                {
                    "plain",
                    "heading",
                    "unordered",
                    "ordered",
                    "codeInline",
                    "title",
                    "region",
                    "prototype"
                };

                if (isDocx
                    && (
                        selectedLayout is not null
                        || selectedColumns.HasValue
                        || selectedComponent is not null && !docxRoles.Contains(selectedComponent)
                    ))
                {
                    Console.Error.WriteLine(
                        "error YADG-TEMPLATE-REPAIR-001: DOCX repair accepts only a DOCX style role through --component."
                    );

                    Usage();
                    return;
                }

                if (isPptx
                    && selectedComponent is not null
                    && !pptxComponents.Contains(selectedComponent))
                {
                    Console.Error.WriteLine(
                        $"error YADG-TEMPLATE-REPAIR-001: unknown PPTX component '{selectedComponent}'."
                    );

                    Usage();
                    return;
                }

                if (isPptx
                    && selectedComponent is "title"
                        or "region"
                        or "prototype"
                    && selectedLayout is null)
                {
                    Console.Error.WriteLine(
                        $"error YADG-TEMPLATE-REPAIR-001: --layout is required when --component is '{selectedComponent}'."
                    );

                    Usage();
                    return;
                }

                if (isPptx
                    && selectedLayout is not null
                    && !PresentationLayouts.All.ContainsKey(selectedLayout))
                {
                    Console.Error.WriteLine($"error YADG-TEMPLATE-REPAIR-001: unknown PPTX layout '{selectedLayout}'.");
                    Usage();
                    return;
                }

                if (isPptx && selectedColumns is < 1 or > 8)
                {
                    Console.Error.WriteLine(
                        "error YADG-TEMPLATE-REPAIR-001: --columns must be an integer from 1 through 8."
                    );

                    Usage();
                    return;
                }

                if (!File.Exists(source))
                {
                    Console.Error.WriteLine($"error YADG-TEMPLATE-REPAIR-002: template does not exist: '{source}'.");
                    fail();
                    return;
                }

                var target = isDryRun
                    ? null
                    : requestedOutput ?? Path.Combine(
                        Path.GetDirectoryName(Path.GetFullPath(source))!,
                        Path.GetFileNameWithoutExtension(source) + ".repaired" + extension
                    );

                try
                {
                    var plan = RunRepairTransaction(
                        source,
                        target,
                        isDryRun,
                        stagedPath =>
                        {
                            List<string> warnings = new();

                            var actions = isDocx
                                ? WordAuthoring.RepairStyles(
                                    stagedPath,
                                    selectedComponent is null
                                        ? null
                                        : [selectedComponent]
                                )
                                : PresentationAuthoring.RepairTemplate(
                                    stagedPath,
                                    selectedComponent,
                                    selectedLayout,
                                    selectedColumns,
                                    warnings
                                );

                            return new RepairPlan(actions, warnings);
                        }
                    );

                    Console.WriteLine($"template repair: {(isDryRun ? "dry run" : $"output '{target}'")}");
                    Console.WriteLine($"format: {(isDocx ? "DOCX" : "PPTX")}");

                    foreach (var action in plan.Actions)
                    {
                        Console.WriteLine($"action: {action}");
                    }

                    foreach (var warning in plan.Warnings)
                    {
                        Console.Error.WriteLine($"warning YADG-TEMPLATE-REPAIR-003: {warning}");
                    }

                    if (plan.Actions.Count == 0)
                    {
                        Console.WriteLine("action: no changes required");
                    }
                }
                catch (Exception ex) when (
                    ex is IOException
                        or UnauthorizedAccessException
                        or InvalidDataException
                        or ArgumentException
                        or NotSupportedException
                )
                {
                    Console.Error.WriteLine($"error YADG-TEMPLATE-REPAIR-002: {ex.Message}");
                    fail();
                }
            }
        );

        template.Add(repair);
        return template;
    }

    private sealed record RepairPlan(IReadOnlyList<string> Actions, IReadOnlyList<string> Warnings);

    private static RepairPlan RunRepairTransaction(
        string source,
        string? target,
        bool dryRun,
        Func<string, RepairPlan> repair
    )
    {
        var fullSource = Path.GetFullPath(source);

        if (target is not null)
        {
            var fullTarget = Path.GetFullPath(target);

            if (!Path.GetExtension(fullTarget).Equals(Path.GetExtension(fullSource), StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Output must use the same file extension as the input.");
            }

            if (string.Equals(fullSource, fullTarget, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Output must not alias the input template.");
            }

            var directory = Path.GetDirectoryName(fullTarget)!;

            if (!Directory.Exists(directory))
            {
                throw new DirectoryNotFoundException($"Output parent directory does not exist: '{directory}'.");
            }

            if (Directory.Exists(fullTarget) || File.Exists(fullTarget))
            {
                throw new IOException($"Output already exists and will not be overwritten: '{fullTarget}'.");
            }

            if (File.Exists(fullTarget) && (File.GetAttributes(fullTarget) & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException("Output cannot be a reparse point.");
            }

            if (HasReparsePointInExistingPath(directory))
            {
                throw new IOException("Output path cannot traverse a reparse point.");
            }
        }

        var stageDirectory = dryRun
            ? Path.Combine(Path.GetTempPath(), "yadg-template-repair-" + Guid.NewGuid().ToString("N"))
            : Path.GetDirectoryName(Path.GetFullPath(target!))!;

        if (dryRun)
        {
            Directory.CreateDirectory(stageDirectory);
        }

        var stage = Path.Combine(
            stageDirectory,
            ".yadg-repair-" + Guid.NewGuid().ToString("N") + Path.GetExtension(fullSource)
        );

        try
        {
            File.Copy(fullSource, stage, overwrite: false);
            OperationCancellation.Checkpoint("template-repair-plan");

            var plan = repair(stage);

            if (plan.Actions.Count == 0 && !dryRun)
            {
                File.Copy(fullSource, stage, overwrite: true);
            }

            ValidateRepairedPackage(stage);
            OperationCancellation.Checkpoint("template-repair-commit");

            if (!dryRun)
            {
                File.Move(stage, target!, overwrite: false);
            }

            return plan;
        }
        finally
        {
            if (File.Exists(stage))
            {
                File.Delete(stage);
            }

            if (dryRun && Directory.Exists(stageDirectory))
            {
                Directory.Delete(stageDirectory, recursive: true);
            }
        }
    }

    private static void ValidateRepairedPackage(string path)
    {
        if (Path.GetExtension(path).Equals(".docx", StringComparison.OrdinalIgnoreCase))
        {
            using var document = WordprocessingDocument.Open(path, false);

            if (document.MainDocumentPart?.Document?.Body is null)
            {
                throw new InvalidDataException("Repaired DOCX has no main document body.");
            }
        }
        else
        {
            using var document = DocumentFormat.OpenXml.Packaging.PresentationDocument.Open(path, false);

            if (document.PresentationPart?.Presentation?.SlideIdList is null)
            {
                throw new InvalidDataException("Repaired PPTX has no presentation slide list.");
            }
        }
    }

    private static string ProductVersion() =>
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(Program).Assembly.GetName().Version?.ToString()
        ?? "unknown";

    private static Command CreateGraphicsCommand(Action fail)
    {
        Command command = new("graphics", "Preview built-in native declarative graphics.");
        Command preview = new("preview", "Render one graphic fence to a passive SVG file.");

        Option<FileInfo?> source = new("--source")
        {
            Description = "One Markdown file containing graphic fences; may come from --config."
        };

        Option<FileInfo?> output = new("--output")
        {
            Description = "One local SVG output file; may come from --config."
        };

        Option<string?> id = new("--id")
        {
            Description = "Exact graphic figure ID; omitted only when there is one candidate."
        };

        Option<FileInfo?> config = new("--config")
        {
            Description = "Explicit direct authoring config; never discovered implicitly."
        };

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Explicit workspace root used only to load YADG.md configuration."
        };

        preview.Add(source);
        preview.Add(output);
        preview.Add(id);
        preview.Add(config);
        preview.Add(workspace);

        preview.SetAction(
            parseResult =>
            {
                var selectedId = parseResult.GetValue(id);
                var configFile = parseResult.GetValue(config)?.FullName;
                var workspaceRoot = parseResult.GetValue(workspace)?.FullName;

                List<Diagnostic> configDiagnostics = new();
                var configPath = configFile ?? (workspaceRoot is null ? null : Path.Combine(workspaceRoot, "YADG.md"));

                var configValues = configPath is null
                    ? WorkspaceValues.Empty
                    : configFile is null
                        ? WorkspaceValuesParser.Parse(configPath, configDiagnostics, false, false)
                        : WorkspaceValuesParser.ParseUtilityConfig(configPath, "graphicsPreview", configDiagnostics);

                var previewSettings = configValues.UtilityOperation("graphicsPreview");

                if (configDiagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    PrintDiagnostics(configDiagnostics);
                    fail();
                    return;
                }

                var operationDirectory = configFile is not null
                    ? Path.GetDirectoryName(Path.GetFullPath(configFile))!
                    : workspaceRoot is not null
                        ? Path.GetFullPath(workspaceRoot)
                        : Directory.GetCurrentDirectory();

                var input = parseResult.GetValue(source)?.FullName;

                input ??= OperationString(previewSettings, "source") is { } configSource
                    ? Path.GetFullPath(Path.Combine(operationDirectory, configSource))
                    : null;

                var target = parseResult.GetValue(output)?.FullName;

                target ??= OperationString(previewSettings, "output") is { } configOutput
                    ? Path.GetFullPath(Path.Combine(operationDirectory, configOutput))
                    : null;

                selectedId ??= OperationString(previewSettings, "id");

                if (input is null || target is null)
                {
                    Console.Error.WriteLine("error YADG-GRAPHIC-CLI-001: --source and --output are required.");
                    fail();
                    return;
                }

                if (configFile is not null && workspaceRoot is not null)
                {
                    Console.Error.WriteLine("error YADG-GRAPHIC-CLI-001: --config and --workspace cannot be combined.");
                    fail();
                    return;
                }

                if (!File.Exists(input))
                {
                    Console.Error.WriteLine($"error YADG-GRAPHIC-CLI-001: Markdown source does not exist: '{input}'.");
                    fail();
                    return;
                }

                if (!Path.GetExtension(input).Equals(".md", StringComparison.OrdinalIgnoreCase)
                    || !Path.GetExtension(target).Equals(".svg", StringComparison.OrdinalIgnoreCase)
                    || target.Contains('*')
                    || target.Contains('?'))
                {
                    Console.Error.WriteLine(
                        "error YADG-GRAPHIC-CLI-001: --source must name a .md file and --output a local .svg path."
                    );

                    fail();
                    return;
                }

                List<string> protectedInputs = [input];
                WorkspaceValues values = configValues;

                if (configFile is not null)
                {
                    if (!File.Exists(configFile))
                    {
                        Console.Error.WriteLine(
                            $"error YADG-GRAPHIC-CLI-001: Config file does not exist: '{configFile}'."
                        );

                        fail();
                        return;
                    }

                    protectedInputs.Add(configFile);
                }
                else if (workspaceRoot is not null)
                {
                    var marker = Path.Combine(workspaceRoot, "YADG.md");

                    if (!File.Exists(marker))
                    {
                        Console.Error.WriteLine($"error YADG-GRAPHIC-CLI-001: Workspace config is missing: '{marker}'.");
                        fail();
                        return;
                    }

                    protectedInputs.Add(marker);
                }

                if (values.ResolvedGraphicsTheme?.SourcePath is { } themePath)
                {
                    protectedInputs.Add(themePath);
                }

                foreach (var diagnostic in configDiagnostics)
                {
                    Console.Error.WriteLine(diagnostic);
                }

                if (configDiagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    fail();
                    return;
                }

                var sourceText = File.ReadAllText(input);

                var sourceLines = sourceText.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split(
                    '\n'
                );

                var ast = Markdown.Parse(sourceText, new MarkdownPipelineBuilder().UsePipeTables().Build());
                List<GraphicFenceInfo> candidates = new();
                List<Diagnostic> metadataDiagnostics = new();

                foreach (var fence in ast.Descendants().OfType<FencedCodeBlock>())
                {
                    if (!GraphicFence.TryRead(fence, sourceLines, out var graphic, out var diagnostic, input))
                    {
                        continue;
                    }

                    if (diagnostic is not null)
                    {
                        metadataDiagnostics.Add(diagnostic);
                    }
                    else
                    {
                        candidates.Add(graphic!);
                    }
                }

                var duplicate = candidates.GroupBy(item => item.Id, StringComparer.Ordinal).FirstOrDefault(
                    group => group.Count() > 1
                );

                if (duplicate is not null)
                {
                    metadataDiagnostics.Add(
                        new(
                            "YADG-GRAPHIC-001",
                            $"Graphic figure ID '{duplicate.Key}' is not unique in the source file.",
                            true,
                            input
                        )
                    );
                }

                foreach (var diagnostic in metadataDiagnostics)
                {
                    Console.Error.WriteLine(diagnostic);
                }

                if (metadataDiagnostics.Count > 0)
                {
                    fail();
                    return;
                }

                var selected = selectedId is null
                    ? candidates.Count == 1
                        ? candidates[0]
                        : null
                    : candidates.SingleOrDefault(candidate => candidate.Id == selectedId);

                if (selected is null)
                {
                    Console.Error.WriteLine(
                        selectedId is null
                            ? $"error YADG-GRAPHIC-CLI-001: Source contains {candidates.Count} graphic fences; supply --id to select exactly one."
                            : $"error YADG-GRAPHIC-CLI-001: No graphic fence has ID '{selectedId}'."
                    );

                    fail();
                    return;
                }

                if (protectedInputs.Any(
                    path => string.Equals(
                        Path.GetFullPath(path),
                        Path.GetFullPath(target),
                        StringComparison.OrdinalIgnoreCase
                    )
                ))
                {
                    Console.Error.WriteLine(
                        "error YADG-GRAPHIC-CLI-001: --output must not overwrite --source, --config, or YADG.md."
                    );

                    fail();
                    return;
                }

                if (Directory.Exists(target))
                {
                    Console.Error.WriteLine(
                        "error YADG-GRAPHIC-CLI-001: --output must be a file path, not a directory."
                    );

                    fail();
                    return;
                }

                if (File.Exists(target) && (File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
                {
                    Console.Error.WriteLine("error YADG-GRAPHIC-CLI-001: --output cannot be a reparse point.");
                    fail();
                    return;
                }

                if (HasReparsePointInExistingPath(Path.GetDirectoryName(Path.GetFullPath(target))!))
                {
                    Console.Error.WriteLine(
                        "error YADG-GRAPHIC-CLI-001: --output cannot traverse a reparse point in its parent path."
                    );

                    fail();
                    return;
                }

                OperationCancellation.Checkpoint("graphics-preview-render");

                var graphicsTheme = values.ResolvedGraphicsTheme ?? GraphicTheme.BuiltIn("light");

                var result = GraphicsRenderer.RenderResolved(
                    selected.Body,
                    selected.Id,
                    input,
                    selected.OpeningLine,
                    graphicsTheme
                );

                foreach (var diagnostic in result.Diagnostics)
                {
                    Console.Error.WriteLine(diagnostic);
                }

                if (!result.IsValid)
                {
                    fail();
                    return;
                }

                OperationCancellation.Checkpoint("graphics-preview-commit");

                var directory = Path.GetDirectoryName(Path.GetFullPath(target))!;

                Directory.CreateDirectory(directory);

                var staging = Path.Combine(directory, ".yadg-graphics-" + Guid.NewGuid().ToString("N") + ".tmp");

                try
                {
                    File.WriteAllText(staging, result.Svg!, new System.Text.UTF8Encoding(false));
                    OperationCancellation.Checkpoint("graphics-preview-replace");
                    File.Move(staging, target, true);
                }
                finally
                {
                    if (File.Exists(staging))
                    {
                        try
                        {
                            File.Delete(staging);
                        }
                        catch
                        {
                        }
                    }
                }

                Console.WriteLine(
                    $"graphics preview: rendered '{selected.Id}' to {target} ({result.Dimensions!.Width.ToString(
                        System.Globalization.CultureInfo.InvariantCulture
                    )} x {result.Dimensions.Height.ToString(System.Globalization.CultureInfo.InvariantCulture)})"
                );
            }
        );

        command.Add(preview);
        return command;
    }

    private static bool HasReparsePointInExistingPath(string path)
    {
        for (var current = new DirectoryInfo(path); current is not null; current = current.Parent)
        {
            if (!current.Exists)
            {
                continue;
            }

            try
            {
                if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    return true;
                }
            }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }

        return false;
    }

    // Developer diagnostic for real Ctrl+C verification (M0021 A3). It uses the production handler and the named checkpoint only.
    internal const string CancellationReadyMarker = "READY_FOR_CANCELLATION";
    internal const string CancellationBoundary = "debug-cancellation";
    internal static readonly TimeSpan CancellationWait = TimeSpan.FromSeconds(60);
    internal static readonly TimeSpan CancellationPoll = TimeSpan.FromMilliseconds(50);

    private static Command CreateDebugCommand(Action fail)
    {
        Command command = new("debug", "Developer and troubleshooting diagnostics; not part of document authoring.");

        Command cancellation = new(
            "cancellation",
            "Wait for Ctrl+C at a safe checkpoint: exits 130 when acknowledged, 2 after 60 seconds without an interruption."
        );

        cancellation.SetAction(
            _ =>
            {
                Console.Error.WriteLine(CancellationReadyMarker);
                Console.Error.Flush();
                WaitForCancellation(CancellationWait, CancellationPoll, fail);
            }
        );

        command.Add(cancellation);
        return command;
    }

    internal static void WaitForCancellation(
        TimeSpan wait,
        TimeSpan poll,
        Action fail
    )
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();

        while (true)
        {
            // Throws OperationCancelledException once a request is acknowledged; Main maps that to exit 130.
            OperationCancellation.Checkpoint(CancellationBoundary);

            if (clock.Elapsed >= wait)
            {
                break;
            }

            System.Threading.Thread.Sleep(poll);
        }

        // The timeout boundary was checked above, so a request that arrived before the deadline is not reported as a timeout.
        Console.Error.WriteLine(
            $"error YADG-DEBUG-001: no interruption was acknowledged within {wait.TotalSeconds:0} seconds at checkpoint '{CancellationBoundary}'."
        );

        fail();
    }

    private static Command CreateCheckCommand(Action fail)
    {
        Command command = new("check", "Validate one YADG workspace; --yolo enables explicit best-effort recoveries.");

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        Option<FileInfo?> config = new("--config")
        {
            Description = "Explicit schema-v2 JSON workspace configuration file."
        };

        Option<bool> list = new("--list")
        {
            Description = "List discovered sources, templates, and references."
        };

        Option<bool> yolo = new("--yolo")
        {
            Description = "Explicit best-effort authoring with visible, deterministic degradations."
        };

        command.Add(workspace);
        command.Add(config);
        command.Add(list);
        command.Add(yolo);

        command.SetAction(
            parseResult =>
            {
                var path = parseResult.GetValue(workspace);
                var configFile = parseResult.GetValue(config);

                if (path is not null && configFile is not null)
                {
                    Console.Error.WriteLine("error YADG-CLI-002: --workspace and --config are mutually exclusive.");
                    Usage();
                    return;
                }

                var yoloExplicit = parseResult.GetResult(yolo)?.Implicit == false;

                var root = Path.GetFullPath(
                    configFile?.DirectoryName ?? path?.FullName ?? Directory.GetCurrentDirectory()
                );

                var configPath = configFile?.FullName ?? Path.Combine(root, "YADG.md");
                List<Diagnostic> selectionDiagnostics = new();

                var selectionValues = configFile is null
                    ? WorkspaceValuesParser.Parse(configPath, selectionDiagnostics, true, true)
                    : WorkspaceValuesParser.ParseDirectConfig(configPath, selectionDiagnostics, true, true);

                var documentSettings = selectionValues.Operation("document", "check");
                var presentationSettings = selectionValues.Operation("presentation", "check");

                var requestedDocumentYolo = yoloExplicit
                    ? parseResult.GetValue(yolo)
                    : OperationBoolean(documentSettings, "yolo") ?? selectionValues.DefaultYolo;

                var requestedPresentationYolo = yoloExplicit
                    ? parseResult.GetValue(yolo)
                    : OperationBoolean(presentationSettings, "yolo") ?? selectionValues.DefaultYolo;

                var documents = configFile is null
                    ? WorkspaceLoader.LoadDocument(root, requestedDocumentYolo)
                    : WorkspaceLoader.LoadConfig(
                        configFile.FullName,
                        requestedDocumentYolo,
                        includeDocuments: true,
                        includePresentations: false
                    );

                var presentations = configFile is null
                    ? WorkspaceLoader.LoadPresentation(root, requestedPresentationYolo)
                    : WorkspaceLoader.LoadConfig(
                        configFile.FullName,
                        requestedPresentationYolo,
                        includeDocuments: false,
                        includePresentations: true
                    );

                var documentYolo = yoloExplicit
                    ? parseResult.GetValue(yolo)
                    : OperationBoolean(documentSettings, "yolo") ?? documents.Values.DefaultYolo;

                var presentationYolo = yoloExplicit
                    ? parseResult.GetValue(yolo)
                    : OperationBoolean(presentationSettings, "yolo") ?? presentations.Values.DefaultYolo;

                var documentValidation = ValidateTemplates(documents, documentYolo);
                var presentationDiagnostics = ValidatePresentations(presentations, presentationYolo);

                var diagnostics = documents.Diagnostics
                    .Concat(presentations.Diagnostics)
                    .Concat(
                        documentValidation.Diagnostics
                    )
                    .Concat(
                        presentationDiagnostics
                    )
                    .ToArray();

                if (parseResult.GetValue(list))
                {
                    PrintInventory(documents);
                    PrintInventory(presentations);
                }

                PrintDiagnostics(diagnostics, root);

                var refs = documents.Documents.Sum(
                    item => item.Document.References.Count + item.Document.Tables.Count + item.Document.Figures.Count
                );

                var documentCount = documents.Documents.Count;
                var presentationCount = presentations.Presentations.Count;

                if (!diagnostics.Any(diagnostic => diagnostic.IsError)
                    && documentCount == 0
                    && presentationCount == 0)
                {
                    Console.Error.WriteLine(
                        "error YADG-WS-003: Workspace declares no document or presentation artifacts."
                    );

                    fail();
                    return;
                }

                if (diagnostics.Any(d => d.IsError))
                {
                    Console.Error.WriteLine(
                        $"check: invalid ({documents.Sources.Count} source(s), {documents.Templates.Count} template(s), {presentationCount} presentation(s), {refs} reference(s))"
                    );

                    fail();
                    return;
                }

                if (documentYolo
                    && documentValidation.UsableTemplates == 0
                    && presentationCount == 0)
                {
                    Console.Error.WriteLine(
                        "error YADG-YOLO-OUTPUT-001: No usable template remains for a useful build."
                    );

                    fail();
                    return;
                }

                var degradeCount = diagnostics.Count(d => d.IsDegradation);

                Console.WriteLine(
                    $"check: valid ({documents.Sources.Count} DOCX source(s), {documents.Templates.Count} DOCX template(s), {presentationCount} presentation(s), {refs} reference(s)){((
                        documentYolo || presentationYolo
                    )
                        ? $"; degradations={degradeCount}"
                        : "")}"
                );
            }
        );

        return command;
    }

    private static Command CreateBuildCommand(Action fail)
    {
        Command command = new(
            "build",
            "Build authored DOCX templates; --yolo enables explicit best-effort presentation recoveries."
        );

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        Option<FileInfo?> config = new("--config")
        {
            Description = "Explicit schema-v2 JSON workspace configuration file."
        };

        Option<bool> yolo = new("--yolo")
        {
            Description = "Explicit best-effort authoring with visible, deterministic degradations."
        };

        command.Add(workspace);
        command.Add(config);
        command.Add(yolo);

        command.SetAction(
            parseResult =>
            {
                var path = parseResult.GetValue(workspace);
                var configFile = parseResult.GetValue(config);

                if (path is not null && configFile is not null)
                {
                    Console.Error.WriteLine("error YADG-CLI-002: --workspace and --config are mutually exclusive.");
                    Usage();
                    return;
                }

                var root = Path.GetFullPath(
                    configFile?.DirectoryName ?? path?.FullName ?? Directory.GetCurrentDirectory()
                );

                var marker = configFile?.FullName ?? Path.Combine(root, "YADG.md");
                var yoloExplicit = parseResult.GetResult(yolo)?.Implicit == false;
                List<Diagnostic> documentSettingsDiagnostics = new();

                var documentSettingsValues = configFile is null
                    ? WorkspaceValuesParser.Parse(marker, documentSettingsDiagnostics, true, false)
                    : WorkspaceValuesParser.ParseDirectConfig(marker, documentSettingsDiagnostics, true, false);

                var documentBuildSettings = documentSettingsValues.Operation("document", "build");

                var useYolo = yoloExplicit
                    ? parseResult.GetValue(yolo)
                    : OperationBoolean(documentBuildSettings, "yolo") ?? documentSettingsValues.DefaultYolo;

                var loaded = configFile is null
                    ? WorkspaceLoader.LoadDocument(root, useYolo)
                    : WorkspaceLoader.LoadConfig(
                        configFile.FullName,
                        useYolo,
                        includeDocuments: true,
                        includePresentations: false
                    );

                string? stageRoot = null;

                try
                {
                    PrintDiagnostics(loaded.Diagnostics, loaded.Root);

                    if (loaded.Diagnostics.Any(d => d.IsError))
                    {
                        fail();
                        return;
                    }

                    stageRoot = Path.Combine(loaded.Root, ".yadg-build-stage-" + Guid.NewGuid().ToString("N"));

                    var stageOutput = Path.Combine(stageRoot, "YadgPreWords");
                    var output = Path.Combine(loaded.Root, "YadgPreWords");
                    int written = 0;
                    var degradationCount = loaded.Diagnostics.Count(d => d.IsDegradation);

                    if (loaded.Documents.Count > 0)
                    {
                        Directory.CreateDirectory(stageOutput);

                        foreach (var artifact in loaded.Documents)
                        {
                            OperationCancellation.Checkpoint("docx-template");

                            var template = artifact.TemplatePath;

                            TemplateAnalysis analysis;

                            try
                            {
                                analysis = WordAuthoring.Analyze(
                                    template,
                                    artifact.Document,
                                    loaded.Values.Values,
                                    useYolo
                                );
                            }
                            catch (Exception ex)
                            {
                                var recoverable = IsRecoverableTemplateFailure(ex);

                                if (useYolo && recoverable)
                                {
                                    Console.Error.WriteLine(
                                        $"degradation YADG-YOLO-TEMPLATE-001 {Path.GetRelativePath(
                                            loaded.Root,
                                            template
                                        )}: file-local access failure; fallback: skip this template. Reason: {ex.Message}"
                                    );

                                    degradationCount++;
                                    continue;
                                }

                                PrintDiagnostics(
                                    new[] {
                                        new Diagnostic(
                                            "YADG-WORD-OPEN",
                                            $"Template inspection failed; no template skip was applied. Reason: {ex.Message}",
                                            true,
                                            template
                                        )
                                    },
                                    loaded.Root
                                );

                                fail();
                                return;
                            }

                            PrintDiagnostics(analysis.Diagnostics, loaded.Root);

                            if (analysis.Diagnostics.Any(d => d.IsError))
                            {
                                fail();
                                return;
                            }

                            degradationCount += analysis.Diagnostics.Count(d => d.IsDegradation);

                            foreach (var authorDiagnostic in WordAuthoring.Author(
                                template,
                                Path.Combine(stageOutput, artifact.Declaration.Output),
                                artifact.Document,
                                loaded.Values.Values,
                                useYolo
                            ))
                            {
                                Console.Error.WriteLine(authorDiagnostic.ToString());
                            }

                            written++;
                        }

                        if (written == 0)
                        {
                            Console.Error.WriteLine(
                                "error YADG-BUILD-001: No requested DOCX template produced an authored output."
                            );

                            fail();
                            return;
                        }

                        OperationCancellation.Checkpoint("docx-commit");
                        CommitPreWordOutputs(stageOutput, output);

                        Console.WriteLine(
                            $"build: wrote {written} DOCX template output(s) to {output}{(useYolo
                                ? $"; degradations={degradationCount}"
                                : "")}"
                        );
                    }

                    List<Diagnostic> presentationSettingsDiagnostics = new();

                    var presentationSettingsValues = configFile is null
                        ? WorkspaceValuesParser.Parse(marker, presentationSettingsDiagnostics, false, true)
                        : WorkspaceValuesParser.ParseDirectConfig(marker, presentationSettingsDiagnostics, false, true);

                    var presentationBuildSettings = presentationSettingsValues.Operation("presentation", "build");

                    var presentationYolo = yoloExplicit
                        ? parseResult.GetValue(yolo)
                        : OperationBoolean(presentationBuildSettings, "yolo") ?? presentationSettingsValues.DefaultYolo;

                    var presentationWorkspace = configFile is null
                        ? WorkspaceLoader.LoadPresentation(root, presentationYolo)
                        : WorkspaceLoader.LoadConfig(
                            configFile.FullName,
                            presentationYolo,
                            includeDocuments: false,
                            includePresentations: true
                        );

                    PrintDiagnostics(presentationSettingsDiagnostics.Concat(presentationWorkspace.Diagnostics), root);

                    if (presentationSettingsDiagnostics.Concat(presentationWorkspace.Diagnostics).Any(
                        diagnostic => diagnostic.IsError
                    ))
                    {
                        fail();
                        return;
                    }

                    if (loaded.Documents.Count == 0 && presentationWorkspace.Presentations.Count == 0)
                    {
                        Console.Error.WriteLine(
                            "error YADG-WS-003: Workspace declares no document or presentation artifacts."
                        );

                        fail();
                        return;
                    }

                    if (presentationWorkspace.Presentations.Count > 0)
                    {
                        if (!BuildConfiguredPresentations(
                            presentationWorkspace,
                            stageRoot,
                            presentationYolo,
                            out var presentationError
                        ))
                        {
                            PrintDiagnostics(presentationError, loaded.Root);
                            fail();
                            return;
                        }

                        var degradations = presentationError.Count(diagnostic => diagnostic.IsDegradation);

                        Console.WriteLine(
                            $"build: wrote {presentationWorkspace.Presentations.Count} presentation(s) to {Path.Combine(
                                presentationWorkspace.Root,
                                "YadgPresentations"
                            )}{(presentationYolo ? $"; degradations={degradations}" : "")}"
                        );
                    }
                }
                catch (Exception ex) when (ex is not OperationCancelledException)
                {
                    Console.Error.WriteLine(
                        new Diagnostic(
                            "YADG-BUILD-001",
                            $"Unable to author workspace output: {ex.Message}",
                            true,
                            loaded.Root
                        )
                    );

                    fail();
                }
                finally
                {
                    if (stageRoot is not null && Directory.Exists(stageRoot))
                    {
                        try
                        {
                            Directory.Delete(stageRoot, true);
                        }
                        catch
                        {
                        }
                    }
                }
            }
        );

        return command;
    }

    private static Command CreatePublishCommand(Action fail)
    {
        Command command = new(
            "publish",
            "Copy declared finalized DOCX, PDF and PPTX artifacts to delivery destinations."
        );

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        Option<string?> publishPath = new("--publish-path")
        {
            Description = "Delivery directory; overrides configured domain publication paths."
        };

        Option<FileInfo?> config = new("--config")
        {
            Description = "Explicit schema-v2 JSON configuration file."
        };

        command.Add(workspace);
        command.Add(publishPath);
        command.Add(config);

        command.SetAction(
            parseResult =>
            {
                var path = parseResult.GetValue(workspace);
                var destination = parseResult.GetValue(publishPath);
                var configFile = parseResult.GetValue(config);

                if (path is not null && configFile is not null)
                {
                    Console.Error.WriteLine("error YADG-CLI-002: --workspace and --config are mutually exclusive.");
                    Usage();
                    return;
                }

                var root = Path.GetFullPath(
                    configFile is null
                        ? path?.FullName ?? Directory.GetCurrentDirectory()
                        : configFile.DirectoryName ?? Directory.GetCurrentDirectory()
                );

                List<Diagnostic> diagnostics = new();
                var marker = configFile?.FullName ?? Path.Combine(root, "YADG.md");

                if (!File.Exists(marker))
                {
                    diagnostics.Add(
                        new(
                            "YADG-PUBLISH-009",
                            $"Missing configuration needed to read publication declarations: '{marker}'.",
                            true,
                            marker
                        )
                    );
                }

                var publication = WorkspaceValuesParser.ParsePublicationConfig(
                    marker,
                    diagnostics,
                    direct: configFile is not null
                );

                if (diagnostics.Any(d => d.IsError))
                {
                    PrintDiagnostics(diagnostics, root);
                    fail();
                    return;
                }

                int count = 0;
                bool attempted = false;
                PublishResult? result = null;

                if (publication.Documents.Count > 0)
                {
                    attempted = true;

                    var settings = publication.Operations.GetValueOrDefault("document.publish");
                    var selectedId = OperationString(settings, "id");
                    var all = OperationBoolean(settings, "all") == true;
                    var artifacts = publication.Documents;
                    var output = OperationString(settings, "output");

                    if (output is not null)
                    {
                        if (all
                            || selectedId is null && artifacts.Count != 1
                            || Path.GetFileName(output) != output
                            || !Path.GetExtension(output).Equals(".docx", StringComparison.OrdinalIgnoreCase))
                        {
                            Console.Error.WriteLine(
                                "error YADG-CONFIG-021: document.publish.output requires one selected DOCX artifact and a .docx basename."
                            );

                            fail();
                            return;
                        }

                        selectedId ??= artifacts[0].Id;

                        if (artifacts.Any(
                            item => item.Id != selectedId
                                && item.Output.Equals(output, StringComparison.OrdinalIgnoreCase)
                        ))
                        {
                            Console.Error.WriteLine(
                                "error YADG-CONFIG-021: document.publish.output conflicts with another declared basename."
                            );

                            fail();
                            return;
                        }

                        artifacts = artifacts.Select(
                            item => item.Id == selectedId ? item with { Output = output } : item
                        ).ToArray();
                    }

                    var publishTo = destination ?? OperationString(settings, "path") ?? publication.DocumentPath;

                    result = Publisher.PublishConfigured(
                        root,
                        publishTo,
                        null,
                        artifacts,
                        Array.Empty<PresentationDeclaration>(),
                        true,
                        false,
                        all ? null : selectedId
                    );

                    PrintDiagnostics(result.Diagnostics, root);

                    if (!result.Success)
                    {
                        fail();
                        return;
                    }

                    count += result.PublishedCount;
                }

                if (publication.Presentations.Count > 0)
                {
                    attempted = true;

                    var settings = publication.Operations.GetValueOrDefault("presentation.publish");
                    var selectedId = OperationString(settings, "id");
                    var all = OperationBoolean(settings, "all") == true;
                    var artifacts = publication.Presentations;
                    var output = OperationString(settings, "output");

                    if (output is not null)
                    {
                        if (all
                            || selectedId is null && artifacts.Count != 1
                            || Path.GetFileName(output) != output
                            || !Path.GetExtension(output).Equals(".pptx", StringComparison.OrdinalIgnoreCase))
                        {
                            Console.Error.WriteLine(
                                "error YADG-CONFIG-021: presentation.publish.output requires one selected PPTX artifact and a .pptx basename."
                            );

                            fail();
                            return;
                        }

                        selectedId ??= artifacts[0].Id;

                        if (artifacts.Any(
                            item => item.Id != selectedId
                                && item.Output.Equals(output, StringComparison.OrdinalIgnoreCase)
                        ))
                        {
                            Console.Error.WriteLine(
                                "error YADG-CONFIG-021: presentation.publish.output conflicts with another declared basename."
                            );

                            fail();
                            return;
                        }

                        artifacts = artifacts.Select(
                            item => item.Id == selectedId ? item with { Output = output } : item
                        ).ToArray();
                    }

                    var publishTo = destination ?? OperationString(settings, "path") ?? publication.PresentationPath;

                    result = Publisher.PublishConfigured(
                        root,
                        publishTo,
                        null,
                        Array.Empty<WorkspaceArtifact>(),
                        artifacts,
                        false,
                        true,
                        null,
                        all ? null : selectedId
                    );

                    PrintDiagnostics(result.Diagnostics, root);

                    if (!result.Success)
                    {
                        fail();
                        return;
                    }

                    count += result.PublishedCount;
                }

                if (!attempted)
                {
                    Console.Error.WriteLine(
                        "error YADG-PUBLISH-015: No declared artifacts were configured for publication."
                    );

                    fail();
                    return;
                }

                Console.WriteLine(
                    $"publish: copied {count} declared finalized artifact(s)"
                );
            }
        );

        return command;
    }

    private static Command CreateDomainPublishCommand(string domain, Action fail)
    {
        var includeDocuments = domain == "document";

        Command command = new(
            "publish",
            $"Publish declared finalized {domain} artifacts without authoring or rendering."
        );

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        Option<FileInfo?> config = new("--config")
        {
            Description = "Explicit schema-v2 JSON workspace config."
        };

        Option<string?> destination = new("--publish-path")
        {
            Description = "Delivery directory; overrides the configured publication path."
        };

        Option<string?> output = new("--output")
        {
            Description = "Consume an invocation-local artifact basename for one selected declaration."
        };

        Option<string?> id = new("--id")
        {
            Description = $"Select one configured {domain} artifact."
        };

        Option<bool> all = new("--all")
        {
            Description = $"Select every configured {domain} artifact."
        };

        command.Add(workspace);
        command.Add(config);
        command.Add(destination);
        command.Add(output);
        command.Add(id);
        command.Add(all);

        command.SetAction(
            result =>
            {
                var workspaceRoot = result.GetValue(workspace);
                var configFile = result.GetValue(config);
                var selectedId = result.GetValue(id);

                if (workspaceRoot is not null && configFile is not null
                    || selectedId is not null && result.GetValue(all))
                {
                    Console.Error.WriteLine(
                        "error YADG-CLI-002: workspace/config locators and id/all selections are mutually exclusive."
                    );

                    Usage();
                    return;
                }

                var root = Path.GetFullPath(
                    configFile is null
                        ? workspaceRoot?.FullName ?? Directory.GetCurrentDirectory()
                        : configFile.DirectoryName ?? Directory.GetCurrentDirectory()
                );

                var configPath = configFile?.FullName ?? Path.Combine(root, "YADG.md");
                List<Diagnostic> diagnostics = new();

                if (!File.Exists(configPath))
                    diagnostics.Add(
                        new("YADG-PUBLISH-009", $"Missing configuration file '{configPath}'.", true, configPath)
                    );

                var parsed = WorkspaceValuesParser.ParsePublicationConfig(
                    configPath,
                    diagnostics,
                    includeDocuments,
                    !includeDocuments,
                    direct: configFile is not null
                );

                if (diagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    PrintDiagnostics(diagnostics, root);
                    fail();
                    return;
                }

                var operation = parsed.Operations.GetValueOrDefault($"{domain}.publish");

                string? ConfigString(string name) =>
                    operation.ValueKind == System.Text.Json.JsonValueKind.Object
                        && operation.TryGetProperty(name, out var item)
                        && item.ValueKind == System.Text.Json.JsonValueKind.String
                        ? item.GetString()
                        : null;

                bool? ConfigBool(string name) =>
                    operation.ValueKind == System.Text.Json.JsonValueKind.Object
                        && operation.TryGetProperty(name, out var item)
                        && item.ValueKind is System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False
                        ? item.GetBoolean()
                        : null;

                var idExplicit = result.GetResult(id)?.Implicit == false;
                var allExplicit = result.GetResult(all)?.Implicit == false;

                if (!idExplicit)
                    selectedId ??= ConfigString("id");

                var useAll = allExplicit ? result.GetValue(all) : ConfigBool("all") == true;

                if (allExplicit && useAll)
                    selectedId = null;

                if (idExplicit)
                    useAll = false;

                var configuredPath = ConfigString("path") ?? (includeDocuments
                    ? parsed.DocumentPath
                    : parsed.PresentationPath);

                var publishPath = result.GetValue(destination) ?? configuredPath;
                var outputOverride = result.GetValue(output) ?? ConfigString("output");

                if (outputOverride is not null)
                {
                    var extension = includeDocuments ? ".docx" : ".pptx";

                    if (useAll
                        || selectedId is null
                            && (includeDocuments ? parsed.Documents.Count : parsed.Presentations.Count) != 1
                        || Path.GetFileName(outputOverride) != outputOverride
                        || !Path.GetExtension(outputOverride).Equals(extension, StringComparison.OrdinalIgnoreCase))
                    {
                        Console.Error.WriteLine(
                            $"error YADG-CLI-002: --output requires one selected {domain} artifact and a {extension} basename."
                        );

                        Usage();
                        return;
                    }

                    if (includeDocuments)
                    {
                        if (selectedId is not null && !parsed.Documents.Any(item => item.Id == selectedId))
                        {
                            Console.Error.WriteLine(
                                $"error YADG-DOC-SELECT-001: No configured document artifact has ID '{selectedId}'."
                            );

                            fail();
                            return;
                        }

                        if (parsed.Documents.Any(
                            item => item.Id != selectedId
                                && item.Output.Equals(outputOverride, StringComparison.OrdinalIgnoreCase)
                        ))
                        {
                            Console.Error.WriteLine(
                                "error YADG-CLI-002: --output conflicts with another declared basename."
                            );

                            fail();
                            return;
                        }

                        parsed = (parsed.Documents.Select(
                            item => item.Id == selectedId ? item with { Output = outputOverride } : item
                        ).ToArray(), parsed.Presentations, parsed.DocumentPath, parsed.PresentationPath, parsed.DefaultYolo, parsed.DefaultVerbose, parsed.Operations);
                    }
                    else
                    {
                        if (selectedId is not null && !parsed.Presentations.Any(item => item.Id == selectedId))
                        {
                            Console.Error.WriteLine(
                                $"error YADG-PPT-SELECT-001: No configured presentation has ID '{selectedId}'."
                            );

                            fail();
                            return;
                        }

                        if (parsed.Presentations.Any(
                            item => item.Id != selectedId
                                && item.Output.Equals(outputOverride, StringComparison.OrdinalIgnoreCase)
                        ))
                        {
                            Console.Error.WriteLine(
                                "error YADG-CLI-002: --output conflicts with another declared basename."
                            );

                            fail();
                            return;
                        }

                        parsed = (parsed.Documents, parsed.Presentations.Select(
                            item => item.Id == selectedId ? item with { Output = outputOverride } : item
                        ).ToArray(), parsed.DocumentPath, parsed.PresentationPath, parsed.DefaultYolo, parsed.DefaultVerbose, parsed.Operations);
                    }

                    if (selectedId is null)
                        selectedId = includeDocuments ? parsed.Documents.Single().Id : parsed.Presentations.Single().Id;
                }

                var published = Publisher.PublishConfigured(
                    root,
                    publishPath,
                    null,
                    parsed.Documents,
                    parsed.Presentations,
                    includeDocuments,
                    !includeDocuments,
                    includeDocuments && !useAll ? selectedId : null,
                    !includeDocuments && !useAll ? selectedId : null
                );

                PrintDiagnostics(published.Diagnostics, root);

                if (!published.Success)
                {
                    fail();
                    return;
                }

                Console.WriteLine(
                    $"{domain} publish: copied {published.PublishedCount} finalized artifact(s) to {published.Destination}"
                );
            }
        );

        return command;
    }

    private static Command CreatePresentationCommand(Action fail)
    {
        Command command = new(
            "presentation",
            "Validate or build an editable PowerPoint presentation without workspace configuration."
        );

        Command check = new("check", "Validate explicit Markdown sources against one PowerPoint template.");
        var checkTemplate = RepeatedOption("--template", "PowerPoint .pptx template path.");
        var checkSource = RepeatedOption("--source", "Markdown slide source path; repeat to preserve source order.");
        var checkOutput = RepeatedOption("--output", "Not valid with presentation check.");

        Option<FileInfo?> checkConfig = new("--config")
        {
            Description = "Explicit schema-v2 JSON workspace or direct authoring config."
        };

        Option<bool> checkYolo = new("--yolo")
        {
            Description = "Enable only the documented authoring recoveries for this invocation."
        };

        Option<string?> checkId = new("--id")
        {
            Description = "Validate one configured presentation by ID."
        };

        Option<DirectoryInfo?> checkWorkspace = new("--workspace")
        {
            Description = "Workspace root for configured presentations; defaults to the current directory."
        };

        Option<bool> checkAll = new("--all")
        {
            Description = "Check every configured presentation in the workspace."
        };

        check.Add(checkTemplate);
        check.Add(checkSource);
        check.Add(checkOutput);
        check.Add(checkConfig);
        check.Add(checkYolo);
        check.Add(checkId);
        check.Add(checkWorkspace);
        check.Add(checkAll);

        check.SetAction(
            result =>
            {
                var templates = result.GetValue(checkTemplate) ?? Array.Empty<string>();
                var sources = result.GetValue(checkSource) ?? Array.Empty<string>();
                var output = result.GetValue(checkOutput) ?? Array.Empty<string>();
                var id = result.GetValue(checkId);
                var all = result.GetValue(checkAll);
                var configFile = result.GetValue(checkConfig);
                var workspacePath = result.GetValue(checkWorkspace)?.FullName;

                if (configFile is not null && workspacePath is not null)
                {
                    Console.Error.WriteLine("error YADG-PPT-CLI-006: --workspace and --config are mutually exclusive.");
                    Usage();
                    return;
                }

                var configPath = configFile?.FullName ?? (workspacePath is null
                    ? null
                    : Path.Combine(workspacePath, "YADG.md"));

                List<Diagnostic> settingsDiagnostics = new();

                var settingsValues = configPath is null
                    ? WorkspaceValues.Empty
                    : configFile is null
                        ? WorkspaceValuesParser.Parse(configPath, settingsDiagnostics, false, true)
                        : WorkspaceValuesParser.ParseDirectConfig(configPath, settingsDiagnostics, false, true);

                var settings = settingsValues.Operation("presentation", "check");
                var idExplicit = result.GetResult(checkId)?.Implicit == false;
                var allExplicit = result.GetResult(checkAll)?.Implicit == false;

                if (idExplicit
                    && allExplicit
                    && id is not null
                    && all)
                {
                    Console.Error.WriteLine("error YADG-PPT-CLI-006: --id and --all cannot be combined.");
                    Usage();
                    return;
                }

                if (!idExplicit)
                    id ??= OperationString(settings, "id");

                if (!allExplicit)
                    all = OperationBoolean(settings, "all") == true
                        || (
                            templates.Length == 0
                            && sources.Length == 0
                            && configPath is not null
                            && settingsValues.Presentations.Count > 0
                        );

                if (allExplicit && all)
                    id = null;

                if (idExplicit)
                    all = false;

                var effectiveYolo = result.GetResult(checkYolo)?.Implicit == false
                    ? result.GetValue(checkYolo)
                    : OperationBoolean(settings, "yolo") ?? settingsValues.DefaultYolo;

                var invocationRoot = Path.GetFullPath(
                    configFile?.DirectoryName ?? workspacePath ?? Directory.GetCurrentDirectory()
                );

                var templateOverride = templates.Length == 0
                    ? OperationString(settings, "template")
                    : Path.GetRelativePath(invocationRoot, Path.GetFullPath(templates[0]));

                var sourcesOverride = sources.Length == 0
                    ? OperationStrings(settings, "sources")
                    : sources.Select(source => Path.GetRelativePath(invocationRoot, Path.GetFullPath(source))).ToArray();

                if (templates.Length > 1
                    || (templateOverride is not null || sourcesOverride is not null)
                        && all)
                {
                    Console.Error.WriteLine(
                        "error YADG-PPT-CLI-006: template/source overrides require one selected presentation."
                    );

                    Usage();
                    return;
                }

                if ((templateOverride is not null || sourcesOverride is not null)
                    && id is null
                    && settingsValues.Presentations.Count > 0)
                {
                    if (settingsValues.Presentations.Count != 1)
                    {
                        Console.Error.WriteLine(
                            "error YADG-PPT-CLI-006: template/source overrides require --id when multiple presentations are declared."
                        );

                        Usage();
                        return;
                    }

                    id = settingsValues.Presentations[0].Id;
                }

                if (configFile is not null
                    && templates.Length == 0
                    && sources.Length == 0
                    && settingsValues.Presentations.Count == 0)
                {
                    var directSettings = settingsValues.Operation("presentation", "check");

                    if (directSettings is not null
                        && (
                            OperationString(directSettings, "template") is not null
                            || OperationStrings(directSettings, "sources") is not null
                        ))
                    {
                        var baseDirectory = configFile.DirectoryName ?? Directory.GetCurrentDirectory();

                        templates = OperationString(directSettings, "template") is { } templateSetting
                            ? [Path.GetFullPath(Path.Combine(baseDirectory, templateSetting))]
                            : Array.Empty<string>();

                        sources = OperationStrings(directSettings, "sources")?.Select(
                            path => Path.GetFullPath(Path.Combine(baseDirectory, path))
                        ).ToArray()
                            ?? Array.Empty<string>();

                        var directAnalysis = AnalyzeDirectPresentation(
                            templates,
                            sources,
                            settingsValues,
                            effectiveYolo
                        );

                        PrintDiagnostics(settingsDiagnostics.Concat(directAnalysis.Diagnostics));

                        if (!directAnalysis.IsValid || settingsDiagnostics.Any(diagnostic => diagnostic.IsError))
                        {
                            Console.Error.WriteLine("presentation check: invalid");
                            FailOrUsage(directAnalysis.Diagnostics, fail);
                            return;
                        }

                        Console.WriteLine(
                            $"presentation check: valid ({directAnalysis.Document.Slides.Count} slide(s))"
                        );

                        return;
                    }
                }

                if (all)
                {
                    if (id is not null
                        || templates.Length > 0
                        || sources.Length > 0
                        || output.Length > 0
                        || result.GetValue(checkWorkspace) is not null && result.GetValue(checkConfig) is not null)
                    {
                        Console.Error.WriteLine(
                            "error YADG-PPT-CLI-006: --all cannot be combined with --id or direct authoring options."
                        );

                        Usage();
                        return;
                    }

                    var root = Path.GetFullPath(
                        configFile?.DirectoryName ?? result.GetValue(checkWorkspace)?.FullName ?? Directory.GetCurrentDirectory()
                    );

                    var loaded = configFile is null
                        ? WorkspaceLoader.LoadPresentation(root, effectiveYolo)
                        : WorkspaceLoader.LoadConfig(configFile.FullName, effectiveYolo, false, true);

                    var diagnostics = settingsDiagnostics.Concat(loaded.Diagnostics).Concat(
                        ValidatePresentations(loaded, effectiveYolo)
                    ).ToArray();

                    PrintDiagnostics(diagnostics, root);

                    if (diagnostics.Any(diagnostic => diagnostic.IsError))
                    {
                        Console.Error.WriteLine("presentation check: invalid");
                        fail();
                        return;
                    }

                    Console.WriteLine($"presentation check: valid ({loaded.Presentations.Count} artifact(s))");
                    return;
                }

                if (id is not null)
                {
                    if (output.Length > 0
                        || result.GetValue(checkWorkspace) is not null && result.GetValue(checkConfig) is not null)
                    {
                        Console.Error.WriteLine(
                            "error YADG-PPT-CLI-006: configured selection cannot be combined with direct inputs or conflicting workspace/config locators."
                        );

                        Usage();
                        return;
                    }

                    OperationCancellation.Checkpoint("selected-presentation-check");

                    var selected = AnalyzeSelectedPresentation(
                        id,
                        result.GetValue(checkWorkspace)?.FullName,
                        effectiveYolo,
                        configFile?.FullName,
                        templateOverride,
                        sourcesOverride
                    );

                    PrintDiagnostics(selected.Diagnostics);

                    if (!selected.IsValid)
                    {
                        Console.Error.WriteLine("presentation check: invalid");
                        FailOrUsage(selected.Diagnostics, fail);
                        return;
                    }

                    Console.WriteLine(
                        $"presentation check: valid ({selected.Document.Slides.Count} slide(s)){(result.GetValue(
                            checkYolo
                        )
                            ? $"; degradations={selected.Diagnostics.Count(diagnostic => diagnostic.IsDegradation)}"
                            : "")}"
                    );

                    return;
                }

                if (workspacePath is not null
                    || configFile is not null
                        && templates.Length == 0
                        && sources.Length == 0)
                {
                    Console.Error.WriteLine(
                        "error YADG-PPT-CLI-006: configured presentation selection could not be resolved."
                    );

                    Usage();
                    return;
                }

                if (output.Length > 0)
                {
                    Console.Error.WriteLine("error YADG-PPT-CLI-001: presentation check does not accept --output.");
                    Usage();
                    return;
                }

                OperationCancellation.Checkpoint("presentation-check");

                var values = LoadDirectConfig(result.GetValue(checkConfig)?.FullName, out var configDiagnostics);
                var analysis = AnalyzeDirectPresentation(templates, sources, values, result.GetValue(checkYolo));

                PrintDiagnostics(configDiagnostics.Concat(analysis.Diagnostics));

                if (!analysis.IsValid || configDiagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    Console.Error.WriteLine("presentation check: invalid");
                    FailOrUsage(analysis.Diagnostics, fail);
                    return;
                }

                Console.WriteLine(
                    $"presentation check: valid ({analysis.Document.Slides.Count} slide(s)){(result.GetValue(checkYolo)
                        ? $"; degradations={analysis.Diagnostics.Count(diagnostic => diagnostic.IsDegradation)}"
                        : "")}"
                );
            }
        );

        Command build = new("build", "Build one editable PowerPoint deck from explicit Markdown sources.");
        var buildTemplate = RepeatedOption("--template", "PowerPoint .pptx template path.");
        var buildSource = RepeatedOption("--source", "Markdown slide source path; repeat to preserve source order.");
        var buildOutput = RepeatedOption("--output", "Explicit output .pptx path.");

        Option<FileInfo?> buildConfig = new("--config")
        {
            Description = "Explicit schema-v2 JSON config; no config is read implicitly."
        };

        Option<bool> buildYolo = new("--yolo")
        {
            Description = "Enable only the documented authoring recoveries for this invocation."
        };

        Option<string?> buildId = new("--id")
        {
            Description = "Build one configured presentation by ID."
        };

        Option<DirectoryInfo?> buildWorkspace = new("--workspace")
        {
            Description = "Workspace root for --id mode; defaults to the current directory."
        };

        Option<bool> buildAll = new("--all")
        {
            Description = "Build every configured presentation in the workspace."
        };

        build.Add(buildTemplate);
        build.Add(buildSource);
        build.Add(buildOutput);
        build.Add(buildConfig);
        build.Add(buildYolo);
        build.Add(buildId);
        build.Add(buildWorkspace);
        build.Add(buildAll);

        build.SetAction(
            result =>
            {
                var templates = result.GetValue(buildTemplate) ?? Array.Empty<string>();
                var sources = result.GetValue(buildSource) ?? Array.Empty<string>();
                var outputs = result.GetValue(buildOutput) ?? Array.Empty<string>();
                var id = result.GetValue(buildId);
                var all = result.GetValue(buildAll);
                var configFile = result.GetValue(buildConfig);
                var workspacePath = result.GetValue(buildWorkspace)?.FullName;

                if (configFile is not null && workspacePath is not null)
                {
                    Console.Error.WriteLine("error YADG-PPT-CLI-006: --workspace and --config are mutually exclusive.");
                    Usage();
                    return;
                }

                var configPath = configFile?.FullName ?? (workspacePath is null
                    ? null
                    : Path.Combine(workspacePath, "YADG.md"));

                List<Diagnostic> settingsDiagnostics = new();

                var settingsValues = configPath is null
                    ? WorkspaceValues.Empty
                    : configFile is null
                        ? WorkspaceValuesParser.Parse(configPath, settingsDiagnostics, false, true)
                        : WorkspaceValuesParser.ParseDirectConfig(configPath, settingsDiagnostics, false, true);

                var settings = settingsValues.Operation("presentation", "build");
                var idExplicit = result.GetResult(buildId)?.Implicit == false;
                var allExplicit = result.GetResult(buildAll)?.Implicit == false;

                if (idExplicit
                    && allExplicit
                    && id is not null
                    && all)
                {
                    Console.Error.WriteLine("error YADG-PPT-CLI-006: --id and --all cannot be combined.");
                    Usage();
                    return;
                }

                if (!idExplicit)
                    id ??= OperationString(settings, "id");

                if (!allExplicit)
                    all = OperationBoolean(settings, "all") == true
                        || (
                            templates.Length == 0
                            && sources.Length == 0
                            && configPath is not null
                            && settingsValues.Presentations.Count > 0
                        );

                if (allExplicit && all)
                    id = null;

                if (idExplicit)
                    all = false;

                var effectiveYolo = result.GetResult(buildYolo)?.Implicit == false
                    ? result.GetValue(buildYolo)
                    : OperationBoolean(settings, "yolo") ?? settingsValues.DefaultYolo;

                var invocationRoot = Path.GetFullPath(
                    configFile?.DirectoryName ?? workspacePath ?? Directory.GetCurrentDirectory()
                );

                var templateOverride = templates.Length == 0
                    ? OperationString(settings, "template")
                    : Path.GetRelativePath(invocationRoot, Path.GetFullPath(templates[0]));

                var sourcesOverride = sources.Length == 0
                    ? OperationStrings(settings, "sources")
                    : sources.Select(source => Path.GetRelativePath(invocationRoot, Path.GetFullPath(source))).ToArray();

                if (templates.Length > 1
                    || (templateOverride is not null || sourcesOverride is not null)
                        && all
                        && settingsValues.Presentations.Count > 0)
                {
                    Console.Error.WriteLine(
                        "error YADG-PPT-CLI-006: template/source overrides require one selected presentation."
                    );

                    Usage();
                    return;
                }

                if ((templateOverride is not null || sourcesOverride is not null)
                    && id is null
                    && settingsValues.Presentations.Count > 0)
                {
                    if (settingsValues.Presentations.Count != 1)
                    {
                        Console.Error.WriteLine(
                            "error YADG-PPT-CLI-006: template/source overrides require --id when multiple presentations are declared."
                        );

                        Usage();
                        return;
                    }

                    id = settingsValues.Presentations[0].Id;
                }

                if (outputs.Length == 0 && OperationString(settings, "output") is { } configOutput)
                    outputs = [configOutput];

                bool standaloneConfigMode = false;

                if (configFile is not null
                    && templates.Length == 0
                    && sources.Length == 0
                    && settingsValues.Presentations.Count == 0)
                {
                    var directSettings = settings;

                    if (directSettings is not null
                        && (
                            OperationString(directSettings, "template") is not null
                            || OperationStrings(directSettings, "sources") is not null
                            || OperationString(directSettings, "output") is not null
                        ))
                    {
                        var baseDirectory = configFile.DirectoryName ?? Directory.GetCurrentDirectory();

                        templates = OperationString(directSettings, "template") is { } templateSetting
                            ? [Path.GetFullPath(Path.Combine(baseDirectory, templateSetting))]
                            : Array.Empty<string>();

                        sources = OperationStrings(directSettings, "sources")?.Select(
                            path => Path.GetFullPath(Path.Combine(baseDirectory, path))
                        ).ToArray()
                            ?? Array.Empty<string>();

                        if (result.GetResult(buildOutput)?.Implicit != false
                            && OperationString(directSettings, "output") is { } standaloneOutput)
                            outputs = [Path.GetFullPath(Path.Combine(baseDirectory, standaloneOutput))];

                        all = false;
                        id = null;
                        standaloneConfigMode = true;
                    }
                }

                if (all)
                {
                    if (id is not null
                        || templates.Length > 0
                        || sources.Length > 0
                        || outputs.Length > 0
                        || result.GetValue(buildWorkspace) is not null && result.GetValue(buildConfig) is not null)
                    {
                        Console.Error.WriteLine(
                            "error YADG-PPT-CLI-006: --all cannot be combined with --id or direct authoring options."
                        );

                        Usage();
                        return;
                    }

                    var root = Path.GetFullPath(
                        configFile?.DirectoryName ?? workspacePath ?? Directory.GetCurrentDirectory()
                    );

                    var loaded = configFile is null
                        ? WorkspaceLoader.LoadPresentation(root, effectiveYolo)
                        : WorkspaceLoader.LoadConfig(configFile.FullName, effectiveYolo, false, true);

                    if (loaded.Diagnostics.Any(diagnostic => diagnostic.IsError) || loaded.Presentations.Count == 0)
                    {
                        PrintDiagnostics(loaded.Diagnostics, root);
                        fail();
                        return;
                    }

                    var stage = Path.Combine(root, ".yadg-presentation-stage-" + Guid.NewGuid().ToString("N"));

                    try
                    {
                        if (!BuildConfiguredPresentations(loaded, stage, effectiveYolo, out var diagnostics))
                        {
                            PrintDiagnostics(diagnostics, root);
                            fail();
                            return;
                        }

                        PrintDiagnostics(diagnostics, root);

                        Console.WriteLine(
                            $"presentation build: wrote {loaded.Presentations.Count} artifact(s) to {Path.Combine(
                                root,
                                "YadgPresentations"
                            )}"
                        );
                    }
                    finally
                    {
                        if (Directory.Exists(stage))
                            Directory.Delete(stage, true);
                    }

                    return;
                }

                if (id is not null)
                {
                    if (outputs.Length > 1
                        || result.GetValue(buildWorkspace) is not null && result.GetValue(buildConfig) is not null)
                    {
                        Console.Error.WriteLine(
                            "error YADG-PPT-CLI-006: --id mode cannot be combined with direct --template, --source, --output, or --config options."
                        );

                        Usage();
                        return;
                    }

                    OperationCancellation.Checkpoint("selected-presentation-build");

                    string? outputOverride = outputs.SingleOrDefault();

                    if (outputOverride is not null
                        && (
                            Path.GetFileName(outputOverride) != outputOverride
                            || !Path.GetExtension(outputOverride).Equals(".pptx", StringComparison.OrdinalIgnoreCase)
                        ))
                    {
                        Console.Error.WriteLine("error YADG-PPT-CLI-003: configured --output must be a .pptx basename.");
                        fail();
                        return;
                    }

                    BuildSelectedPresentation(
                        id,
                        result.GetValue(buildWorkspace)?.FullName,
                        effectiveYolo,
                        fail,
                        outputOverride,
                        configFile?.FullName,
                        templateOverride,
                        sourcesOverride
                    );

                    return;
                }

                if (!standaloneConfigMode
                    && (
                        workspacePath is not null
                        || configFile is not null
                            && templates.Length == 0
                            && sources.Length == 0
                    ))
                {
                    Console.Error.WriteLine("error YADG-PPT-CLI-006: --workspace is valid only with --id.");
                    Usage();
                    return;
                }

                OperationCancellation.Checkpoint("presentation-build");

                var values = LoadDirectConfig(configFile?.FullName, out var configDiagnostics);
                var useYolo = effectiveYolo;
                var analysis = AnalyzeDirectPresentation(templates, sources, values, useYolo);

                if (!analysis.IsValid || configDiagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    PrintDiagnostics(configDiagnostics.Concat(analysis.Diagnostics));
                    Console.Error.WriteLine("presentation build: invalid");
                    FailOrUsage(configDiagnostics.Concat(analysis.Diagnostics), fail);
                    return;
                }

                if (outputs.Length != 1)
                {
                    Console.Error.WriteLine("error YADG-PPT-CLI-002: presentation build requires exactly one --output.");
                    Usage();
                    return;
                }

                var protectedInputs = sources.Concat(
                    result.GetValue(buildConfig) is { } protectedConfig
                        ? new[] { protectedConfig.FullName }
                        : Array.Empty<string>()
                ).ToArray();

                if (!TryResolveDirectOutput(
                    outputs[0],
                    templates[0],
                    protectedInputs,
                    out var outputPath,
                    out var outputError
                ))
                {
                    Console.Error.WriteLine($"error YADG-PPT-CLI-003: {outputError}");
                    fail();
                    return;
                }

                var directory = Path.GetDirectoryName(outputPath)!;

                var temporary = Path.Combine(
                    directory,
                    $".{Path.GetFileName(outputPath)}.yadg-stage-{Guid.NewGuid():N}.pptx"
                );

                try
                {
                    Directory.CreateDirectory(directory);

                    var diagnostics = PresentationAuthoring.BuildAnalyzed(
                        Path.GetFullPath(templates[0]),
                        analysis,
                        Directory.GetCurrentDirectory(),
                        temporary
                    );

                    PrintDiagnostics(diagnostics);

                    if (diagnostics.Any(diagnostic => diagnostic.IsError))
                    {
                        fail();
                        return;
                    }

                    OperationCancellation.Checkpoint("presentation-commit");
                    File.Move(temporary, outputPath, true);

                    Console.WriteLine(
                        $"presentation build: wrote {outputPath}{(useYolo
                            ? $"; degradations={diagnostics.Count(diagnostic => diagnostic.IsDegradation)}"
                            : "")}"
                    );
                }
                catch (Exception ex) when (ex is not OperationCancelledException)
                {
                    Console.Error.WriteLine($"error YADG-PPT-CLI-005: Unable to build presentation: {ex.Message}");
                    fail();
                }
                finally
                {
                    if (File.Exists(temporary))
                    {
                        try
                        {
                            File.Delete(temporary);
                        }
                        catch
                        {
                        }
                    }
                }
            }
        );

        command.Add(check);
        command.Add(build);
        command.Add(CreateDomainPublishCommand("presentation", fail));
        return command;
    }

    private static Command CreateDocumentCommand(Action fail)
    {
        Command command = new(
            "document",
            "Validate or author one DOCX from explicit sources without workspace discovery."
        );

        Command check = new("check", "Validate explicit Markdown sources against one DOCX template.");
        var checkTemplate = RepeatedOption("--template", "One DOCX template path.");
        var checkSource = RepeatedOption("--source", "Markdown source path; repeat to preserve source order.");
        var checkOutput = RepeatedOption("--output", "Not valid with document check.");

        Option<bool> checkYolo = new("--yolo")
        {
            Description = "Enable only the documented authoring recoveries for this invocation."
        };

        Option<FileInfo?> checkConfig = new("--config")
        {
            Description = "Explicit schema-v2 JSON workspace or direct authoring config."
        };

        Option<DirectoryInfo?> checkWorkspace = new("--workspace")
        {
            Description = "Workspace root containing explicit document artifacts."
        };

        Option<string?> checkId = new("--id")
        {
            Description = "Select one configured document artifact."
        };

        Option<bool> checkAll = new("--all")
        {
            Description = "Select every configured document artifact."
        };

        Option<bool> checkList = new("--list")
        {
            Description = "List selected document artifacts and references."
        };

        check.Add(checkTemplate);
        check.Add(checkSource);
        check.Add(checkOutput);
        check.Add(checkYolo);
        check.Add(checkConfig);
        check.Add(checkWorkspace);
        check.Add(checkId);
        check.Add(checkAll);
        check.Add(checkList);

        check.SetAction(
            result =>
            {
                var templates = result.GetValue(checkTemplate) ?? Array.Empty<string>();
                var sources = result.GetValue(checkSource) ?? Array.Empty<string>();
                var configFile = result.GetValue(checkConfig);
                var workspace = result.GetValue(checkWorkspace);
                var id = result.GetValue(checkId);
                var all = result.GetValue(checkAll);

                if ((result.GetValue(checkOutput) ?? Array.Empty<string>()).Length > 0)
                {
                    Console.Error.WriteLine("error YADG-DOC-CLI-001: document check does not accept --output.");
                    Usage();
                    return;
                }

                if (configFile is not null
                    && templates.Length == 0
                    && sources.Length == 0)
                {
                    List<Diagnostic> directDiagnostics = new();

                    var directValues = WorkspaceValuesParser.ParseDirectConfig(
                        configFile.FullName,
                        directDiagnostics,
                        true,
                        false
                    );

                    var directSettings = directValues.Operation("document", "check");

                    if (directValues.Documents.Count == 0
                        && (
                            directSettings is not null
                            && (
                                OperationString(directSettings, "template") is not null
                                || OperationStrings(directSettings, "sources") is not null
                            )
                        ))
                    {
                        var baseDirectory = configFile.DirectoryName ?? Directory.GetCurrentDirectory();

                        templates = OperationString(directSettings, "template") is { } templateSetting
                            ? [Path.GetFullPath(Path.Combine(baseDirectory, templateSetting))]
                            : Array.Empty<string>();

                        sources = OperationStrings(directSettings, "sources")?.Select(
                            path => Path.GetFullPath(Path.Combine(baseDirectory, path))
                        ).ToArray()
                            ?? Array.Empty<string>();

                        var directYolo = result.GetResult(checkYolo)?.Implicit == false
                            ? result.GetValue(checkYolo)
                            : OperationBoolean(directSettings, "yolo") ?? directValues.DefaultYolo;

                        var directAnalysis = AnalyzeDirectDocument(templates, sources, directYolo, directValues);

                        PrintDiagnostics(directDiagnostics.Concat(directAnalysis.Diagnostics));

                        if (!directAnalysis.IsValid || directDiagnostics.Any(diagnostic => diagnostic.IsError))
                        {
                            Console.Error.WriteLine("document check: invalid");
                            FailOrUsage(directAnalysis.Diagnostics, fail);
                            return;
                        }

                        Console.WriteLine(
                            $"document check: valid ({directAnalysis.Document.Blocks.Count} top-level block(s))"
                        );

                        return;
                    }
                }

                OperationCancellation.Checkpoint("document-check");

                var configuredMode = workspace is not null
                    || id is not null
                    || all
                    || configFile is not null
                        && templates.Length == 0
                        && sources.Length == 0;

                if (configuredMode)
                {
                    if (workspace is not null && configFile is not null)
                    {
                        Console.Error.WriteLine(
                            "error YADG-DOC-CLI-006: configured selection cannot be combined with direct inputs or conflicting locators/options."
                        );

                        Usage();
                        return;
                    }

                    var root = workspace?.FullName ?? Directory.GetCurrentDirectory();
                    var configPath = configFile?.FullName ?? Path.Combine(root, "YADG.md");
                    List<Diagnostic> settingsDiagnostics = new();

                    var settingsValues = configFile is null
                        ? WorkspaceValuesParser.Parse(configPath, settingsDiagnostics, true, false)
                        : WorkspaceValuesParser.ParseDirectConfig(configPath, settingsDiagnostics, true, false);

                    var settings = settingsValues.Operation("document", "check");
                    var idExplicit = result.GetResult(checkId)?.Implicit == false;
                    var allExplicit = result.GetResult(checkAll)?.Implicit == false;

                    if (idExplicit
                        && allExplicit
                        && id is not null
                        && all)
                    {
                        Console.Error.WriteLine("error YADG-DOC-CLI-006: --id and --all cannot be combined.");
                        Usage();
                        return;
                    }

                    if (!idExplicit)
                        id ??= OperationString(settings, "id");

                    if (!allExplicit)
                        all = OperationBoolean(settings, "all") == true;

                    if (allExplicit && all)
                        id = null;

                    if (idExplicit)
                        all = false;

                    if (id is not null && all)
                    {
                        Console.Error.WriteLine("error YADG-DOC-CLI-006: configured id and all selections conflict.");
                        Usage();
                        return;
                    }

                    var effectiveYolo = result.GetResult(checkYolo)?.Implicit == false
                        ? result.GetValue(checkYolo)
                        : OperationBoolean(settings, "yolo") ?? settingsValues.DefaultYolo;

                    var templateOverride = templates.Length == 0
                        ? OperationString(settings, "template")
                        : Path.GetRelativePath(root, Path.GetFullPath(templates[0]));

                    var sourcesOverride = sources.Length == 0
                        ? OperationStrings(settings, "sources")
                        : sources.Select(source => Path.GetRelativePath(root, Path.GetFullPath(source))).ToArray();

                    if (templates.Length > 1
                        || (templateOverride is not null || sourcesOverride is not null)
                            && all)
                    {
                        Console.Error.WriteLine(
                            "error YADG-DOC-CLI-006: template/source overrides require one selected artifact."
                        );

                        Usage();
                        return;
                    }

                    if ((templateOverride is not null || sourcesOverride is not null)
                        && id is null)
                    {
                        if (settingsValues.Documents.Count != 1)
                        {
                            Console.Error.WriteLine(
                                "error YADG-DOC-CLI-006: template/source overrides require --id when multiple artifacts are declared."
                            );

                            Usage();
                            return;
                        }

                        id = settingsValues.Documents[0].Id;
                    }

                    var loaded = configFile is null
                        ? WorkspaceLoader.LoadDocument(
                            root,
                            effectiveYolo,
                            id,
                            templateOverride: templateOverride,
                            sourcesOverride: sourcesOverride
                        )
                        : WorkspaceLoader.LoadConfig(
                            configFile.FullName,
                            effectiveYolo,
                            true,
                            false,
                            id,
                            documentTemplateOverride: templateOverride,
                            documentSourcesOverride: sourcesOverride
                        );

                    var validation = ValidateTemplates(loaded, effectiveYolo);
                    var allDiagnostics = settingsDiagnostics.Concat(validation.Diagnostics).ToArray();

                    PrintDiagnostics(allDiagnostics, loaded.Root);

                    if (allDiagnostics.Any(diagnostic => diagnostic.IsError))
                    {
                        Console.Error.WriteLine("document check: invalid");
                        fail();
                        return;
                    }

                    var listArtifacts = result.GetResult(checkList)?.Implicit == false
                        ? result.GetValue(checkList)
                        : OperationBoolean(settings, "list") ?? false;

                    if (listArtifacts)
                        PrintInventory(loaded);

                    Console.WriteLine($"document check: valid ({loaded.Documents.Count} artifact(s))");
                    return;
                }

                var values = LoadDirectConfig(configFile?.FullName, out var configDiagnostics);
                var analysis = AnalyzeDirectDocument(templates, sources, result.GetValue(checkYolo), values);

                PrintDiagnostics(configDiagnostics.Concat(analysis.Diagnostics));

                if (!analysis.IsValid || configDiagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    Console.Error.WriteLine("document check: invalid");
                    FailOrUsage(analysis.Diagnostics, fail);
                    return;
                }

                Console.WriteLine($"document check: valid ({analysis.Document.Blocks.Count} top-level block(s))");
            }
        );

        Command build = new("build", "Build one authored, unfinalized DOCX from explicit Markdown sources.");
        var buildTemplate = RepeatedOption("--template", "One DOCX template path.");
        var buildSource = RepeatedOption("--source", "Markdown source path; repeat to preserve source order.");
        var buildOutput = RepeatedOption("--output", "One explicit output .docx path.");

        Option<bool> buildYolo = new("--yolo")
        {
            Description = "Enable only the documented authoring recoveries for this invocation."
        };

        Option<FileInfo?> buildConfig = new("--config")
        {
            Description = "Explicit schema-v2 JSON workspace or direct authoring config."
        };

        Option<DirectoryInfo?> buildWorkspace = new("--workspace")
        {
            Description = "Workspace root containing explicit document artifacts."
        };

        Option<string?> buildId = new("--id")
        {
            Description = "Select one configured document artifact."
        };

        Option<bool> buildAll = new("--all")
        {
            Description = "Select every configured document artifact."
        };

        build.Add(buildTemplate);
        build.Add(buildSource);
        build.Add(buildOutput);
        build.Add(buildYolo);
        build.Add(buildConfig);
        build.Add(buildWorkspace);
        build.Add(buildId);
        build.Add(buildAll);

        build.SetAction(
            result =>
            {
                var templates = result.GetValue(buildTemplate) ?? Array.Empty<string>();
                var sources = result.GetValue(buildSource) ?? Array.Empty<string>();
                var outputs = result.GetValue(buildOutput) ?? Array.Empty<string>();
                var configFile = result.GetValue(buildConfig);
                var workspace = result.GetValue(buildWorkspace);
                var id = result.GetValue(buildId);
                var all = result.GetValue(buildAll);

                OperationCancellation.Checkpoint("document-build");

                var useYolo = result.GetValue(buildYolo);
                bool standaloneConfigMode = false;

                if (configFile is not null
                    && templates.Length == 0
                    && sources.Length == 0
                    && outputs.Length <= 1)
                {
                    List<Diagnostic> directSettingsDiagnostics = new();

                    var directValues = WorkspaceValuesParser.ParseDirectConfig(
                        configFile.FullName,
                        directSettingsDiagnostics,
                        true,
                        false
                    );

                    var directSettings = directValues.Operation("document", "build");

                    if (directValues.Documents.Count == 0
                        && directSettings is not null
                        && (
                            OperationString(directSettings, "template") is not null
                            || OperationStrings(directSettings, "sources") is not null
                            || OperationString(directSettings, "output") is not null
                        ))
                    {
                        if (directSettingsDiagnostics.Any(diagnostic => diagnostic.IsError))
                        {
                            PrintDiagnostics(directSettingsDiagnostics);
                            fail();
                            return;
                        }

                        var baseDirectory = configFile.DirectoryName ?? Directory.GetCurrentDirectory();

                        templates = OperationString(directSettings, "template") is { } templateSetting
                            ? [Path.GetFullPath(Path.Combine(baseDirectory, templateSetting))]
                            : Array.Empty<string>();

                        sources = OperationStrings(directSettings, "sources")?.Select(
                            path => Path.GetFullPath(Path.Combine(baseDirectory, path))
                        ).ToArray()
                            ?? Array.Empty<string>();

                        if (outputs.Length == 0 && OperationString(directSettings, "output") is { } outputSetting)
                            outputs = [Path.GetFullPath(Path.Combine(baseDirectory, outputSetting))];

                        useYolo = result.GetResult(buildYolo)?.Implicit == false
                            ? result.GetValue(buildYolo)
                            : OperationBoolean(directSettings, "yolo") ?? directValues.DefaultYolo;

                        standaloneConfigMode = true;
                    }
                }

                var configuredMode = !standaloneConfigMode
                    && (
                        workspace is not null
                        || id is not null
                        || all
                        || configFile is not null
                            && templates.Length == 0
                            && sources.Length == 0
                    );

                if (configuredMode)
                {
                    if (workspace is not null && configFile is not null
                        || outputs.Length > 1)
                    {
                        Console.Error.WriteLine(
                            "error YADG-DOC-CLI-006: configured selection cannot be combined with direct inputs or conflicting locators/options."
                        );

                        Usage();
                        return;
                    }

                    var root = workspace?.FullName ?? Directory.GetCurrentDirectory();
                    var configPath = configFile?.FullName ?? Path.Combine(root, "YADG.md");
                    List<Diagnostic> settingsDiagnostics = new();

                    var settingsValues = configFile is null
                        ? WorkspaceValuesParser.Parse(configPath, settingsDiagnostics, true, false)
                        : WorkspaceValuesParser.ParseDirectConfig(configPath, settingsDiagnostics, true, false);

                    var settings = settingsValues.Operation("document", "build");
                    var idExplicit = result.GetResult(buildId)?.Implicit == false;
                    var allExplicit = result.GetResult(buildAll)?.Implicit == false;

                    if (idExplicit
                        && allExplicit
                        && id is not null
                        && all)
                    {
                        Console.Error.WriteLine("error YADG-DOC-CLI-006: --id and --all cannot be combined.");
                        Usage();
                        return;
                    }

                    if (!idExplicit)
                        id ??= OperationString(settings, "id");

                    if (!allExplicit)
                        all = OperationBoolean(settings, "all") == true;

                    if (allExplicit && all)
                        id = null;

                    if (idExplicit)
                        all = false;

                    if (id is not null && all)
                    {
                        Console.Error.WriteLine("error YADG-DOC-CLI-006: configured id and all selections conflict.");
                        Usage();
                        return;
                    }

                    useYolo = result.GetResult(buildYolo)?.Implicit == false
                        ? result.GetValue(buildYolo)
                        : OperationBoolean(settings, "yolo") ?? settingsValues.DefaultYolo;

                    if (outputs.Length == 0 && OperationString(settings, "output") is { } configOutput)
                        outputs = [configOutput];

                    var templateOverride = templates.Length == 0
                        ? OperationString(settings, "template")
                        : Path.GetRelativePath(root, Path.GetFullPath(templates[0]));

                    var sourcesOverride = sources.Length == 0
                        ? OperationStrings(settings, "sources")
                        : sources.Select(source => Path.GetRelativePath(root, Path.GetFullPath(source))).ToArray();

                    if (templates.Length > 1
                        || (templateOverride is not null || sourcesOverride is not null)
                            && all)
                    {
                        Console.Error.WriteLine(
                            "error YADG-DOC-CLI-006: template/source overrides require one selected artifact."
                        );

                        Usage();
                        return;
                    }

                    if ((templateOverride is not null || sourcesOverride is not null)
                        && id is null)
                    {
                        if (settingsValues.Documents.Count != 1)
                        {
                            Console.Error.WriteLine(
                                "error YADG-DOC-CLI-006: template/source overrides require --id when multiple artifacts are declared."
                            );

                            Usage();
                            return;
                        }

                        id = settingsValues.Documents[0].Id;
                    }

                    var loaded = configFile is null
                        ? WorkspaceLoader.LoadDocument(
                            root,
                            useYolo,
                            id,
                            templateOverride: templateOverride,
                            sourcesOverride: sourcesOverride
                        )
                        : WorkspaceLoader.LoadConfig(
                            configFile.FullName,
                            useYolo,
                            true,
                            false,
                            id,
                            documentTemplateOverride: templateOverride,
                            documentSourcesOverride: sourcesOverride
                        );

                    if (outputs.Length == 1)
                    {
                        if (id is null
                            || Path.GetFileName(outputs[0]) != outputs[0]
                            || !Path.GetExtension(outputs[0]).Equals(".docx", StringComparison.OrdinalIgnoreCase))
                        {
                            Console.Error.WriteLine(
                                "error YADG-DOC-CLI-003: configured --output requires one selected --id and a .docx basename."
                            );

                            fail();
                            return;
                        }

                        if (loaded.Values.Documents.Any(
                            item => item.Id != id && item.Output.Equals(outputs[0], StringComparison.OrdinalIgnoreCase)
                        ))
                        {
                            Console.Error.WriteLine(
                                "error YADG-DOC-CLI-003: configured --output conflicts with another declared artifact basename."
                            );

                            fail();
                            return;
                        }

                        var requestedPath = Path.GetFullPath(Path.Combine(root, "YadgPreWords", outputs[0]));

                        if (loaded.Documents.Any(
                            item => string.Equals(
                                Path.GetFullPath(item.TemplatePath),
                                requestedPath,
                                StringComparison.OrdinalIgnoreCase
                            )
                                || item.SourcePaths.Any(
                                    source => string.Equals(
                                        Path.GetFullPath(source),
                                        requestedPath,
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                )
                        ))
                        {
                            Console.Error.WriteLine(
                                "error YADG-DOC-CLI-003: configured --output aliases a protected template or source."
                            );

                            fail();
                            return;
                        }

                        loaded = loaded with
                        {
                            Documents = loaded.Documents.Select(
                                item => item with { Declaration = item.Declaration with { Output = outputs[0] } }
                            ).ToArray()
                        };
                    }

                    if (settingsDiagnostics.Any(diagnostic => diagnostic.IsError)
                        || loaded.Diagnostics.Any(diagnostic => diagnostic.IsError)
                        || loaded.Documents.Count == 0)
                    {
                        PrintDiagnostics(settingsDiagnostics.Concat(loaded.Diagnostics), loaded.Root);
                        Console.Error.WriteLine("document build: invalid");
                        fail();
                        return;
                    }

                    var stage = Path.Combine(root, ".yadg-document-stage-" + Guid.NewGuid().ToString("N"));

                    try
                    {
                        var staged = Path.Combine(stage, "YadgPreWords");

                        Directory.CreateDirectory(staged);

                        foreach (var artifact in loaded.Documents)
                        {
                            OperationCancellation.Checkpoint("document-artifact");

                            var stagedAnalysis = WordAuthoring.Analyze(
                                artifact.TemplatePath,
                                artifact.Document,
                                loaded.Values.Values,
                                useYolo
                            );

                            PrintDiagnostics(stagedAnalysis.Diagnostics, root);

                            if (!stagedAnalysis.IsValid)
                            {
                                fail();
                                return;
                            }

                            WordAuthoring.Author(
                                artifact.TemplatePath,
                                Path.Combine(staged, artifact.Declaration.Output),
                                artifact.Document,
                                loaded.Values.Values,
                                useYolo
                            );
                        }

                        OperationCancellation.Checkpoint("document-commit");

                        var outputDirectory = Path.Combine(root, "YadgPreWords");

                        if (id is null)
                        {
                            CommitPreWordOutputs(staged, outputDirectory);
                        }
                        else
                        {
                            Directory.CreateDirectory(outputDirectory);

                            var authored = Directory.EnumerateFiles(staged, "*.docx").Single();

                            File.Move(authored, Path.Combine(outputDirectory, Path.GetFileName(authored)), true);
                        }

                        Console.WriteLine(
                            $"document build: wrote {loaded.Documents.Count} artifact(s) to {outputDirectory}"
                        );
                    }
                    catch (Exception ex) when (ex is not OperationCancelledException)
                    {
                        Console.Error.WriteLine($"error YADG-DOC-CLI-004: {ex.Message}");
                        fail();
                    }
                    finally
                    {
                        if (Directory.Exists(stage))
                            Directory.Delete(stage, true);
                    }

                    return;
                }

                var values = LoadDirectConfig(configFile?.FullName, out var configDiagnostics);
                var analysis = AnalyzeDirectDocument(templates, sources, useYolo, values);

                PrintDiagnostics(configDiagnostics.Concat(analysis.Diagnostics));

                if (!analysis.IsValid || configDiagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    Console.Error.WriteLine("document build: invalid");
                    FailOrUsage(analysis.Diagnostics, fail);
                    return;
                }

                if (outputs.Length != 1)
                {
                    Console.Error.WriteLine("error YADG-DOC-CLI-002: document build requires exactly one --output.");
                    Usage();
                    return;
                }

                if (!TryResolveDirectDocumentOutput(
                    outputs[0],
                    templates[0],
                    sources.Concat(
                        result.GetValue(buildConfig) is { } directConfigFile
                            ? new[] { directConfigFile.FullName }
                            : Array.Empty<string>()
                    ).ToArray(),
                    out var outputPath,
                    out var outputError
                ))
                {
                    Console.Error.WriteLine($"error YADG-DOC-CLI-003: {outputError}");
                    fail();
                    return;
                }

                var directory = Path.GetDirectoryName(outputPath)!;

                var temporary = Path.Combine(
                    directory,
                    $".{Path.GetFileName(outputPath)}.yadg-stage-{Guid.NewGuid():N}.docx"
                );

                try
                {
                    Directory.CreateDirectory(directory);

                    foreach (var authorDiagnostic in WordAuthoring.Author(
                        Path.GetFullPath(templates[0]),
                        temporary,
                        analysis.Document,
                        values.Values,
                        useYolo
                    ))
                    {
                        Console.Error.WriteLine(authorDiagnostic.ToString());
                    }

                    OperationCancellation.Checkpoint("document-commit");
                    File.Move(temporary, outputPath, true);

                    var degradationCount = analysis.Diagnostics.Count(diagnostic => diagnostic.IsDegradation);

                    Console.WriteLine(
                        $"document build: wrote authored, unfinalized DOCX {outputPath}{(useYolo
                            ? $"; degradations={degradationCount}"
                            : "")}"
                    );
                }
                catch (Exception ex) when (ex is not OperationCancelledException)
                {
                    Console.Error.WriteLine($"error YADG-DOC-CLI-004: Unable to author DOCX: {ex.Message}");
                    fail();
                }
                finally
                {
                    if (File.Exists(temporary))
                    {
                        try
                        {
                            File.Delete(temporary);
                        }
                        catch
                        {
                        }
                    }
                }
            }
        );

        command.Add(check);
        command.Add(build);
        command.Add(CreateDocumentInspectCommand(fail));
        command.Add(CreateDomainPublishCommand("document", fail));
        command.Add(CreateDocumentRenderCommand(fail));
        return command;
    }

    private static Command CreateDocumentInspectCommand(Action fail)
    {
        Command inspect = new("inspect", "Inspect DOCX template styles and YADG roles.");

        inspect.Add(CreateDocumentTemplateInspectCommand(fail));
        inspect.Add(CreateDocumentStylesInspectCommand(fail));
        return inspect;
    }

    private static Command CreateDocumentTemplateInspectCommand(Action fail) =>
        CreateDocumentInspectLeaf(
            "template",
            "Explain YADG roles, prototypes, locations, and fallback choices.",
            inspectStyles: false,
            fail
        );

    private static Command CreateDocumentStylesInspectCommand(Action fail) =>
        CreateDocumentInspectLeaf(
            "styles",
            "List DOCX styles, aliases, visibility, and numbering information.",
            inspectStyles: true,
            fail
        );

    private static Command CreateDocumentInspectLeaf(
        string name,
        string description,
        bool inspectStyles,
        Action fail
    )
    {
        Command command = new(name, description);

        Option<FileInfo?> template = new("--template")
        {
            Description = "One DOCX template path."
        };

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        Option<FileInfo?> config = new("--config")
        {
            Description = "Explicit schema-v2 JSON workspace config."
        };

        command.Add(template);
        command.Add(workspace);
        command.Add(config);

        command.SetAction(
            result =>
            {
                var explicitTemplate = result.GetValue(template);
                var workspaceRoot = result.GetValue(workspace)?.FullName;
                var configPath = result.GetValue(config)?.FullName;

                if (workspaceRoot is not null && configPath is not null)
                {
                    Console.Error.WriteLine("error YADG-CLI-002: --workspace and --config are mutually exclusive.");
                    Usage();
                    return;
                }

                var settingsPath = configPath ?? (workspaceRoot is null ? null : Path.Combine(workspaceRoot, "YADG.md"));
                List<Diagnostic> diagnostics = new();

                var values = settingsPath is null
                    ? WorkspaceValues.Empty
                    : configPath is null
                        ? WorkspaceValuesParser.Parse(settingsPath, diagnostics, true, false)
                        : WorkspaceValuesParser.ParseDirectConfig(settingsPath, diagnostics, true, false);

                if (diagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    PrintDiagnostics(diagnostics);
                    fail();
                    return;
                }

                var configuredTemplate = OperationString(values.Operation("document", "inspect"), "template");

                var configDirectory = settingsPath is null
                    ? Directory.GetCurrentDirectory()
                    : Path.GetDirectoryName(Path.GetFullPath(settingsPath))!;

                IReadOnlyList<string> paths;

                paths = explicitTemplate is not null
                    ? [Path.GetFullPath(explicitTemplate.FullName)]
                    : configuredTemplate is not null
                        ? [Path.GetFullPath(Path.Combine(configDirectory, configuredTemplate))]
                        : values.Documents.Select(
                            artifact => Path.GetFullPath(Path.Combine(configDirectory, artifact.Template))
                        )
                            .Distinct(
                                StringComparer.OrdinalIgnoreCase
                            ).ToArray();

                if (paths.Count == 0)
                {
                    Console.Error.WriteLine("error YADG-INSPECT-001: No configured DOCX template was found.");
                    fail();
                    return;
                }

                foreach (var path in paths)
                {
                    try
                    {
                        var lines = inspectStyles
                            ? WordAuthoring.InspectStyles(path)
                            : WordAuthoring.InspectTemplate(path, configDirectory);

                        foreach (var line in lines)
                            Console.WriteLine(inspectStyles ? $"{Path.GetFileName(path)}: {line}" : line);
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine(
                            $"error {(inspectStyles ? "YADG-INSPECT-002" : "YADG-INSPECT-003")} {path}: {ex.Message}"
                        );

                        fail();
                    }
                }
            }
        );

        return command;
    }

    private static Command CreateDocumentRenderCommand(
        Action fail,
        bool exposeSelection = true,
        bool exposeOutput = true
    )
    {
        Command command = new(
            "render",
            "Finalize declared authored DOCX intermediates without parsing Markdown or rebuilding."
        );

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        Option<FileInfo?> config = new("--config")
        {
            Description = "Explicit schema-v2 JSON workspace config."
        };

        Option<string?> id = new("--id")
        {
            Description = "Render one configured document artifact."
        };

        Option<bool> all = new("--all")
        {
            Description = "Render every configured document artifact."
        };

        Option<string?> output = new("--output")
        {
            Description = "Invocation-local output basename for one selected artifact."
        };

        Option<string> renderer = new("--renderer")
        {
            DefaultValueFactory = _ => "libreoffice",
            Description = "Renderer ID: libreoffice or word."
        };

        Option<FileInfo?> rendererPath = new("--renderer-path")
        {
            Description = "Explicit LibreOffice soffice executable."
        };

        Option<bool> yolo = new("--yolo")
        {
            Description = "Allow the supported alternate renderer fallback."
        };

        Option<bool> verbose = new("--verbose")
        {
            Description = "Write renderer phase timings to stderr."
        };

        command.Add(workspace);
        command.Add(config);

        if (exposeSelection)
        {
            command.Add(id);
            command.Add(all);
        }

        if (exposeOutput)
            command.Add(output);

        command.Add(renderer);
        command.Add(rendererPath);
        command.Add(yolo);
        command.Add(verbose);

        command.SetAction(
            result =>
            {
                var workspaceRoot = result.GetValue(workspace);
                var configFile = result.GetValue(config);
                var selectedId = exposeSelection ? result.GetValue(id) : null;
                var useAll = exposeSelection && result.GetValue(all);
                var requestedRenderer = result.GetValue(renderer)!;
                var executable = result.GetValue(rendererPath);
                var useYolo = result.GetValue(yolo);
                var useVerbose = result.GetValue(verbose);

                if (workspaceRoot is not null && configFile is not null
                    || selectedId is not null && useAll)
                {
                    Console.Error.WriteLine(
                        "error YADG-DOC-CLI-006: workspace/config locators and id/all selections are mutually exclusive."
                    );

                    Usage();
                    return;
                }

                var root = Path.GetFullPath(
                    configFile is null
                        ? workspaceRoot?.FullName ?? Directory.GetCurrentDirectory()
                        : configFile.DirectoryName ?? Directory.GetCurrentDirectory()
                );

                var configPath = configFile?.FullName ?? Path.Combine(root, "YADG.md");
                List<Diagnostic> diagnostics = new();

                if (!File.Exists(configPath))
                    diagnostics.Add(
                        new("YADG-CONFIG-001", $"Missing configuration file '{configPath}'.", true, configPath)
                    );

                var parsed = WorkspaceValuesParser.ParsePublicationConfig(
                    configPath,
                    diagnostics,
                    true,
                    false,
                    direct: configFile is not null
                );

                var renderSettings = parsed.Operations.GetValueOrDefault("document.render");

                string? ConfigString(string name) =>
                    renderSettings.ValueKind == JsonValueKind.Object
                        && renderSettings.TryGetProperty(name, out var item)
                        && item.ValueKind == JsonValueKind.String
                        ? item.GetString()
                        : null;

                bool? ConfigBool(string name) =>
                    renderSettings.ValueKind == JsonValueKind.Object
                        && renderSettings.TryGetProperty(name, out var item)
                        && item.ValueKind is JsonValueKind.True or JsonValueKind.False
                        ? item.GetBoolean()
                        : null;

                var idExplicit = exposeSelection && result.GetResult(id)?.Implicit == false;
                var allExplicit = exposeSelection && result.GetResult(all)?.Implicit == false;

                if (!idExplicit)
                    selectedId ??= ConfigString("id");

                if (!allExplicit)
                    useAll = ConfigBool("all") == true;

                if (allExplicit && useAll)
                    selectedId = null;

                if (idExplicit)
                    useAll = false;

                var configuredYolo = ConfigBool("yolo");
                var configuredVerbose = ConfigBool("verbose");

                if (result.GetResult(yolo)?.Implicit != false)
                    useYolo = configuredYolo ?? parsed.DefaultYolo;

                if (result.GetResult(verbose)?.Implicit != false)
                    useVerbose = configuredVerbose ?? parsed.DefaultVerbose;

                if (result.GetResult(renderer)?.Implicit != false)
                    requestedRenderer = ConfigString("renderer") ?? "libreoffice";

                if (requestedRenderer == "libreoffice"
                    && executable is null
                    && ConfigString("rendererPath") is { } configRendererPath)
                    executable = new FileInfo(
                        Path.GetFullPath(
                            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configPath))!, configRendererPath)
                        )
                    );

                if (requestedRenderer is not "word" and not "libreoffice")
                {
                    Console.Error.WriteLine($"error YADG-RENDER-020: Unsupported renderer ID '{requestedRenderer}'.");
                    fail();
                    return;
                }

                if (requestedRenderer == "word" && executable is not null)
                {
                    Console.Error.WriteLine("error YADG-RENDER-021: --renderer-path is valid only for LibreOffice.");
                    Usage();
                    return;
                }

                var outputOverride = (exposeOutput ? result.GetValue(output) : null) ?? ConfigString("output");

                if (selectedId is not null && useAll)
                    diagnostics.Add(
                        new("YADG-DOC-CLI-006", "document.render id and all selections conflict.", true, configPath)
                    );

                if (outputOverride is not null
                    && (
                        selectedId is null
                        || Path.GetFileName(outputOverride) != outputOverride
                        || !Path.GetExtension(outputOverride).Equals(".docx", StringComparison.OrdinalIgnoreCase)
                    ))
                    diagnostics.Add(
                        new(
                            "YADG-DOC-CLI-003",
                            "document.render output requires a selected ID and a .docx basename.",
                            true,
                            configPath
                        )
                    );

                var declarations = selectedId is null
                    ? parsed.Documents
                    : parsed.Documents.Where(item => item.Id == selectedId).ToArray();

                if (selectedId is not null && declarations.Count == 0)
                    diagnostics.Add(
                        new(
                            "YADG-DOC-SELECT-001",
                            $"No configured document artifact has ID '{selectedId}'.",
                            true,
                            configPath
                        )
                    );

                if (outputOverride is not null && declarations.Count == 1)
                {
                    if (parsed.Documents.Any(
                        item => item.Id != selectedId
                            && item.Output.Equals(outputOverride, StringComparison.OrdinalIgnoreCase)
                    ))
                        diagnostics.Add(
                            new(
                                "YADG-DOC-CLI-003",
                                "document.render output conflicts with another declared artifact basename.",
                                true,
                                configPath
                            )
                        );

                    declarations = [declarations[0] with { Output = outputOverride }];
                }

                foreach (var declaration in declarations)
                {
                    var input = Path.Combine(root, "YadgPreWords", declaration.Output);

                    if (!File.Exists(input))
                        diagnostics.Add(
                            new(
                                "YADG-RENDER-001",
                                $"Required authored intermediate is missing: '{input}'.",
                                true,
                                input
                            )
                        );
                }

                if (declarations.Count == 0 && selectedId is null)
                    diagnostics.Add(
                        new(
                            "YADG-DOC-SELECT-002",
                            "No configured document artifacts are available to render.",
                            true,
                            configPath
                        )
                    );

                if (diagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    PrintDiagnostics(diagnostics, root);
                    fail();
                    return;
                }

                var stage = Path.Combine(root, ".yadg-document-render-" + Guid.NewGuid().ToString("N"));

                try
                {
                    var inputs = Path.Combine(stage, "YadgPreWords");

                    Directory.CreateDirectory(inputs);

                    foreach (var declaration in declarations)
                    {
                        OperationCancellation.Checkpoint("document-render-input");

                        File.Copy(
                            Path.Combine(root, "YadgPreWords", declaration.Output),
                            Path.Combine(inputs, declaration.Output)
                        );
                    }

                    OperationCancellation.Checkpoint("document-render");

                    RenderResult rendered = requestedRenderer == "word"
                        ? new WordRendererEngine().Render(stage)
                        : new LibreOfficeRenderer().Render(
                            stage,
                            executable?.FullName,
                            useVerbose
                                ? Console.Error.WriteLine
                                : null
                        );

                    if (!rendered.Success && useYolo)
                    {
                        var alternate = requestedRenderer == "word" ? "libreoffice" : "word";

                        OperationCancellation.Checkpoint("renderer-fallback");

                        rendered = alternate == "word"
                            ? new WordRendererEngine().Render(stage)
                            : new LibreOfficeRenderer().Render(
                                stage,
                                null,
                                useVerbose
                                    ? Console.Error.WriteLine
                                    : null
                            );
                    }

                    foreach (var diagnostic in rendered.Diagnostics)
                        Console.Error.WriteLine(diagnostic);

                    if (!rendered.Success)
                    {
                        fail();
                        return;
                    }

                    if (selectedId is null)
                    {
                        OperationCancellation.Checkpoint("document-render-commit");

                        FinalizedOutputCommit.Commit(
                            root,
                            Path.Combine(stage, "YadgWords"),
                            rendered.ActualRenderer == "libreoffice" ? Path.Combine(stage, "YadgPdfs") : null
                        );
                    }
                    else
                    {
                        CommitSelectedRenderedDocument(
                            root,
                            stage,
                            declarations[0].Output,
                            rendered.ActualRenderer == "libreoffice"
                        );
                    }

                    Console.WriteLine(
                        $"document render: finalized {declarations.Count} artifact(s) through {rendered.ActualRenderer}"
                    );
                }
                catch (Exception ex) when (ex is not OperationCancelledException)
                {
                    Console.Error.WriteLine($"error YADG-RENDER-001: {ex.Message}");
                    fail();
                }
                finally
                {
                    if (Directory.Exists(stage))
                        Directory.Delete(stage, true);
                }
            }
        );

        return command;
    }

    private static void CommitSelectedRenderedDocument(
        string root,
        string stage,
        string basename,
        bool hasPdf
    )
    {
        var words = Path.Combine(root, "YadgWords");
        var pdfs = Path.Combine(root, "YadgPdfs");

        Directory.CreateDirectory(words);
        Directory.CreateDirectory(pdfs);

        var sourceDocx = Path.Combine(stage, "YadgWords", basename);

        if (!File.Exists(sourceDocx))
            throw new FileNotFoundException("Renderer did not produce the selected DOCX.", sourceDocx);

        var sourcePdf = Path.Combine(stage, "YadgPdfs", Path.ChangeExtension(basename, ".pdf"));
        var targetDocx = Path.Combine(words, basename);
        var targetPdf = Path.Combine(pdfs, Path.ChangeExtension(basename, ".pdf"));
        var backup = Path.Combine(stage, "selected-backup");

        Directory.CreateDirectory(backup);

        var oldDocx = Path.Combine(backup, basename);
        var oldPdf = Path.Combine(backup, Path.GetFileName(targetPdf));
        bool movedDocx = false;
        bool movedPdf = false;
        bool installedDocx = false;
        bool installedPdf = false;

        try
        {
            OperationCancellation.Checkpoint("document-render-commit");

            if (File.Exists(targetDocx))
            {
                File.Move(targetDocx, oldDocx);
                movedDocx = true;
            }

            if (File.Exists(targetPdf))
            {
                File.Move(targetPdf, oldPdf);
                movedPdf = true;
            }

            File.Move(sourceDocx, targetDocx, true);
            installedDocx = true;

            if (hasPdf && File.Exists(sourcePdf))
            {
                File.Move(sourcePdf, targetPdf, true);
                installedPdf = true;
            }
        }
        catch
        {
            if (installedDocx && File.Exists(targetDocx))
                File.Delete(targetDocx);

            if (installedPdf && File.Exists(targetPdf))
                File.Delete(targetPdf);

            if (movedDocx && File.Exists(oldDocx))
                File.Move(oldDocx, targetDocx, true);

            if (movedPdf && File.Exists(oldPdf))
                File.Move(oldPdf, targetPdf, true);

            throw;
        }
    }

    private sealed record DirectDocumentAnalysis(
        YadgDocument Document,
        IReadOnlyList<Diagnostic> Diagnostics,
        bool IsValid
    );

    private static DirectDocumentAnalysis AnalyzeDirectDocument(
        string[] templates,
        string[] sources,
        bool yolo,
        WorkspaceValues values
    )
    {
        List<Diagnostic> diagnostics = new();

        if (templates.Length != 1
            || !Path.GetExtension(templates.FirstOrDefault() ?? string.Empty).Equals(
                ".docx",
                StringComparison.OrdinalIgnoreCase
            ))
        {
            diagnostics.Add(
                new("YADG-DOC-CLI-001", "Document command requires exactly one --template naming a .docx file.")
            );
        }

        if (sources.Length == 0)
        {
            diagnostics.Add(new("YADG-DOC-CLI-001", "Document command requires one or more --source arguments."));
        }

        if (diagnostics.Count > 0)
        {
            return EmptyTemplateAnalysis(diagnostics);
        }

        var template = Path.GetFullPath(templates[0]);

        if (IsRemoteOrPattern(templates[0])
            || Directory.Exists(templates[0])
            || !File.Exists(template))
        {
            diagnostics.Add(
                new("YADG-DOC-CLI-005", $"DOCX template must be one existing local file: '{templates[0]}'.")
            );

            return EmptyTemplateAnalysis(diagnostics);
        }

        List<string> resolvedSources = new();

        foreach (var source in sources)
        {
            if (IsRemoteOrPattern(source)
                || Directory.Exists(source)
                || !Path.GetExtension(source).Equals(".md", StringComparison.OrdinalIgnoreCase)
                || !File.Exists(Path.GetFullPath(source)))
            {
                diagnostics.Add(
                    new("YADG-DOC-CLI-005", $"--source must identify one existing local Markdown file: '{source}'.")
                );

                return EmptyTemplateAnalysis(diagnostics);
            }

            resolvedSources.Add(Path.GetFullPath(source));
        }

        List<(string Location, Yadg.Core.ParseResult Result)> parsedSources = new();

        foreach (var source in resolvedSources)
        {
            try
            {
                var text = File.ReadAllText(source);
                var thematic = yolo && values.ThematicBreakPolicy == "error" ? "ignore" : values.ThematicBreakPolicy;
                var codePolicy = yolo && values.CodeInlinePolicy == "error" ? "ignore" : values.CodeInlinePolicy;
                var parsed = MarkdownDocumentParser.Parse(text, source, thematic, codePolicy, values.DiagramsAutoDetect);

                if (parsed.Document is not null)
                {
                    parsed = parsed with
                    {
                        Document = ValueSubstitution.ApplyToDocument(
                            parsed.Document,
                            values.Values,
                            yolo,
                            diagnostics,
                            source
                        )
                    };
                }

                parsedSources.Add((source, parsed));

                var graphicsLines = GraphicFence.GraphicBodyLines(text);

                bool InGraphic(System.Text.RegularExpressions.Match match) =>
                    graphicsLines.Contains(text[..match.Index].Count(character => character == '\n'));

                if (yolo && values.ThematicBreakPolicy == "error")
                {
                    foreach (var match in System.Text.RegularExpressions.Regex.Matches(
                        text,
                        @"(?m)^\s{0,3}([-*_])(?:\s*\1){2,}\s*$"
                    ).Cast<System.Text.RegularExpressions.Match>().Where(
                        match => !InGraphic(match)
                    ))
                    {
                        diagnostics.Add(
                            new(
                                "YADG-YOLO-MD-001",
                                "Markdown thematic break omitted; fallback: no thematic-break output.",
                                false,
                                source
                            )
                            {
                                IsDegradation = true
                            }
                        );
                    }
                }

                if (yolo && values.CodeInlinePolicy == "error")
                {
                    foreach (var match in System.Text.RegularExpressions.Regex.Matches(text, "(?<!`)`[^`\\r\\n]+`(?!`)").Cast<System.Text.RegularExpressions.Match>().Where(
                        match => !InGraphic(match)
                    ))
                    {
                        diagnostics.Add(
                            new(
                                "YADG-YOLO-CODE-001",
                                "Inline code is prohibited by markdown.codeInline: error; fallback: preserve code as plain text.",
                                false,
                                source
                            )
                            {
                                IsDegradation = true
                            }
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                diagnostics.Add(new("YADG-DOC-CLI-006", $"Unable to read Markdown source: {ex.Message}", true, source));
            }
        }

        var document = MarkdownDocumentParser.Merge(parsedSources, diagnostics);

        document = AssetValidation.AttachAndValidate(document, Directory.GetCurrentDirectory(), diagnostics, yolo);

        document = DiagramForgeAdapter.RenderFigures(
            document,
            values.DiagramForgeThemeJson,
            diagnostics,
            values.ResolvedGraphicsTheme
        );

        var templateAnalysis = WordAuthoring.Analyze(template, document, values.Values, yolo);

        diagnostics.AddRange(templateAnalysis.Diagnostics);

        return new(
            document,
            diagnostics,
            diagnostics.All(diagnostic => !diagnostic.IsError) && templateAnalysis.IsValid
        );
    }

    private static DirectDocumentAnalysis EmptyTemplateAnalysis(IReadOnlyList<Diagnostic> diagnostics) => new(
        new YadgDocument(
            Array.Empty<YadgBlock>(),
            new Dictionary<string, YadgSection>(),
            new Dictionary<string, YadgTable>(),
            new Dictionary<string, YadgFigure>()
        ),
        diagnostics,
        false
    );

    private static bool TryResolveDirectDocumentOutput(
        string output,
        string template,
        string[] sources,
        out string outputPath,
        out string? error
    )
    {
        outputPath = string.Empty;
        error = null;

        if (IsRemoteOrPattern(output)
            || Directory.Exists(output)
            || !Path.GetExtension(output).Equals(".docx", StringComparison.OrdinalIgnoreCase))
        {
            error = "--output must be a local .docx file path.";
            return false;
        }

        outputPath = Path.GetFullPath(output);

        var resolvedOutput = outputPath;

        if (new[] { template }.Concat(sources).Any(
            path => string.Equals(Path.GetFullPath(path), resolvedOutput, StringComparison.OrdinalIgnoreCase)
        ))
        {
            error = "--output must not overwrite the template or a Markdown source.";
            return false;
        }

        return true;
    }

    private static Option<string[]?> RepeatedOption(string name, string description) =>
        new(name)
        {
            Description = description,
            AllowMultipleArgumentsPerToken = false
        };

    private static PresentationAnalysis AnalyzeDirectPresentation(
        string[] templates,
        string[] sources,
        WorkspaceValues values,
        bool yolo
    )
    {
        List<Diagnostic> diagnostics = new();

        if (templates.Length != 1)
        {
            diagnostics.Add(new("YADG-PPT-CLI-001", "Presentation command requires exactly one --template."));
        }

        if (sources.Length == 0)
        {
            diagnostics.Add(new("YADG-PPT-CLI-001", "Presentation command requires one or more --source arguments."));
        }

        if (diagnostics.Count > 0)
        {
            return new(new(Array.Empty<PresentationSlide>(), diagnostics), diagnostics);
        }

        if (!ValidateDirectInputs(templates[0], sources, out var templatePath, out var sourcePaths, out var error))
        {
            diagnostics.Add(new("YADG-PPT-CLI-004", error!));
            return new(new(Array.Empty<PresentationSlide>(), diagnostics), diagnostics);
        }

        var content = ReadDirectSources(sourcePaths, out error);

        if (content is null)
        {
            diagnostics.Add(new("YADG-PPT-CLI-004", error!));
            return new(new(Array.Empty<PresentationSlide>(), diagnostics), diagnostics);
        }

        return PresentationAuthoring.Analyze(
            templatePath,
            content,
            Directory.GetCurrentDirectory(),
            values.CodeInlinePolicy,
            values.ThematicBreakPolicy,
            values.Values,
            yolo,
            values.DiagramForgeThemeJson,
            values.DiagramsAutoDetect,
            values.ResolvedGraphicsTheme
        );
    }

    private static WorkspaceValues LoadDirectConfig(string? path, out IReadOnlyList<Diagnostic> diagnostics)
    {
        List<Diagnostic> collected = new();

        var values = path is null
            ? WorkspaceValues.Empty
            : WorkspaceValuesParser.ParseDirectConfig(Path.GetFullPath(path), collected);

        diagnostics = collected;
        return values;
    }

    private static PresentationAnalysis AnalyzeSelectedPresentation(
        string id,
        string? workspacePath,
        bool yolo,
        string? configPath = null,
        string? templateOverride = null,
        IReadOnlyList<string>? sourcesOverride = null
    )
    {
        var workspace = configPath is null
            ? WorkspaceLoader.LoadSelectedPresentation(workspacePath, id, templateOverride, sourcesOverride)
            : WorkspaceLoader.LoadConfig(
                configPath,
                yolo,
                includeDocuments: false,
                includePresentations: true,
                presentationId: id,
                presentationTemplateOverride: templateOverride,
                presentationSourcesOverride: sourcesOverride
            );

        var diagnostics = workspace.Diagnostics.ToList();

        if (diagnostics.Any(diagnostic => diagnostic.IsError) || workspace.Presentations.Count != 1)
        {
            return new(
                new Yadg.Presentation.PresentationDocument(Array.Empty<PresentationSlide>(), diagnostics),
                diagnostics
            );
        }

        var deck = workspace.Presentations[0];

        try
        {
            var sources = deck.SourcePaths.Select(path => new PresentationSource(path, File.ReadAllText(path))).ToArray();

            var analysis = PresentationAuthoring.Analyze(
                deck.TemplatePath,
                sources,
                workspace.Root,
                workspace.Values.CodeInlinePolicy,
                workspace.Values.ThematicBreakPolicy,
                workspace.Values.Values,
                yolo,
                workspace.Values.DiagramForgeThemeJson,
                workspace.Values.DiagramsAutoDetect,
                workspace.Values.ResolvedGraphicsTheme
            );

            diagnostics.AddRange(analysis.Diagnostics);
            return new(analysis.Document, diagnostics);
        }
        catch (Exception ex)
        {
            diagnostics.Add(
                new(
                    "YADG-PPT-WORKSPACE-001",
                    $"Presentation '{id}' cannot be checked: {ex.Message}",
                    true,
                    deck.TemplatePath
                )
            );

            return new(
                new Yadg.Presentation.PresentationDocument(Array.Empty<PresentationSlide>(), diagnostics),
                diagnostics
            );
        }
    }

    private static void BuildSelectedPresentation(
        string id,
        string? workspacePath,
        bool yolo,
        Action fail,
        string? outputOverride = null,
        string? configPath = null,
        string? templateOverride = null,
        IReadOnlyList<string>? sourcesOverride = null
    )
    {
        var workspace = configPath is null
            ? WorkspaceLoader.LoadSelectedPresentation(workspacePath, id, templateOverride, sourcesOverride)
            : WorkspaceLoader.LoadConfig(
                configPath,
                yolo,
                includeDocuments: false,
                includePresentations: true,
                presentationId: id,
                presentationTemplateOverride: templateOverride,
                presentationSourcesOverride: sourcesOverride
            );

        var diagnostics = workspace.Diagnostics.ToList();

        if (diagnostics.Any(diagnostic => diagnostic.IsError) || workspace.Presentations.Count != 1)
        {
            PrintDiagnostics(diagnostics, workspace.Root);
            fail();
            return;
        }

        var deck = workspace.Presentations[0];

        if (outputOverride is not null)
        {
            if (workspace.Values.Presentations.Any(
                item => item.Id != id && item.Output.Equals(outputOverride, StringComparison.OrdinalIgnoreCase)
            ))
            {
                Console.Error.WriteLine(
                    "error YADG-PPT-CLI-003: configured --output conflicts with another declared presentation basename."
                );

                fail();
                return;
            }

            deck = deck with
            {
                Declaration = deck.Declaration with
                {
                    Output = outputOverride
                }
            };
        }

        try
        {
            var sources = deck.SourcePaths.Select(path => new PresentationSource(path, File.ReadAllText(path))).ToArray();

            var analysis = PresentationAuthoring.Analyze(
                deck.TemplatePath,
                sources,
                workspace.Root,
                workspace.Values.CodeInlinePolicy,
                workspace.Values.ThematicBreakPolicy,
                workspace.Values.Values,
                yolo,
                workspace.Values.DiagramForgeThemeJson,
                workspace.Values.DiagramsAutoDetect,
                workspace.Values.ResolvedGraphicsTheme
            );

            diagnostics.AddRange(analysis.Diagnostics);
            PrintDiagnostics(diagnostics, workspace.Root);

            if (!analysis.IsValid || diagnostics.Any(diagnostic => diagnostic.IsError))
            {
                fail();
                return;
            }

            var outputDirectory = Path.Combine(workspace.Root, "YadgPresentations");

            Directory.CreateDirectory(outputDirectory);

            var output = Path.Combine(outputDirectory, deck.Declaration.Output);

            var temporary = Path.Combine(
                outputDirectory,
                $".{deck.Declaration.Output}.yadg-stage-{Guid.NewGuid():N}.pptx"
            );

            try
            {
                var buildDiagnostics = PresentationAuthoring.BuildAnalyzed(
                    deck.TemplatePath,
                    analysis,
                    workspace.Root,
                    temporary
                );

                PrintDiagnostics(buildDiagnostics, workspace.Root);

                if (buildDiagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    fail();
                    return;
                }

                OperationCancellation.Checkpoint("presentation-commit");
                File.Move(temporary, output, true);

                var degradations = buildDiagnostics.Count(diagnostic => diagnostic.IsDegradation);

                Console.WriteLine(
                    $"presentation build: wrote selected deck '{id}' to {Path.GetRelativePath(workspace.Root, output)}{(yolo
                        ? $"; degradations={degradations}"
                        : "")}"
                );
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    try
                    {
                        File.Delete(temporary);
                    }
                    catch
                    {
                    }
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCancelledException)
        {
            Console.Error.WriteLine(
                $"error YADG-PPT-SELECT-001: Unable to build selected presentation '{id}': {ex.Message}"
            );

            fail();
        }
    }

    private static bool ValidateDirectInputs(
        string template,
        string[] sources,
        out string templatePath,
        out string[] sourcePaths,
        out string? error
    )
    {
        templatePath = string.Empty;
        sourcePaths = Array.Empty<string>();
        error = null;

        if (IsRemoteOrPattern(template)
            || Directory.Exists(template)
            || !Path.GetExtension(template).Equals(".pptx", StringComparison.OrdinalIgnoreCase))
        {
            error = "--template must identify one local .pptx file path.";
            return false;
        }

        templatePath = Path.GetFullPath(template);

        if (!File.Exists(templatePath))
        {
            error = $"PowerPoint template does not exist: '{template}'.";
            return false;
        }

        List<string> resolved = new();

        foreach (var source in sources)
        {
            if (IsRemoteOrPattern(source)
                || Directory.Exists(source)
                || !Path.GetExtension(source).Equals(".md", StringComparison.OrdinalIgnoreCase))
            {
                error = $"--source must identify a local .md file path: '{source}'.";
                return false;
            }

            var full = Path.GetFullPath(source);

            if (!File.Exists(full))
            {
                error = $"Markdown source does not exist: '{source}'.";
                return false;
            }

            resolved.Add(full);
        }

        sourcePaths = resolved.ToArray();
        return true;
    }

    private static IReadOnlyList<PresentationSource>? ReadDirectSources(string[] paths, out string? error)
    {
        error = null;

        try
        {
            return paths.Select(path => new PresentationSource(Path.GetFullPath(path), File.ReadAllText(path))).ToArray();
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    private static bool TryResolveDirectOutput(
        string output,
        string template,
        string[] sources,
        out string outputPath,
        out string? error
    )
    {
        outputPath = string.Empty;
        error = null;

        if (IsRemoteOrPattern(output)
            || Directory.Exists(output)
            || !Path.GetExtension(output).Equals(".pptx", StringComparison.OrdinalIgnoreCase))
        {
            error = "--output must be a local .pptx file path.";
            return false;
        }

        outputPath = Path.GetFullPath(output);

        var resolvedOutput = outputPath;

        if (new[] { template }.Concat(sources).Any(
            path => string.Equals(Path.GetFullPath(path), resolvedOutput, StringComparison.OrdinalIgnoreCase)
        ))
        {
            error = "--output must not overwrite the template or a Markdown source.";
            return false;
        }

        return true;
    }

    private static bool IsRemoteOrPattern(string path) =>
        Uri.TryCreate(path, UriKind.Absolute, out var uri) && !uri.IsFile
            || path.Contains('*')
            || path.Contains('?');

    private static IReadOnlyList<Diagnostic> ValidatePresentations(YadgWorkspace workspace, bool yolo)
    {
        List<Diagnostic> diagnostics = new();

        foreach (var deck in workspace.Presentations)
        {
            OperationCancellation.Checkpoint("check-presentation");

            try
            {
                var sources = deck.SourcePaths.Select(path => new PresentationSource(path, File.ReadAllText(path))).ToArray();

                var analysis = PresentationAuthoring.Analyze(
                    deck.TemplatePath,
                    sources,
                    workspace.Root,
                    workspace.Values.CodeInlinePolicy,
                    workspace.Values.ThematicBreakPolicy,
                    workspace.Values.Values,
                    yolo,
                    workspace.Values.DiagramForgeThemeJson,
                    workspace.Values.DiagramsAutoDetect,
                    workspace.Values.ResolvedGraphicsTheme
                );

                diagnostics.AddRange(
                    analysis.Diagnostics.Select(
                        diagnostic => diagnostic with
                        {
                            Message = $"Presentation '{deck.Declaration.Id}': {diagnostic.Message}"
                        }
                    )
                );
            }
            catch (Exception ex)
            {
                diagnostics.Add(
                    new(
                        "YADG-PPT-WORKSPACE-001",
                        $"Presentation '{deck.Declaration.Id}' cannot be checked: {ex.Message}",
                        true,
                        deck.TemplatePath
                    )
                );
            }
        }

        return diagnostics;
    }

    private static bool BuildConfiguredPresentations(
        YadgWorkspace workspace,
        string stageRoot,
        bool yolo,
        out IReadOnlyList<Diagnostic> diagnostics
    )
    {
        List<Diagnostic> allDiagnostics = new();
        List<(WorkspaceLoader.ResolvedPresentation Deck, IReadOnlyList<PresentationSource> Sources)> loaded = new();

        foreach (var deck in workspace.Presentations)
        {
            try
            {
                var sources = deck.SourcePaths.Select(path => new PresentationSource(path, File.ReadAllText(path))).ToArray();

                loaded.Add((deck, sources));
            }
            catch (Exception ex)
            {
                allDiagnostics.Add(
                    new(
                        "YADG-PPT-WORKSPACE-001",
                        $"Presentation '{deck.Declaration.Id}' cannot be checked: {ex.Message}",
                        true,
                        deck.TemplatePath
                    )
                );
            }
        }

        if (allDiagnostics.Any(diagnostic => diagnostic.IsError))
        {
            diagnostics = allDiagnostics;
            return false;
        }

        var staged = Path.Combine(stageRoot, "YadgPresentations");

        Directory.CreateDirectory(staged);

        try
        {
            foreach (var (deck, sources) in loaded)
            {
                OperationCancellation.Checkpoint("presentation-unit");

                var target = Path.Combine(staged, deck.Declaration.Output);

                allDiagnostics.AddRange(
                    PresentationAuthoring.Build(
                        deck.TemplatePath,
                        sources,
                        workspace.Root,
                        target,
                        workspace.Values.CodeInlinePolicy,
                        workspace.Values.ThematicBreakPolicy,
                        workspace.Values.Values,
                        yolo,
                        workspace.Values.DiagramForgeThemeJson,
                        workspace.Values.DiagramsAutoDetect,
                        workspace.Values.ResolvedGraphicsTheme
                    )
                        .Select(
                            diagnostic => diagnostic with
                            {
                                Message = $"Presentation '{deck.Declaration.Id}': {diagnostic.Message}"
                            }
                        )
                );

                if (allDiagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    diagnostics = allDiagnostics;
                    return false;
                }
            }

            OperationCancellation.Checkpoint("presentation-commit");
            CommitPresentationOutputs(staged, Path.Combine(workspace.Root, "YadgPresentations"));
        }
        catch (Exception ex) when (ex is not OperationCancelledException)
        {
            allDiagnostics.Add(
                new(
                    "YADG-PPT-BUILD-001",
                    $"Unable to stage or commit the presentation set: {ex.Message}",
                    true,
                    workspace.Root
                )
            );

            diagnostics = allDiagnostics;
            return false;
        }

        diagnostics = allDiagnostics;
        return true;
    }

    private static void CommitPresentationOutputs(string staged, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        var backup = Path.Combine(Path.GetDirectoryName(staged)!, "previous-presentations");

        Directory.CreateDirectory(backup);

        List<(string Original, string Backup)> moved = new();
        List<string> committed = new();

        try
        {
            foreach (var existing in Directory.EnumerateFiles(outputDirectory, "*.pptx", SearchOption.TopDirectoryOnly).ToArray())
            {
                var saved = Path.Combine(backup, Path.GetFileName(existing));

                File.Move(existing, saved, true);
                moved.Add((existing, saved));
            }

            foreach (var stagedFile in Directory.EnumerateFiles(staged, "*.pptx", SearchOption.TopDirectoryOnly))
            {
                var destination = Path.Combine(outputDirectory, Path.GetFileName(stagedFile));

                File.Move(stagedFile, destination, true);
                committed.Add(destination);
            }
        }
        catch
        {
            foreach (var file in committed)
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }

            foreach (var (original, saved) in moved)
            {
                if (File.Exists(saved))
                {
                    File.Move(saved, original, true);
                }
            }

            throw;
        }
    }

    private sealed record TemplateValidation(IReadOnlyList<Diagnostic> Diagnostics, int UsableTemplates);

    private static TemplateValidation ValidateTemplates(YadgWorkspace workspace, bool yolo = false)
    {
        var diagnostics = workspace.Diagnostics.ToList();
        int usable = 0;

        foreach (var artifact in workspace.Documents)
        {
            OperationCancellation.Checkpoint("check-template");

            try
            {
                var analysis = WordAuthoring.Analyze(
                    artifact.TemplatePath,
                    artifact.Document,
                    workspace.Values.Values,
                    yolo
                );

                diagnostics.AddRange(analysis.Diagnostics);

                if (analysis.IsValid)
                {
                    usable++;
                }
            }
            catch (Exception ex)
            {
                var recoverable = IsRecoverableTemplateFailure(ex);
                var degradation = yolo && recoverable;

                diagnostics.Add(
                    new(
                        degradation ? "YADG-YOLO-TEMPLATE-001" : "YADG-WORD-OPEN",
                        degradation
                            ? $"Template cannot be read due to a file-local access failure; fallback: skip this template. Reason: {ex.Message}"
                            : $"Template inspection failed ({(recoverable
                                ? "file-local access failure"
                                : "unsafe/corrupt or unexpected failure")}); no template skip was applied. Reason: {ex.Message}",
                        !degradation,
                        artifact.TemplatePath
                    )
                    {
                        IsDegradation = degradation
                    }
                );
            }
        }

        return new(diagnostics, usable);
    }

    private static bool IsRecoverableTemplateFailure(Exception ex)
    {
        if (ex is OpenXmlPackageException or InvalidDataException)
        {
            return false;
        }

        return ex is FileNotFoundException
            or DirectoryNotFoundException
            or UnauthorizedAccessException
            or IOException;
    }

    private static void CommitPreWordOutputs(string stagedOutput, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        var backupDirectory = Path.Combine(Path.GetDirectoryName(stagedOutput)!, "previous-docx");

        Directory.CreateDirectory(backupDirectory);

        List<(string Original, string Backup)> movedPrevious = new();
        List<string> committed = new();

        try
        {
            foreach (var existing in Directory.EnumerateFiles(outputDirectory, "*.docx", SearchOption.TopDirectoryOnly).ToArray())
            {
                var backup = Path.Combine(backupDirectory, Path.GetFileName(existing));

                File.Move(existing, backup);
                movedPrevious.Add((existing, backup));
            }

            foreach (var staged in Directory.EnumerateFiles(stagedOutput, "*.docx", SearchOption.TopDirectoryOnly).ToArray())
            {
                var destination = Path.Combine(outputDirectory, Path.GetFileName(staged));

                File.Move(staged, destination);
                committed.Add(destination);
            }
        }
        catch
        {
            foreach (var file in committed)
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }

            foreach (var (original, backup) in movedPrevious)
            {
                if (File.Exists(backup))
                {
                    File.Move(backup, original, true);
                }
            }

            throw;
        }
    }

    private static void PrintDiagnostics(IEnumerable<Diagnostic> diagnostics)
=> PrintDiagnostics(diagnostics, null);

    private static string? OperationString(JsonElement? settings, string key) =>
        settings is { ValueKind: JsonValueKind.Object } value
            && value.TryGetProperty(key, out var property)
            && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private static bool? OperationBoolean(JsonElement? settings, string key) =>
        settings is { ValueKind: JsonValueKind.Object } value
            && value.TryGetProperty(key, out var property)
            && property.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? property.GetBoolean()
            : null;

    private static int? OperationInteger(JsonElement? settings, string key) =>
        settings is { ValueKind: JsonValueKind.Object } value
            && value.TryGetProperty(key, out var property)
            && property.ValueKind == JsonValueKind.Number
            && property.TryGetInt32(out var number)
            ? number
            : null;

    private static string[]? OperationStrings(JsonElement? settings, string key) =>
        settings is { ValueKind: JsonValueKind.Object } value
            && value.TryGetProperty(key, out var property)
            && property.ValueKind == JsonValueKind.Array
            ? property.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(
                item => item.GetString()!
            ).ToArray()
            : null;

    private static void PrintDiagnostics(IEnumerable<Diagnostic> diagnostics, string? workspaceRoot)
    {
        foreach (var diagnostic in diagnostics)
        {
            var location = diagnostic.StructuredLocation is { } structured && workspaceRoot is not null
                ? structured.Format(Path.GetRelativePath(workspaceRoot, structured.FilePath).Replace('\\', '/'))
                : diagnostic.StructuredLocation?.Format() ?? diagnostic.Location;

            var message = diagnostic.Message;

            if (diagnostic.StructuredLocation is null
                && workspaceRoot is not null
                && location is not null)
            {
                var root = Path.GetFullPath(workspaceRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

                message = message.Replace(root, "", StringComparison.OrdinalIgnoreCase).Replace(
                    root.TrimEnd(Path.DirectorySeparatorChar),
                    ".",
                    StringComparison.OrdinalIgnoreCase
                );

                var suffix = "";
                var path = location;
                var match = System.Text.RegularExpressions.Regex.Match(location, @"^(.*?)(:\d+(?::\d+)?)$");

                if (match.Success)
                {
                    path = match.Groups[1].Value;
                    suffix = match.Groups[2].Value;
                }

                if (Path.IsPathRooted(path)
                    && Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    location = Path.GetRelativePath(workspaceRoot, path) + suffix;
                }
            }

            var severity = diagnostic.IsDegradation
                ? "degradation"
                : diagnostic.IsError
                    ? "error"
                    : "warning";

            Console.Error.WriteLine(
                location is null
                    ? $"{severity} {diagnostic.Code}: {message}"
                    : $"{severity} {diagnostic.Code} {location}: {message}"
            );
        }
    }

    private static void PrintInventory(YadgWorkspace workspace)
    {
        static string Rel(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

        if (workspace.Sources.Count > 0)
        {
            Console.WriteLine("Sources");

            foreach (var item in workspace.Sources.OrderBy(x => Rel(workspace.Root, x), StringComparer.Ordinal))
                Console.WriteLine($"  {Rel(workspace.Root, item)}");
        }

        if (workspace.Templates.Count > 0)
        {
            Console.WriteLine("Templates");

            foreach (var item in workspace.Templates.OrderBy(x => Rel(workspace.Root, x), StringComparer.Ordinal))
                Console.WriteLine($"  {Rel(workspace.Root, item)}");
        }

        if (workspace.Values.Presentations.Count > 0)
        {
            Console.WriteLine("Presentations");

            foreach (var declaration in workspace.Values.Presentations)
            {
                Console.WriteLine($"  {declaration.Id}");
                Console.WriteLine($"    template: {declaration.Template}");

                foreach (var source in declaration.Sources)
                    Console.WriteLine($"    source:   {source}");

                Console.WriteLine($"    output:   {declaration.Output}");
            }
        }

        if (workspace.Documents.Count > 0)
        {
            Console.WriteLine("Documents");

            foreach (var artifact in workspace.Documents)
            {
                Console.WriteLine($"  {artifact.Declaration.Id} -> {artifact.Declaration.Output}");
                Console.WriteLine($"    template: {Rel(workspace.Root, artifact.TemplatePath)}");

                foreach (var source in artifact.SourcePaths)
                    Console.WriteLine($"    source:   {Rel(workspace.Root, source)}");

                foreach (var id in artifact.Document.References.Keys.OrderBy(x => x, StringComparer.Ordinal))
                    Console.WriteLine($"    reference: {id}  section");

                foreach (var id in artifact.Document.Tables.Keys.OrderBy(x => x, StringComparer.Ordinal))
                    Console.WriteLine($"    reference: {id}  table");

                foreach (var id in artifact.Document.Figures.Keys.OrderBy(x => x, StringComparer.Ordinal))
                    Console.WriteLine($"    reference: {id}  figure");
            }
        }

        var hasReferences = workspace.Documents.Any(
            artifact => artifact.Document.References.Count + artifact.Document.Tables.Count + artifact.Document.Figures.Count > 0
        );

        if (!hasReferences)
            return;

        Console.WriteLine("References");

        foreach (var id in workspace.Documents.SelectMany(item => item.Document.References.Keys).Distinct(
            StringComparer.Ordinal
        ).OrderBy(
            x => x,
            StringComparer.Ordinal
        ))
        {
            Console.WriteLine($"  {id}  section");
        }

        foreach (var id in workspace.Documents.SelectMany(item => item.Document.Tables.Keys).Distinct(
            StringComparer.Ordinal
        ).OrderBy(
            x => x,
            StringComparer.Ordinal
        ))
        {
            Console.WriteLine($"  {id}  table");
        }

        foreach (var id in workspace.Documents.SelectMany(item => item.Document.Figures.Keys).Distinct(
            StringComparer.Ordinal
        ).OrderBy(
            x => x,
            StringComparer.Ordinal
        ))
        {
            Console.WriteLine($"  {id}  figure");
        }
    }

    private static Command CreateInitCommand(Action fail)
    {
        Command command = new("init", "Create a starter YADG workspace without overwriting existing files.");

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        command.Add(workspace);

        Option<FileInfo?> config = new("--config")
        {
            Description = "Explicit version 2 JSON initializer settings."
        };

        command.Add(config);

        Option<bool> example = new("--example")
        {
            Description = "Create the complete embedded example workspace instead of the minimal starter."
        };

        Option<string?> format = new("--format")
        {
            Description = "Starter content format: document, presentation, or all; defaults to document."
        };

        command.Add(example);
        command.Add(format);

        command.SetAction(
            result =>
            {
                var root = Path.GetFullPath(result.GetValue(workspace)?.FullName ?? Directory.GetCurrentDirectory());
                List<Diagnostic> configDiagnostics = new();
                var configFile = result.GetValue(config);

                var configValues = configFile is null
                    ? WorkspaceValues.Empty
                    : WorkspaceValuesParser.ParseUtilityConfig(configFile.FullName, "init", configDiagnostics);

                var settings = configValues.UtilityOperation("init");

                if (configDiagnostics.Any(diagnostic => diagnostic.IsError))
                {
                    PrintDiagnostics(configDiagnostics);
                    fail();
                    return;
                }

                var useExample = result.GetResult(example)?.Implicit == false
                    ? result.GetValue(example)
                    : OperationBoolean(settings, "example") ?? false;

                var selectedFormat = result.GetResult(format)?.Implicit == false
                    ? result.GetValue(format)
                    : OperationString(settings, "format") ?? (useExample
                        ? "all"
                        : "document");

                if (selectedFormat is not "document"
                    and not "presentation"
                    and not "all")
                {
                    Console.Error.WriteLine("error YADG-CLI-002: --format must be document, presentation, or all.");
                    Usage();
                    return;
                }

                if (useExample)
                {
                    ExampleWorkspace.Initialize(root, selectedFormat, fail);
                    return;
                }

                var owned = new[] { "YADG.md", "content.md", "slides.md", "YadgTemplates" }.Select(
                    name => Path.Combine(root, name)
                ).Where(
                    path => File.Exists(path) || Directory.Exists(path)
                ).ToArray();

                if (owned.Length > 0)
                {
                    Console.Error.WriteLine(
                        $"error YADG-INIT-001: Bootstrap conflicts: {string.Join(
                            ", ",
                            owned.Select(path => Path.GetRelativePath(root, path))
                        )}"
                    );

                    fail();
                    return;
                }

                try
                {
                    Directory.CreateDirectory(root);
                    Directory.CreateDirectory(Path.Combine(root, "YadgTemplates"));

                    File.WriteAllText(
                        Path.Combine(root, "YADG.md"),
                        """
                    ---
                    {
                      "version": 2
                    }
                    ---
                    
                    # Workspace guidance
                    
                    - Declare each document or presentation artifact in its matching domain with an explicit ordered source list.
                    - DOCX: add a prepared template in YadgTemplates with {{content:introduction}}.
                    - PPTX: add a prepared PPTX template and a slide Markdown source.
                    - DiagramForge is built in; no external producer or theme is required.
                    - Run yadg check --list, then yadg build. Render applies to documents.
                    
                    Guides: https://github.com/carlrabbit/yadg/blob/main/docs/user/GETTING-STARTED.md
                    Configuration: https://github.com/carlrabbit/yadg/blob/main/docs/user/CONFIGURATION.md
                    Presentations: https://github.com/carlrabbit/yadg/blob/main/docs/user/PRESENTATIONS.md
                    """ + "\n"
                    );

                    if (selectedFormat is "document" or "all")
                    {
                        File.WriteAllText(
                            Path.Combine(root, "content.md"),
                            "# Introduction {#introduction}\n\nAdd your document content here.\n"
                        );
                    }

                    if (selectedFormat is "presentation" or "all")
                    {
                        File.WriteAllText(
                            Path.Combine(root, "slides.md"),
                            "# Introduction {#content}\n\nAdd your slide content here.\n"
                        );
                    }

                    Console.WriteLine(
                        $"Initialized {selectedFormat} workspace at {root}. Add a v2 artifact declaration for each template and ordered source list. See YADG.md, then run yadg check --list."
                    );
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"error YADG-INIT-002: {ex.Message}");
                    fail();
                }
            }
        );

        return command;
    }

}
