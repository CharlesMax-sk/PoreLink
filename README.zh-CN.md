# PoreLink 0.6.0

**孔道半径分析与结构联动可视化 · powered by HOLE**

[English](README.md) · [下载](https://github.com/CharlesMax-sk/PoreLink/releases) · [中文说明](src/v06/packaging/使用说明.txt) · [构建](BUILD.md) · [验证](VALIDATION.md) · [引用](CITATION.md) · [版本 DOI · 10.5281/zenodo.25518157](https://doi.org/10.5281/zenodo.25518157) · [贡献与归属](CREDITS.md)

PoreLink 将曲线上的每个点关联到同一次计算的结构、邻近残基和 HOLE 原始日志行。0.6.0 支持在同一张图比较多条孔径曲线，逐条改色，叠加结构与孔道，导出合并图和逐点长表。

**先核对各结构的原点、朝向和孔道方向。** 程序按原始孔道坐标绘图，按输入的笛卡尔坐标叠加结构，不自动配准、平滑或重采样。解释差异时还要核对半径表、排除项和搜索参数。

![同一份 1GRM 结构的两种输入格式叠加](docs/overlay.png)

*示例为同一模型的 PDB 和 mmCIF 输入，孔道重合。右侧列出两次运行的最小半径和当前选点。*

## 快速上手

1. 从发布页下载 `PoreLink-0.6.0-windows-x64.zip`，完整解压到新目录，双击 **PoreLink.exe**。保留相邻的引擎、半径表、运行库和许可目录。
2. 点「添加结构」，选取 examples 下两个文件。选择可写的结果目录，展开「计算参数」，设 ENDRAD 为 5、RASEED 为 1993，其他项留空。点「开始计算」。
3. 两份表各有 281 行。点「全选对比」，点色块改色，再点「3D 叠加」查看最窄处或单独显示某项。另存 PNG 得到带图例的合并图，另存 TSV 得到保留原始行的合并表。
4. 保留结果目录结构，通过「打开已有结果」选择 batch.json 或 run.json 可复查。勾选与改色保留在当前队列。

需要 Windows x64 和 .NET Framework 4.8 或以上。计算可离线完成。三维另需 Microsoft Edge WebView2 Runtime 和 WebGL。三维不可用时仍可计算和导出二维结果。

## 从 PowerShell 运行

在便携包解压目录运行，随后可在桌面程序打开批次进行比较。

~~~powershell
& .\PoreLink.exe --run .\results --endrad 5 --raseed 1993 .\examples\1grm_single.pdb .\examples\1grm_single.cif | Out-String
& .\PoreLink.exe --cite | Out-String
~~~

## 源码、归属与引用

浙江大学 [Cheng Ma](https://orcid.org/0000-0002-7214-4084) 独立开发和维护 PoreLink。**Oliver Smart 等人**开发的 [HOLE 2.2.005](https://www.holeprogram.org/) 完成孔道搜索和半径计算。[3Dmol.js](https://3dmol.org/) 渲染结构。研究中欢迎同时引用软件版本和 HOLE 原作，引用自愿。[中英文引文及方法段示例](CITATION.md)。

[源码](src)包含桌面界面、三维视图、测试、引擎构建输入、Windows 适配及[重链接材料](src/v051/runtime/RELINK.md)。PoreLink 原创代码采用 [Apache-2.0](LICENSE.txt)，[第三方组件和示例](THIRD_PARTY.md)保留各自条款。另见[版本说明](CHANGELOG.md)和[参与维护](CONTRIBUTING.md)。
