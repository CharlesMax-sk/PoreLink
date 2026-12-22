# PoreLink 0.6.0

**Interactive pore analysis and structural visualisation powered by HOLE**

[中文](README.zh-CN.md) · [Windows releases](https://github.com/CharlesMax-sk/PoreLink/releases) · [User guide](src/v06/packaging/README-English.txt) · [Build](BUILD.md) · [Verification](VALIDATION.md) · [Cite](CITATION.md) · [Version DOI · 10.5281/zenodo.25518157](https://doi.org/10.5281/zenodo.25518157) · [Credits](CREDITS.md)

PoreLink lets you follow a point on a pore radius profile back to the molecular structure, the nearest residues and the line in the HOLE output that produced it. Version 0.6.0 lets you compare profiles from multiple runs, give each series a colour, inspect their structures together and export a combined plot and table.

**Before comparing structures**, check their coordinate origins, orientation and pore directions. PoreLink draws each profile at its original channel coordinates and overlays the structures in their existing frames. It applies no automatic alignment, smoothing or resampling. Check the radius table, exclusions and search parameters before interpreting differences.

![PoreLink overlay of two input formats of the same 1GRM model](docs/overlay.png)

*The example shows the same 1GRM model supplied in two formats. The two paths overlap. The side panel identifies the selected run and the minimum for each input.*

## Run the portable application

1. Download `PoreLink-0.6.0-windows-x64.zip` from the Windows releases. Extract the entire ZIP to a fresh folder. Leave the engine, radii, libraries and licence files in place. Start **PoreLink.exe**.
2. Choose **English** if needed. Use **Add files** to select both files in **examples**. Choose a writable results folder. In **Settings**, set **ENDRAD** to **5** and **RASEED** to **1993**. Leave the other fields blank and select **Start**.
3. Choose **Compare all**. Both profiles have 281 rows. Select a colour swatch to change one series. Open **3D overlay** to select a minimum or isolate a structure. Use **Save PNG** and **Save TSV** for the combined outputs.
4. Use **Open results** with a saved `batch.json` or `run.json` to reopen the original results. Keep the enclosing folders intact. Selections and colour edits belong to the current queue.

Windows x64 and .NET Framework 4.8 or later are required. Computation works offline. Interactive 3D views also require Microsoft Edge WebView2 Runtime and WebGL. You can calculate and export 2D results without the 3D viewer.

## Command line

Run these commands in PowerShell from the extracted application folder. Open the resulting batch in the desktop application for comparison.

~~~powershell
& .\PoreLink.exe --en --run .\results --endrad 5 --raseed 1993 .\examples\1grm_single.pdb .\examples\1grm_single.cif | Out-String
& .\PoreLink.exe --cite | Out-String
~~~

## Source and attribution

[Cheng Ma](https://orcid.org/0000-0002-7214-4084), Zhejiang University, developed and maintains PoreLink independently. **Oliver Smart and colleagues** developed [HOLE](https://www.holeprogram.org/). HOLE 2.2.005 performs the pore search and radius calculations. [3Dmol.js](https://3dmol.org/) renders the structures. Please consider citing both the software version and the original HOLE papers. [References and examples](CITATION.md) are available in both languages. Citation is voluntary.

The [source tree](src) includes the [desktop application](src/v06/app), [viewer](src/v06/viewer), [tests](src/v06/tests), engine inputs, Windows adapters and runtime [relinking instructions](src/v051/runtime/RELINK.md). Original PoreLink code uses [Apache-2.0](LICENSE.txt). [Third-party terms](THIRD_PARTY.md) apply to the components and example data. See the [version history](CHANGELOG.md) and [contribution guide](CONTRIBUTING.md).
