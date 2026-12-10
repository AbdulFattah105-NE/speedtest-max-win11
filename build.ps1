$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Write-Host "1. Generating crisp SpeedTest Max icon (SpeedTestMax.ico)..."
Add-Type -AssemblyName System.Drawing

function New-SpeedIconPngBytes([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [Math]::Max(1, [int]($size * 0.06))
    $box = $size - ($pad * 2)
    $rad = [Math]::Max(3, [int]($size * 0.22))

    # Rounded dark fluent square background
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($pad, $pad, $rad, $rad, 180, 90)
    $path.AddArc($pad + $box - $rad, $pad, $rad, $rad, 270, 90)
    $path.AddArc($pad + $box - $rad, $pad + $box - $rad, $rad, $rad, 0, 90)
    $path.AddArc($pad, $pad + $box - $rad, $rad, $rad, 90, 90)
    $path.CloseFigure()

    $p1 = New-Object System.Drawing.Point($pad, $pad)
    $p2 = New-Object System.Drawing.Point(($pad + $box), ($pad + $box))
    $bgGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $p1, $p2,
        [System.Drawing.Color]::FromArgb(255, 22, 42, 68),
        [System.Drawing.Color]::FromArgb(255, 16, 18, 32)
    )
    $g.FillPath($bgGrad, $path)

    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 76, 194, 255), [Math]::Max(1.0, $size * 0.035))
    $g.DrawPath($borderPen, $path)

    # Speedometer arc track
    $arcPad = [int]($size * 0.20)
    $arcBox = $size - ($arcPad * 2)
    $arcY = [int]($size * 0.23)
    $strokeW = [Math]::Max(1.8, $size * 0.095)

    $trackPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(120, 110, 128, 155), $strokeW)
    $trackPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $trackPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawArc($trackPen, $arcPad, $arcY, $arcBox, $arcBox, 145, 250)

    # Active cyan-to-violet gradient arc
    $arcGrad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.Point($arcPad, $arcY)),
        (New-Object System.Drawing.Point(($arcPad + $arcBox), $arcY)),
        [System.Drawing.Color]::FromArgb(255, 76, 194, 255),
        [System.Drawing.Color]::FromArgb(255, 192, 132, 252)
    )
    $activePen = New-Object System.Drawing.Pen($arcGrad, $strokeW)
    $activePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $activePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawArc($activePen, $arcPad, $arcY, $arcBox, $arcBox, 145, 195)

    # Needle pointing high (MAX!)
    $cx = $size * 0.50
    $cy = $arcY + ($arcBox * 0.50)
    $nr = $arcBox * 0.34
    $ang = -32.0 * [Math]::PI / 180.0
    $nx = $cx + ($nr * [Math]::Cos($ang))
    $ny = $cy + ($nr * [Math]::Sin($ang))
    $nPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 245, 250, 255), [Math]::Max(1.4, $size * 0.065))
    $nPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $nPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($nPen, [float]$cx, [float]$cy, [float]$nx, [float]$ny)

    $dotR = [Math]::Max(1.5, $size * 0.075)
    $dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 76, 194, 255))
    $g.FillEllipse($dotBrush, [float]($cx - $dotR), [float]($cy - $dotR), [float]($dotR * 2), [float]($dotR * 2))

    # Small mini pulse line at bottom
    $py = $size * 0.77
    $pts = @(
        (New-Object System.Drawing.PointF(($size * 0.24), $py)),
        (New-Object System.Drawing.PointF(($size * 0.38), $py)),
        (New-Object System.Drawing.PointF(($size * 0.46), ($py - $size * 0.09))),
        (New-Object System.Drawing.PointF(($size * 0.54), ($py + $size * 0.06))),
        (New-Object System.Drawing.PointF(($size * 0.62), $py)),
        (New-Object System.Drawing.PointF(($size * 0.76), $py))
    )
    $pPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(230, 52, 211, 153), [Math]::Max(1.1, $size * 0.042))
    $pPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawLines($pPen, $pts)

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()
    $ms.Dispose(); $pPen.Dispose(); $dotBrush.Dispose(); $nPen.Dispose()
    $activePen.Dispose(); $arcGrad.Dispose(); $trackPen.Dispose()
    $borderPen.Dispose(); $bgGrad.Dispose(); $path.Dispose(); $g.Dispose(); $bmp.Dispose()
    return ,$bytes
}

