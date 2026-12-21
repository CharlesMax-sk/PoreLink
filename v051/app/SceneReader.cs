using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace HoleWindows
{
    internal sealed class Scene
    {
        public string name, id, pdb, format;
        public int min, skipped;
        public double[][] points;
        public Dictionary<string, string> chains = new Dictionary<string, string>(StringComparer.Ordinal);
        public int? seed;
    }

    // A scene is a read-only projection of one completed attempt. Never run HOLE
    // or infer radii from sphere coordinates, which the log rounds to 0.001 Å.
    internal static class SceneReader
    {
        const string Highest = "highest radius point found:";
        const string Position = "  at point ";
        const string Surface = "  closest atom surface ";
        const string Seed = "Seed integer used by ran # generator on this run";
        const string Ignore = "IGNORE card read so will ignore residue types:";
        static readonly Regex Count = new Regex(@"^Have read *(\d+) atom records\.$");
        static readonly Regex Skipped = new Regex(@"^\(Have ignored +(\d+) atoms in the read\)$");
        static readonly Regex Minimum = new Regex(@"^\(TAG +\d+ +Rmin= *(-?\d+\.\d{5}) +Gmacro=");
        static readonly Regex Element = new Regex(@"^[a-zA-Z]{1,2}$");
        static readonly Regex DecimalField = new Regex(@"^ *[+-]?\d+\.\d{3}$");

        static InvalidDataException Invalid(string zh, string en)
        {
            return new InvalidDataException(Lang.T(zh, en));
        }

        static InvalidDataException BadLog()
        {
            return Invalid("日志中的球心、编号或原子记录不完整，无法显示三维结构。",
                           "The log lacks complete, consistent sphere centres, indices or atom counts.");
        }

        static InvalidDataException BadProfile()
        {
            return Invalid("孔径曲线与原始日志不匹配，无法定位三维球心。",
                           "The radius profile does not match the log. Cannot locate the sphere centres.");
        }

        static InvalidDataException BadInput()
        {
            return Invalid("结构、链映射或原子数与本次计算记录不符，请检查结果目录。",
                           "Structure, chain mapping or atom count mismatch. Check the result folder.");
        }

        static void Verify(FileStream stream, string hash)
        {
            if (stream.Length > Engine.LogLimit || String.IsNullOrEmpty(hash) || Files.Hash(stream) != hash)
                throw Invalid("文件与本次计算的摘要不符，无法显示三维结构。请检查 " + Path.GetFileName(stream.Name),
                              "File checksum mismatch. Cannot show the 3D structure. Check " + Path.GetFileName(stream.Name));
            stream.Position = 0;
        }

        public static Scene Read(Attempt a, CancellationToken token)
        {
            try { return ReadFiles(a, token); }
            catch (InvalidDataException) { throw; }
            catch (IOException)
            {
                throw Invalid("无法读取三维结构，请检查结果目录中的 input.pdb 和 hole_out.txt。",
                              "Cannot read the 3D structure. Check input.pdb and hole_out.txt in the result folder.");
            }
            catch (UnauthorizedAccessException)
            {
                throw Invalid("无法访问结果目录，请检查读取权限。",
                              "Cannot access the result folder. Check read permissions.");
            }
        }

        static Scene ReadFiles(Attempt a, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (a == null || a.Info == null || a.Data == null || a.Info.status != "succeeded" ||
                !a.Info.normal_completion || a.Info.exit_code != 0 || a.Info.core_version != "2.2.005")
                throw Invalid("请先选择已完成的 HOLE 2.2.005 结果。", "Select a completed HOLE 2.2.005 result.");
            Record r = a.Info;
            Profile data = a.Data;
            string logHash;
            if (String.IsNullOrEmpty(r.attempt_id) || String.IsNullOrEmpty(r.run_id) ||
                a.Data.attempt_id != r.attempt_id || a.Data.run_id != r.run_id ||
                r.outputs == null || !r.outputs.TryGetValue("hole_out.txt", out logHash) ||
                data.source_output_sha256 != logHash || data.records == null ||
                data.raw_row_count != data.records.Count || data.raw_row_count < 1 ||
                data.raw_row_count > 200001 || data.raw_row_count % 2 == 0) throw BadProfile();

            var scene = new Scene { name = a.Name, id = r.attempt_id, seed = r.actual_seed,
                                    format = r.source_format ?? "PDB", min = 0 };
            if (scene.format == "mmCIF")
            {
                if (r.conversion == null || r.conversion.chain_map == null) throw BadInput();
                foreach (var kv in r.conversion.chain_map)
                {
                    if (String.IsNullOrEmpty(kv.Key) || String.IsNullOrEmpty(kv.Value) ||
                        kv.Value.Length != 1 || scene.chains.ContainsKey(kv.Value)) throw BadInput();
                    scene.chains.Add(kv.Value, kv.Key);
                }
            }
            else if (scene.format != "PDB" || r.conversion != null ||
                     (r.source_sha256 != null && r.source_sha256 != r.input_sha256)) throw BadInput();

            string path = a.PathOf("hole_out.txt");
            // Hold both files open without write sharing from hash check to final read.
            using (var pdb = File.OpenRead(a.PathOf("input.pdb")))
            using (var log = File.OpenRead(path))
            {
                Verify(pdb, r.input_sha256);
                token.ThrowIfCancellationRequested();
                Verify(log, logHash);
                Profile raw;
                try { raw = ProfileReader.Parse(path, r, token); }
                catch (InvalidDataException) { throw BadProfile(); }
                if (raw.source_output_sha256 != logHash || raw.records.Count != data.records.Count)
                    throw BadProfile();
                for (int i = 0; i < raw.records.Count; i++)
                {
                    var x = data.records[i];
                    var y = raw.records[i];
                    if (x == null || x.row_index != y.row_index || x.source_line != y.source_line ||
                        x.raw_line != y.raw_line || x.point_kind != y.point_kind ||
                        x.radius_angstrom != y.radius_angstrom ||
                        x.channel_coordinate_angstrom != y.channel_coordinate_angstrom ||
                        x.centerline_distance_angstrom != y.centerline_distance_angstrom) throw BadProfile();
                }
                int atoms;
                using (var reader = new StreamReader(log, Encoding.ASCII))
                    Locate(reader, scene, raw, r, token, out atoms);
                using (var reader = new StreamReader(pdb, Encoding.ASCII, false))
                    Atoms(reader, scene, r, atoms, token);
            }
            return scene;
        }

        static double Field(string line, int index)
        {
            if (line.Length < index + 8) throw BadLog();
            string value = line.Substring(index, 8);
            if (!DecimalField.IsMatch(value)) throw BadLog();
            return Double.Parse(value, Files.Invariant);
        }

        static void Locate(StreamReader log, Scene scene, Profile data, Record r, CancellationToken token,
                           out int atoms)
        {
            // HOLCAL prints the best candidate before an optional, different current
            // position. Only a subsequent stored index commits the best candidate.
            var centres = new SortedDictionary<int, double[]>();
            string line, position = null, surface = null;
            double? minimum = null;
            int ends = 0, next = 0, skipped = 0;
            bool seedFound = false, ignoredFound = false, ignoreFound = false;
            atoms = -1;
            while ((line = log.ReadLine()) != null)
            {
                token.ThrowIfCancellationRequested();
                string text = line.Trim();
                if (text == Highest)
                {
                    if (position != null || ends > 1) throw BadLog();
                    position = log.ReadLine();
                    surface = log.ReadLine();
                    if (position == null || surface == null ||
                        !position.StartsWith(Position, StringComparison.Ordinal) ||
                        !surface.StartsWith(Surface, StringComparison.Ordinal)) throw BadLog();
                }
                else if (text.StartsWith("stored as ", StringComparison.Ordinal))
                {
                    int id;
                    if (position == null || !Int32.TryParse(text.Substring(10), NumberStyles.Integer,
                            Files.Invariant, out id) || id != next || centres.Count >= 100001) throw BadLog();
                    centres.Add(id, new [] { Field(position, Position.Length),
                        Field(position, Position.Length + 8), Field(position, Position.Length + 16),
                        Field(surface, Surface.Length) });
                    next += ends == 0 ? 1 : -1;
                    position = null;
                }
                else if (text.StartsWith("This is an end!", StringComparison.Ordinal))
                {
                    if (position == null || ++ends > 2) throw BadLog();
                    position = null;
                    next = -1;
                }
                else if (text.StartsWith(Seed, StringComparison.Ordinal))
                {
                    int actual;
                    if (seedFound || !Int32.TryParse(text.Substring(Seed.Length), NumberStyles.Integer,
                            Files.Invariant, out actual) || actual != scene.seed) throw BadLog();
                    seedFound = true;
                }
                else if (text.StartsWith("(TAG ", StringComparison.Ordinal))
                {
                    Match m = Minimum.Match(text);
                    if (!m.Success || minimum.HasValue) throw BadLog();
                    minimum = Double.Parse(m.Groups[1].Value, Files.Invariant);
                }
                else if (text.StartsWith("Have read", StringComparison.Ordinal) && text.EndsWith(" atom records.", StringComparison.Ordinal))
                {
                    Match m = Count.Match(text);
                    if (atoms != -1 || !m.Success || !Int32.TryParse(m.Groups[1].Value, out atoms)) throw BadLog();
                }
                else if (text.StartsWith("(Have ignored ", StringComparison.Ordinal))
                {
                    Match m = Skipped.Match(text);
                    if (ignoredFound || !m.Success || !Int32.TryParse(m.Groups[1].Value, out skipped)) throw BadLog();
                    ignoredFound = true;
                }
                else if (text.StartsWith(Ignore, StringComparison.Ordinal) ||
                         text == "No IGNORE card read so will read all residue types")
                {
                    string value = text.StartsWith(Ignore, StringComparison.Ordinal) ? text.Substring(Ignore.Length).Trim() : "";
                    if (ignoreFound || value != IgnoreList(r)) throw BadInput();
                    ignoreFound = true;
                }
            }
            if (ends != 2 || position != null || !seedFound || !ignoreFound || atoms < 1 ||
                !centres.ContainsKey(0) || centres.Count * 2 - 1 != data.records.Count) throw BadLog();
            scene.skipped = skipped;
            scene.points = new double[data.records.Count][];
            int index = 0;
            foreach (double[] point in centres.Values)
            {
                token.ThrowIfCancellationRequested();
                var p = data.records[index];
                // F8.3 and F12.5 round the same stored radius independently.
                if (p.point_kind != "sampled" || Math.Abs(p.radius_angstrom - point[3]) > 0.0005050001)
                    throw BadProfile();
                scene.points[index] = new [] {point[0], point[1], point[2],
                                               p.channel_coordinate_angstrom, p.radius_angstrom, 0.0};
                if (index > 0)
                {
                    var previous = scene.points[index - 2];
                    var mid = data.records[index - 1];
                    // HOGRAP 301–319 uses the adjacent centre mean, then evaluates
                    // its radius separately. Retain that printed radius and projection.
                    var xyz = new [] {0.0, 0.0, 0.0, mid.channel_coordinate_angstrom, mid.radius_angstrom, 1.0};
                    double length2 = 0;
                    for (int j = 0; j < 3; j++)
                    {
                        xyz[j] = 0.5 * (point[j] + previous[j]);
                        length2 += (point[j] - previous[j]) * (point[j] - previous[j]);
                    }
                    // Two printed endpoints each have 0.0005 Å per-axis uncertainty.
                    double path = p.centerline_distance_angstrom - data.records[index - 2].centerline_distance_angstrom;
                    if (mid.point_kind != "mid-point" || Math.Abs(Math.Sqrt(length2) - path) > Math.Sqrt(3) * 0.001 + 0.000010001)
                        throw BadProfile();
                    scene.points[index - 1] = xyz;
                }
                index += 2;
            }
            for (int i = 1; i < scene.points.Length; i++)
                if (scene.points[i][4] < scene.points[scene.min][4]) scene.min = i;
            // HOGRAP's TAG is the independent five-decimal minimum including mid-points.
            if (scene.points[scene.min][4] != minimum) throw BadProfile();
        }

        static string IgnoreList(Record r)
        {
            if (r.parameters == null) throw BadInput();
            return r.parameters.ignore == null ? "" : String.Join(" ", r.parameters.ignore).ToUpperInvariant();
        }

        static string ElementField(string line)
        {
            string elem = line.Substring(76, 2).Trim();
            if (Element.IsMatch(elem)) return elem.PadLeft(2);
            // Old 1GRM places entry and line numbers in 73–80. Recover a
            // conventional element from the aligned atom name, never a digit.
            string atom = line.Substring(12, 4);
            if (Char.IsLetter(atom[0]) && Char.IsLetter(atom[1]) && atom[0] != 'H')
                return atom.Substring(0, 2).ToUpperInvariant();
            foreach (char c in atom)
                if (Char.IsLetter(c)) return " " + Char.ToUpperInvariant(c);
            return "  ";
        }

        static void Atoms(StreamReader input, Scene scene, Record r, int expected, CancellationToken token)
        {
            // RCONTR fills an 80-column, upper-case, left-stripped IGNRES.
            // TSATR uses INDEX on the *untrimmed* PDB columns 18–20. Matching
            // split residue tokens would change the handling of short names.
            string ignore = IgnoreList(r);
            ignore = ignore.Length == 0 ? new string('.', 80) : ignore.PadRight(80);
            int used = 0, skipped = 0;
            string line;
            var output = new StringBuilder();
            while ((line = input.ReadLine()) != null)
            {
                token.ThrowIfCancellationRequested();
                if (!line.StartsWith("ATOM", StringComparison.Ordinal) &&
                    !line.StartsWith("HETATM", StringComparison.Ordinal)) continue;
                if (line.Length < 54) throw BadInput();
                if (line.Length < 80) line = line.PadRight(80);
                if (ignore.IndexOf(line.Substring(17, 3).ToUpperInvariant(), StringComparison.Ordinal) >= 0)
                {
                    skipped++;
                    continue;
                }
                if (++used > expected) throw BadInput();
                string chain = line.Substring(21, 1);
                if (!scene.chains.ContainsKey(chain))
                {
                    if (r.conversion != null && chain != " ") throw BadInput();
                    scene.chains.Add(chain, chain.Trim());
                }
                for (int j = 30; j < 54; j += 8)
                {
                    double value;
                    if (!Double.TryParse(line.Substring(j, 8), NumberStyles.Float, Files.Invariant, out value)
                        || Double.IsNaN(value) || Double.IsInfinity(value)) throw BadInput();
                }
                output.Append(line, 0, 66).Append("          ").Append(ElementField(line)).Append("  \n");
            }
            if (used != expected || skipped != scene.skipped ||
                (r.conversion != null && r.conversion.atoms != used + skipped)) throw BadInput();
            scene.pdb = output.ToString();
        }
    }
}
