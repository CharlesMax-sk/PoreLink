# Contributions and provenance · 贡献与来源

[English home](README.md) · [中文首页](README.zh-CN.md) · [Citation](CITATION.md) · [Licences](THIRD_PARTY.md)

## PoreLink 0.6.0

**[Cheng Ma](https://orcid.org/0000-0002-7214-4084), Zhejiang University** is the author and maintainer of PoreLink. Cheng Ma conceived the project and designed the analysis workflow. The affiliation identifies the author and implies no institutional endorsement.

**Cheng Ma（浙江大学）**是 PoreLink 的署名作者及维护人，负责项目构思和分析工作流程设计。机构信息用于标明作者单位。

The PoreLink project contributed the following work.

- Windows adapters and a separate build of the pinned HOLE source, with comparisons against reference output on Linux.
- Bilingual desktop and command-line workflows, mixed PDB and mmCIF batches, input snapshots, retries, saved results and PNG/TSV export.
- Links from a profile row to its original log line, actual seed, corresponding structure and nearby residues. The interface supports curve and centreline selection, switching jobs, and interactive mesh and sphere views.

- Multi-structure profile plots, per-series colours, original-coordinate overlays and combined exports.

项目的独立工作包括多结构对比、独立改色、原坐标叠加与合并导出，以及 Windows 适配与跨平台结果复核、双语界面、混合格式批处理、输入存档、重试、导出、曲线与同次日志行及种子的对应，以及结构定位、近邻残基、网格与球体的交互显示。

## HOLE 2.2.005

**Oliver Smart and colleagues** developed [HOLE](https://www.holeprogram.org/), including the pore search and radius calculation. Their methods and software papers are listed in [How to cite](CITATION.md). The original attribution to Oliver Smart, Birkbeck College, Imperial College, SmartSci Limited and the other named contributors is preserved in the [source files](src/vendor/2.2.005/source), [historical file notices](src/v051/packaging/HOLE-file-notices.txt) and [distribution credits](src/packaging/licenses/HOLE-origin.txt). FREDA credits Sam Motherwell and Eleanor Dodson.

PoreLink uses the [2.2.005 source revision](https://github.com/osmart/hole2/tree/ba82cfcea8782ce59f68804ef6914582290a9b30). The Windows build links two project-specific adapters at their respective build and execution stages. The generated version display adds library credits. The HOLE computational routines retain their upstream source. The [community Windows build](https://github.com/aminkvh/hole2/releases/tag/v2.3.1-windows) and [later upstream Windows support](https://github.com/osmart/hole2/releases/tag/v2.3.2) are separate projects or versions. Their executables are not bundled here.

孔道搜索与半径计算属于 Oliver Smart 等人的 HOLE 原作。PoreLink 独立构建固定版本，保留官方计算源码、署名和历史声明。社区与上游均已有 Windows 支持。PoreLink 独立维护，未获 HOLE 原作者官方背书。

## Rendering, data and tools

[3Dmol.js](https://3dmol.org/) provides molecular rendering and Microsoft WebView2 hosts the local viewer. The examples derive from public structural data. See the [component inventory](THIRD_PARTY.md) for the data sources, build tools, applicable licences and notices.

分子图形由 3Dmol.js 渲染，本地视图使用 Microsoft WebView2。示例、依赖及开发工具的出处见[第三方清单](THIRD_PARTY.md)。
