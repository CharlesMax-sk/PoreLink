param(
    [Parameter(Mandatory=$true)][string]$Exe,
    [Parameter(Mandatory=$true)][ValidatePattern('^v06-[a-zA-Z0-9_-]{1,40}$')][string]$Run,
    [string]$Cif, [switch]$Comparison, [string]$InputRoot, [string]$LegacyBatch
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath "$PSScriptRoot\..\..\..").Path
$legacy = $PSScriptRoot
$sources = @("$legacy\GuiCheck.cs", "$legacy\Bilingual.cs", "$PSScriptRoot\Linkage.cs")
$driver = 'LinkageDriver'
if ($Comparison) {
    $sources += "$legacy\ComparisonChecks.cs"
    $driver = 'CompareDriver'
}
$program = (Get-Item -LiteralPath $Exe).FullName
$programDir = [IO.Path]::GetDirectoryName($program)
$preference = Join-Path $programDir 'language.txt'
if (!$programDir.StartsWith("$root\build\gui-qa\v06-",[StringComparison]::OrdinalIgnoreCase) -and
    !$programDir.StartsWith("$root\build\v06\gui-",[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Use a fresh, unpacked test copy in build/gui-qa/v06-* or build/v06/gui-*.'
}
$version = [Reflection.AssemblyName]::GetAssemblyName($program).Version
if ([IO.Path]::GetFileName($program) -ne 'PoreLink.exe' -or $version.Major -ne 0 -or $version.Minor -ne 6 -or $version.Build -ne 0) {
    throw 'Expected PoreLink 0.6.0.'
}
if (Test-Path -LiteralPath $preference) { throw 'Choose an unused test copy without language.txt.' }
if (!$Cif) {
    $Cif = Join-Path $programDir 'examples\1GRM_single.cif'

}
$Cif = (Get-Item -LiteralPath $Cif).FullName
if ((Get-FileHash -LiteralPath $Cif).Hash -ne '3adb7b5c61080cd429636224c1109e75a8899044b3ba334e335227a7d293812b') {
    throw 'Expected the original single-model mmCIF fixture.'
}
$folder = Join-Path $root "build\gui-qa\$Run"
if (Test-Path -LiteralPath $folder) { throw 'Use a new run name.' }
New-Item -ItemType Directory -Path $folder | Out-Null
$cache = Join-Path $folder 'webview-cache'
New-Item -ItemType Directory -Path $cache | Out-Null
$runner = Join-Path $folder 'GuiCheck05.exe'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /codepage:65001 /platform:x64 /target:exe "/main:$driver" /r:System.Drawing.dll /r:System.Web.Extensions.dll "/out:$runner" $sources
if ($LASTEXITCODE -ne 0) { throw 'Driver compilation failed.' }
$oldPath = $env:PATH
$oldData = $env:WEBVIEW2_USER_DATA_FOLDER
$exitCode = $null
try {
    $env:PATH = "$env:WINDIR\System32;$env:WINDIR"
    $env:WEBVIEW2_USER_DATA_FOLDER = $cache
    if ($Comparison) {
        $more = @()
        if ($LegacyBatch) { $more += (Get-Item -LiteralPath $LegacyBatch).FullName }
        if (!$InputRoot) { $InputRoot = Join-Path $programDir 'examples' }
        $InputRoot = (Resolve-Path -LiteralPath $InputRoot).Path
        & $runner $program $folder $InputRoot @more
    } else { & $runner $program $folder $Cif }
    $exitCode = $LASTEXITCODE
} finally {
    $env:PATH = $oldPath
    $env:WEBVIEW2_USER_DATA_FOLDER = $oldData
    if (Test-Path -LiteralPath $preference) {
        $state = Get-Item -LiteralPath $preference
        if ($state.FullName -ne $preference -or $state.DirectoryName -ne $programDir -or
            $state.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint) -or
            [IO.File]::ReadAllText($preference).Trim() -cnotin @('en','zh')) {
            throw 'Unexpected language state, left unchanged.'
        }
        Move-Item -LiteralPath $state.FullName -Destination (Join-Path $folder 'test-language.txt')
        if (Test-Path -LiteralPath $preference) { throw 'Could not collect test preference.' }
    }
}
# WebView owns and may still be finalising its private cache. It is never evidence.
$files = @(Get-ChildItem -LiteralPath $folder -File)
foreach ($child in (Get-ChildItem -LiteralPath $folder -Directory)) {
    if ($child.FullName -ne $cache) { $files += @(Get-ChildItem -LiteralPath $child.FullName -File -Recurse) }
}
$dependencies = @("$programDir\engine\hole.exe","$programDir\rad\simple.rad","$programDir\examples\1grm_single.pdb") +
    @(Get-ChildItem -LiteralPath $programDir -File -Filter '*.dll' | ForEach-Object FullName)
$paths = $sources + @($program, $Cif, "$PSScriptRoot\check.ps1") + $dependencies + @($files.FullName)
$audit = $paths | ForEach-Object { Get-FileHash -LiteralPath $_ | Select-Object Path,Hash }
$json = $audit | ConvertTo-Json -Depth 4
[IO.File]::WriteAllText((Join-Path $folder 'files.json'), $json.Replace([Environment]::NewLine, [string][char]10) + [char]10, [Text.UTF8Encoding]::new($false))
if ($exitCode -ne 0) { throw "Desktop verification failed. See $folder\trace.txt" }
if (!(Get-ChildItem -LiteralPath $cache -Force | Select-Object -First 1)) { throw 'WebView2 private cache was not populated.' }
Write-Output "Verified $folder"
