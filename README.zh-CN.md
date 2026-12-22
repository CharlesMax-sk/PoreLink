# PoreLink

**孔道半径分析与结构联动可视化 · powered by HOLE**

[English](README.md) · [详细说明](src/v051/packaging/使用说明.txt) · [构建](BUILD.md) · [验证](src/VALIDATION.md) · [引用](CITATION.md) · [贡献与归属](src/CREDITS.md)

PoreLink 将半径曲线上的每个点关联到同一次运行的结构与 HOLE 原始输出行。选中曲线上的狭窄位置，可查看孔道中心、周围残基和最小半径所在的采样点或中间点。批量计算后可在同一三维窗口切换结构。

**PoreLink 0.5.1** 由浙江大学 [Cheng Ma](https://orcid.org/0000-0002-7214-4084) 独立署名并维护。孔道搜索和半径计算由 **Oliver Smart 等人**开发的 [HOLE 2.2.005](https://www.holeprogram.org/) 完成。分子结构使用 [3Dmol.js](https://3dmol.org/) 渲染。

![PoreLink 在 1AF6 的三维网格、残基列表和曲线上定位选中的中间点](src/docs/1af6.png)

*上图使用 [PDB 1AF6](https://www.rcsb.org/structure/1AF6)。孔道和曲线标出同一位置，右侧列出该中心到各残基最近原子的距离。数值只对应图示运行。*

## 快速上手

1. 从 [v0.5.1 发布页](https://github.com/CharlesMax-sk/PoreLink/releases/tag/v0.5.1)下载 [**PoreLink-0.5.1-windows-x64.zip**](https://github.com/CharlesMax-sk/PoreLink/releases/download/v0.5.1/PoreLink-0.5.1-windows-x64.zip)。完整解压至新目录，双击 **PoreLink.exe**。保留相邻的引擎、半径表、运行库和许可目录。
2. 点「添加结构」，同时选取 examples 内的 PDB 和 CIF。选择可写的结果目录，展开「计算参数」，将 **ENDRAD** 设为 **5**、**RASEED** 设为 **1993**，其他项留空。
3. 点「开始计算」。示例的两份半径表应各有 **281 行**。在「3D 联动」窗口点选曲线位置，切换网格和球体，观察相邻残基。
4. 打开结果目录查看图片、表格、输入快照、控制文件和原始日志。保留完整的结果目录，以后可通过「打开已有结果」选择 `batch.json` 或 `run.json` 复查。

运行需要 Windows x64 和 .NET Framework 4.8 或以上。便携包自带计算引擎，计算可离线完成。三维显示另需 Microsoft Edge WebView2 Runtime 和 WebGL。缺少三维环境时仍可计算、绘图和导出。

## 用 PowerShell 复现示例

在解压目录里运行，末尾的管道将等待程序结束并显示响应。

~~~powershell
& .\PoreLink.exe --run .\results --endrad 5 --raseed 1993 .\examples\1grm_single.pdb .\examples\1grm_single.cif | Out-String
& .\PoreLink.exe --cite | Out-String
~~~

示例来自 HOLE 所附单模型 1GRM 及其转换所得的 mmCIF。处理其他结构时，请按实际孔道选择起点、方向、半径表、排除项与种子，并检查搜索到的路径。视图用相邻两个已打印中心的几何中点表示中间点。定量比较应使用表格和运行参数，网格只用于显示。

## 开源与引用

[src/](src) 完整保留了 [v0.5.1 标签](https://github.com/CharlesMax-sk/PoreLink/tree/v0.5.1)下的全部文件。在 `src/` 目录中执行[构建和测试命令](BUILD.md)，[文件校验清单](src/SHA256SUMS.txt)也以该目录为起点。

源码包涵盖应用程序、数据处理、三维联动、Windows 适配、该引擎实际使用的 HOLE 官方输入、测试及依赖来源。另见[版本说明](src/CHANGELOG.md)和[参与维护](CONTRIBUTING.md)。

PoreLink 独立新增代码采用 [Apache-2.0](LICENSE.txt)。[第三方软件与数据](THIRD_PARTY.md)保留各自条款。便携包内含 GNU libquadmath 对应源码、许可及[重链接材料](src/v051/runtime/RELINK.md)。

PoreLink 0.5.1 · [源码仓库](https://github.com/CharlesMax-sk/PoreLink) · 版本 DOI [10.5281/zenodo.25474633](https://doi.org/10.5281/zenodo.25474633)

如研究中使用本软件，欢迎同时引用 PoreLink 实际版本和 Smart、Goodfellow 与 Wallace（1993）的 HOLE 原作。[中英文引文和方法段示例](CITATION.md)可供选用，引用自愿。
