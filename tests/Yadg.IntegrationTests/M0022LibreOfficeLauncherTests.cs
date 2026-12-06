using System.Diagnostics;
using Yadg.Renderer;

namespace Yadg.IntegrationTests;

/// <summary>M0022 A5 (issue #33): Windows launcher resolution and the bounded LibreOffice version probe.</summary>
// Serial with the other CLI/process classes: the PATH-mutating discovery test must not overlap any child that resolves PATH.
[Collection(CliProcessCollection.Name)]
public sealed class M0022LibreOfficeLauncherTests
{
    [Fact]
    public void Explicit_soffice_exe_resolves_to_the_sibling_console_launcher()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var root = TempRoot();
        var program = Path.Combine(root.Path, "program");

        Directory.CreateDirectory(program);

        var exe = Path.Combine(program, "soffice.exe");
        var com = Path.Combine(program, "soffice.com");

        File.WriteAllText(exe, string.Empty);
        File.WriteAllText(com, string.Empty);

        List<RendererDiagnostic> diagnostics = new();
        var fromExe = LibreOfficeRenderer.ResolveExecutable(exe, diagnostics);
        var fromCom = LibreOfficeRenderer.ResolveExecutable(com, diagnostics);

        Assert.Empty(diagnostics);
        Assert.Equal(com, fromExe, ignoreCase: true);
        Assert.Equal(com, fromCom, ignoreCase: true);
    }

    [Fact]
    public void Explicit_soffice_exe_selection_is_reported_in_verbose_output()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var root = TempRoot();
        var program = Path.Combine(root.Path, "program");

        Directory.CreateDirectory(program);

        var exe = Path.Combine(program, "soffice.exe");

        File.WriteAllText(exe, string.Empty);
        File.WriteAllText(Path.Combine(program, "soffice.com"), string.Empty);

        List<string> messages = new();
        var resolved = LibreOfficeRenderer.ResolveExecutable(exe, new List<RendererDiagnostic>(), messages.Add);

        Assert.NotNull(resolved);

        var message = Assert.Single(messages);

        Assert.Contains("soffice.com", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("sibling console launcher used instead of", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_requested_soffice_exe_stays_a_missing_path_even_with_a_sibling_com()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var root = TempRoot();
        var program = Path.Combine(root.Path, "program");

        Directory.CreateDirectory(program);
        File.WriteAllText(Path.Combine(program, "soffice.com"), string.Empty);

        var exe = Path.Combine(program, "soffice.exe");

        List<RendererDiagnostic> diagnostics = new();
        var resolved = LibreOfficeRenderer.ResolveExecutable(exe, diagnostics);

        Assert.Null(resolved);

        var diagnostic = Assert.Single(diagnostics);

        Assert.Equal("YADG-RENDER-004", diagnostic.Code);
    }

    [Fact]
    public void Soffice_exe_without_a_sibling_and_custom_launchers_keep_the_requested_path()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var root = TempRoot();
        var bare = Path.Combine(root.Path, "bare");
        var custom = Path.Combine(root.Path, "custom");

        Directory.CreateDirectory(bare);
        Directory.CreateDirectory(custom);

        var bareExe = Path.Combine(bare, "soffice.exe");

        File.WriteAllText(bareExe, string.Empty);

        var customExe = Path.Combine(custom, "office-launcher.exe");

        File.WriteAllText(customExe, string.Empty);
        File.WriteAllText(Path.Combine(custom, "soffice.com"), string.Empty);

        List<RendererDiagnostic> diagnostics = new();

        Assert.Equal(bareExe, LibreOfficeRenderer.ResolveExecutable(bareExe, diagnostics));
        Assert.Equal(customExe, LibreOfficeRenderer.ResolveExecutable(customExe, diagnostics));
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void Path_discovery_prefers_the_sibling_console_launcher_and_keeps_search_order()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        using var root = TempRoot();
        var withBoth = Path.Combine(root.Path, "both");
        var exeOnly = Path.Combine(root.Path, "exe-only");

        Directory.CreateDirectory(withBoth);
        Directory.CreateDirectory(exeOnly);
        File.WriteAllText(Path.Combine(withBoth, "soffice.exe"), string.Empty);
        File.WriteAllText(Path.Combine(withBoth, "soffice.com"), string.Empty);
        File.WriteAllText(Path.Combine(exeOnly, "soffice.exe"), string.Empty);

        var originalPath = Environment.GetEnvironmentVariable("PATH");

        try
        {
            Environment.SetEnvironmentVariable("PATH", withBoth + Path.PathSeparator + exeOnly);

            var fromBoth = LibreOfficeRenderer.ResolveExecutable(null, new List<RendererDiagnostic>());

            Assert.Equal(Path.Combine(withBoth, "soffice.com"), fromBoth, ignoreCase: true);

            Environment.SetEnvironmentVariable("PATH", exeOnly + Path.PathSeparator + withBoth);

            var fromExeOnly = LibreOfficeRenderer.ResolveExecutable(null, new List<RendererDiagnostic>());

            Assert.Equal(Path.Combine(exeOnly, "soffice.exe"), fromExeOnly, ignoreCase: true);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
        }
    }

    [Fact]
    public void Probe_returns_the_output_of_a_normally_exiting_launcher()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        List<RendererDiagnostic> diagnostics = new();

        var text = LibreOfficeRenderer.ProbeVersion(
            CmdExecutable(),
            new[] { "/d", "/c", "echo LibreOffice test 7.0" },
            TimeSpan.FromSeconds(10),
            TimeSpan.FromSeconds(1),
            diagnostics
        );

        Assert.Empty(diagnostics);
        Assert.Contains("LibreOffice test 7.0", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Probe_reports_YADG_RENDER_017_promptly_when_the_launcher_outlives_the_deadline()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        List<RendererDiagnostic> diagnostics = new();
        var clock = Stopwatch.StartNew();

        var text = LibreOfficeRenderer.ProbeVersion(
            CmdExecutable(),
            new[] { "/d", "/c", $"{PingExecutable()} -n 30 127.0.0.1 > nul" },
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            diagnostics
        );

        Assert.Null(text);

        Assert.True(
            diagnostics.Count == 1 && diagnostics[0].Code == "YADG-RENDER-017",
            string.Join(" | ", diagnostics.Select(d => d.ToString()))
        );

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"Probe returned after {clock.Elapsed.TotalSeconds:F1} s.");
    }

    [Fact]
    public void Probe_reports_YADG_RENDER_017_when_the_launcher_exits_but_a_child_keeps_the_pipes_open()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        // The launcher exits at once; the started child inherits the redirected pipes and runs for about five seconds.
        // The probe must not report success, and must return near the deadline rather than wait for the child.
        List<RendererDiagnostic> diagnostics = new();
        var clock = Stopwatch.StartNew();

        var text = LibreOfficeRenderer.ProbeVersion(
            CmdExecutable(),
            new[] { "/d", "/c", $"start /b {PingExecutable()} -n 6 127.0.0.1" },
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            diagnostics
        );

        Assert.Null(text);
        Assert.Equal("YADG-RENDER-017", Assert.Single(diagnostics).Code);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(4), $"Probe returned after {clock.Elapsed.TotalSeconds:F1} s.");
    }

    [Fact]
    public void Probe_reports_YADG_RENDER_018_for_a_launcher_that_cannot_be_started()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        List<RendererDiagnostic> diagnostics = new();

        var text = LibreOfficeRenderer.ProbeVersion(
            Path.Combine(Path.GetTempPath(), "yadg-m0022-missing-" + Guid.NewGuid().ToString("N") + ".exe"),
            new[] { "--version" },
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            diagnostics
        );

        Assert.Null(text);
        Assert.Equal("YADG-RENDER-018", Assert.Single(diagnostics).Code);
    }

    [Fact]
    public void Owned_sweep_terminates_only_processes_carrying_this_session_identity_and_preserves_unrelated_ones()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var owned = Guid.NewGuid().ToString("N");
        var unrelated = Guid.NewGuid().ToString("N");
        var ownedProcess = StartMarkedPing(owned);
        var unrelatedProcess = StartMarkedPing(unrelated);

        try
        {
            Assert.Contains(ownedProcess.Id, LibreOfficeRenderer.FindProcessIdsByIdentity(owned));

            List<RendererDiagnostic> diagnostics = new();

            Assert.True(LibreOfficeRenderer.SweepOwnedProcesses(owned, diagnostics));
            Assert.Empty(diagnostics);
            Assert.True(ownedProcess.WaitForExit(10000));
            Assert.Empty(LibreOfficeRenderer.FindProcessIdsByIdentity(owned));

            // Only the owned identity is terminated; the unrelated marked process is preserved.
            Assert.False(unrelatedProcess.HasExited);
            Assert.Contains(unrelatedProcess.Id, LibreOfficeRenderer.FindProcessIdsByIdentity(unrelated));
        }
        finally
        {
            KillQuietly(ownedProcess);
            KillQuietly(unrelatedProcess);
        }
    }

    // The marker follows the ping: REM comments out everything after it, so a leading rem would end the cmd.exe at once.
    // The marker stays on this cmd.exe's own command line for as long as the ping runs.
    private static Process StartMarkedPing(string marker)
    {
        ProcessStartInfo info = new(CmdExecutable())
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };

        info.ArgumentList.Add("/d");
        info.ArgumentList.Add("/c");
        info.ArgumentList.Add($"{PingExecutable()} -n 120 127.0.0.1 > nul & rem {marker}");

        return Process.Start(info)!;
    }

    private static void KillQuietly(Process process)
    {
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
    }

    // cmd.exe may run with a PATH that omits System32 on some hosts, so the child is addressed absolutely.
    // The system directory contains no spaces, so the command line needs no embedded quotes.
    private static string PingExecutable() => Path.Combine(Environment.SystemDirectory, "PING.EXE");

    private static string CmdExecutable() => Path.Combine(Environment.SystemDirectory, "cmd.exe");

    private static TempRootDirectory TempRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), "yadg-m0022-lo-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(path);
        return new TempRootDirectory(path);
    }

    private sealed class TempRootDirectory : IDisposable
    {
        public TempRootDirectory(string path) => Path = path;

        public string Path
        {
            get;
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