$sizes = @(16, 32, 48, 256)
$pngs = @()
foreach ($s in $sizes) { $pngs += ,(New-SpeedIconPngBytes $s) }

$icoPath = Join-Path $root "SpeedTestMax.ico"
try {
    $fs = [System.IO.File]::Create($icoPath)
    $bw = New-Object System.IO.BinaryWriter($fs)
    $bw.Write([UInt16]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]$sizes.Count)

    $offset = 6 + (16 * $sizes.Count)
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $sz = $sizes[$i]
        $data = $pngs[$i]
        $dim = if ($sz -eq 256) { [byte]0 } else { [byte]$sz }
        $bw.Write($dim)
        $bw.Write($dim)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([UInt16]1)
        $bw.Write([UInt16]32)
        $bw.Write([UInt32]$data.Length)
        $bw.Write([UInt32]$offset)
        $offset += $data.Length
    }
    for ($i = 0; $i -lt $pngs.Count; $i++) { $bw.Write($pngs[$i]) }
    $bw.Close(); $fs.Close()
} catch [System.IO.IOException] {
    if (Test-Path -LiteralPath $icoPath) {
        Write-Host "   (SpeedTestMax.ico sedang dipakai aplikasi berjalan - memakai ikon yang sudah ada.)"
    } else {
        throw
    }
}

Write-Host "2. Validating C# sources via csc.exe (syntax & type check)..."
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$tmpDll = Join-Path $env:TEMP "SpeedTestMax_check.dll"

$srcFiles = @(
    "src\NativeApi.cs",
    "src\FluentStyles.cs",
    "src\LiveGraph.cs",
    "src\NetworkEngine.cs",
    "src\SpeedTestEngine.cs",
    "src\WifiOptimizer.cs",
    "src\Views.cs",
    "src\TracerouteView.cs",
    "src\MainWindow.cs",
    "src\Program.cs"
)

$argsList = @(
    "/nologo",
    "/target:library",
    "/platform:x64",
    "/optimize+",
    "/out:$tmpDll",
    "/reference:$wpf\PresentationCore.dll",
    "/reference:$wpf\PresentationFramework.dll",
    "/reference:$wpf\WindowsBase.dll",
    "/reference:System.Xaml.dll",
    "/reference:System.Xml.dll",
    "/reference:System.Core.dll",
    "/reference:System.Drawing.dll"
) + $srcFiles

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation check failed with exit code $LASTEXITCODE"
}
Remove-Item $tmpDll -Force -ErrorAction SilentlyContinue

Write-Host "3. Creating portable .bat launcher & local .lnk shortcut..."
$ps1Path = Join-Path $root "SpeedTestMax.ps1"
$batPath = Join-Path $root "Buka-SpeedTest-Max.bat"
"@echo off`r`ncd /d `"%~dp0`"`r`nstart `"`" /MIN powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"%~dp0SpeedTestMax.ps1`"`r`n" | Set-Content -Path $batPath -Encoding ASCII

$lnkPath = Join-Path $root "SpeedTest Max.lnk"
$ws = New-Object -ComObject WScript.Shell
$sc = $ws.CreateShortcut($lnkPath)
$sc.TargetPath = "C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe"
$sc.Arguments = "-STA -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$ps1Path`""
$sc.WorkingDirectory = $root
$sc.IconLocation = "$icoPath,0"
$sc.WindowStyle = 7
$sc.Description = "SpeedTest Max - Wi-Fi Telemetry, Task Manager Graph & Safe Booster"
$sc.Save()

Write-Host "SUCCESS! Ready to launch via: $lnkPath or $batPath"
