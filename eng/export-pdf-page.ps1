# Rasterizes one page of a PDF to PNG with the Windows PDF API. Requires Windows PowerShell 5.1 (WinRT projection).
param(
    [Parameter(Mandatory = $true)][string] $Pdf,
    [Parameter(Mandatory = $true)][string] $OutFile,
    [Parameter(Mandatory = $true)][int] $Page
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Storage.StorageFile, Windows.Storage, ContentType = WindowsRuntime]
$null = [Windows.Data.Pdf.PdfDocument, Windows.Data.Pdf, ContentType = WindowsRuntime]
$null = [Windows.Storage.Streams.InMemoryRandomAccessStream, Windows.Storage.Streams, ContentType = WindowsRuntime]
$asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 }
function Wait-WinRt($operation, [Type] $resultType) {
    if ($null -eq $resultType) {
        $method = $asTask | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' } | Select-Object -First 1
        $task = $method.Invoke($null, @($operation))
    } else {
        $method = ($asTask | Where-Object { $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1).MakeGenericMethod($resultType)
        $task = $method.Invoke($null, @($operation))
    }
    $task.Wait(-1) | Out-Null
    if ($null -ne $resultType) { return $task.Result }
}
$file = Wait-WinRt ([Windows.Storage.StorageFile]::GetFileFromPathAsync($Pdf)) ([Windows.Storage.StorageFile])
$document = Wait-WinRt ([Windows.Data.Pdf.PdfDocument]::LoadFromFileAsync($file)) ([Windows.Data.Pdf.PdfDocument])
if ($Page -lt 1 -or $Page -gt $document.PageCount) { throw "Page $Page is outside 1..$($document.PageCount)." }
$pdfPage = $document.GetPage([int]($Page - 1))
$stream = New-Object Windows.Storage.Streams.InMemoryRandomAccessStream
Wait-WinRt ($pdfPage.RenderToStreamAsync($stream)) $null
$stream.Seek(0) | Out-Null
$net = [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($stream)
$memory = New-Object System.IO.MemoryStream
$net.CopyTo($memory)
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $OutFile) | Out-Null
[IO.File]::WriteAllBytes($OutFile, $memory.ToArray())
Write-Output "Rendered page $Page of $($document.PageCount) to $OutFile."
