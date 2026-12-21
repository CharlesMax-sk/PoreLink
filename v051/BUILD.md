# Build PoreLink 0.5.1 from source

Paths here are relative to the source root. The complete public source archive includes the repository documentation. Extract the archive to a fresh directory or check out the matching tag. Use a short Windows path and keep the original file bytes. Installation for end users (README.md) only needs the portable archive.

## Windows x64 build

The reference environment uses Python 3.12, PowerShell 7, .NET Framework 4.8 or later with the Framework64 C# compiler, and WinLibs GCC 16.2.0, UCRT POSIX SEH r3 (https://github.com/brechtsanders/winlibs_mingw/releases/tag/16.2.0posix-23.1.3-14.0.0-ucrt-r3). The engine lock (v051/engine-lock.json) gives the toolchain URL and hashes. The build record (docs/build-info.json) identifies the exact C# compiler. The packaging script verifies its SHA-256 and will stop on a different toolchain.

Extract WinLibs separately. From the source root containing v051 and vendor, set the path to its mingw64 directory and run the following commands in order. Stop on any error.

~~~powershell
$env:PORELINK_MINGW64 = 'C:\tools\mingw64'
python -B v051/relink.py
.\v051\app\build.ps1
python -B v051/package.py candidate-01
.\v051\app\test.ps1
~~~

The output is **build/v051/candidate-01.zip**. Use a fresh candidate number for each run. The code reconstructs the previous engine, verifies all 53 objects, updates only the generated VERTIM display, and verifies the new engine. The 51 members of the static archive are listed in members.txt (v051/members.txt). The main object and Windows run-time adapter link separately. The other C adapter is used only while generating version information.

The C# compiler assigns a build timestamp and module identifier. A clean rebuild can therefore produce a different desktop executable hash. Compare the engine, dependencies, data and functional tests. The release manifest authenticates file integrity against a trusted copy of that manifest. It is not a digital signature.

## Verify and replace the numerical runtime

~~~powershell
python -B v051/tests/replace_library.py build/v051/candidate-01.zip
~~~

This optional check rebuilds the supplied GNU libquadmath and a separate diagnostic copy in a fresh test directory. Follow the relinking instructions (v051/runtime/RELINK.md) for your own library. To bind an independently relinked engine to a separate desktop build, use the following command with your actual path.

~~~powershell
.\v051\app\build.ps1 -LocalEngine C:\work\my-lib\linked\hole.exe
~~~

## Source and tests

- Desktop application (v051/app) · viewer and mesh (v051/viewer) · two C adapters (engine) · original HOLE inputs (vendor/2.2.005/source) · display credits (v051/notice.py).
- Tests (v051/tests) and the application test script are provided. Some historical regression tests rely on earlier versions. Their per-run hashes are recorded in regression.tsv (docs/regression.tsv).
- The existing `v051/source_kit.py` helper creates a smaller developer kit named *source-local*. It enumerates build inputs and omits the repository documentation. Use the complete source archive or repository snapshot for distribution.
- The compiler, system libraries and WebView2 Runtime are external. See dependencies (THIRD_PARTY.md), test scope (VALIDATION.md) and licences (NOTICE.txt).

## 中文速查

普通用户直接使用便携包。开发者在 Windows x64 的新目录解压完整源码，按上文设置固定版本的工具链路径，依次重建引擎、构建界面、打包并运行测试。完整公开源码包含文档、软件引用和依赖清单。原有源码辅助脚本生成的是精简开发包。
