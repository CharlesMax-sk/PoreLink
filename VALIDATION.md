# Verification of PoreLink 0.6.0

## Repeatable example

The [quick start](README.md) uses one 1GRM model in two formats, with ENDRAD 5 and RASEED 1993. Expect two 281-row profiles and 562 data rows after combining the two. Each single-run TSV has SHA-256 `0895e2f66c3cf62e39fab7d375d039909ea9c45cbb63f3fcb606f304bf8d7078`. The combined TSV includes run-specific identifiers. Compare the last six columns to each original profile, including the source line and point kind.

The [GUI checks](BUILD.md) add a third entry with the first file name. They test repeated inputs, selection, colour changes, switching between one and multiple profiles, PNG and TSV export, and reopening. The overlay test checks both meshes, point selection, visibility, recolouring, the camera and recovery from missing data. Missing WebView2 components are tested on separate copies.

## Comparison of two structures

An additional Windows x64 test used pre-oriented 4DW0 (PDB) and 4DW1 (mmCIF) with CPOINT 0 0 0, CVECT 0 0 1, SAMPLE 0.25, ENDRAD 15, RASEED 31415 and simple.rad. The profiles contained 945 and 1,029 data rows. The exported comparison preserved all 1,974 positions and radii. A repeated first input gave 2,919 rows. Reopening the 0.5.1 batch reproduced the original profiles.

These are engineering observations for one pair of structures. The files are not included. The optional comparison driver expects `4DW0/input.pdb` and `4DW1/input.cif` under the supplied input root. The exact prepared file digests appear in [the test record](docs/comparison.tsv). Raw downloads can differ in orientation and atom selection. Run the bundled example for the self-contained test.

## Limits

Use a common frame, compatible pore directions and comparable parameters. The viewer draws positions as supplied. The comparison does not establish a biological correspondence, apply a structural alignment or change the HOLE search. The recorded tests used Windows 11 x64. No cross-system performance or scientific accuracy threshold is implied.

[Engine inputs](src/v051/packaging/HOLE-inputs.tsv) · [Build provenance](docs/build-info.json) · [Runtime inventory](docs/components.cdx.json)
