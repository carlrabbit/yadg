using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Yadg.Core;

namespace Yadg.Renderer;

public sealed record RendererDiagnostic(
    string Code,
    string Message,
    string? Location = null
)
{
    public override string ToString() => Location is null ? $"{Code}: {Message}" : $"{Code}: {Location}: {Message}";
}

public sealed record RenderResult(
    bool Success,
    IReadOnlyList<RendererDiagnostic> Diagnostics,
    string? RuntimeVersion = null,
    string? Executable = null,
    string? ProfileIdentity = null,
    string ActualRenderer = "unknown"
);

public sealed class LibreOfficeRenderer
{
    private const int TimeoutMs = 30000;

    // Bounded lifecycle for one isolated LibreOffice invocation (M0022 correction, Planner review item 1).
    internal const int ShutdownTimeoutMs = 15000;
    internal const int OfficeExitTimeoutMs = 10000;
    internal const int StreamDrainTimeoutMs = 5000;
    internal const int OwnedSweepTimeoutMs = 15000;

    public RenderResult Render(
        string workspaceRoot,
        string? rendererPath = null,
        Action<string>? verbose = null
    )
    {
        var renderClock = Stopwatch.StartNew();

        void Log(string message) => verbose?.Invoke($"[renderer +{renderClock.Elapsed.TotalSeconds:F3}s] {message}");

        void StartPhase(string phase, string? input = null) =>
            Log($"phase started: {phase}" + (input is null ? string.Empty : $"; input={input}"));

        void Timed(
            string phase,
            Stopwatch clock,
            string? input = null
        ) =>
            Log(
                $"phase complete: {phase}; elapsed={clock.Elapsed.TotalMilliseconds:F0}ms" + (input is null
                    ? string.Empty
                    : $"; input={input}")
            );

        RenderResult FailWithTotal(
            List<RendererDiagnostic> items,
            string code,
            string message,
            string? version = null,
            string? executable = null,
            string? profile = null
        )
        {
            Timed("total render", renderClock);
            return Fail(items, code, message, version, executable, profile);
        }

        List<RendererDiagnostic> diagnostics = new();
        var root = Path.GetFullPath(workspaceRoot);

        if (!Directory.Exists(root))
        {
            return FailWithTotal(diagnostics, "YADG-RENDER-001", $"Workspace directory does not exist: '{root}'.");
        }

        var preWords = Path.Combine(root, "YadgPreWords");

        if (!Directory.Exists(preWords))
        {
            return FailWithTotal(diagnostics, "YADG-RENDER-002", $"Missing authored-input directory '{preWords}'.");
        }

        var inputs = Directory.EnumerateFiles(preWords, "*.docx", SearchOption.TopDirectoryOnly).OrderBy(
            p => p,
            StringComparer.Ordinal
        ).ToArray();

        if (inputs.Length == 0)
        {
            return FailWithTotal(
                diagnostics,
                "YADG-RENDER-003",
                $"No top-level DOCX inputs were found in '{preWords}'."
            );
        }

        var phaseClock = Stopwatch.StartNew();

        StartPhase("runtime/executable resolution");

        var executable = ResolveExecutable(rendererPath, diagnostics, Log);

        Timed("runtime/executable resolution", phaseClock);

        if (executable is null)
        {
            Timed("total render", renderClock);
            return new(false, diagnostics, ActualRenderer: "libreoffice");
        }

        phaseClock.Restart();
        StartPhase("version/runtime discovery");

        var version = ReadVersion(executable, diagnostics);

        Timed("version/runtime discovery", phaseClock);

        if (version is null)
        {
            Timed("total render", renderClock);
            return new(false, diagnostics, null, executable, ActualRenderer: "libreoffice");
        }

        phaseClock.Restart();
        StartPhase("UNO runtime resolution");

        var python = ResolvePython(executable, diagnostics);

        Timed("UNO runtime resolution", phaseClock);

        if (python is null)
        {
            Timed("total render", renderClock);
            return new(false, diagnostics, version, executable, ActualRenderer: "libreoffice");
        }

        phaseClock.Restart();
        StartPhase("UNO sidecar resolution");

        var sidecar = Path.Combine(AppContext.BaseDirectory, "uno_renderer.py");

        if (!File.Exists(sidecar))
        {
            return FailWithTotal(diagnostics, "YADG-RENDER-006", $"Renderer UNO sidecar is missing: '{sidecar}'.");
        }

        Timed("UNO sidecar resolution", phaseClock);

        var words = Path.Combine(root, "YadgWords");
        var pdfs = Path.Combine(root, "YadgPdfs");
        var sessionId = Guid.NewGuid().ToString("N");
        var sessionRoot = Path.Combine(Path.GetTempPath(), "yadg-lo-" + sessionId);
        var profile = Path.Combine(sessionRoot, "profile");
        var stage = Path.Combine(sessionRoot, "stage");

        Directory.CreateDirectory(profile);
        Directory.CreateDirectory(stage);

        var port = GetFreePort();
        Process? office = null;
        Task officeOutputTask = Task.CompletedTask;
        bool officeStopped = false;

        try
        {
            phaseClock.Restart();
            StartPhase($"isolated session/process start; session={sessionId}");
            office = StartOffice(executable, profile, port, diagnostics);

            if (office is null)
            {
                return new(false, diagnostics, version, executable, sessionId, "libreoffice");
            }

            officeOutputTask = DrainChildOutputAsync(office.StandardOutput, office.StandardError, null, null);
            Timed($"isolated session/process start; session={sessionId}", phaseClock);

            foreach (var input in inputs)
            {
                // Each document is an independent unit: a request is acknowledged here, never inside the synchronous sidecar.
                OperationCancellation.Checkpoint("renderer-document");

                var inputName = Path.GetFileName(input);
                var inputClock = Stopwatch.StartNew();
                var stagedInput = Path.Combine(stage, "input-" + Path.GetFileName(input));

                phaseClock.Restart();
                StartPhase("per-document package normalization", inputName);
                NormalizeImageRelationships(input, stagedInput);
                Timed("per-document package normalization", phaseClock, inputName);

                var stagedDocx = Path.Combine(stage, Path.GetFileName(input));
                var stagedPdf = Path.Combine(stage, Path.GetFileNameWithoutExtension(input) + ".pdf");

                var sidecarResult = RunSidecar(
                    python,
                    sidecar,
                    port,
                    stagedInput,
                    stagedDocx,
                    stagedPdf,
                    diagnostics,
                    verbose is null ? null : Log,
                    inputName
                );

                if (!sidecarResult)
                {
                    Timed("per-document total", inputClock, inputName);
                    return new(false, diagnostics, version, executable, sessionId, "libreoffice");
                }

                phaseClock.Restart();
                StartPhase("output validation", inputName);

                if (!File.Exists(stagedDocx) || new FileInfo(stagedDocx).Length == 0)
                {
                    Timed("per-document total", inputClock, inputName);

                    return Fail(
                        diagnostics,
                        "YADG-RENDER-014",
                        $"LibreOffice did not produce a non-empty DOCX for '{input}'.",
                        version,
                        executable,
                        sessionId
                    );
                }

                if (!File.Exists(stagedPdf) || new FileInfo(stagedPdf).Length == 0)
                {
                    Timed("per-document total", inputClock, inputName);

                    return Fail(
                        diagnostics,
                        "YADG-RENDER-015",
                        $"LibreOffice did not produce a non-empty PDF for '{input}'.",
                        version,
                        executable,
                        sessionId
                    );
                }

                Timed("output validation", phaseClock, inputName);
                Timed("per-document total", inputClock, inputName);
            }

            // The owned LibreOffice invocation is stopped and verified before any output is committed.
            if (!StopOwnedOffice(python, sidecar, port, sessionId, office, officeOutputTask, diagnostics))
            {
                return Fail(
                    diagnostics,
                    "YADG-RENDER-019",
                    "LibreOffice owned process cleanup could not be verified; no outputs were committed.",
                    version,
                    executable,
                    sessionId
                );
            }

            officeStopped = true;

            var stagedWords = Path.Combine(stage, "YadgWords");
            var stagedPdfs = Path.Combine(stage, "YadgPdfs");

            Directory.CreateDirectory(stagedWords);
            Directory.CreateDirectory(stagedPdfs);
            phaseClock.Restart();
            StartPhase("output validation/commit");

            foreach (var input in inputs)
            {
                File.Move(
                    Path.Combine(stage, Path.GetFileName(input)),
                    Path.Combine(stagedWords, Path.GetFileName(input))
                );

                File.Move(
                    Path.Combine(stage, Path.GetFileNameWithoutExtension(input) + ".pdf"),
                    Path.Combine(stagedPdfs, Path.GetFileNameWithoutExtension(input) + ".pdf")
                );
            }

            FinalizedOutputCommit.Commit(root, stagedWords, stagedPdfs);
            Timed("output validation/commit", phaseClock);
            return new(true, diagnostics, version, executable, sessionId, "libreoffice");
        }
        catch (Exception ex) when (ex is not OperationCancelledException)
        {
            return Fail(
                diagnostics,
                "YADG-RENDER-016",
                $"LibreOffice rendering failed: {ex.Message}",
                version,
                executable,
                sessionId
            );
        }
        finally
        {
            phaseClock.Restart();

            // Failure and cancellation paths reach here without a committed stop; the same bounded lifecycle applies.
            if (!officeStopped && office is not null)
            {
                StopOwnedOffice(python, sidecar, port, sessionId, office, officeOutputTask, diagnostics);
            }

            try
            {
                office?.Dispose();
            }
            catch
            {
            }

            try
            {
                if (Directory.Exists(sessionRoot))
                {
                    Directory.Delete(sessionRoot, true);
                }
            }
            catch
            {
            }

            Timed("cleanup", phaseClock);
            Timed("total render", renderClock);
        }
    }

