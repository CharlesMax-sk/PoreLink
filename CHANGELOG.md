# PoreLink release notes

## 0.5.1

This Windows x64 version uses the same HOLE 2.2.005 computation as 0.5.0.

- **Cite** and `--cite` include the PoreLink version DOI, the HOLE references and the source repository. The GitHub button opens the repository in your browser.
- The generated version display now credits GNU libquadmath and points to its licence. The total number of lines in the banner is unchanged.
- The archive includes the corresponding library sources, configuration, notices and a tested way to relink the engine with a modified library. Developers can build a separate desktop application for a replacement engine.
- The standard application continues to verify its engine. The release includes the original file notices and an inventory of the 55 upstream build inputs.
- The result format remains at version 1.1. Results from 0.1.0 through 0.5.0 were reopened in compatibility tests. Keep the original result directories intact.

Extract the distribution into a fresh directory. No result migration or initial toolchain download is needed. See [test coverage and limitations](VALIDATION.md).

## 版本说明

0.5.1 延续 0.5.0 的计算核心和结果格式，新增运行库版权显示、许可依据、对应源码及重链接材料。请解压到新目录，勿覆盖旧版。原有结果目录可直接打开。
