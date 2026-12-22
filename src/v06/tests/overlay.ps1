param([Parameter(Mandatory=$true)][string]$App, [Parameter(Mandatory=$true)][string]$Check)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath "$PSScriptRoot\..\..").Path
$appDir=(Resolve-Path -LiteralPath $App).Path
$build=Join-Path $root ('build\v06\overlay-'+[guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $build | Out-Null
Write-Host $build
$exe = "$appDir\PoreLink.exe"
[IO.File]::WriteAllText("$build\exe-path.txt",$exe)
(Get-FileHash -LiteralPath $exe).Hash | Set-Content -LiteralPath "$build\sha256.txt"
$records=(Get-Content -Raw -LiteralPath $Check | ConvertFrom-Json).records
if($records.Count -ne 3) { throw "Expected a successful comparison GUI run" }
[IO.File]::WriteAllLines("$build\records.txt",[string[]]$records)
$second = Get-Content -LiteralPath $records[1] -Raw | ConvertFrom-Json
$name = [IO.Path]::GetFileNameWithoutExtension($second.source_path)
if ($name -notin @('1grm-B','4DW1')) { throw 'Expected the supplied or the optional test pair' }
[IO.File]::WriteAllText("$build\second.txt",$name)
Get-ChildItem -LiteralPath $appDir -Filter '*.dll' | Copy-Item -Destination $build
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /codepage:65001 /platform:x64 /target:exe /main:OverlayDriver /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll "/r:$build\Microsoft.Web.WebView2.WinForms.dll" "/r:$build\Microsoft.Web.WebView2.Core.dll" "/win32manifest:$root\v06\app\app.manifest" "/out:$build\Screen.exe" "$PSScriptRoot\gui\GuiCheck.cs" "$PSScriptRoot\gui\Bilingual.cs" "$PSScriptRoot\OverlayChecks.cs"
if ($LASTEXITCODE -ne 0) { throw 'Could not compile' }
$oldData = $env:WEBVIEW2_USER_DATA_FOLDER
Push-Location -LiteralPath $build
try {
    $env:WEBVIEW2_USER_DATA_FOLDER = "$build\webview-cache"
    & "$build\Screen.exe"
    Get-Content -LiteralPath "$build\screen.txt"
    if ($LASTEXITCODE -ne 0) {throw 'Overlay tests failed'}
} finally { Pop-Location; $env:WEBVIEW2_USER_DATA_FOLDER=$oldData }
