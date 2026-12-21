using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace HoleWindows
{
    internal static class ProfileReader
    {
        const string End = "HOLE: normal completion";
        const string Seed = "Seed integer used by ran # generator on this run";
        static readonly Regex Header = new Regex(@"^cenxyz\.cvec\s+radius\s+cen_line_D\s+sum\{s/\(area\s+point\s+sourc$");
        static readonly Regex Footer = new Regex(@"^Minimum radius found:\s+(\S+)\s+angstroms\.$");
        static readonly Regex Split = new Regex(@"\s+");

        // A few native error paths also print 'normal completion'. Require all three
        // of process success, a complete table and the actual end of the log.
        public static void Inspect(string path, Record r)
        {
            string last = "", error = null;
            foreach (string line in File.ReadLines(path, Encoding.ASCII))
            {
                string text = line.Trim();
                if (text.Length > 0) last = text;
                if (text.StartsWith("ERROR", StringComparison.OrdinalIgnoreCase)) error = text;
                int seed;
                if (text.StartsWith(Seed, StringComparison.Ordinal)
                    && Int32.TryParse(text.Substring(Seed.Length), NumberStyles.Integer, Files.Invariant, out seed))
                {
                    r.actual_seed = seed;
                    r.rand_initial_seed = seed % 2 == 0 ? seed + 1 : seed;
                    // machine_dep.g77: an explicit even seed is advanced locally; FSEED is the reported value.
                    r.seed_note = "取自核心日志的 FSEED。显式偶数种子在首次调用 RAND 前由原例程加 1。";
                }
            }
            r.normal_completion = last == End;
            if (error != null) throw new InvalidDataException("HOLE 报错，请查看原始日志。\n" + error);
            if (!r.normal_completion) throw new InvalidDataException("没有正常结束标记，请检查输入、原始日志和 stderr.txt。");
        }

        static double Number(string value, int line)
        {
            double n;
            if (!Double.TryParse(value.Replace('D','E').Replace('d','e'), NumberStyles.Float, Files.Invariant, out n)
                || Double.IsNaN(n) || Double.IsInfinity(n))
                throw Error(line, "数值缺失、溢出或非有限。");
            return n;
        }

        static InvalidDataException Error(int line, string detail)
        {
            return new InvalidDataException("原始日志第 " + line + " 行，" + detail);
        }

        static ProfilePoint Row(string line, int index, int number)
        {
            string kind = index % 2 == 1 ? "sampled" : "mid-point";
            string suffix = "(" + kind + ")";
            string text = line.TrimEnd();
            if (!text.EndsWith(suffix, StringComparison.Ordinal))
                throw Error(number, "缺少 " + suffix + " 或表格行不完整。");
            string[] fields = Split.Split(text.Substring(0, text.Length - suffix.Length).Trim());
            // HOGRAP writes 4F12.5, A12. Full fields need not have intervening whitespace.
            if (fields.Length != 4 && text.Length == 60 && text.Substring(48).Trim() == suffix)
                fields = Enumerable.Range(0, 4).Select(i => text.Substring(i * 12, 12).Trim()).ToArray();
            if (fields.Length != 4) throw Error(number, "应有四个数值和一个点类型。");
            Number(fields[3], number);
            return new ProfilePoint
            {
                source_line = number, row_index = index, raw_line = line, point_kind = kind,
                channel_coordinate_angstrom = Number(fields[0], number),
                radius_angstrom = Number(fields[1], number),
                centerline_distance_angstrom = Number(fields[2], number)
            };
        }

        public static Profile Parse(string path, Record r, CancellationToken token)
        {
            var data = new Profile { run_id = r.run_id, attempt_id = r.attempt_id, source_output_sha256 = Files.Hash(path) };
            var coordinates = new HashSet<double>();
            int lineNumber = 0;
            bool started = false, closed = false, blank = false, duplicate = false, negative = false;
            string last = "";
            foreach (string line in File.ReadLines(path, Encoding.ASCII))
            {
                token.ThrowIfCancellationRequested();
                lineNumber++;
                string text = line.Trim();
                if (text.Length != 0) last = text;
                if (text.StartsWith("cenxyz.cvec", StringComparison.Ordinal))
                {
                    if (started) throw Error(lineNumber, "PROFILE_MULTIPLE_BLOCKS，检测到多个结果块，请每次选择单个结构。");
                    if (!Header.IsMatch(text)) throw Error(lineNumber, "表头不符合第 4.3 节球形探针输出格式。");
                    started = true;
                    continue;
                }
                if (!started || closed)
                {
                    if (text.EndsWith("(sampled)", StringComparison.Ordinal) || text.EndsWith("(mid-point)", StringComparison.Ordinal))
                        throw Error(lineNumber, "数据行位于表格之外。");
                    continue;
                }
                if (text.Length == 0) { blank = true; continue; }
                Match footer = Footer.Match(text);
                if (footer.Success)
                {
                    Number(footer.Groups[1].Value, lineNumber);
                    if (data.records.Count % 2 == 0) throw Error(lineNumber, "表格为空或末行不是 sampled。");
                    closed = true;
                    continue;
                }
                if (blank) throw Error(lineNumber, "结果表在中途断开。");
                if (data.records.Count >= 200001) throw Error(lineNumber, "超过原版 STRMAX 可生成的点数。");
                var point = Row(line, data.records.Count + 1, lineNumber);
                data.records.Add(point);
                duplicate |= !coordinates.Add(point.channel_coordinate_angstrom);
                negative |= point.radius_angstrom < 0;
            }
            if (!started) throw new InvalidDataException("找不到 cenxyz.cvec 结果表，请检查日志和输入结构。");
            if (!closed || last != End) throw new InvalidDataException("结果表或日志不完整，请检查原始输出。");
            if (r.conversion != null)
            {
                if (r.conversion.rounded_coordinates > 0) data.warnings.Add("坐标已按 PDB 取整至 0.001 Å");
                foreach (var pair in r.conversion.chain_map)
                    if (pair.Key != pair.Value) { data.warnings.Add("链标识已映射，详见 run.json"); break; }
            }
            if (duplicate) data.warnings.Add("存在重复坐标");
            if (negative) data.warnings.Add("存在负半径");
            data.raw_row_count = data.records.Count;
            return data;
        }

        public static string Tsv(Profile profile)
        {
            var text = new StringBuilder("row_index\tsource_line\tchannel_coordinate_angstrom\tradius_angstrom\tpoint_kind\tcenterline_distance_angstrom\n");
            foreach (var p in profile.records)
                text.AppendFormat(Files.Invariant, "{0}\t{1}\t{2:R}\t{3:R}\t{4}\t{5:R}\n", p.row_index, p.source_line,
                    p.channel_coordinate_angstrom, p.radius_angstrom, p.point_kind, p.centerline_distance_angstrom);
            return text.ToString();
        }
    }
}
