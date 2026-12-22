PoreLink 0.6.0  |  Windows x64  |  powered by HOLE 2.2.005

Extract the complete ZIP and double-click PoreLink.exe. Keep the folders together.
Select Cite to copy references for PoreLink and HOLE, run .\PoreLink.exe --cite
or read CITATION.cff. Citation is voluntary. Cheng Ma (Zhejiang University) is the
author and maintainer of PoreLink. The Apache-2.0 licence covers original PoreLink
code. See NOTICE.txt and licenses for HOLE and other third-party terms.
The engine includes GNU libquadmath under LGPL 2.1. See licenses/runtime for
the licence, source and relinking guide (RELINK.md). These materials require
no action to run PoreLink. Computation needs no download or compiler.
New results default to the PoreLink folder in Documents. To open earlier results,
select the original batch.json or run.json. No migration is necessary.

The application runs locally on Windows with .NET Framework 4.8 or later.
Select English in the top right. The application saves the preference to language.txt
if the folder is writable. Switching languages keeps the queue, settings and results.
Windows controls the language of system dialogues.

Try a batch

1. Choose Add files and select both 1grm_single.pdb and 1grm_single.cif from examples.
   You can also drop files onto the window.
2. Choose a writable results folder. Open Settings and set ENDRAD to 5 to follow the
   official 1GRM example. To compare formats, set RASEED to 1993 for both files.
   Leave the other fields blank.
3. Select Start and click a completed job to see its pore radius plot. Open folder
   takes you to the raw output and saved results.
4. Select Export all. Choose a destination for the PNG and TSV files from every
   successful entry in the list. They go into a new HOLE_export_… folder, numbered
   in list order to distinguish identical filenames. An incomplete export stays in a
   .partial folder. The preview follows the window language. PNG labels use English.

Compare structures

1. Tick completed rows or choose Compare all. Previously saved batch.json and
   run.json results work too. Space toggles the current row. End comparison
   returns to the single profile. Only checked rows enter the comparison.
2. Click a swatch or press C to set the curve colour for this session. Move over
   the chart to read the nearest original point. Queue numbers distinguish
   repeated names. The ≡ symbol and a dashed line mark a later profile whose
   positions and radii exactly match another profile in the same row order.
3. Save PNG includes a legend. Save TSV includes each selected point with its
   series number, filename, colour, run and attempt identifiers and original
   row references. Export all still copies individual plots and tables from
   all successful jobs. Check filenames before sharing.
4. Choose 3D overlay for two or more results. Hover over the main plot to
   locate a point. Click a name in the overlay to see that structure's minimum.
   Toggle individual layers or choose Solo and Show all. The overlay checkboxes
   affect visibility only. Structures use a lighter tint on the dark background.
   The meshes and paths use the curve colours.

Profiles use the original positions and radii in Å. Check that coordinate frames,
pore directions and settings are comparable. No alignment, shifts, reversal or
interpolation are applied. Both example files describe the same structure.
The overlay requires intact snapshots and logs. Use smaller groups above
24 MiB of displayed atom text or 400,000 profile points. These limits affect 3D
only. Split PNG exports if the legend takes the height above 12,000 pixels.
TSV still retains all rows. View changes leave the original results intact.

Linked single-structure 3D view

Choose a completed job and select 3D view. The ring marks the first lowest radius
in the full table, including mid-points. You can also click the main plot to open a
particular position. Bottleneck zooms in and hides the surrounding backbone. Fit all
restores the overview. Use Structure, Pore and Labels to control individual layers.

New 3D windows open in Mesh mode. Select Spheres for the original style or Mesh
to switch back. Your viewing angle, selected row and highlighted residue stay in
place. The same window keeps your choice when you browse other jobs. Selecting
either style also reveals a hidden pore.

Hover over the lower plot to preview. Click to pin. Press Esc to resume preview or
use the left and right arrow keys to step through rows. Click near the centreline to
select the closest point on screen. Use the plot to separate overlapping projections.
Drag to rotate, scroll to zoom and Ctrl-drag to pan. Use the arrows beside the file
name or Page Up and Page Down to browse successful jobs.