    private static Process? StartOffice(
        string executable,
        string profile,
        int port,
        List<RendererDiagnostic> diagnostics
    )
    {
        var profileUrl = new Uri(profile + Path.DirectorySeparatorChar).AbsoluteUri;

        ProcessStartInfo info = new(
            executable,
            $"--headless --norestore --nofirststartwizard --nodefault --nolockcheck --accept=socket,host=127.0.0.1,port={port};urp;StarOffice.ComponentContext -env:UserInstallation={profileUrl}"
        )
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };

        var process = Process.Start(info);

        if (process is null)
        {
            diagnostics.Add(new("YADG-RENDER-007", "Unable to start LibreOffice."));
            return null;
        }

        return process;
    }

    internal static bool RunSidecar(
        string python,
        string sidecar,
        int port,
        string input,
        string docx,
        string pdf,
        List<RendererDiagnostic> diagnostics,
        Action<string>? verbose,
        string inputIdentity,
        int timeoutMs = TimeoutMs
    )
    {
        ProcessStartInfo info = new(python)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        info.ArgumentList.Add(sidecar);
        info.ArgumentList.Add("--port");
        info.ArgumentList.Add(port.ToString());
        info.ArgumentList.Add("--input");
        info.ArgumentList.Add(input);
        info.ArgumentList.Add("--docx-output");
        info.ArgumentList.Add(docx);
        info.ArgumentList.Add("--pdf-output");
        info.ArgumentList.Add(pdf);

        using var process = Process.Start(info);

        if (process is null)
        {
            diagnostics.Add(new("YADG-RENDER-008", "Unable to start the LibreOffice UNO bridge."));
            return false;
        }

        var clock = Stopwatch.StartNew();
        var currentPhase = "UNO connect";
        var lastCompletedPhase = "none";
        object phaseLock = new();
        StringBuilder stdout = new();
        StringBuilder stderr = new();
        object outputLock = new();

        var stdoutTask = DrainSidecarStdoutAsync(
            process.StandardOutput,
            stdout,
            outputLock,
            phase =>
            {
                lock (phaseLock)
                {
                    currentPhase = phase.Current;

                    if (phase.Completed is not null)
                    {
                        lastCompletedPhase = phase.Completed;
                    }
                }

                if (phase.Message is not null)
                {
                    verbose?.Invoke(
                        $"[LibreOffice input={inputIdentity} +{clock.Elapsed.TotalSeconds:F3}s] {phase.Message}"
                    );
                }
            }
        );

        var stderrTask = CaptureChildOutputAsync(process.StandardError, stderr, outputLock);
        var waitTask = process.WaitForExitAsync();

        if (Task.WhenAny(waitTask, Task.Delay(timeoutMs)).GetAwaiter().GetResult() != waitTask)
        {
            var elapsed = clock.Elapsed;
            string timeoutPhase;
            string timeoutLastCompleted;

            lock (phaseLock)
            {
                timeoutPhase = currentPhase;
                timeoutLastCompleted = lastCompletedPhase;
            }

            try
            {
                process.Kill(true);
            }
            catch
            {
            }

            // Bounded: a descendant that inherited the pipes must not keep the timeout path waiting for EOF.
            WaitForReaders(new Task[] { waitTask }, TimeSpan.FromMilliseconds(StreamDrainTimeoutMs));

            if (!WaitForReaders(new Task[] { stdoutTask, stderrTask }, TimeSpan.FromMilliseconds(StreamDrainTimeoutMs)))
            {
                CloseRedirectedStreams(process);
            }

            diagnostics.Add(
                new(
                    "YADG-RENDER-009",
                    $"Timed out waiting for the LibreOffice UNO operation after {timeoutMs} ms (timeout={timeoutMs} ms; elapsed={elapsed.TotalMilliseconds:F0} ms; input='{inputIdentity}'; current phase='{timeoutPhase}'; last completed phase='{timeoutLastCompleted}')."
                )
            );

            return false;
        }

        if (!WaitForReaders(new Task[] { stdoutTask, stderrTask }, TimeSpan.FromMilliseconds(StreamDrainTimeoutMs)))
        {
            CloseRedirectedStreams(process);

            diagnostics.Add(
                new(
                    "YADG-RENDER-009",
                    $"LibreOffice UNO bridge output did not reach end-of-stream within {StreamDrainTimeoutMs} ms after the operation exited (input='{inputIdentity}')."
                )
            );

            return false;
        }

        string resultOutput;
        string stderrOutput;

        lock (outputLock)
        {
            resultOutput = stdout.ToString();
            stderrOutput = stderr.ToString();
        }

        var lines = resultOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var resultLine = lines.LastOrDefault();
        var childOutput = string.Join(Environment.NewLine, lines.Take(lines.Length - (resultLine is null ? 0 : 1)));

        if (childOutput.Length > 0)
        {
            verbose?.Invoke($"[LibreOffice input={inputIdentity}] sidecar output: {childOutput}");
        }

        if (process.ExitCode != 0)
        {
            diagnostics.Add(
                new("YADG-RENDER-010", $"LibreOffice UNO operation failed for '{input}': {resultLine} {stderrOutput}")
            );

            return false;
        }

        try
        {
            using var json = JsonDocument.Parse(resultLine ?? string.Empty);

            if (!json.RootElement.GetProperty("ok").GetBoolean())
            {
                diagnostics.Add(
                    new(
                        "YADG-RENDER-011",
                        json.RootElement.GetProperty("error").GetString() ?? "LibreOffice reported an unspecified failure.",
                        input
                    )
                );

                return false;
            }
        }
        catch (Exception ex)
        {
            diagnostics.Add(
                new("YADG-RENDER-012", $"LibreOffice UNO bridge returned invalid status: {ex.Message}", input)
            );

            return false;
        }

        return true;
    }

    // Stops everything this invocation started and returns true only when each owned element is verified gone:
    // 1. graceful UNO Desktop terminate through a bounded sidecar invocation;
    // 2. bounded wait for the launcher, then a tree kill if it is still alive;
    // 3. a sweep for processes whose command line carries this session's unique identity (never by executable name);
    // 4. bounded pipe drain, closing the redirected streams if a surviving holder keeps them open.
    internal static bool StopOwnedOffice(
        string python,
        string sidecar,
        int port,
        string sessionId,
        Process office,
        Task officeOutputTask,
        List<RendererDiagnostic> diagnostics
    )
    {
        bool verified = true;

        if (!office.HasExited)
        {
            RunShutdownSidecar(python, sidecar, port);
        }

        if (!WaitForExitBounded(office, OfficeExitTimeoutMs))
        {
            try
            {
                office.Kill(true);
            }
            catch
            {
            }

            verified = WaitForExitBounded(office, OfficeExitTimeoutMs);

            if (!verified)
            {
                diagnostics.Add(
                    new("YADG-RENDER-019", "LibreOffice launcher did not exit after graceful shutdown and a tree kill.")
                );
            }
        }

        if (!SweepOwnedProcesses(ProgramDirectoryOf(office), sessionId, diagnostics))
        {
            verified = false;
        }

        if (!WaitForReaders(new[] { officeOutputTask }, TimeSpan.FromMilliseconds(StreamDrainTimeoutMs)))
        {
            CloseRedirectedStreams(office);

            diagnostics.Add(
                new(
                    "YADG-RENDER-019",
                    "LibreOffice output pipes did not reach end-of-stream within the cleanup bound; redirected streams were closed."
                )
            );

            verified = false;
        }

        return verified;
    }

    // The directory of the known LibreOffice installation that started this invocation (the owned launcher and its worker live there).
    private static string ProgramDirectoryOf(Process office) =>
        Path.GetDirectoryName(office.StartInfo.FileName) ?? string.Empty;

    // Asks this invocation's UNO Desktop to terminate. The caller verifies the actual exit; a failed request is not trusted.
    private static void RunShutdownSidecar(
        string python,
        string sidecar,
        int port
    )
    {
        ProcessStartInfo info = new(python)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        info.ArgumentList.Add(sidecar);
        info.ArgumentList.Add("--port");
        info.ArgumentList.Add(port.ToString());
        info.ArgumentList.Add("--shutdown");

        try
        {
            using var process = Process.Start(info);

            if (process is null)
            {
                return;
            }

            Task[] readers = { process.StandardOutput.ReadToEndAsync(), process.StandardError.ReadToEndAsync() };

            if (!process.WaitForExit(ShutdownTimeoutMs))
            {
                try
                {
                    process.Kill(true);
                }
                catch
                {
                }

                WaitForExitBounded(process, StreamDrainTimeoutMs);
            }

            WaitForReaders(readers, TimeSpan.FromMilliseconds(StreamDrainTimeoutMs));
        }
        catch
        {
        }
    }

    private static bool WaitForExitBounded(Process process, int timeoutMs)
    {
        try
        {
            return process.WaitForExit(timeoutMs);
        }
        catch
        {
            return process.HasExited;
        }
    }

    private static void CloseRedirectedStreams(Process process)
    {
        try
        {
            process.StandardOutput.Close();
        }
        catch
        {
        }

        try
        {
            process.StandardError.Close();
        }
        catch
        {
        }
    }

    // A process this invocation owns: its executable lives in the known LibreOffice program directory, and its command line
    // carries this invocation's profile argument and its unique session folder. The start time pins the identity against PID reuse.
    internal sealed record OwnedProcess(
        int ProcessId,
        DateTime CreatedUtc,
        string ExecutablePath
    );

    // Kills the owned processes of this invocation, then re-checks. Only a verified empty re-check is success; a failed,
    // timed-out or malformed query is reported as YADG-RENDER-019 and never read as an empty set. Orphan detection needs the
    // Windows process query: on other platforms the caller verifies only the launcher exit and the redirected pipes.
    internal static bool SweepOwnedProcesses(
        string programDirectory,
        string sessionId,
        List<RendererDiagnostic> diagnostics
    )
    {
        if (!OperatingSystem.IsWindows())
        {
            return true;
        }

        try
        {
            foreach (var owned in FindOwnedProcesses(programDirectory, sessionId))
            {
                KillOwnedIfUnchanged(owned);
            }

            var remaining = FindOwnedProcesses(programDirectory, sessionId);

            if (remaining.Count > 0)
            {
                diagnostics.Add(
                    new(
                        "YADG-RENDER-019",
                        $"Owned LibreOffice processes survived the sweep (pids={string.Join(
                            ",",
                            remaining.Select(p => p.ProcessId)
                        )})."
                    )
                );

                return false;
            }

            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            diagnostics.Add(
                new(
                    "YADG-RENDER-019",
                    $"Owned process query failed; descendants are not verified gone: {ex.Message}"
                )
            );

            return false;
        }
    }

    // Path of the Windows PowerShell host, resolved from the system directory. Tests replace it to force a query failure.
    internal static string OwnedQueryHost
    {
        get; set;
    } = Path.Combine(
        Environment.SystemDirectory,
        "WindowsPowerShell",
        "v1.0",
        "powershell.exe"
    );

    private const string OwnedQuerySentinel = "YADG-OWNED-QUERY-END";

    // Windows only. The needles reach the query through its environment, so its own command line never contains them.
    // Output contract: zero or more "pid|creationUtc|executable" lines, then the sentinel. Anything else is a failure.
    internal static IReadOnlyList<OwnedProcess> FindOwnedProcesses(string programDirectory, string sessionId)
    {
        if (!Path.IsPathFullyQualified(programDirectory))
        {
            throw new ArgumentException(
                "The LibreOffice program directory must be an absolute path.",
                nameof(programDirectory)
            );
        }

        if (sessionId.Length != 32 || !sessionId.All(char.IsAsciiHexDigit))
        {
            throw new ArgumentException(
                "Process identity must be a 32-character hexadecimal session id.",
                nameof(sessionId)
            );
        }

        const string script =
            "$ErrorActionPreference = 'Stop'; " +
            "$program = $env:YADG_LO_PROGRAM + '\\'; " +
            "Get-CimInstance -ClassName Win32_Process -ErrorAction Stop | Where-Object { " +
            "$_.ExecutablePath -ne $null -and $_.CommandLine -ne $null -and " +
            "$_.ExecutablePath.StartsWith($program, [System.StringComparison]::OrdinalIgnoreCase) -and " +
            "$_.CommandLine.Contains($env:YADG_LO_PROFILE_ARG) -and $_.CommandLine.Contains($env:YADG_LO_SESSION) " +
            "} | ForEach-Object { $_.ProcessId.ToString() + '|' + $_.CreationDate.ToUniversalTime().ToString('o') + '|' + $_.ExecutablePath }; " +
            "Write-Output 'YADG-OWNED-QUERY-END'";

        ProcessStartInfo info = new(OwnedQueryHost)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        info.ArgumentList.Add("-NoProfile");
        info.ArgumentList.Add("-NonInteractive");
        info.ArgumentList.Add("-Command");
        info.ArgumentList.Add(script);
        info.Environment["YADG_LO_PROGRAM"] = programDirectory;
        info.Environment["YADG_LO_PROFILE_ARG"] = "-env:UserInstallation=";
        info.Environment["YADG_LO_SESSION"] = "yadg-lo-" + sessionId;

        using var process = Process.Start(info) ?? throw new InvalidOperationException(
            "The owned process query could not be started."
        );

        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        if (!WaitForExitBounded(process, OwnedSweepTimeoutMs))
        {
            try
            {
                process.Kill(true);
            }
            catch
            {
            }

            if (!WaitForReaders(new Task[] { stdout, stderr }, TimeSpan.FromMilliseconds(StreamDrainTimeoutMs)))
            {
                CloseRedirectedStreams(process);
            }

            throw new TimeoutException($"Owned process query did not finish within {OwnedSweepTimeoutMs} ms.");
        }

        if (!WaitForReaders(new Task[] { stdout, stderr }, TimeSpan.FromMilliseconds(StreamDrainTimeoutMs)))
        {
            CloseRedirectedStreams(process);
            throw new InvalidOperationException("Owned process query output did not reach end-of-stream.");
        }

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Owned process query exited with code {process.ExitCode}: {stderr.Result.Trim()}"
            );
        }

        var lines = stdout.Result.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (lines.Length == 0 || lines[^1] != OwnedQuerySentinel)
        {
            throw new InvalidOperationException("Owned process query returned no completion sentinel.");
        }

        List<OwnedProcess> owned = new();

        foreach (var line in lines.Take(lines.Length - 1))
        {
            var parts = line.Split('|', 3);

            if (parts.Length != 3
                || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                || !DateTimeOffset.TryParse(
                    parts[1],
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal,
                    out var created
                ))
            {
                throw new FormatException($"Owned process query returned an unrecognized line: '{line}'.");
            }

            owned.Add(new(id, created.UtcDateTime, parts[2]));
        }

        return owned;
    }

    // Terminates only the process the query observed: a reused PID has a different start time and is left alone.
    private static void KillOwnedIfUnchanged(OwnedProcess owned)
    {
        try
        {
            using var process = Process.GetProcessById(owned.ProcessId);

            if (Math.Abs((process.StartTime.ToUniversalTime() - owned.CreatedUtc).TotalSeconds) > 2)
            {
                return;
            }

            process.Kill(true);
        }
        catch (ArgumentException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
    }

    private sealed record SidecarPhase(
        string Current,
        string? Completed,
        string? Message
    );

    private static async Task DrainSidecarStdoutAsync(
        StreamReader reader,
        StringBuilder output,
        object sync,
        Action<SidecarPhase> phaseObserved
    )
    {
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            try
            {
                using var json = JsonDocument.Parse(line);
                var root = json.RootElement;

                if (root.TryGetProperty("type", out var type) && type.GetString() == "progress")
                {
                    var phase = root.GetProperty("phase").GetString() ?? "unknown";
                    var status = root.GetProperty("status").GetString();
                    var elapsed = root.TryGetProperty("elapsedMs", out var elapsedValue) ? elapsedValue.GetDouble() : 0d;

                    var duration = root.TryGetProperty("phaseMs", out var durationValue)
                        ? durationValue.GetDouble()
                        : (double?)null;

                    phaseObserved(
                        new(
                            status == "complete" ? $"after {phase}" : phase,
                            status == "complete" ? phase : null,
                            status == "complete"
                                ? $"phase complete: {phase}; phaseElapsed={duration.GetValueOrDefault():F0}ms; sidecarElapsed={elapsed:F0}ms"
                                : $"phase started: {phase}; sidecarElapsed={elapsed:F0}ms"
                        )
                    );

                    continue;
                }
            }
            catch (Exception)
            {
            }

            if (line.Length > 2048)
            {
                line = line[..2048] + "…";
            }

            lock (sync)
            {
                output.AppendLine(line);

                if (output.Length > 16_384)
                {
                    output.Remove(0, output.Length - 16_384);
                }
            }
        }
    }

    private static async Task CaptureChildOutputAsync(
        StreamReader reader,
        StringBuilder destination,
        object sync
    )
    {
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            // Keep diagnostics bounded while continuing to drain the pipe.
            if (line.Length > 2048)
            {
                line = line[..2048] + "…";
            }

            lock (sync)
            {
                destination.AppendLine(line);

                if (destination.Length > 16_384)
                {
                    destination.Remove(0, destination.Length - 16_384);
                }
            }
        }
    }

    private static async Task DrainChildOutputAsync(
        StreamReader stdout,
        StreamReader stderr,
        Action<string>? onOutput,
        Action<string>? onError
    )
    {
        await Task.WhenAll(DrainOne(stdout, onOutput), DrainOne(stderr, onError)).ConfigureAwait(false);

        static async Task DrainOne(StreamReader reader, Action<string>? sink)
        {
            if (sink is not null)
            {
                while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
                {
                    sink(line.Length > 2048 ? line[..2048] + "…" : line);
                }

                return;
            }

            char[] buffer = new char[4096];

            while (await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(false) > 0)
            {
            }
        }
    }

    internal static string? ResolveExecutable(
        string? requested,
        List<RendererDiagnostic> diagnostics,
        Action<string>? log = null
    )
    {
        if (!string.IsNullOrWhiteSpace(requested))
        {
            var path = Path.GetFullPath(requested);

            if (File.Exists(path))
            {
                return SelectExecutable(path, requested, log);
            }

            diagnostics.Add(new("YADG-RENDER-004", $"Specified LibreOffice executable does not exist: '{path}'."));
            return null;
        }

        var names = OperatingSystem.IsWindows()
            ? new[] { "soffice.com", "soffice.exe" }
            : new[] { "libreoffice", "soffice" };

        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(
            Path.PathSeparator,
            StringSplitOptions.RemoveEmptyEntries
        ))
        {
            foreach (var name in names)
            {
                var path = Path.Combine(directory, name);

                if (File.Exists(path))
                {
                    return SelectExecutable(path, null, log);
                }
            }
        }

        diagnostics.Add(
            new(
                "YADG-RENDER-005",
                "LibreOffice was not found on PATH. Provide --renderer-path with soffice.com/soffice.",
                null
            )
        );

        return null;
    }

    // On Windows, soffice.exe is a GUI-subsystem launcher whose redirected pipes can stay open after it exits.
    // soffice.com in the same directory is the console launcher and is used for probing and startup instead.
    internal static string SelectExecutable(
        string path,
        string? requested,
        Action<string>? log
    )
    {
        var selected = PreferSiblingConsoleLauncher(path);
        var origin = requested is null ? "discovered on PATH" : $"explicitly selected (requested '{requested}')";
        var sibling = selected == path ? string.Empty : $"; sibling console launcher used instead of '{path}'";

        log?.Invoke($"LibreOffice executable {origin}: '{selected}'{sibling}");
        return selected;
    }

    internal static string PreferSiblingConsoleLauncher(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return path;
        }

        var directory = Path.GetDirectoryName(path);

        if (directory is null
            || !string.Equals(Path.GetFileName(path), "soffice.exe", StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        var sibling = Path.Combine(directory, "soffice.com");

        return File.Exists(sibling) ? sibling : path;
    }

    private static string? ResolvePython(string executable, List<RendererDiagnostic> diagnostics)
    {
        var sibling = Path.Combine(Path.GetDirectoryName(executable)!, "python.exe");

        if (File.Exists(sibling))
        {
            return sibling;
        }

        diagnostics.Add(
            new("YADG-RENDER-013", "The selected LibreOffice installation has no bundled Python/UNO runtime.")
        );

        return null;
    }

    internal static readonly TimeSpan VersionProbeDeadline = TimeSpan.FromSeconds(10);
    internal static readonly TimeSpan VersionProbeCleanupBudget = TimeSpan.FromSeconds(1);

    private static string? ReadVersion(string executable, List<RendererDiagnostic> diagnostics) =>
        ProbeVersion(executable, new[] { "--version" }, VersionProbeDeadline, VersionProbeCleanupBudget, diagnostics);

    // Runs a probe whose output is only trusted when the process exits and both redirected pipes reach end-of-stream
    // within the deadline. A launcher that exits while a child keeps the pipes open is a timeout, not a success.
    // Cleanup is bounded by cleanupBudget; only the probe's own launcher and its descendants are terminated.
    internal static string? ProbeVersion(
        string executable,
        IReadOnlyList<string> arguments,
        TimeSpan deadline,
        TimeSpan cleanupBudget,
        List<RendererDiagnostic> diagnostics
    )
    {
        var clock = Stopwatch.StartNew();

        try
        {
            ProcessStartInfo startInfo = new(executable)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo);

            if (process is null)
            {
                diagnostics.Add(new("YADG-RENDER-018", "LibreOffice version detection failed."));
                return null;
            }

            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            Task[] readers = [stdout, stderr];

            var exited = process.WaitForExit(ToMilliseconds(Remaining(deadline, clock)));
            var drained = exited && WaitForReaders(readers, Remaining(deadline, clock));

            if (!drained)
            {
                var cleanup = Stopwatch.StartNew();

                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(true);
                    }
                }
                catch
                {
                }

                try
                {
                    process.WaitForExit(ToMilliseconds(Remaining(cleanupBudget, cleanup)));
                }
                catch
                {
                }

                if (!WaitForReaders(readers, Remaining(cleanupBudget, cleanup)))
                {
                    // Do not wait for EOF indefinitely: close the redirected pipes so the readers end.
                    CloseRedirectedStreams(process);
                }

                diagnostics.Add(
                    new(
                        "YADG-RENDER-017",
                        $"Timed out obtaining the LibreOffice runtime version (deadline={deadline.TotalMilliseconds:F0} ms). Redirected pipes were closed; a descendant that still holds them is not verified gone."
                    )
                );

                return null;
            }

            var text = (stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult()).Trim();

            if (process.ExitCode != 0 || text.Length == 0)
            {
                diagnostics.Add(new("YADG-RENDER-018", "LibreOffice version detection failed."));
                return null;
            }

            return text;
        }
        catch (Exception ex)
        {
            diagnostics.Add(new("YADG-RENDER-018", $"LibreOffice version detection failed: {ex.Message}"));
            return null;
        }
    }

    private static bool WaitForReaders(Task[] readers, TimeSpan timeout)
    {
        try
        {
            return Task.WaitAll(readers, ToMilliseconds(timeout));
        }
        catch (AggregateException)
        {
            return true;
        }
    }

    private static TimeSpan Remaining(TimeSpan budget, Stopwatch clock)
    {
        var left = budget - clock.Elapsed;

        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    private static int ToMilliseconds(TimeSpan value) => (int)Math.Min(value.TotalMilliseconds, int.MaxValue);

    private static int GetFreePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);

        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static void NormalizeImageRelationships(string input, string staged)
    {
        File.Copy(input, staged, true);

        using var archive = ZipFile.Open(staged, ZipArchiveMode.Update);

        var rootImages = archive.Entries.Where(
            e => e.FullName.StartsWith("media/", StringComparison.OrdinalIgnoreCase)
                && !e.FullName.EndsWith("/", StringComparison.Ordinal)
        ).ToArray();

        foreach (var source in rootImages)
        {
            var targetName = "word/" + source.FullName;
            var target = archive.CreateEntry(targetName, CompressionLevel.Optimal);

            using (var sourceStream = source.Open())
            using (var targetStream = target.Open())
            {
                sourceStream.CopyTo(targetStream);
            }

            List<(ZipArchiveEntry Entry, string Content)> replacements = new();

            foreach (var relationship in archive.Entries.Where(
                e => e.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)
                    || e.FullName.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase)
            ).ToArray())
            {
                string xml;

                using (var read = relationship.Open())
                using (var buffer = new MemoryStream())
                {
                    read.CopyTo(buffer);
                    xml = System.Text.Encoding.UTF8.GetString(buffer.ToArray());
                }

                // A document relationship is resolved relative to /word/, so use the
                // canonical relative target after moving the package part. Content
                // types use package-root part names and must not receive this rewrite.
                var updated = relationship.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)
                    ? xml.Replace("/" + source.FullName, targetName["word/".Length..], StringComparison.Ordinal)
                    : xml;

                if (!string.Equals(xml, updated, StringComparison.Ordinal))
                {
                    replacements.Add((relationship, updated));
                }
            }

            source.Delete();

            foreach (var (relationship, content) in replacements)
            {
                var name = relationship.FullName;

                relationship.Delete();

                var replacement = archive.CreateEntry(name, CompressionLevel.Optimal);
                using StreamWriter write = new(replacement.Open(), new System.Text.UTF8Encoding(false));

                write.Write(content);
            }
        }
    }

    private static RenderResult Fail(
        List<RendererDiagnostic> diagnostics,
        string code,
        string message,
        string? version = null,
        string? executable = null,
        string? profile = null
    )
    {
        diagnostics.Add(new(code, message));
        return new(false, diagnostics, version, executable, profile, "libreoffice");
    }
}
