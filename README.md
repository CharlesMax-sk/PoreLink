# PoreLink

**Interactive pore analysis and structural visualisation powered by HOLE**

[中文](README.zh-CN.md) · [User guide](src/v051/packaging/README-English.txt) · [Build](BUILD.md) · [Verification](src/VALIDATION.md) · [Cite](CITATION.md) · [Credits](src/CREDITS.md)

PoreLink links each point on a pore radius profile to the corresponding structure and line of the HOLE output. Select a narrow region to see the pore centre, inspect nearby residues and check which sample or mid-point produced the minimum. You can move between structures in a batch without closing the viewer.

**PoreLink 0.5.1** is an independent Windows application by [Cheng Ma](https://orcid.org/0000-0002-7214-4084), Zhejiang University. [HOLE 2.2.005](https://www.holeprogram.org/) by **Oliver Smart and colleagues** performs the pore search and radius calculation. [3Dmol.js](https://3dmol.org/) renders the molecular structure.

![PoreLink showing the selected mid-point, mesh and nearby residues in 1AF6](src/docs/1af6.png)

*An example using [PDB 1AF6](https://www.rcsb.org/structure/1AF6). The selected mid-point is highlighted in the profile and in the pore. The list shows distances to the nearest atom of each residue. Values belong to the run shown.*

## Try the Windows application

1. Download [**PoreLink-0.5.1-windows-x64.zip**](https://github.com/CharlesMax-sk/PoreLink/releases/download/v0.5.1/PoreLink-0.5.1-windows-x64.zip) from [release v0.5.1](https://github.com/CharlesMax-sk/PoreLink/releases/tag/v0.5.1). Extract the entire archive to a new folder. Double-click **PoreLink.exe**. Keep the engine, radii, libraries and licence folders together.
2. Select **English** if needed. Choose **Add files** and select both files in **examples**. Choose a results folder you can write to. In **Settings**, set **ENDRAD** to **5** and **RASEED** to **1993**. Leave other fields blank.
3. Select **Start**. The two example profiles should each contain **281 rows**. Open **3D view**, select a row on the plot, then switch between **Mesh** and **Spheres**.
4. Open the results folder to find the plot, table, input snapshot, control file and original log. Use **Open results** with a saved `batch.json` or `run.json` to return to the data. Keep the enclosing folder intact.

**Requirements** · Windows x64 and .NET Framework 4.8 or later. The calculation works offline with the bundled engine. Interactive 3D display also needs Microsoft Edge WebView2 Runtime and WebGL. Without them you can still calculate, plot and export.

## Repeat the example from PowerShell

Run from the extracted application folder. The pipeline waits for this Windows application to finish and displays its response.

~~~powershell
& .\PoreLink.exe --en --run .\results --endrad 5 --raseed 1993 .\examples\1grm_single.pdb .\examples\1grm_single.cif | Out-String
& .\PoreLink.exe --cite | Out-String
~~~

The example uses the single-model 1GRM structure distributed with HOLE and a matching mmCIF conversion. For a new structure, choose suitable start coordinates, direction, radius table, exclusions and seed. Check the path before interpreting a minimum. A mid-point in the viewer is positioned halfway between the adjacent printed centres. The mesh is a visual aid. Use the table and the recorded settings for quantitative comparisons.

## Reuse and attribution

The [src/](src) directory contains the complete source tree of [v0.5.1](https://github.com/CharlesMax-sk/PoreLink/tree/v0.5.1). Run the [build and test commands](BUILD.md) from `src/`. The [file checksums](src/SHA256SUMS.txt) are relative to that directory.

The source distribution contains the PoreLink application, analysis and viewer code, the Windows adapters, original HOLE inputs used by this build, tests and dependency records. See [version notes](src/CHANGELOG.md) and [how to contribute](CONTRIBUTING.md).

The original PoreLink code is available under [Apache-2.0](LICENSE.txt). [Third-party components](THIRD_PARTY.md) retain their respective terms. The portable archive includes the GNU libquadmath source, licence and [relinking materials](src/v051/runtime/RELINK.md).

PoreLink 0.5.1 · [Source repository](https://github.com/CharlesMax-sk/PoreLink) · Version DOI [10.5281/zenodo.25474633](https://doi.org/10.5281/zenodo.25474633)

If you use PoreLink in research, please consider citing this software version and the original HOLE work by Smart, Goodfellow and Wallace (1993). [Reference entries and a Methods example](CITATION.md) are available in English and Chinese. Citation is voluntary.
