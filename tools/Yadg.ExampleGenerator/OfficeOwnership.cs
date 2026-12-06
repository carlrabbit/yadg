using System.Diagnostics;
using System.Runtime.Versioning;

namespace Yadg.ExampleGenerator;

// Conservative ownership for desktop Office automation (A4). The generator automates only an application instance it starts
// itself. A preexisting instance is refused before automation: it is never reused, closed or killed. The generator closes only
// documents it opened or created, and quits the application only when it owns the instance and no other document is open.
[SupportedOSPlatform("windows")]
internal static class OfficeOwnership
{
    public static void RequireNoPreexistingInstance(string processName, string application)
    {
        if (Process.GetProcessesByName(processName).Length > 0)
        {
            throw new InvalidOperationException(
                $"{application} is already running. The generator refuses to automate a preexisting session and does not close or reuse it. Close {application} and run the generator again."
            );
        }
    }

    // Quits the instance this generator started. The count is read after the generator's own documents are closed. When it
    // cannot be read, or any document remains open, the instance is left running and a warning is written: the generator
    // cannot prove whose document it would close.
    public static void QuitOwned(
        object app,
        Func<int> openDocuments,
        string application
    )
    {
        int remaining;

        try
        {
            remaining = openDocuments();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            remaining = -1;
        }

        if (remaining == 0)
        {
            ((dynamic)app).Quit();
            return;
        }

        Console.Error.WriteLine(
            remaining < 0
                ? $"warning: {application} document state could not be read; the generator-started instance is left running."
                : $"warning: {application} still has {remaining} open document(s); the generator-started instance is left running."
        );
    }
}
