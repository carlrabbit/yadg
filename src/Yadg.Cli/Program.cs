using System.CommandLine;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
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
            root.Add(CreateInspectCommand(Fail));
            root.Add(CreateBuildCommand(Fail));
            root.Add(CreateRenderCommand(Fail));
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

        Argument<FileInfo> input = new("path")
        {
            Description = "One existing local .docx or .pptx template."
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
        repair.Add(output);
        repair.Add(dryRun);
        repair.Add(component);
        repair.Add(layout);
        repair.Add(columns);

        repair.SetAction(
            parse =>
            {
                var source = parse.GetValue(input)?.FullName;
                var requestedOutput = parse.GetValue(output)?.FullName;
                var isDryRun = parse.GetValue(dryRun);
                var selectedComponent = parse.GetValue(component);
                var selectedLayout = parse.GetValue(layout);
                var selectedColumns = parse.GetValue(columns);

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

        Option<FileInfo> source = new("--source")
        {
            Description = "One Markdown file containing graphic fences.",
            Required = true
        };

        Option<FileInfo> output = new("--output")
        {
            Description = "One local SVG output file.",
            Required = true
        };

        Option<string?> id = new("--id")
        {
            Description = "Explicit graphic fence ID (an authored {#id}); omit when the source has exactly one graphic fence."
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
                var input = parseResult.GetValue(source)?.FullName;
                var target = parseResult.GetValue(output)?.FullName;
                var selectedId = parseResult.GetValue(id);
                var configFile = parseResult.GetValue(config)?.FullName;
                var workspaceRoot = parseResult.GetValue(workspace)?.FullName;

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
                List<Diagnostic> configDiagnostics = new();
                WorkspaceValues values = WorkspaceValues.Empty;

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
                    values = WorkspaceValuesParser.ParseDirectConfig(configFile, configDiagnostics);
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
                    values = WorkspaceValuesParser.Parse(marker, configDiagnostics);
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

                // Only explicit IDs can be duplicated or selected; anonymous fences carry private processing keys.
                var duplicate = candidates.Where(item => item.AuthoredId is not null).GroupBy(
                    item => item.AuthoredId!,
                    StringComparer.Ordinal
                ).FirstOrDefault(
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

                if (selectedId is not null && !AuthoredIdentity.IsAuthoredIdSyntax(selectedId))
                {
                    Console.Error.WriteLine(
                        $"error YADG-GRAPHIC-CLI-001: --id '{selectedId}' is not a valid explicit graphic ID."
                    );

                    fail();
                    return;
                }

                var selected = selectedId is null
                    ? candidates.Count == 1
                        ? candidates[0]
                        : null
                    : candidates.SingleOrDefault(candidate => candidate.AuthoredId == selectedId);

                if (selected is null)
                {
                    Console.Error.WriteLine(
                        selectedId is null
                            ? candidates.Count == 0
                                ? "error YADG-GRAPHIC-CLI-001: Source contains no graphic fence."
                                : $"error YADG-GRAPHIC-CLI-001: Source contains {candidates.Count} graphic fences. Add an explicit ID such as {{#id}} to the desired fence and pass --id id, or put that single fence in its own file."
                            : $"error YADG-GRAPHIC-CLI-001: No graphic fence has explicit ID '{selectedId}'. Only fences with an authored {{#id}} can be selected."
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
                    $"graphics preview: rendered {(selected.AuthoredId is { } authoredId
                        ? $"'{authoredId}'"
                        : AuthoredIdentity.SourceDescription("graphic", input, selected.OpeningLine))} to {target} ({result.Dimensions!.Width.ToString(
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

        Option<bool> list = new("--list")
        {
            Description = "List discovered sources, templates, and references."
        };

        Option<bool> yolo = new("--yolo")
        {
            Description = "Explicit best-effort authoring with visible, deterministic degradations."
        };

        command.Add(workspace);
        command.Add(list);
        command.Add(yolo);

        command.SetAction(
            parseResult =>
            {
                var path = parseResult.GetValue(workspace);
                var useYolo = parseResult.GetValue(yolo);
                var loaded = WorkspaceLoader.Load(path?.FullName, useYolo);
                var validation = ValidateTemplates(loaded, useYolo);
                var diagnostics = validation.Diagnostics.Concat(ValidatePresentations(loaded, useYolo)).ToArray();

                if (parseResult.GetValue(list))
                {
                    PrintInventory(loaded);
                }

                PrintDiagnostics(diagnostics, loaded.Root);

                var refs = PublicReferenceCount(loaded.Document);

                if (diagnostics.Any(d => d.IsError))
                {
                    Console.Error.WriteLine(
                        $"check: invalid ({loaded.Sources.Count} source(s), {loaded.Templates.Count} template(s), {loaded.Presentations.Count} presentation(s), {refs} reference(s))"
                    );

                    fail();
                    return;
                }

                if (useYolo
                    && validation.UsableTemplates == 0
                    && loaded.Presentations.Count == 0)
                {
                    Console.Error.WriteLine(
                        "error YADG-YOLO-OUTPUT-001: No usable template remains for a useful build."
                    );

                    fail();
                    return;
                }

                var degradeCount = diagnostics.Count(d => d.IsDegradation);

                Console.WriteLine(
                    $"check: valid ({loaded.Sources.Count} DOCX source(s), {loaded.Templates.Count} DOCX template(s), {loaded.Presentations.Count} presentation(s), {refs} reference(s)){(useYolo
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

        Option<bool> yolo = new("--yolo")
        {
            Description = "Explicit best-effort authoring with visible, deterministic degradations."
        };

        command.Add(workspace);
        command.Add(yolo);

        command.SetAction(
            parseResult =>
            {
                var path = parseResult.GetValue(workspace);
                var useYolo = parseResult.GetValue(yolo);
                var loaded = WorkspaceLoader.Load(path?.FullName, useYolo);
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

                    if (loaded.Sources.Count > 0)
                    {
                        Directory.CreateDirectory(stageOutput);

                        foreach (var template in loaded.Templates)
                        {
                            OperationCancellation.Checkpoint("docx-template");

                            TemplateAnalysis analysis;

                            try
                            {
                                analysis = WordAuthoring.Analyze(
                                    template,
                                    loaded.Document,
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
                                Path.Combine(stageOutput, Path.GetFileName(template)),
                                loaded.Document,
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

                    if (loaded.Presentations.Count > 0)
                    {
                        if (!BuildConfiguredPresentations(loaded, stageRoot, useYolo, out var presentationError))
                        {
                            PrintDiagnostics(presentationError, loaded.Root);
                            fail();
                            return;
                        }

                        var degradations = presentationError.Count(diagnostic => diagnostic.IsDegradation);

                        Console.WriteLine(
                            $"build: wrote {loaded.Presentations.Count} presentation(s) to {Path.Combine(
                                loaded.Root,
                                "YadgPresentations"
                            )}{(useYolo ? $"; degradations={degradations}" : "")}"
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

    private static Command CreateRenderCommand(Action fail)
    {
        Command command = new(
            "render",
            "Finalize authored DOCX files; --yolo may use the alternate supported renderer."
        );

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        Option<string> renderer = new("--renderer")
        {
            Description = "Renderer ID: libreoffice (default) or word.",
            DefaultValueFactory = _ => "libreoffice"
        };

        Option<FileInfo?> rendererPath = new("--renderer-path")
        {
            Description = "Explicit LibreOffice soffice executable path."
        };

        Option<bool> yolo = new("--yolo")
        {
            Description = "Explicit best-effort rendering; may use the alternate supported renderer."
        };

        Option<bool> verbose = new("--verbose")
        {
            Description = "Write invocation-local renderer phase timings to stderr."
        };

        command.Add(workspace);
        command.Add(renderer);
        command.Add(rendererPath);
        command.Add(yolo);
        command.Add(verbose);

        command.SetAction(
            parseResult =>
            {
                var path = parseResult.GetValue(workspace);
                var rendererId = parseResult.GetValue(renderer)!;
                var executable = parseResult.GetValue(rendererPath);
                var useYolo = parseResult.GetValue(yolo);
                var useVerbose = parseResult.GetValue(verbose);
                RenderResult result;

                if (!string.Equals(rendererId, "word", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(rendererId, "libreoffice", StringComparison.OrdinalIgnoreCase))
                {
                    Console.Error.WriteLine(
                        $"YADG-RENDER-020: Unsupported renderer ID '{rendererId}'. Supported renderers are 'libreoffice' and 'word'."
                    );

                    fail();
                    return;
                }

                if (string.Equals(rendererId, "word", StringComparison.OrdinalIgnoreCase) && executable is not null)
                {
                    Console.Error.WriteLine("YADG-RENDER-021: --renderer-path is valid only for LibreOffice.");
                    Usage();
                    return;
                }

                var root = Path.GetFullPath(path?.FullName ?? Directory.GetCurrentDirectory());

                if (useYolo)
                {
                    result = RunStagedRenderer(rendererId, root, executable?.FullName, useVerbose);

                    if (!result.Success)
                    {
                        var alternate = rendererId.Equals("word", StringComparison.OrdinalIgnoreCase)
                            ? "libreoffice"
                            : "word";

                        OperationCancellation.Checkpoint("renderer-fallback");

                        var second = RunStagedRenderer(alternate, root, null, useVerbose);

                        if (!second.Success)
                        {
                            foreach (var d in second.Diagnostics)
                            {
                                Console.Error.WriteLine(d);
                            }

                            fail();
                            return;
                        }

                        Console.Error.WriteLine(
                            $"degradation YADG-YOLO-RENDER-001: requested renderer '{rendererId}' failed; fallback: '{second.ActualRenderer}' ({second.RuntimeVersion ?? "runtime version unavailable"})."
                        );

                        foreach (var d in result.Diagnostics)
                        {
                            Console.Error.WriteLine($"  detail {d}");
                        }

                        result = second;
                    }

                    var actual = result.ActualRenderer;

                    foreach (var diagnostic in result.Diagnostics)
                    {
                        Console.Error.WriteLine(diagnostic);
                    }

                    var fallbackUsed = !actual.Equals(rendererId, StringComparison.OrdinalIgnoreCase);

                    Console.WriteLine(
                        $"render: finalized PreWords; requested={rendererId}; actual={actual}; runtime={result.RuntimeVersion ?? "runtime detected"}; yolo={(fallbackUsed
                            ? "fallback used"
                            : "no fallback")}; degradations={(fallbackUsed ? 1 : 0)}"
                    );

                    return;
                }

                if (string.Equals(rendererId, "word", StringComparison.OrdinalIgnoreCase))
                {
                    var clock = Stopwatch.StartNew();

                    if (useVerbose)
                    {
                        Console.Error.WriteLine("[renderer] phase started: Microsoft Word render");
                    }

                    result = new WordRendererEngine().Render(root);

                    if (useVerbose)
                    {
                        Console.Error.WriteLine(
                            $"[renderer] phase {(result.Success ? "complete" : "failed")}: Microsoft Word render; elapsed={clock.Elapsed.TotalMilliseconds:F0}ms"
                        );
                    }
                }
                else
                {
                    result = new LibreOfficeRenderer().Render(
                        root,
                        executable?.FullName,
                        useVerbose ? Console.Error.WriteLine : null
                    );
                }

                foreach (var diagnostic in result.Diagnostics)
                {
                    Console.Error.WriteLine(diagnostic);
                }

                if (!result.Success)
                {
                    fail();
                    return;
                }

                Console.WriteLine(
                    $"render: finalized PreWords through {rendererId} ({result.RuntimeVersion ?? "runtime detected"})"
                );
            }
        );

        return command;
    }

    private static Command CreatePublishCommand(Action fail)
    {
        Command command = new("publish", "Copy finalized DOCX files to an explicit delivery destination.");

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        Option<string?> publishPath = new("--publish-path")
        {
            Description = "Delivery directory; overrides YADG.md publish.path."
        };

        command.Add(workspace);
        command.Add(publishPath);

        command.SetAction(
            parseResult =>
            {
                var path = parseResult.GetValue(workspace);
                var destination = parseResult.GetValue(publishPath);
                var root = Path.GetFullPath(path?.FullName ?? Directory.GetCurrentDirectory());
                List<Diagnostic> diagnostics = new();
                string? configured = null;

                if (destination is null)
                {
                    var marker = Path.Combine(root, "YADG.md");

                    if (File.Exists(marker))
                    {
                        configured = WorkspaceValuesParser.ParsePublishPath(marker, diagnostics);
                    }
                    else
                    {
                        diagnostics.Add(
                            new(
                                "YADG-PUBLISH-009",
                                $"Missing YADG.md needed to read publish.path: '{marker}'.",
                                true,
                                marker
                            )
                        );
                    }
                }

                if (diagnostics.Any(d => d.IsError))
                {
                    PrintDiagnostics(diagnostics, root);
                    fail();
                    return;
                }

                var result = Publisher.Publish(root, destination, configured);

                PrintDiagnostics(result.Diagnostics, root);

                if (!result.Success)
                {
                    fail();
                    return;
                }

                Console.WriteLine(
                    $"publish: copied {result.PublishedCount} finalized DOCX file(s) to {result.Destination}"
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
            Description = "Explicit schema-v1 direct authoring config; no config is read implicitly."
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
            Description = "Workspace root for --id mode; defaults to the current directory."
        };

        check.Add(checkTemplate);
        check.Add(checkSource);
        check.Add(checkOutput);
        check.Add(checkConfig);
        check.Add(checkYolo);
        check.Add(checkId);
        check.Add(checkWorkspace);

        check.SetAction(
            result =>
            {
                var templates = result.GetValue(checkTemplate) ?? Array.Empty<string>();
                var sources = result.GetValue(checkSource) ?? Array.Empty<string>();
                var output = result.GetValue(checkOutput) ?? Array.Empty<string>();
                var id = result.GetValue(checkId);

                if (id is not null)
                {
                    if (templates.Length > 0
                        || sources.Length > 0
                        || output.Length > 0
                        || result.GetValue(checkConfig) is not null)
                    {
                        Console.Error.WriteLine(
                            "error YADG-PPT-CLI-006: --id mode cannot be combined with direct --template, --source, --output, or --config options."
                        );

                        Usage();
                        return;
                    }

                    OperationCancellation.Checkpoint("selected-presentation-check");

                    var selected = AnalyzeSelectedPresentation(
                        id,
                        result.GetValue(checkWorkspace)?.FullName,
                        result.GetValue(checkYolo)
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

                if (result.GetValue(checkWorkspace) is not null)
                {
                    Console.Error.WriteLine("error YADG-PPT-CLI-006: --workspace is valid only with --id.");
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
            Description = "Explicit schema-v1 direct authoring config; no config is read implicitly."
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

        build.Add(buildTemplate);
        build.Add(buildSource);
        build.Add(buildOutput);
        build.Add(buildConfig);
        build.Add(buildYolo);
        build.Add(buildId);
        build.Add(buildWorkspace);

        build.SetAction(
            result =>
            {
                var templates = result.GetValue(buildTemplate) ?? Array.Empty<string>();
                var sources = result.GetValue(buildSource) ?? Array.Empty<string>();
                var outputs = result.GetValue(buildOutput) ?? Array.Empty<string>();
                var id = result.GetValue(buildId);

                if (id is not null)
                {
                    if (templates.Length > 0
                        || sources.Length > 0
                        || outputs.Length > 0
                        || result.GetValue(buildConfig) is not null)
                    {
                        Console.Error.WriteLine(
                            "error YADG-PPT-CLI-006: --id mode cannot be combined with direct --template, --source, --output, or --config options."
                        );

                        Usage();
                        return;
                    }

                    OperationCancellation.Checkpoint("selected-presentation-build");

                    BuildSelectedPresentation(
                        id,
                        result.GetValue(buildWorkspace)?.FullName,
                        result.GetValue(buildYolo),
                        fail
                    );

                    return;
                }

                if (result.GetValue(buildWorkspace) is not null)
                {
                    Console.Error.WriteLine("error YADG-PPT-CLI-006: --workspace is valid only with --id.");
                    Usage();
                    return;
                }

                OperationCancellation.Checkpoint("presentation-build");

                var values = LoadDirectConfig(result.GetValue(buildConfig)?.FullName, out var configDiagnostics);
                var useYolo = result.GetValue(buildYolo);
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
                    result.GetValue(buildConfig) is { } configFile
                        ? new[] { configFile.FullName }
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
            Description = "Explicit schema-v1 direct authoring config; no config is read implicitly."
        };

        check.Add(checkTemplate);
        check.Add(checkSource);
        check.Add(checkOutput);
        check.Add(checkYolo);
        check.Add(checkConfig);

        check.SetAction(
            result =>
            {
                var templates = result.GetValue(checkTemplate) ?? Array.Empty<string>();
                var sources = result.GetValue(checkSource) ?? Array.Empty<string>();

                if ((result.GetValue(checkOutput) ?? Array.Empty<string>()).Length > 0)
                {
                    Console.Error.WriteLine("error YADG-DOC-CLI-001: document check does not accept --output.");
                    Usage();
                    return;
                }

                OperationCancellation.Checkpoint("document-check");

                var values = LoadDirectConfig(result.GetValue(checkConfig)?.FullName, out var configDiagnostics);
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
            Description = "Explicit schema-v1 direct authoring config; no config is read implicitly."
        };

        build.Add(buildTemplate);
        build.Add(buildSource);
        build.Add(buildOutput);
        build.Add(buildYolo);
        build.Add(buildConfig);

        build.SetAction(
            result =>
            {
                var templates = result.GetValue(buildTemplate) ?? Array.Empty<string>();
                var sources = result.GetValue(buildSource) ?? Array.Empty<string>();
                var outputs = result.GetValue(buildOutput) ?? Array.Empty<string>();

                OperationCancellation.Checkpoint("document-build");

                var useYolo = result.GetValue(buildYolo);
                var values = LoadDirectConfig(result.GetValue(buildConfig)?.FullName, out var configDiagnostics);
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
                        result.GetValue(buildConfig) is { } configFile
                            ? new[] { configFile.FullName }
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
        return command;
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
                var codePolicy = yolo && values.CodeInlinePolicy == "error" ? "ignore" : values.CodeInlinePolicy;

                var parsed = MarkdownDocumentParser.Parse(
                    text,
                    source,
                    values.ThematicBreakPolicy,
                    codePolicy,
                    values.DiagramsAutoDetect,
                    yolo
                );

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
        bool yolo
    )
    {
        var workspace = WorkspaceLoader.LoadSelectedPresentation(workspacePath, id);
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
        Action fail
    )
    {
        var workspace = WorkspaceLoader.LoadSelectedPresentation(workspacePath, id);
        var diagnostics = workspace.Diagnostics.ToList();

        if (diagnostics.Any(diagnostic => diagnostic.IsError) || workspace.Presentations.Count != 1)
        {
            PrintDiagnostics(diagnostics, workspace.Root);
            fail();
            return;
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

        foreach (var template in workspace.Templates)
        {
            OperationCancellation.Checkpoint("check-template");

            try
            {
                var analysis = WordAuthoring.Analyze(template, workspace.Document, workspace.Values.Values, yolo);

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
                        template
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

        Console.WriteLine("Sources");

        foreach (var item in workspace.Sources.OrderBy(x => Rel(workspace.Root, x), StringComparer.Ordinal))
        {
            Console.WriteLine($"  {Rel(workspace.Root, item)}");
        }

        Console.WriteLine("Templates");

        foreach (var item in workspace.Templates.OrderBy(x => Rel(workspace.Root, x), StringComparer.Ordinal))
        {
            Console.WriteLine($"  {Rel(workspace.Root, item)}");
        }

        Console.WriteLine("Presentations");

        foreach (var declaration in workspace.Values.Presentations)
        {
            Console.WriteLine($"  {declaration.Id}");
            Console.WriteLine($"    template: {declaration.Template}");

            foreach (var source in declaration.Sources)
            {
                Console.WriteLine($"    source:   {source}");
            }

            Console.WriteLine($"    output:   {declaration.Output}");
        }

        Console.WriteLine("References");

        foreach (var id in PublicIds(workspace.Document.References.Keys))
        {
            Console.WriteLine($"  {id}  section");
        }

        foreach (var id in PublicIds(workspace.Document.Tables.Keys))
        {
            Console.WriteLine($"  {id}  table");
        }

        foreach (var id in PublicIds(workspace.Document.Figures.Keys))
        {
            Console.WriteLine($"  {id}  figure");
        }
    }

    /// <summary>Authored IDs only, in stable order; private processing keys are never listed or selectable.</summary>
    private static IEnumerable<string> PublicIds(IEnumerable<string> keys) =>
        keys.Where(key => AuthoredIdentity.PublicId(key) is not null).OrderBy(x => x, StringComparer.Ordinal);

    private static int PublicReferenceCount(YadgDocument document) =>
        PublicIds(document.References.Keys).Count()
        + PublicIds(document.Tables.Keys).Count()
        + PublicIds(document.Figures.Keys).Count();

    private static Command CreateInitCommand(Action fail)
    {
        Command command = new("init", "Create a starter YADG workspace without overwriting existing files.");

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        command.Add(workspace);

        Option<bool> example = new("--example")
        {
            Description = "Create the complete embedded example workspace instead of the minimal starter."
        };

        command.Add(example);

        command.SetAction(
            result =>
            {
                var root = Path.GetFullPath(result.GetValue(workspace)?.FullName ?? Directory.GetCurrentDirectory());

                if (result.GetValue(example))
                {
                    ExampleWorkspace.Initialize(root, fail);
                    return;
                }

                var owned = new[] { "YADG.md", "content.md", "YadgTemplates" }.Select(name => Path.Combine(root, name)).Where(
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
                    yadg:
                      version: 1
                    # Optional workspace settings (uncomment only what you use):
                    # values:
                    #   release: "1.2"
                    # markdown:
                    #   # thematicBreak: error|ignore  (omit for format defaults: DOCX native rule, PPTX error)
                    #   codeInline: style
                    # diagrams:
                    #   autoDetect: false
                    #   diagramforgeTheme: themes/brand.json
                    # references:
                    #   figures: number
                    # presentations:
                    #   - id: overview
                    #     template: YadgTemplates/overview.pptx
                    #     sources:
                    #       - slides/overview.md
                    #     output: overview.pptx
                    # publish:
                    #   path: ./Published
                    ---
                    
                    # Workspace guidance
                    
                    - DOCX: add a prepared template in YadgTemplates with {{content:introduction}}.
                    - PPTX: configure a named deck in presentations and add a prepared PPTX template and slide Markdown. For PPTX-only use, remove or repurpose the starter content.md; unassigned Markdown is discovered as DOCX content.
                    - DiagramForge is built in; no external producer or theme is required.
                    - Run yadg check --list, then yadg build. Render and publish are DOCX-only.
                    
                    Guides: https://github.com/carlrabbit/yadg/blob/main/docs/user/GETTING-STARTED.md
                    Configuration: https://github.com/carlrabbit/yadg/blob/main/docs/user/CONFIGURATION.md
                    Presentations: https://github.com/carlrabbit/yadg/blob/main/docs/user/PRESENTATIONS.md
                    """ + "\n"
                    );

                    File.WriteAllText(
                        Path.Combine(root, "content.md"),
                        "# Introduction {#introduction}\n\nAdd your document content here.\n"
                    );

                    Console.WriteLine(
                        $"Initialized workspace at {root}. For DOCX, add a prepared template with {{{{content:introduction}}}} in YadgTemplates. For PPTX, configure a named deck in YADG.md and remove or repurpose content.md if no DOCX is needed. See YADG.md, then run yadg check --list."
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

    private static Command CreateInspectCommand(Action fail)
    {
        Command command = new("inspect", "Inspect template resources.");
        Command styles = new("styles", "List Word styles, aliases, visibility, and numbering information.");

        Option<DirectoryInfo?> workspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        Option<string?> template = new("--template")
        {
            Description = "One top-level DOCX template filename."
        };

        styles.Add(workspace);
        styles.Add(template);

        styles.SetAction(
            result =>
            {
                var root = Path.GetFullPath(result.GetValue(workspace)?.FullName ?? Directory.GetCurrentDirectory());
                var dir = Path.Combine(root, "YadgTemplates");
                var requested = result.GetValue(template);

                if (!Directory.Exists(dir))
                {
                    Console.Error.WriteLine("error YADG-INSPECT-001: Missing YadgTemplates directory.");
                    fail();
                    return;
                }

                var files = Directory.EnumerateFiles(dir, "*.docx", SearchOption.TopDirectoryOnly).OrderBy(
                    Path.GetFileName,
                    StringComparer.Ordinal
                ).ToArray();

                if (requested is not null)
                {
                    files = files.Where(
                        f => string.Equals(Path.GetFileName(f), requested, StringComparison.OrdinalIgnoreCase)
                    ).ToArray();
                }

                if (files.Length == 0)
                {
                    Console.Error.WriteLine("error YADG-INSPECT-001: No matching top-level DOCX template was found.");
                    fail();
                    return;
                }

                foreach (var file in files)
                {
                    try
                    {
                        foreach (var line in WordAuthoring.InspectStyles(file))
                        {
                            Console.WriteLine($"{Path.GetFileName(file)}: {line}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine(
                            $"error YADG-INSPECT-002 {Path.GetRelativePath(root, file)}: {ex.Message}"
                        );

                        fail();
                    }
                }
            }
        );

        Command templateCommand = new(
            "template",
            "Explain YADG presentation roles, examples, locations, and fallback choices."
        );

        Option<DirectoryInfo?> templateWorkspace = new("--workspace")
        {
            Description = "Workspace root; defaults to the current directory."
        };

        Option<string?> templateFile = new("--template")
        {
            Description = "One top-level DOCX template filename."
        };

        templateCommand.Add(templateWorkspace);
        templateCommand.Add(templateFile);

        templateCommand.SetAction(
            result =>
            {
                var root = Path.GetFullPath(
                    result.GetValue(templateWorkspace)?.FullName ?? Directory.GetCurrentDirectory()
                );

                var directory = Path.Combine(root, "YadgTemplates");
                var requested = result.GetValue(templateFile);

                if (!Directory.Exists(directory))
                {
                    Console.Error.WriteLine("error YADG-INSPECT-001: Missing YadgTemplates directory.");
                    fail();
                    return;
                }

                var files = Directory.EnumerateFiles(directory, "*.docx", SearchOption.TopDirectoryOnly).OrderBy(
                    Path.GetFileName,
                    StringComparer.Ordinal
                ).ToArray();

                if (requested is not null)
                {
                    files = files.Where(
                        f => string.Equals(Path.GetFileName(f), requested, StringComparison.OrdinalIgnoreCase)
                    ).ToArray();
                }

                if (files.Length == 0)
                {
                    Console.Error.WriteLine("error YADG-INSPECT-001: No matching top-level DOCX template was found.");
                    fail();
                    return;
                }

                foreach (var file in files)
                {
                    try
                    {
                        foreach (var line in WordAuthoring.InspectTemplate(file, root))
                        {
                            Console.WriteLine(line);
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine(
                            $"error YADG-INSPECT-003 {Path.GetRelativePath(root, file)}: {ex.Message}"
                        );

                        fail();
                    }
                }
            }
        );

        command.Add(styles);
        command.Add(templateCommand);
        return command;
    }

    private static RenderResult RunStagedRenderer(
        string rendererId,
        string workspaceRoot,
        string? rendererPath,
        bool verbose
    )
    {
        var stage = Path.Combine(workspaceRoot, ".yadg-yolo-stage-" + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(Path.Combine(stage, "YadgPreWords"));

            foreach (var input in Directory.EnumerateFiles(
                Path.Combine(workspaceRoot, "YadgPreWords"),
                "*.docx",
                SearchOption.TopDirectoryOnly
            ))
            {
                File.Copy(input, Path.Combine(stage, "YadgPreWords", Path.GetFileName(input)), true);
            }

            RenderResult result;

            if (rendererId.Equals("word", StringComparison.OrdinalIgnoreCase))
            {
                var clock = Stopwatch.StartNew();

                if (verbose)
                {
                    Console.Error.WriteLine("[renderer] phase started: Microsoft Word staged render");
                }

                result = new WordRendererEngine().Render(stage);

                if (verbose)
                {
                    Console.Error.WriteLine(
                        $"[renderer] phase {(result.Success ? "complete" : "failed")}: Microsoft Word staged render; elapsed={clock.Elapsed.TotalMilliseconds:F0}ms"
                    );
                }
            }
            else
            {
                result = new LibreOfficeRenderer().Render(
                    stage,
                    rendererPath,
                    verbose ? message => Console.Error.WriteLine(message) : null
                );
            }

            if (!result.Success)
            {
                return result;
            }

            FinalizedOutputCommit.Commit(
                workspaceRoot,
                Path.Combine(stage, "YadgWords"),
                result.ActualRenderer == "libreoffice" ? Path.Combine(stage, "YadgPdfs") : null
            );

            return result;
        }
        catch (Exception ex) when (ex is not OperationCancelledException)
        {
            return new(
                false,
                new[] {
                    new RendererDiagnostic(
                        "YADG-YOLO-STAGE-001",
                        $"Staged renderer output could not be committed safely: {ex.Message}"
                    )
                },
                ActualRenderer: rendererId
            );
        }
        finally
        {
            try
            {
                if (Directory.Exists(stage))
                {
                    Directory.Delete(stage, true);
                }
            }
            catch
            {
            }
        }
    }
}
