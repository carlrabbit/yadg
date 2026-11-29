namespace Yadg.IntegrationTests;

/// <summary>
/// xUnit collection for every test class that runs the CLI entry point in this process or starts LibreOffice/Word.
/// The CLI keeps process-wide state (its exit-code holder and the cooperative cancellation request), and concurrent
/// Office/LibreOffice startups exceed the renderer's UNO bound under load, so these classes run serially rather than in parallel.
/// </summary>
public static class CliProcessCollection
{
    public const string Name = "CliProcess";
}
