# Components, data and licence scope

[Credits](src/CREDITS.md) · [Notice](NOTICE.txt) · [CycloneDX inventory](src/docs/components.cdx.json) · [Build record](src/docs/build-info.json)

The [Apache-2.0 licence](LICENSE.txt) applies to original PoreLink code. Retain the notices and applicable terms of each component when redistributing either archive. Licence identifiers below describe those components within their stated scope. The source inventory records which files this build uses. The CycloneDX file lists the main distributed runtime components. For subcomponents and exceptions, refer to the full bundled notices. The build tools, examples and system prerequisites are described separately below.

## Computation

| Component | Source and role | Terms or notices |
| --- | --- | --- |
| HOLE 2.2.005 | [Upstream release](https://github.com/osmart/hole2/releases/tag/v2.2.005), [fixed revision](https://github.com/osmart/hole2/tree/ba82cfcea8782ce59f68804ef6914582290a9b30), [55 inputs](src/v051/packaging/HOLE-inputs.tsv). Pore search and radius calculation by Oliver Smart and colleagues. | [Upstream Apache-2.0](src/vendor/2.2.005/source/LICENSE), [provenance](src/packaging/licenses/HOLE-origin.txt), [original notices](src/v051/packaging/HOLE-file-notices.txt). |
| GNU libquadmath 16.2.0 | Statically linked. [Source archive](src/v051/runtime/libquadmath-16.2.0-source.tar.xz), [configuration](src/v051/runtime/config.h), [lock](src/v051/runtime/runtime-lock.json), [guide](src/v051/runtime/RELINK.md). | [LGPL 2.1](src/engine/licenses/libquadmath-LGPL-2.1.txt) with individual file terms and [credits](src/v051/runtime/libquadmath-credits.txt), including the FSF and Sun notices. Individual grants of later versions remain available. |
| GCC 16.2.0 runtime libraries | libgfortran, libgcc and libgcc_eh in the engine. [Toolchain](src/v051/engine-lock.json). | [GCC licence](src/engine/licenses/GCC-3.txt) and [GCC Runtime Library Exception](src/engine/licenses/GCC-Runtime-Exception.txt) where applicable. |
| MinGW-w64 14.0.0 and Winpthreads | Windows startup objects and runtime libraries. [Component sources](src/engine/licenses/sources.json). | [Runtime](src/engine/licenses/COPYING.MinGW-w64-runtime.txt), [project notices](src/engine/licenses/COPYING.MinGW-w64.txt), [Winpthreads](src/engine/licenses/Winpthreads.txt) and [additional notices](src/engine/licenses). |

The HOLE website and the 2.2.005 release describe this version as Apache-2.0. Earlier ownership and use statements in the source remain in place. They name Oliver Smart, Birkbeck College and Imperial College among others. The inventory records the statements as found. PoreLink makes no independent claim about historic transfers of rights. The generated VERTIM display identifies the change to the runtime credits. The numerical source files are preserved.

The portable package includes the complete libquadmath source directory and support files, licence, configuration, build script and relinkable engine objects in **licenses/runtime**. See [runtime details](src/v051/packaging/runtime-notices.txt). Users may modify the work for their own use and reverse engineer it to debug those modifications. [The source kit](BUILD.md) also supports building a desktop application that verifies a replacement engine. The standard executable verifies the matching engine supplied with it.

## Interface

| Component | Version and use | Licence files |
| --- | --- | --- |
| 3Dmol.js | 2.5.5, embedded molecular graphics. Includes other components listed in the distribution. | [BSD-3-Clause and credits](src/v03/vendor/3dmol/LICENSE), [bundled notices](src/v03/vendor/3dmol/3Dmol-min.js.LICENSE.txt). |
| Microsoft WebView2 SDK | 1.0.4402.50, the x64 loader, Core and WinForms assemblies. | [Microsoft terms](src/v03/vendor/webview2/LICENSE.txt) and [notices](src/v03/vendor/webview2/NOTICE.txt). |

The [viewer package metadata](src/v03/vendor/sources.json) includes distribution URLs and checksums. Windows, UCRT, .NET Framework, Microsoft Edge WebView2 Runtime and WebGL are host dependencies. Their installers are not included.

## Structural data

- [1GRM](https://www.rcsb.org/structure/1GRM) and [1AF6](https://www.rcsb.org/structure/1AF6) are public PDB entries. Cite the original depositors and the data used for your research. See [RCSB PDB policies](https://www.rcsb.org/pages/policies).
- The single-model 1GRM PDB, simple.rad, 1AF6 test fixture and historical test output come from the [HOLE reference distribution](src/vendor/2.2.005/linux). The example CIF was converted from that single-model PDB using Gemmi 0.7.5 during preparation. Gemmi is not required by the application. The original atom records through column 66 were used to omit legacy line numbers.
- The viewer screenshot uses a separate public 1AF6 mmCIF example. For inputs and settings used in the paired regression tests, see [verification](src/VALIDATION.md).

## 中文摘要

PoreLink 自研部分采用 Apache-2.0。HOLE 使用上游明确按 Apache-2.0 发布的 2.2.005，保留各文件原文及历史署名。计算引擎静态链接 GNU libquadmath。便携包的 licenses/runtime 目录随附许可、对应源码、配置和重链接对象，允许自用修改并为调试这些修改进行逆向工程。其他运行库、渲染组件和示例按各自的条款及来源处理。
