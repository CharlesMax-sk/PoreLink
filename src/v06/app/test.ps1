#requires -Version 7.2
# Run after build.ps1. CLI tests exercise the actual production exe.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$versionRoot = Split-Path -Parent $PSScriptRoot
$project = Split-Path -Parent $versionRoot
$build = Join-Path $project 'build\v06\app'
$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
. (Join-Path $PSScriptRoot 'sources.ps1')
# Match PoreLink's Windows subsystem. The console subsystem can prepend a BOM to redirected HOLE input on CP 65001.
$harness = Join-Path $build 'WorkerChecks.exe'
$refs = @("/r:$build\Microsoft.Web.WebView2.Core.dll","/r:$build\Microsoft.Web.WebView2.WinForms.dll")
& $csc @refs /nologo /target:winexe /platform:x64 /optimize+ /langversion:5 /codepage:65001 /warn:4 /warnaserror+ "/out:$harness" /main:HoleWindows.WorkerChecks /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll $code (Join-Path $build 'Build.cs') (Join-Path $shared 'tests\WorkerChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
$exe = Join-Path $build 'PoreLink.exe'
$vendor = Join-Path $project 'vendor\2.2.005\linux'
$historical = Join-Path $vendor 'doc\hole_test\hole_out.txt'
$pdb = Join-Path $vendor 'examples\01_gramicidin_1grm\1grm_single.pdb'
$af6 = Join-Path $vendor 'examples\03_maltoporin_1af6\03_1af6.pdb'
$dir = Join-Path $build ('tests_' + [guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $dir | Out-Null
$checks = [Collections.Generic.List[object]]::new()

function Invoke-RegressionCase([string]$name,[scriptblock]$work) {
    $issue = $null
    try { & $work | Out-Null }
    catch { $issue = $_.Exception.Message + ' ' + $_.ScriptStackTrace }
    $checks.Add([ordered]@{ name=$name; passed=($null -eq $issue); issue=$issue })
    if ($issue) { Write-Host "FAIL $name $issue" } else { Write-Host "PASS $name" }
}
function Confirm-Condition([bool]$ok,[string]$reason) { if (!$ok) { throw $reason } }
function Invoke-HoleWindow([int]$status,[string[]]$argv) {
    $result = & $exe @argv | Out-String
    $exit = $LASTEXITCODE
    [IO.File]::AppendAllText("$dir\cli.jsonl", (([ordered]@{argv=$argv;exit=$exit;output=$result} | ConvertTo-Json -Compress) + [char]10))
    Confirm-Condition ($exit -eq $status) "Exit $exit $result"
    return ($result | ConvertFrom-Json)
}
function Compare-Rows([string]$log,[string]$table) {
    $values = Import-Csv -LiteralPath $table -Delimiter ([char]9)
    $raw = [IO.File]::ReadAllLines($log)
    $rows = 0
    for ($i=0; $i -lt $raw.Length; $i++) {
        if ($raw[$i] -notmatch '\((sampled|mid-point)\)\s*$') { continue }
        $cells = $raw[$i].Trim() -split '\s+'
        $row = $values[$rows++]
        Confirm-Condition (([int]$row.row_index -eq $rows) -and ([int]$row.source_line -eq $i+1) -and
            ([double]$row.channel_coordinate_angstrom -eq [double]$cells[0]) -and
            ([double]$row.radius_angstrom -eq [double]$cells[1]) -and
            ([double]$row.centerline_distance_angstrom -eq [double]$cells[2]) -and ($row.point_kind -ceq $cells[4].Trim('()'))) "Mismatch line $i"
    }
    Confirm-Condition ($rows -gt 0 -and $rows -eq $values.Count) 'Row count'
}
function Test-Products($item) {
    $folder = Split-Path -Parent $item.record
    Compare-Rows "$folder\hole_out.txt" "$folder\profile.tsv"
    $image = [Drawing.Image]::FromFile("$folder\profile.png")
    try { Confirm-Condition ($image.Width -eq 2400 -and $image.Height -eq 1500 -and [math]::Abs($image.HorizontalResolution-300) -lt 0.01) 'PNG' }
    finally { $image.Dispose() }
}

Invoke-RegressionCase 'CLI official historical log' {
    $r = Invoke-HoleWindow 0 @('--parse',$historical,"$dir\historical")
    Compare-Rows $historical "$dir\historical\profile.tsv"
    $rows = Import-Csv "$dir\historical\profile.tsv" -Delimiter ([char]9)
    Confirm-Condition ($r.raw_row_count -eq 281 -and ($rows | Where-Object point_kind -EQ 'sampled').Count -eq 141 -and
        $rows[0].source_line -eq '1705' -and $rows[-1].source_line -eq '1985') 'Historical endpoints'
}

$nl = [Environment]::NewLine
$header = ' cenxyz.cvec   radius   cen_line_D sum{s/(area point sourc' + $nl
$data = "-2.5D+00 -1.0e-1 0 0 (sampled)$nl-2.5 2 3 4 (mid-point)$nl" + "1 2 3 4 (sampled)$nl"
$footer = "$nl Minimum radius found: -0.100 angstroms.$nl HOLE: normal completion$nl"
Invoke-RegressionCase 'CLI synthetic CRLF D negative duplicate' {
    [IO.File]::WriteAllText("$dir\synthetic.log",$header+$data+$footer)
    $r = Invoke-HoleWindow 0 @('--parse',"$dir\synthetic.log","$dir\synthetic")
    Confirm-Condition ($r.raw_row_count -eq 3 -and $r.warnings.Count -eq 2) 'Syntax warnings'
}
$badLogs = [ordered]@{
    no_header=$data+$footer
    no_completion=$header+$data+$footer.Split('H')[0]
    truncated=$header+$data.Replace("1 2 3 4 (sampled)$nl",'')+$footer
    multiple=($header+$data+$footer)*2
    nan=$header+$data.Replace('-1.0e-1','NaN')+$footer
    infinity=$header+$data.Replace('-1.0e-1','Infinity')+$footer
    overflow=$header+$data.Replace('-1.0e-1','*******')+$footer
    lost_row=$header+$data.Replace("-2.5 2 3 4 (mid-point)$nl",'')+$footer
    native_error=" ERROR: synthetic failure$nl"+$header+$data+$footer
}
foreach ($key in $badLogs.Keys) {
    Invoke-RegressionCase "CLI synthetic rejection $key" {
        $file = "$dir\synthetic-$key.log"
        [IO.File]::WriteAllText($file,$badLogs[$key])
        Invoke-HoleWindow 2 @('--parse',$file,"$file-out")
        Confirm-Condition (!(Test-Path -LiteralPath "$file-out")) 'Malformed table accepted'
    }
}

Invoke-RegressionCase 'CLI real 1GRM native defaults' {
    $r = Invoke-HoleWindow 0 @('--run',$dir,$pdb)
    Test-Products $r.results[0]
    $record = Get-Content -LiteralPath $r.results[0].record -Raw | ConvertFrom-Json
    Confirm-Condition ($record.control -ceq ('COORD input.pdb' + [char]10 + 'RADIUS radii.rad' + [char]10) -and $record.actual_seed) 'Defaults changed'
}
Invoke-RegressionCase 'CLI real 1AF6 CPOINT CVECT IGNORE RASEED' {
    $r = Invoke-HoleWindow 0 @('--run',$dir,'--cpoint','-14.285 47.809 82.707','--cvect','0 0 1','--ignore','FRU GLC MG HOH','--raseed','1993',$af6)
    Test-Products $r.results[0]
    Confirm-Condition ($r.results[0].actual_seed -eq 1993 -and $r.results[0].points -eq 615) '1AF6 count or seed'
    Invoke-HoleWindow 0 @('--check',$r.index)
}
Invoke-RegressionCase 'CLI mixed inputs duplicate paths move reopen retry and tamper' {
    New-Item -ItemType Directory -Path "$dir\甲","$dir\乙" | Out-Null
    $one = "$dir\甲\同名 1.pdb"
    $two = "$dir\乙\同名 1.pdb"
    Copy-Item -LiteralPath $pdb -Destination $one
    Copy-Item -LiteralPath $pdb -Destination $two
    [IO.File]::WriteAllText("$dir\invalid.pdb","REMARK synthetic invalid$nl")
    [IO.File]::WriteAllText("$dir\models.pdb","MODEL 1$nl" + "MODEL 2$nl")
    $r = Invoke-HoleWindow 1 @('--run',$dir,'--endrad','5','--raseed','1993',$one,"$dir\invalid.pdb",$two,"$dir\models.pdb",$two)
    $source = (Resolve-Path -LiteralPath (Split-Path -Parent $r.index)).Path
    $target = [IO.Path]::GetFullPath("$dir\移动结果")
    Confirm-Condition ($source.StartsWith("$dir\batch_") -and $target.StartsWith("$dir\")) 'Unexpected batch path'
    Move-Item -LiteralPath $source -Destination $target
    $jobs = (Invoke-HoleWindow 1 @('--check',"$target\batch.json")).results
    Confirm-Condition (($jobs.status -join ',') -eq 'succeeded,failed,succeeded,failed,succeeded' -and
        ($jobs.record | Sort-Object -Unique).Count -eq 5) 'Isolation'
    foreach ($j in $jobs | Where-Object status -EQ 'succeeded') {
        Test-Products $j
        Confirm-Condition ($j.points -eq 281) '1GRM explicit seed'
    }
    $record = $jobs[0].record
    $before = (Get-FileHash -LiteralPath $record).Hash
    [IO.File]::WriteAllText($one,'REMARK synthetic change')
    $new = (Invoke-HoleWindow 0 @('--retry',$record,$dir)).results[0]
    $r = Get-Content -LiteralPath $new.record -Raw | ConvertFrom-Json
    Confirm-Condition ($new.run_id -eq $jobs[0].run_id -and $new.attempt_id -ne $jobs[0].attempt_id -and
        $r.parent_attempt_id -eq $jobs[0].attempt_id -and $r.input_sha256 -eq (Get-FileHash -LiteralPath $pdb).Hash -and
        (Get-FileHash -LiteralPath $record).Hash -eq $before) 'Retry changed previous attempt or source'
    $broken = "$dir\synthetic-corrupt"
    New-Item -ItemType Directory -Path $broken | Out-Null
    Get-ChildItem -File -LiteralPath (Split-Path -Parent $new.record) | Copy-Item -Destination $broken
    [IO.File]::AppendAllText("$broken\profile.tsv",'synthetic tamper')
    Invoke-HoleWindow 2 @('--check',"$broken\run.json")
}
Invoke-RegressionCase 'CLI long Unicode input and output' {
    $oldTmp=$env:TMP
    $oldTemp=$env:TEMP
    try {
        $env:TMP=$dir
        $env:TEMP=$dir
        $long = Join-Path $dir ('甲'*164)
        New-Item -ItemType Directory -Path $long | Out-Null
        $file = Join-Path $long (('乙'*69)+'.pdb')
        Copy-Item -LiteralPath $pdb -Destination $file
        $r = Invoke-HoleWindow 0 @('--run',$long,$file)
        Invoke-HoleWindow 0 @('--check',$r.index)
        $record = [IO.File]::ReadAllText($r.results[0].record) | ConvertFrom-Json
        Confirm-Condition ($file.Length -gt 260 -and $r.results[0].record.Length -gt 260 -and
            $record.input_sha256 -eq (Get-FileHash -LiteralPath $pdb).Hash -and !(Test-Path -LiteralPath $record.cwd)) 'Long paths'
    } finally { $env:TMP=$oldTmp; $env:TEMP=$oldTemp }
}
Invoke-RegressionCase 'CLI invalid control cards and unwritable location' {
    Invoke-HoleWindow 2 @('--run',$dir,'--cvect','0 0 0',$pdb)
    Invoke-HoleWindow 2 @('--run',$dir,'--endrad','NaN',$pdb)
    Invoke-HoleWindow 2 @('--run',$dir,'--ignore',("HOH$nl" + 'COORD alt.pdb'),$pdb)
    Invoke-HoleWindow 2 @('--run',$dir,'--sample','0',$pdb)
    Invoke-HoleWindow 2 @('--run',$dir,'--raseed','99999999999',$pdb)
    $notDirectory = Join-Path $dir 'synthetic-file'
    [IO.File]::WriteAllText($notDirectory,'synthetic')
    Invoke-HoleWindow 2 @('--run',$notDirectory,$pdb)
}
foreach ($phase in 'running','postprocessing','source','snapshot') {
    Invoke-RegressionCase "Worker $phase" {
        & $harness $dir $phase | Out-Null
        Confirm-Condition ($LASTEXITCODE -eq 0) "Worker check $phase"
    }
}
$failed = @($checks | Where-Object { !$_.passed }).Count
$report = [ordered]@{exe=$exe;sha256=(Get-FileHash -LiteralPath $exe).Hash;engine=(Get-FileHash -LiteralPath "$build\engine\hole.exe").Hash;count=$checks.Count;failures=$failed;checks=$checks}
[IO.File]::WriteAllText("$dir\checks.json",($report | ConvertTo-Json -Depth 5).Replace([string][char]13,''))
Write-Host "$dir $($checks.Count) checks, $failed failures"
if ($failed -or !$checks.Count) { throw "Regression failure" }
