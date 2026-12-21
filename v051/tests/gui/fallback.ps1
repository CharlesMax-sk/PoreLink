param([string]$App)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath "$PSScriptRoot\..\..\..").Path
$pkg=(Resolve-Path -LiteralPath $App).Path
$dest=Join-Path $root ('build\v051\fallback-'+[guid]::NewGuid().ToString("N").Substring(0,7))
New-Item -ItemType Directory -Path $dest | Out-Null
$legacy = $PSScriptRoot
$runner="$dest\Check.exe"
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /codepage:65001 /platform:x64 /target:exe /main:FallbackDriver /r:System.Drawing.dll /r:System.Web.Extensions.dll "/out:$runner" "$legacy\GuiCheck.cs" "$legacy\Bilingual.cs" "$PSScriptRoot\Linkage.cs" "$PSScriptRoot\Fallback.cs"
if ($LASTEXITCODE -ne 0) {throw 'Driver failed to compile'}
$oldData = $env:WEBVIEW2_USER_DATA_FOLDER
$oldBrowser = $env:WEBVIEW2_BROWSER_EXECUTABLE_FOLDER
Write-Host $dest
try {
    foreach ($name in 'dll','runtime') {
        $base = Join-Path $dest $name
        $copy = New-Item -ItemType Directory -Path "$base\app"
        Get-ChildItem -LiteralPath $pkg | Where-Object {$_.Name -ne 'language.txt' -and ($name -ne 'dll' -or $_.Extension -ne '.dll')} | Copy-Item -Destination $copy -Recurse
        $env:WEBVIEW2_USER_DATA_FOLDER = "$base\cache"
        if ($name -eq 'runtime') { $env:WEBVIEW2_BROWSER_EXECUTABLE_FOLDER="$base\runtime-absent" }
        & $runner "$copy\PoreLink.exe" $base $name
        if ($LASTEXITCODE -ne 0) {throw "Failed $name"}
    }
} finally {
    $env:WEBVIEW2_USER_DATA_FOLDER = $oldData
    $env:WEBVIEW2_BROWSER_EXECUTABLE_FOLDER = $oldBrowser
}