The list shows up to six residues, ranked by the centre-to-centre distance between
the selected pore sphere and the closest atom in each residue. Click a row to isolate
its highlight. The display restores original CIF chain names. A dash marks an empty
chain. Distances include no correction for atomic radius. Read the HOLE radius above
the list. The list follows the input snapshot and IGNORE settings, including retained
waters, ligands and alternate locations. ATOM only hides HETATM in this list and its
highlights. It leaves the radius unchanged and resets on switching files.

The profile uses the original radii and channel coordinates. Sampled positions use
centres printed to 0.001 Å in the log. A mid-point is positioned halfway between
adjacent centres. Colours run from warm to blue over the range of the current job.
The mesh traces the exposed surface of the same positive-radius spheres used in
Spheres mode. Both styles thin the background spheres above 1,600 rows, retaining
the minimum, the full centreline and every profile row. If the mesh exceeds the
drawing budget, a message indicates a coarser mesh or a temporary return to spheres.
Neither changes the radius readings.

The embedded page and 3Dmol.js display local data. The viewer needs Microsoft Edge
WebView2 Runtime and WebGL. Calculations, plots and exports remain available without
the viewer. The WebView2 cache is in %LOCALAPPDATA%\PoreLink\Viewer.

Your own data

Prepare one oriented model per file. Mix .pdb, .cif and .mmcif files in one batch.
Load example adds the bundled PDB. Clear all in Settings restores native defaults.
All jobs in a batch share the same settings and run one at a time. If one fails,
the others continue. You can stop the queue and retry jobs with a saved input.

The default SAMPLE is 0.25 Å and the default ENDRAD is 15 Å. CPOINT and CVECT take
three space-separated values each. IGNORE takes space-separated residue names.
The radii table is the original simple.rad.

HOLE uses a random search. Consecutive jobs can share an automatic seed. Check the
reported seeds before treating runs as independent. For a controlled replay, keep
the structure and settings unchanged and enter the reported seed in RASEED. HOLE
adds one to an even seed internally. Retrying a job reuses the original settings.
An empty RASEED requests a new clock-based seed.

PDB files are copied byte for byte. For uncompressed PDBx/mmCIF text the application
saves source.cif and converts the Cartesian atom table into input.pdb locally.
It retains ATOM and HETATM records, alternate positions and row order. It does not
rotate structures, select chains or merge models. PDB stores three decimal places
for coordinates. The application flags rounding and chain remapping and records
details in run.json under conversion. Split multiple models before import. Values
outside the supported PDB fields are reported. Fractional crystal coordinates are
unsupported. The input and each log stream have individual 256 MiB limits.

Results

Use Open results to select batch.json or a single run.json, including versions 0.1.0 to 0.5.1.
Move the complete batch folder to keep results together. Editing files may cause
integrity checks to fail. Review paths and snapshots before sharing.

  profile.png     Channel coordinate (cenxyz.cvec) against pore radius (radius), in Å.
  profile.tsv     Original point order, point types, coordinates, radii and line numbers.
  hole_out.txt    Original HOLE output. Standard error is saved as stderr.txt.
  input.pdb       The structure used by HOLE. See radii.rad and hole.inp for settings.

The Windows build uses the HOLE 2.2.005 source linked at https://www.holeprogram.org/.
The Windows interface, viewer and CIF converter were added by this project. See the HOLE output
for citation information, build-info.json for versions, SHA256SUMS.txt for hashes and
licenses for attribution. In PowerShell, run  & .\PoreLink.exe --en --help | Out-String

Ma C. PoreLink: Interactive pore analysis and structural visualisation powered by HOLE.
Version 0.6.0 [computer software]. Zenodo. https://doi.org/10.5281/zenodo.25518157
GitHub    https://github.com/CharlesMax-sk/PoreLink
Please identify the version and consider citing the original HOLE work. See CITATION.cff.
