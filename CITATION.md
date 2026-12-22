# How to cite PoreLink · 如何引用

[English](README.md) · [中文](README.zh-CN.md) · [CITATION.cff](CITATION.cff) · [BibTeX](CITATION.bib) · [RIS](CITATION.ris)

If you use PoreLink, please consider citing the exact application version and the original HOLE work. Cite 3Dmol.js when describing the renderer. Citation is voluntary. Select **Cite** in PoreLink or run `PoreLink.exe --cite` to copy the software citation, both HOLE references and the repository address. **GitHub repository** opens the project in your browser.

欢迎同时引用实际使用的 PoreLink 版本和 HOLE 原作。报告分子渲染方法时可另引 3Dmol.js。引用自愿。在「引用」窗口或通过命令行可复制软件引文、两篇 HOLE 文献及仓库地址。点击「GitHub 仓库」可在浏览器中打开项目。

## Application · 应用与工作流程

Ma C. *PoreLink: Interactive pore analysis and structural visualisation powered by HOLE*. Version 0.6.0 [computer software]. Zenodo. [https://doi.org/10.5281/zenodo.25518157](https://doi.org/10.5281/zenodo.25518157) · [GitHub](https://github.com/CharlesMax-sk/PoreLink).

Author and maintainer · [Cheng Ma](https://orcid.org/0000-0002-7214-4084), Zhejiang University.

[Source repository · 源码仓库](https://github.com/CharlesMax-sk/PoreLink). Include the version when citing the application.

## HOLE · 孔道计算

1. Smart OS, Goodfellow JM, Wallace BA. The pore dimensions of gramicidin A. *Biophysical Journal*. 1993, 65(6), 2455–2460. [doi 10.1016/S0006-3495(93)81293-1](https://doi.org/10.1016/S0006-3495%2893%2981293-1).
2. Smart OS, Neduvelil JG, Wang X, Wallace BA, Sansom MSP. HOLE: a program for the analysis of the pore dimensions of ion channel structural models. *Journal of Molecular Graphics*. 1996, 14(6), 354–360, 376. [doi 10.1016/S0263-7855(97)00009-X](https://doi.org/10.1016/S0263-7855%2897%2900009-X). [PubMed pagination](https://pubmed.ncbi.nlm.nih.gov/9195488/).

## 3Dmol.js · 结构显示

Rego N, Koes D. 3Dmol.js: molecular visualization with WebGL. *Bioinformatics*. 2015, 31(8), 1322–1324. [doi 10.1093/bioinformatics/btu829](https://doi.org/10.1093/bioinformatics/btu829).

## Example Methods text · 方法段示例

Use this wording only if it describes your analysis. Report the structures and models, preparation, exclusions, radii, search settings and actual seeds used in your study.

> We used PoreLink 0.6.0 (Ma) to inspect the pore radius profiles alongside the corresponding structures. HOLE 2.2.005 (Smart et al., 1993, 1996) calculated the pore path and radii. For each run, we identified the minimum radius across all sampled positions and mid-points and recorded the corresponding line of the HOLE output.

> 我们使用 PoreLink 0.6.0（Ma）对照结构查看孔道半径曲线。HOLE 2.2.005（Smart 等，1993、1996）计算孔道路径和半径。每次运行均在全部采样点和中间点中查找最小半径，并记录其在 HOLE 输出中对应的行号。

请按实际分析调整上述表述，另列结构和模型、预处理、排除项、半径表、搜索参数及实际种子。
