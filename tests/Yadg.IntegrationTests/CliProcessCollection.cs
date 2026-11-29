namespace Yadg.IntegrationTests;

/// <summary>
/// xUnit collection for every test class that runs the CLI entry point in this process. The CLI keeps process-wide
/// state (its exit-code holder and the cooperative cancellation request), so these classes run serially rather than in parallel.
/// </summary>
public static class CliProcessCollection
{
    public const string Name = "CliProcess";
}
