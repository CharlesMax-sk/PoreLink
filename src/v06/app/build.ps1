# Rebuild with Windows PowerShell 5.1 or PowerShell 7, no Visual Studio required.
param([string]$LocalEngine)
$ErrorActionPreference = "Stop"
$versionRoot = Split-Path -Parent $PSScriptRoot
$project = Split-Path -Parent $versionRoot
$build = Join-Path $project "build\v06\app"
if ($LocalEngine) {
    $engine = (Get-Item -LiteralPath $LocalEngine -ErrorAction Stop).FullName
    $build = Join-Path $project ('build\v06\local-' + [guid]::NewGuid().ToString('N').Substring(0,10))
    Write-Host "Local build only, outside the packaging directory. $build"
} else {
    # Use either the independently rebuilt engine or a verified copy of the public 0.5.1 archive.
    & python -B "$versionRoot\package.py" prepare
    if ($LASTEXITCODE -ne 0) { throw "Could not verify release inputs." }
    $engine = Join-Path $project "build\v06\parent\hole.exe"
}
$vendor = Join-Path $project "vendor\2.2.005\linux"
$csc = Join-Path $env:SystemRoot "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
foreach ($folder in "engine", "rad", "examples") {
    New-Item -ItemType Directory -Path (Join-Path $build $folder) -Force | Out-Null
}
Copy-Item -LiteralPath $engine -Destination (Join-Path $build "engine\hole.exe") -Force
Copy-Item -LiteralPath (Join-Path $vendor "rad\simple.rad") -Destination (Join-Path $build "rad\simple.rad") -Force
Copy-Item -LiteralPath (Join-Path $vendor "examples\01_gramicidin_1grm\1grm_single.pdb") -Destination (Join-Path $build "examples\1grm_single.pdb") -Force
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $engine).Hash.ToLowerInvariant()
if (!$LocalEngine -and $hash -ne '2c0340bf3ee35f1904b3c3245807e0b24936cc3642cbe2ab9c126b82b3c842cc') { throw "Unexpected HOLE build" }
$source = 'namespace HoleWindows { internal static class Build { public const string EngineHash = "' + $hash + '"; } }'
$generated = Join-Path $build "Build.cs"
[IO.File]::WriteAllText($generated, $source, [Text.UTF8Encoding]::new($false))
$exe = Join-Path $build "PoreLink.exe"
$manifest = Join-Path $PSScriptRoot "app.manifest"
. (Join-Path $PSScriptRoot 'sources.ps1')
# Build a small native icon from the same linked apertures as the window header.
Add-Type -AssemblyName System.Drawing
$icon = Join-Path $build "PoreLink.ico"
$bitmap = [Drawing.Bitmap]::new(64, 64)
$g = [Drawing.Graphics]::FromImage($bitmap)
$brush = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(8, 32, 83))
$pen = [Drawing.Pen]::new([Drawing.Color]::FromArgb(67, 215, 255), 5)
$g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.FillEllipse($brush, 0, 0, 63, 63)
$g.DrawEllipse($pen, 10, 21, 31, 31)
$pen.Color = [Drawing.Color]::FromArgb(117, 153, 255)
$g.DrawEllipse($pen, 22, 10, 31, 31)
$g.FillEllipse([Drawing.Brushes]::White, 28, 27, 8, 8)
$g.Dispose()
$brush.Dispose()
$pen.Dispose()
$png = [IO.MemoryStream]::new()
$bitmap.Save($png, [Drawing.Imaging.ImageFormat]::Png)
$bitmap.Dispose()
$writer = [IO.BinaryWriter]::new([IO.File]::Create($icon))
try {
    $writer.Write([byte[]](0,0,1,0,1,0,64,64,0,0,1,0,32,0))
    $writer.Write([int]$png.Length)
    $writer.Write([int]22)
    $writer.Write($png.ToArray())
} finally { $writer.Dispose(); $png.Dispose() }
$refs = @("/r:$build\Microsoft.Web.WebView2.Core.dll","/r:$build\Microsoft.Web.WebView2.WinForms.dll")
Get-ChildItem -LiteralPath "$project\v03\vendor\webview2" -Filter "*.dll" | Copy-Item -Destination $build -Force
foreach ($asset in "viewer.css","mesh.js","viewer.js","index.html","overlay.html","overlay.js","overlay.css") { $refs += "/resource:$versionRoot\viewer\$asset,$asset" }
$refs += "/resource:$project\v03\vendor\3dmol\3Dmol-min.js,3Dmol-min.js"
& $csc @refs /nologo /target:winexe /platform:x64 /optimize+ /langversion:5 /codepage:65001 /warn:4 /warnaserror+ "/win32icon:$icon" "/win32manifest:$manifest" "/out:$exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll $code $generated
if ($LASTEXITCODE -ne 0) { throw "C# compilation failed" }
Get-FileHash -LiteralPath $exe, $engine -Algorithm SHA256
