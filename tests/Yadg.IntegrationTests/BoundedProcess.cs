using System.Diagnostics;

namespace Yadg.IntegrationTests;

/// <summary>
/// Runs a test child process with a single deadline. Both redirected pipes are drained concurrently from launch, so a child
/// that fills one pipe cannot deadlock the test, and no wait is unbounded. On timeout the child tree is killed and the pipes
/// are closed before the timeout is reported.
/// </summary>
internal static class BoundedProcess
{
    internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan CleanupBudget = TimeSpan.FromSeconds(10);

    internal static (int ExitCode, string StandardOutput, string StandardError) Run(
        ProcessStartInfo startInfo,
        TimeSpan? timeout = null
    )
    {
        var limit = timeout ?? DefaultTimeout;
        var startedAt = DateTime.Now;

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException(
            $"Process '{startInfo.FileName}' could not be started."
        );

        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(ToMilliseconds(limit)))
        {
            try
            {
                process.Kill(true);
            }
            catch
            {
            }

            process.WaitForExit(ToMilliseconds(CleanupBudget));

            try
            {
                process.StandardOutput.Close();
                process.StandardError.Close();
            }
            catch
            {
            }

            throw new TimeoutException(
                $"Process '{startInfo.FileName}' did not exit within {limit.TotalSeconds:F0} s; its process tree was killed."
            );
        }

        if (!Task.WaitAll(new[] { stdout, stderr }, ToMilliseconds(CleanupBudget)))
        {
            var candidates = ProcessesStartedSince(startedAt);

            try
            {
                process.StandardOutput.Close();
                process.StandardError.Close();
            }
            catch
            {
            }

            // The observation is exit plus no end-of-stream. The holder is not identified: a process created during the
            // wait is listed as a candidate, and no cause is asserted.
            throw new TimeoutException(
                $"Process '{startInfo.FileName}' (pid {process.Id}) exited with code {process.ExitCode}, but its redirected output did not reach end-of-stream within {CleanupBudget.TotalSeconds:F0} s. Processes started during the wait (candidates, unverified): {(candidates.Length == 0
                    ? "none"
                    : string.Join(", ", candidates))}."
            );
        }

        return (process.ExitCode, stdout.Result, stderr.Result);
    }

    private static int ToMilliseconds(TimeSpan value) => (int)Math.Min(value.TotalMilliseconds, int.MaxValue);

    // Diagnostic only, on the failure path: names of processes that started after the child, so a holder can be looked for.
    private static string[] ProcessesStartedSince(DateTime since)
    {
        List<string> names = new();

        foreach (var candidate in Process.GetProcesses())
        {
            try
            {
                if (candidate.StartTime >= since)
                {
                    names.Add($"{candidate.ProcessName}({candidate.Id})");
                }
            }
            catch
            {
            }
            finally
            {
                candidate.Dispose();
            }
        }

        return names.ToArray();
    }
}
