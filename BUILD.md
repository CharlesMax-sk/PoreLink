# Build PoreLink 0.5.1

For the Windows application, [download the portable ZIP](https://github.com/CharlesMax-sk/PoreLink/releases/download/v0.5.1/PoreLink-0.5.1-windows-x64.zip) and follow the [quick start](README.md).

## Choose the build directory

| Source | Where to run the commands |
| --- | --- |
| This repository layout | Open PowerShell 7 at the repository root and run `Set-Location .\src`. |
| [Release tag v0.5.1](https://github.com/CharlesMax-sk/PoreLink/tree/v0.5.1) or [archived source ZIP](https://github.com/CharlesMax-sk/PoreLink/releases/download/v0.5.1/PoreLink-0.5.1-source.zip) | Start in the extracted directory containing `v051`, `engine` and `vendor`. |

The [src/](src) tree matches the release tag in full. All paths in the [build instructions](src/BUILD.md) and [checksum list](src/SHA256SUMS.txt) are relative to that tree. Keep the files together and use a short Windows path.

## Compile and test

Check the [compiler and runtime requirements](src/BUILD.md) first. Set `PORELINK_MINGW64` to the extracted [WinLibs toolchain](src/v051/engine-lock.json). Run each command in order and stop if any command fails. Use a new candidate number for each build.

~~~powershell
$env:PORELINK_MINGW64 = 'C:\tools\mingw64'
python -B v051/relink.py
.\v051\app\build.ps1
python -B v051/package.py candidate-01
.\v051\app\test.ps1
~~~

The portable archive appears in `build/v051/candidate-01.zip` under the build directory. Compare the engine and [example profiles](src/VALIDATION.md). A clean build can assign a new timestamp and module identifier to the Windows application. See the [runtime relinking guide](src/v051/runtime/RELINK.md) for the optional library replacement test.

## 中文说明

在当前仓库根目录先执行 `Set-Location .\src`，再按[完整说明](src/BUILD.md)配置工具链、编译、打包和测试。若使用原发布标签或正式源码包，在含有 `v051`、`engine`、`vendor` 的目录直接执行上述构建命令。生成的便携包在该目录下的 `build/v051/` 中。
