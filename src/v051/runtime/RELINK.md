# Rebuilding GNU libquadmath and relinking HOLE on Windows x64

**Using the program** — Extract the portable ZIP and run PoreLink.exe. The complete engine is included. No toolchain, network initialisation or library installation is needed for computation.

**For developers** — The engine links GNU libquadmath statically. PoreLink permits modification for your own use and reverse engineering to debug those modifications. The applicable terms and notices are in libquadmath-LGPL-2.1.txt, libquadmath-credits.txt and the accompanying source archive. Individual source files retain their notices. The original HOLE files and credits retain their respective terms. The application and the engine communicate through files and separate processes.

## From the extracted portable folder

Use PowerShell, Python 3.12 or later and the x64 WinLibs GCC 16.2.0 UCRT POSIX SEH r3 toolchain identified in runtime-lock.json. Change the example paths to your own locations. Choose a short new work path for each experiment, outside both the portable folder and the source tree. No administrator rights are needed.

~~~powershell
$env:PORELINK_MINGW64 = 'C:\tools\mingw64'
$pkg = (Get-Location).Path
$script = "$pkg\licenses\runtime\rebuild_runtime.py"
$work = 'C:\work\reference'
python -B $script extract $work
python -B $script build $work
python -B $script link $work
Get-FileHash "$work\linked\hole.exe", "$pkg\engine\hole.exe"
~~~

The reference path checks the 114 compiled objects against the toolchain's archive. A deterministic archive can have different member dates and modes. The resulting engine should match the portable engine. See objects/build.json, linked/link.json, linked/hole.map and the two commands.log files in the work directory. The build includes all library source files, shared headers, support files, a local configuration and a build script. The script uses short relative names for compiler inputs.

## Using your own library

~~~powershell
$work = 'C:\work\my-lib'
python -B $script extract $work
# Edit the library in $work\gcc-16.2.0\libquadmath before building.
python -B $script build $work --custom
python -B $script link $work
~~~

Alternatively, run `python -B $script link C:\work\other --library C:\my-build\libquadmath.a` with your own compatible static library. The linker searches the working directory first. The script checks the library path in the link map. The object kit contains hole.o, hole.a (51 members) and win_system.o. See runtime-notices.txt for the manual command. The resulting standalone engine can run with the control file on standard input. Keep any custom copy separate, identify modifications and validate results before relying on them.

## From the matching source kit

The names above refer to the portable ZIP. In a source-only build, work in src and set `$script` to the full path of `v051\runtime\rebuild_runtime.py`. After running `python -B v051/relink.py`, use the generated object kit for each link step.

~~~powershell
$run = (Get-Content .\build\v051\engine.json -Raw | ConvertFrom-Json).run
python -B $script link $work --archive ".\build\v051\$run\hole-relink.zip"
~~~

To use a custom engine with the desktop application, run the following from the src directory, with the prerequisites listed in ../BUILD.md. The reference executable checks the original engine digest. A separate local build pins the replacement digest and writes to a new build\v06\local-* folder. It leaves the reference copy untouched. Keep the licences, notices and replacement source with your copy.

~~~powershell
.\v06\app\build.ps1 -LocalEngine "$work\linked\hole.exe"
~~~

## 中文速查

普通用户直接启动 PoreLink.exe。随包提供静态库对应源码、许可、配置和重链接所需的对象文件。允许用户为自用修改并为调试这些修改进行逆向工程。参考构建会核对全部 114 个对象。复核时可在新目录解出库源码、修改后带 `--custom` 构建，再重链接。已有兼容静态库时可直接指定 `--library`。若要用界面调用自编引擎，请在配套源码目录按上例传入 `-LocalEngine`，生成单独的本地程序。正式包仍校验随包引擎。
