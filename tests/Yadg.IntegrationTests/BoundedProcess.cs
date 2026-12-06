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
            try
            {
                process.StandardOutput.Close();
                process.StandardError.Close();
            }
            catch
            {
            }

            throw new TimeoutException(
                $"Process '{startInfo.FileName}' exited, but its output did not reach end-of-stream within {CleanupBudget.TotalSeconds:F0} s; a descendant still holds the pipes."
            );
        }

        return (process.ExitCode, stdout.Result, stderr.Result);
    }

    private static int ToMilliseconds(TimeSpan value) => (int)Math.Min(value.TotalMilliseconds, int.MaxValue);
}
