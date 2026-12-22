# Build PoreLink 0.6.0 on Windows x64

For ordinary use, extract the portable ZIP and follow [the quick start](README.md). Developers can use either route below. Start with a fresh copy of the [source](src) in a short path. Use a separate copy for each route.

Use PowerShell 7.2+, Python 3.12 and .NET Framework 4.8 or later. The packaged build checks the Framework64 C# compiler (14.8.10001.0) against the SHA-256 in the [build record](docs/build-info.json). The viewer uses the supplied WebView2 SDK files and 3Dmol.js. GUI checks use an interactive Windows session with WebView2 Runtime and WebGL.

## Route A · Build from source

Extract the WinLibs GCC 16.2.0 UCRT POSIX SEH r3 x64 toolchain identified by the URL and SHA-256 in the [engine lock](src/v051/engine-lock.json). Keep all source files byte-for-byte intact. From the repository root, run the following commands one at a time. Stop on any error.

~~~powershell
Set-Location .\src
$env:PORELINK_051 = $null
$env:PORELINK_MINGW64 = 'C:\tools\mingw64'
python -B v051/relink.py
.\v06\app\build.ps1
python -B v06/package.py candidate-01
.\v06\app\test.ps1
~~~

The directory `v051` holds the unchanged HOLE engine build inputs used for 0.5.1. The build checks the original objects, reproduces the display credits and checks the engine hash. The 0.6.0 application and [packaging code](src/v06/source_inputs.py) are in `v06`. The output is `src/build/v06/candidate-01.zip`. Use a new candidate number for each build. A different C# timestamp and module identifier can change the desktop hash.

## Route B · Reuse the public engine

Download [the 0.5.1 portable ZIP](https://github.com/CharlesMax-sk/PoreLink/releases/download/v0.5.1/PoreLink-0.5.1-windows-x64.zip) and keep it zipped. This route checks its SHA-256 (`639bbfdeaa2de6d585fd8f2a94098b309dc286bd3346bb2adc89a4c711ec37df`) and reuses the engine, runtime and example materials. Point to the file on your system. Start at a fresh repository root.

~~~powershell
Set-Location .\src
$env:PORELINK_051 = 'C:\tools\PoreLink-0.5.1-windows-x64.zip'
.\v06\app\build.ps1
python -B v06/package.py candidate-01
.\v06\app\test.ps1
~~~

## Check the portable build

From `src` after either route, use a fresh test directory. The GUI tests run on a separate desktop. The comparison test uses the two supplied examples and a repeated PDB filename. It also accepts a prepared pair via `-InputRoot` and an optional matching `-LegacyBatch`. See [test scope](VALIDATION.md).

~~~powershell
Expand-Archive -LiteralPath build/v06/candidate-01.zip -DestinationPath build/v06/gui-01
$app = 'build/v06/gui-01/PoreLink-0.6.0-x64'
.\v06\tests\gui\check.ps1 -Exe "$app/PoreLink.exe" -Run v06-classic01
.\v06\tests\gui\check.ps1 -Exe "$app/PoreLink.exe" -Run v06-cmp01 -Comparison
.\v06\tests\overlay.ps1 -App $app -Check build/gui-qa/v06-cmp01/compare.json
.\v06\tests\gui\fallback.ps1 -App $app
~~~

To test library replacement with the reference toolchain, set `PORELINK_MINGW64` as above and run `python -B v06/tests/replace_library.py build/v06/candidate-01.zip`. The test makes separate reference and diagnostic copies. See [runtime instructions](src/v051/runtime/RELINK.md) for building the desktop with a custom engine.

## 中文说明

普通用户仅需便携包。开发者在新目录解压源码，在根目录打开 PowerShell。路线 A 使用锁定的 WinLibs 从源码重建引擎，路线 B 通过环境变量指定原始 0.5.1 公开便携包，可省去编译 Fortran。两个流程均切换至 src 后执行，任一步失败应停止。测试使用独立目录。自编引擎界面从 v06 构建，原引擎工具保留在 v051。
