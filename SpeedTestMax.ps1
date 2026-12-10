# SpeedTest Max - Windows 11/10 Native WPF Launcher (Smart App Control Friendly)
# Runs via Microsoft-signed PowerShell STA + in-memory compiled C# WPF (no unsigned .exe)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $root "src"
$icoPath = Join-Path $root "SpeedTestMax.ico"
$scriptPath = $MyInvocation.MyCommand.Path

Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName WindowsBase
Add-Type -AssemblyName System.Xaml
Add-Type -AssemblyName System.Drawing

$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$refs = @(
    "System.dll",
    "System.Core.dll",
    (Join-Path $wpfDir "PresentationCore.dll"),
    (Join-Path $wpfDir "PresentationFramework.dll"),
    (Join-Path $wpfDir "WindowsBase.dll"),
    "System.Xaml.dll",
    "System.Xml.dll",
    "System.Drawing.dll"
)

$sourceFiles = @(
    "NativeApi.cs",
    "FluentStyles.cs",
    "LiveGraph.cs",
    "NetworkEngine.cs",
    "SpeedTestEngine.cs",
    "WifiOptimizer.cs",
    "Views.cs",
    "TracerouteView.cs",
    "MainWindow.cs",
    "Program.cs"
) | ForEach-Object { Join-Path $srcDir $_ }

$provider = New-Object Microsoft.CSharp.CSharpCodeProvider
$cp = New-Object System.CodeDom.Compiler.CompilerParameters
$cp.GenerateInMemory = $true
$cp.GenerateExecutable = $false
$cp.CompilerOptions = "/optimize+"
foreach ($r in $refs) { [void]$cp.ReferencedAssemblies.Add($r) }

$results = $provider.CompileAssemblyFromFile($cp, [string[]]$sourceFiles)
if ($results.Errors.HasErrors) {
    $errText = ($results.Errors | ForEach-Object { "$($_.FileName)($($_.Line),$($_.Column)): $($_.ErrorText)" }) -join "`r`n"
    [System.Windows.MessageBox]::Show("Compile error:`r`n$errText", "SpeedTest Max", "OK", "Error") | Out-Null
    exit 1
}

try {
    $asm = $results.CompiledAssembly
    $progType = $asm.GetType("SpeedTestMax.Program")
    $runMethod = $progType.GetMethod("RunFromPowerShell")
    $invokeArgs = [object[]]@([string]$scriptPath, [string]$icoPath)
    $runMethod.Invoke($null, $invokeArgs)
} catch {
    $msg = if ($_.Exception.InnerException) { $_.Exception.InnerException.ToString() } else { $_.Exception.ToString() }
    [System.Windows.MessageBox]::Show("Gagal menjalankan SpeedTest Max:`r`n$msg", "SpeedTest Max", "OK", "Error") | Out-Null
    exit 1
}
