# Verification of PoreLink 0.5.1

These checks cover engineering reproducibility and the supplied examples. The two structures illustrate the workflow. A new biological interpretation requires checking the selected model, axis, path, parameters and variation across seeds.

## Replicate the bundled example

Use the two example files with ENDRAD 5 and RASEED 1993. Both profiles have 281 data rows and a matching TSV SHA-256 of `0895e2f66c3cf62e39fab7d375d039909ea9c45cbb63f3fcb606f304bf8d7078`. Compare the complete TSV, including the sample type and original log line. The input is the single-model 1GRM example in the HOLE distribution.

## Comparison with 0.5.0

The release check used freshly extracted Windows packages. It compared the same input and control settings within each seed pair. [The table](docs/regression.tsv) contains every seed, number of rows and the SHA-256 values shared by the two outputs.

| Example | Seed pairs | Rows compared | Result |
| --- | ---: | ---: | --- |
| 1GRM | 21 | 5,859 | Identical tables and PNGs |
| 1AF6 | 21 | 12,915 | Identical tables and PNGs |
| Total | 42 | 18,774 | 42 pairs matched |

For 1GRM the test used ENDRAD 5. For the 1AF6 example supplied with HOLE, CPOINT was set to `-14.285 47.809 82.707`, CVECT to `0 0 1` and IGNORE to `FRU GLC MG HOH`. The tests used the bundled simple.rad and the seeds in the table. Keep the input filenames unchanged when comparing exported PNGs, as the filename appears in the plot title. The 1GRM run with seed 1993 used the name `同名 样本.pdb` to test Unicode paths. Other 1GRM pairs used `1grm_single.pdb`. All 1AF6 pairs used `03_1af6.pdb`. Only lines 14–18 in the original logs differ, with the new runtime credits and the original help and release text occupying the same total number of lines.

## Build and execution

- Windows x64, build 26300. The command-line application ran the PDB and mmCIF examples in a Windows AppContainer with zero network capabilities and a system-only executable path. The results folder must allow file creation and replacement. Desktop, rendering and viewer navigation were tested separately on the host.
- The release passed 40 package checks. The desktop checks included switching languages, viewing a result, changing the selected structure, exporting and returning to the main window. Calculation and saving were also tested with missing WebView2 components.
- For the underlying 0.5.1 program, additional tests covered 48 format checks, reopening earlier result formats, unavailable WebGL, and geometry checks of 12 meshes with 282,543 vertices. These tests predate the addition of the version DOI to the Cite window. The engine, runtime objects and viewer components remain byte-identical.
- Both language settings show the same version DOI, two HOLE references and repository address. After adding the citation details, all 42 cases were repeated against the preceding 0.5.1 build. Each table, plot and HOLE log matched its earlier counterpart byte for byte.
- The [build](BUILD.md) reproduced the reference engine, then changed only the generated VERTIM object. All 114 libquadmath objects were reproduced. A modified diagnostic library changed one object. The relinked engine and a separate local application used that library in both examples. See [relinking](v051/runtime/RELINK.md).

## Reading a profile

The minimum is taken over the full table, including mid-points. The structure view locates mid-points from adjacent printed centres. Very long profiles can use fewer background spheres for display. A mesh may be coarsened or replaced by spheres. The underlying profile rows remain available. Nearby residues are ranked by distance from the pore centre to the nearest atom of each residue. A short distance alone does not establish a functional interaction.

## 验证摘要

两版在 1GRM 和 1AF6 上按同一输入、参数和种子作 42 组配对，逐项核对 18,774 行数据，全部 TSV 和 PNG 完全一致。日志仅第 14–18 行有许可显示差异。计算核对覆盖指定结构和设置。应用于其他体系时需独立检查孔道路径与种子稳定性。
