using System;
using System.Collections.Generic;

namespace HoleWindows
{
    // Run records keep the original diagnostics. Localise only for presentation,
    // including records produced by the Chinese-only 0.1 series.
    internal static class Lang
    {
        public static bool English;
        public static string T(string zh, string en) { return English ? en : zh; }

        static readonly Dictionary<string, string> Text = new Dictionary<string, string> {
            {" 校验不符，请检查原始文件。", " failed its integrity check. Check the original file."},
            {"任务记录超过 4 MiB，请检查文件。","The record exceeds 4 MiB. Check the file."},
            {"缺少版本或版本不支持，请选择本版 run.json 或 batch.json。","Missing or unsupported version. Select a compatible run.json or batch.json."},
            {"任务记录不完整，请选择原始 run.json 或 batch.json。","Incomplete record. Select the original run.json or batch.json."},
            {" 仅允许单行英文字符，数值间用空格分隔。"," accepts one line of ASCII text. Separate values with spaces."},
            {"IGNORE 请填写 1 到 3 位的残基名，以空格分隔。","IGNORE requires residue names of 1 to 3 characters, separated by spaces."},
            {"RASEED 须为 32 位整数，含符号最多 10 位。0 表示自动取值。","RASEED requires a 32-bit integer of up to 10 characters including the sign. Use 0 for automatic seeding."},
            {" 需要三个数值，以空格分隔。"," requires three numbers separated by spaces."},
            {" 需要一个数值。"," requires one number."},
            {" 请输入有效数值，使用小数点和空格。"," requires valid numbers. Use decimal points and spaces."},
            {"CVECT 方向向量不能为零。","CVECT must be a non-zero vector."},
            {" 请输入正数，单位为 Å。"," requires a positive value in Å."},
            {" 含卡名不能超过 80 个字符。"," cannot exceed 80 characters including the keyword."},
            {"缺少参数记录。","Missing parameter record."},
            {"无法识别控制卡。","Unrecognised control card."},
            {"参数记录与控制卡不一致。","The recorded parameters do not match the control cards."},
            {"单个输入超过 256 MiB，请检查结构。","The input exceeds 256 MiB. Check the structure."},
            {"原始快照或随包半径表校验失败，请检查文件后重新提交。","The input snapshot or radii table failed its integrity check. Check the files and submit again."},
            {"包含多个 MODEL。请为每个结构单独准备已定向的 PDB。","Multiple models. Provide one oriented structure per file."},
            {"请检查 PDB 第 ","Check PDB line "},{" 行的坐标（第 31 至 54 列）。"," for invalid coordinates in columns 31 to 54."},
            {"未找到 ATOM 或 HETATM，请检查 PDB 格式。","No ATOM or HETATM records found. Check the PDB format."},
            {"单个日志超过 256 MiB，已停止。","Stopped because a log exceeded 256 MiB."},
            {"临时目录无法用于计算。请缩短结果目录或 TEMP 路径。","Cannot use the temporary directory. Shorten the results or TEMP path."},
            {"执行前校验失败，程序或快照已更改，请重新提交。","The engine or input snapshot has changed. Check the files and submit again."},
            {"HOLE 退出码 ","HOLE exit code "},{"，请检查 stderr.txt。",". Check stderr.txt."},
            {"缺少可重试的输入快照，请重新添加结构。","No input snapshot. Add the structure again."},
            {"已停止，已生成的文件保留在原目录。","Stopped. Existing files remain in the results folder."},
            {"无法保存任务记录，请检查可写权限与剩余空间。","Cannot save the record. Check write permissions and available space."},
            {"正在保存输入快照","Saving the input snapshot"},
            {"请添加扩展名为 .pdb 的结构文件。","Select a PDB file."},
            {"请选择 PDB 或 mmCIF 结构文件。","Select a PDB or mmCIF structure."},
            {"HOLE 执行文件与本版不匹配，请重新解压完整程序包。","This HOLE executable does not match the application. Extract the complete ZIP again."},
            {"已保存快照，等待计算","Snapshot saved. Waiting to run."},
            {"HOLE 正在计算","HOLE is running."},
            {"正在读取孔道半径","Reading pore radii"},
            {"正在保存 PNG 和 TSV","Saving PNG and TSV"},
            {"已保存原始输出、曲线与数据","Raw output, plot and table saved."},
            {"请先添加结构文件。","Add a structure first."},
            {"任务标识、版本或来源文件无效。","Invalid job ID, version or source file."},
            {"未知任务状态。","Unknown job status."},
            {"任务仍在运行，请等待它结束后再打开。","The job is still running. Open it once it finishes."},
            {"上次任务未完成。请检查保留的文件，确认后可重试。","The last job was interrupted. Check the saved files before retrying."},
            {"成功记录与步骤状态不一致。","The saved outcome conflicts with the recorded steps."},
            {"参数与记录不符。","Parameters do not match the record."},
            {"缺少输出记录 ","Missing output record for "},
            {"原始结果与 TSV 不一致。","The TSV differs from the raw results."},
            {"请选择 batch.json 或 run.json。","Select batch.json or run.json."},
            {"批次没有任务。","The batch contains no jobs."},
            {"批次中的路径无效。","Invalid path in batch record."},
            {"任务与批次记录不符。","The job does not match the batch."},
            {"HOLE 报错，请查看原始日志。","HOLE reported an error. Check the raw log."},
            {"没有正常结束标记，请检查输入、原始日志和 stderr.txt。","Missing completion marker. Check the input, raw log and stderr.txt."},
            {"数值缺失、溢出或非有限。","Missing, overflowing or non-finite value."},
            {"原始日志第 ","Raw log line "},{" 行，"," — "},
            {"缺少 ","Missing "},{" 或表格行不完整。"," or incomplete table row."},
            {"应有四个数值和一个点类型。","Expected four values and a point type."},
            {"PROFILE_MULTIPLE_BLOCKS，检测到多个结果块，请每次选择单个结构。","PROFILE_MULTIPLE_BLOCKS. Use one structure per file."},
            {"表头不符合第 4.3 节球形探针输出格式。","The table header does not match the spherical probe format in section 4.3."},
            {"数据行位于表格之外。","Data row outside the table."},
            {"表格为空或末行不是 sampled。","Empty table or missing final sampled point."},
            {"结果表在中途断开。","Unexpected gap in the result table."},
            {"超过原版 STRMAX 可生成的点数。","Point count exceeds HOLE's STRMAX."},
            {"找不到 cenxyz.cvec 结果表，请检查日志和输入结构。","Missing cenxyz.cvec table. Check the log and input structure."},
            {"结果表或日志不完整，请检查原始输出。","Incomplete table or log. Check the raw output."},
            {"存在重复坐标","Repeated coordinates"},{"存在负半径","Negative radius"},
            {"请选择尚不存在的导出目录。","Select a new export folder."},
            {"日志超过 256 MiB。","Log exceeds 256 MiB."},
            {"参数无效或重复 ","Invalid or repeated option "},{"无法识别命令，请查看 --help。","Unknown command. See --help."},
            {"输入快照与转换记录不一致。","Input snapshot does not match the conversion record."},
            {"坐标已按 PDB 取整至 0.001 Å","Coordinates rounded to 0.001 Å for PDB"},
            {"链标识已映射，详见 run.json","Chain IDs remapped. See run.json."},
            {"残基编号已映射，详见 run.json","Residues renumbered. See run.json."},
            {"，",", "}
        };

        public static string Translate(string raw)
        {
            if (!English || String.IsNullOrEmpty(raw)) return raw;
            string translation;
            if (Text.TryGetValue(raw, out translation)) return translation;
            // Preserve the external HOLE text, paths and line numbers.
            int n = raw.IndexOf('\n');
            string head = n < 0 ? raw : raw.Substring(0, n);
            if (head.StartsWith("mmCIF ", StringComparison.Ordinal)) head = Cif.ErrorText(head);
            foreach (var entry in Text) head = head.Replace(entry.Key, entry.Value);
            return n < 0 ? head : head + raw.Substring(n);
        }
    }
}
