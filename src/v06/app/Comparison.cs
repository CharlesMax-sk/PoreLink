using System;
using System.Drawing;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace HoleWindows
{
    // The queue number is a display key, even for two copies of the same saved attempt.
    // All data access and integrity checks use the attempt itself.
    internal sealed class ProfileSeries
    {
        public readonly Attempt Job;
        public readonly int Number, Minimum;
        public readonly Color Colour;
        public readonly double Left, Right, Bottom, Top;
        public string Label { get { return "#" + Number + "  " + Job.Name; } }
        public string Hex { get { return "#" + (Colour.ToArgb() & 0xffffff).ToString("X6", Files.Invariant); } }
        public Profile Data { get { return Job.Data; } }

        public ProfileSeries(Attempt job, int number, Color colour)
        {
            if (job == null || job.Info.status != "succeeded" || job.Data == null ||
                job.Data.run_id != job.Info.run_id || job.Data.attempt_id != job.Info.attempt_id ||
                job.Data.records.Count == 0 || job.Data.raw_row_count != job.Data.records.Count ||
                job.Data.source_output_sha256 != job.Info.outputs["hole_out.txt"])
                throw new InvalidDataException(Lang.T("请勾选完整的成功结果。", "Choose complete, successful results."));
            Job = job;
            Colour = colour;
            Number = number;
            var rows = Data.records;
            Left = Right = rows[0].channel_coordinate_angstrom;
            Bottom = Top = rows[0].radius_angstrom;
            for (int i = 1; i < rows.Count; ++i)
            {
                var p = rows[i];
                if (p.radius_angstrom < Bottom) { Bottom = p.radius_angstrom; Minimum = i; }
                Top = Math.Max(Top, p.radius_angstrom);
                Left = Math.Min(Left, p.channel_coordinate_angstrom);
                Right = Math.Max(Right, p.channel_coordinate_angstrom);
            }
        }
    }

    internal sealed class Comparison
    {
        public readonly ProfileSeries[] Lines;
        public readonly int[] CoincidentWith;
        public readonly double Left, Right, Bottom, Top;
        public readonly long Count;

        public Comparison(ProfileSeries[] series)
        {
            Lines = series;
            Left = series.Min(s => s.Left);
            Right = series.Max(s => s.Right);
            Bottom = series.Min(s => s.Bottom);
            Top = series.Max(s => s.Top);
            Count = series.Sum(s => (long)s.Data.records.Count);
            CoincidentWith = new int[series.Length];
            // Bounds only narrow the candidates. A coincidence requires exact equality of
            // every plotted pair in the same order, independent of the file names.
            var candidates = new Dictionary<Tuple<int,double,double,double,double>,List<ProfileSeries>>();
            for (int i = 0; i < series.Length; i++)
            {
                var s = series[i];
                var key = Tuple.Create(s.Data.raw_row_count, s.Left, s.Right, s.Bottom, s.Top);
                List<ProfileSeries> group;
                if (!candidates.TryGetValue(key, out group)) candidates[key] = group = new List<ProfileSeries>();
                var match = group.FirstOrDefault(other => SameCurve(other, s));
                if (match == null) group.Add(s);
                else CoincidentWith[i] = match.Number;
            }
        }

        static bool SameCurve(ProfileSeries a, ProfileSeries b)
        {
            for (int j = 0; j < a.Data.records.Count; ++j)
            {
                var p = a.Data.records[j];
                var q = b.Data.records[j];
                if (p.channel_coordinate_angstrom != q.channel_coordinate_angstrom || p.radius_angstrom != q.radius_angstrom)
                    return false;
            }
            return true;
        }

        // A single bounded message is published only after every member is verified.
        public string OverlayJson(CancellationToken token)
        {
            long length = 0, points = 0;
            var scenes = new object[Lines.Length];
            for (int i = 0; i < Lines.Length; ++i)
            {
                token.ThrowIfCancellationRequested();
                var s = Lines[i];
                Scene scene;
                try { scene = SceneReader.Read(s.Job, token); }
                catch (InvalidDataException e) { throw new InvalidDataException(s.Label + "\n" + e.Message); }
                length += scene.pdb.Length;
                points += scene.points.Length;
                if (length > 24 * 1024 * 1024 || points > 400000)
                    throw new InvalidDataException(Lang.T("所选结构超出三维显示容量，请减少勾选项。二维图仍包含所有选中项。",
                        "Reduce the selection for 3D. The combined 2D plot still includes every checked result."));
                scenes[i] = new { number = s.Number, colour = s.Hex, scene };
            }
            token.ThrowIfCancellationRequested();
            return Files.Json(scenes);
        }

        public void Save(string path, string extension)
        {
            if (Path.GetFileName(path).Equals("profile." + extension, StringComparison.OrdinalIgnoreCase)
                && File.Exists(Path.Combine(Path.GetDirectoryName(path), "run.json")))
                throw new IOException(Lang.T("请换一个文件名，避免覆盖已有任务记录。", "Use a different name to protect saved results."));
            foreach (var s in Lines)
            {
                try { Files.Verify(s.Job.PathOf("hole_out.txt"), s.Data.source_output_sha256); }
                catch (Exception e) { throw new IOException(s.Label + "\n" + Lang.Translate(e.Message)); }
            }
            if (extension == "png") Plot.SaveComparison(path, this);
            else if (extension == "tsv") Files.Atomic(path, WriteTable);
            else throw new ArgumentException(extension);
        }

        // No join on channel position. Prints can contain duplicates, different spacing
        // and different extents. Preserve both the row number and the original log line.
        void WriteTable(Stream stream)
        {
            using (var writer = new StreamWriter(stream, Files.Utf8, 65536, true))
            {
                writer.Write("series\tfile\tcolour\trun_id\tattempt_id\trow_index\tsource_line\tchannel_coordinate_angstrom\tradius_angstrom\tpoint_kind\tcenterline_distance_angstrom\n");
                foreach (var s in Lines)
                {
                    string name = s.Job.Name.Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');
                    string first = name.TrimStart();
                    if (first.Length > 0 && "=+-@".IndexOf(first[0]) >= 0) name = "'" + name;
                    string prefix = s.Number + "\t" + name + "\t" + s.Hex + "\t" +
                        s.Job.Info.run_id + "\t" + s.Job.Info.attempt_id + "\t";
                    foreach (var p in s.Data.records)
                    {
                        writer.Write(prefix);
                        writer.Write(String.Format(Files.Invariant, "{0}\t{1}\t{2:R}\t{3:R}\t{4}\t{5:R}\n",
                            p.row_index, p.source_line, p.channel_coordinate_angstrom, p.radius_angstrom,
                            p.point_kind, p.centerline_distance_angstrom));
                    }
                }
            }
        }
    }
}
