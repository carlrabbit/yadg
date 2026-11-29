param([Parameter(Mandatory)] [int] $ProcessId)

# Runs in its own hidden console so the console detaching below never affects the invoking shell.
$ErrorActionPreference = 'Stop'
Add-Type -Namespace Yadg -Name ConsoleSignal -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] public static extern bool FreeConsole();
[System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] public static extern bool AttachConsole(uint processId);
[System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] public static extern bool GenerateConsoleCtrlEvent(uint ctrlEvent, uint processGroupId);
[System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] public static extern bool SetConsoleCtrlHandler(IntPtr handler, bool add);
'@
[Yadg.ConsoleSignal]::FreeConsole() | Out-Null
if (-not [Yadg.ConsoleSignal]::AttachConsole([uint32]$ProcessId)) { exit 3 }
# Ignore the event for this helper, then send Ctrl+C to the attached console (the target yadg process only).
[Yadg.ConsoleSignal]::SetConsoleCtrlHandler([IntPtr]::Zero, $true) | Out-Null
[Yadg.ConsoleSignal]::GenerateConsoleCtrlEvent(0, 0) | Out-Null
Start-Sleep -Milliseconds 200
[Yadg.ConsoleSignal]::FreeConsole() | Out-Null
exit 0
