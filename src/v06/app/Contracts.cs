using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

[assembly: AssemblyTitle("PoreLink")]
[assembly: AssemblyProduct("PoreLink")]
[assembly: AssemblyDescription("Pore radius analysis and structural visualisation powered by HOLE")]
[assembly: AssemblyVersion("0.6.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace HoleWindows
{
    // Public JSON fields match the names in docs/02. Paths inside a result are relative.
    internal static class Files
    {
        public const string Version = "0.6.0", Standard = "1.5", Schema = "1.1";
        public static bool IsCif(string path)
        {
            var ext = Path.GetExtension(path);
            return String.Equals(ext, ".cif", StringComparison.OrdinalIgnoreCase) ||
                   String.Equals(ext, ".mmcif", StringComparison.OrdinalIgnoreCase);
        }
        public static bool IsStructure(string path)
        {
            return IsCif(path) || String.Equals(Path.GetExtension(path), ".pdb", StringComparison.OrdinalIgnoreCase);
        }
        public const string RadiiHash = "d09b6e01434d7f76bed6dfe61e51a936c6820030bcaf52a86fd13a39d5207a73";
        public static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string Engine = Path.Combine(Home, @"engine\hole.exe");
        public static readonly string Radii = Path.Combine(Home, @"rad\simple.rad");
        public static readonly string Example = Path.Combine(Home, @"examples\1grm_single.pdb");
        public static readonly string AppHash = Hash(Assembly.GetExecutingAssembly().Location);
        public static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        public static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        public static string Now() { return DateTimeOffset.Now.ToString("o", Invariant); }
        public static string Id() { return Guid.NewGuid().ToString("N"); }

        // Windows can have LongPathsEnabled=0 even on a recent system. The prefix
        // only affects filesystem calls; never expose it to the Fortran card reader.
        public static string Full(string path)
        {
            string full = Path.GetFullPath(path);
            if (full.Length < 220 || full.StartsWith(@"\\?\", StringComparison.Ordinal)) return full;
            if (full.StartsWith(@"\\", StringComparison.Ordinal)) return @"\\?\UNC\" + full.Substring(2);
            return @"\\?\" + full;
        }

        public static string Hash(Stream stream)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        public static string Hash(string path)
        {
            using (var input = File.OpenRead(path)) return Hash(input);
        }

        public static void Verify(string path, string expected)
        {
            if (String.IsNullOrEmpty(expected) || Hash(path) != expected)
                throw new InvalidDataException(Path.GetFileName(path) + " 校验不符，请检查原始文件。");
        }

        public static string Json(object value)
        {
            return new JavaScriptSerializer { MaxJsonLength = 128 * 1024 * 1024 }.Serialize(value) + "\n";
        }

        public static T Read<T>(string path)
        {
            if (new FileInfo(path).Length > 4 * 1024 * 1024)
                throw new InvalidDataException("任务记录超过 4 MiB，请检查文件。");
            string json = File.ReadAllText(path, Utf8);
            var codec = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024, RecursionLimit = 16 };
            var fields = codec.Deserialize<Dictionary<string, object>>(json);
            if (fields == null || !fields.ContainsKey("schema_version") || (fields["schema_version"] as string != Schema && fields["schema_version"] as string != "1.0"))
                throw new InvalidDataException("缺少版本或版本不支持，请选择本版 run.json 或 batch.json。");
            var required = typeof(T) == typeof(Batch) ? new [] { "batch_id", "attempts" } :
                new [] { "run_id", "attempt_id", "batch_id", "source_path", "parameters", "status", "core_version", "outputs" };
            if (required.Any(k => !fields.ContainsKey(k) || fields[k] == null))
                throw new InvalidDataException("任务记录不完整，请选择原始 run.json 或 batch.json。");
            return codec.ConvertToType<T>(fields);
        }

        public static void Atomic(string path, Action<Stream> write)
        {
            string tmp = path + ".tmp";
            bool created = false;
            try
            {
                using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    write(stream);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch
            {
                // A failed conversion must never publish a partial PDB. Remove
                // only a temporary file that this particular call created.
                if (created) try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                throw;
            }
        }

        public static void WriteText(string path, string text)
        {
            Atomic(path, delegate(Stream stream)
            {
                byte[] bytes = Utf8.GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
            });
        }
    }

    internal sealed class Parameters
    {
        public double[] cpoint, cvect;
        public double? sample, endrad;
        public int? raseed;
        public string[] ignore;
        // Preserve the user's decimal digits. FREDA reads 80 columns and recognises lower-case e.
        public string[] cards;
        public static readonly string[] Names = { "CPOINT", "CVECT", "SAMPLE", "ENDRAD", "RASEED", "IGNORE" };
        public string Control() { return "COORD input.pdb\nRADIUS radii.rad\n" + String.Concat(cards.Select(c => c + "\n")); }

        public static Parameters Parse(string[] values)
        {
            var p = new Parameters();
            var lines = new List<string>();
            for (int i = 0; i < Names.Length; i++)
            {
                string key = Names[i], text = values[i] ?? "";
                if (!Regex.IsMatch(text, @"\A[ -~]*\z"))
                    throw new ArgumentException(key + " 仅允许单行英文字符，数值间用空格分隔。");
                string[] parts = text.Split(new []{' '}, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;
                if (i == 5)
                {
                    if (parts.Any(x => !Regex.IsMatch(x, @"\A[A-Za-z0-9+-]{1,3}\z")))
                        throw new ArgumentException("IGNORE 请填写 1 到 3 位的残基名，以空格分隔。");
                    p.ignore = parts;
                }
                else if (i == 4)
                {
                    int seed;
                    if (parts.Length != 1 || !Int32.TryParse(parts[0], NumberStyles.AllowLeadingSign, Files.Invariant, out seed)
                        || parts[0].Length > 10)
                        throw new ArgumentException("RASEED 须为 32 位整数，含符号最多 10 位。0 表示自动取值。");
                    p.raseed = seed;
                }
                else
                {
                    if (parts.Length != (i < 2 ? 3 : 1))
                        throw new ArgumentException(key + (i < 2 ? " 需要三个数值，以空格分隔。" : " 需要一个数值。"));
                    double[] numbers = new double[parts.Length];
                    for (int j = 0; j < parts.Length; j++)
                    {
                        parts[j] = parts[j].Replace('E', 'e');
                        float f;
                        if (!Regex.IsMatch(parts[j], @"\A[-+]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:e[-+]?[0-9]+)?\z")
                            || !Double.TryParse(parts[j], NumberStyles.Float, Files.Invariant, out numbers[j])
                            || !Single.TryParse(parts[j], NumberStyles.Float, Files.Invariant, out f) || Single.IsInfinity(f)
                            || (f == 0 && Regex.IsMatch(parts[j].Split('e')[0], "[1-9]"))
                            || (parts[j].IndexOfAny(new []{'.','e'}) < 0 && Math.Abs(numbers[j]) > Int32.MaxValue))
                            throw new ArgumentException(key + " 请输入有效数值，使用小数点和空格。");
                    }
                    if (i == 0) p.cpoint = numbers;
                    if (i == 1)
                    {
                        if (numbers.All(x => x == 0)) throw new ArgumentException("CVECT 方向向量不能为零。");
                        p.cvect = numbers;
                    }
                    if (i == 2 || i == 3)
                    {
                        if (numbers[0] <= 0) throw new ArgumentException(key + " 请输入正数，单位为 Å。");
                        if (i == 2) p.sample = numbers[0];
                        else p.endrad = numbers[0];
                    }
                }
                string line = key + " " + String.Join(" ", parts);
                if (line.Length > 80) throw new ArgumentException(key + " 含卡名不能超过 80 个字符。");
                lines.Add(line);
            }
            p.cards = lines.ToArray();
            return p;
        }

        // Never run control text from an opened result. Rebuild and validate every card.
        public static Parameters Restore(Parameters saved)
        {
            if (saved == null || saved.cards == null) throw new InvalidDataException("缺少参数记录。");
            var values = new string[Names.Length];
            foreach (var line in saved.cards)
            {
                int space = line.IndexOf(' ');
                int i = space < 1 ? -1 : Array.IndexOf(Names, line.Substring(0, space));
                if (i < 0 || values[i] != null) throw new InvalidDataException("无法识别控制卡。");
                values[i] = line.Substring(space + 1);
            }
            var parsed = Parse(values);
            if (Files.Json(parsed) != Files.Json(saved)) throw new InvalidDataException("参数记录与控制卡不一致。");
            return parsed;
        }
    }

    internal sealed class Batch
    {
        public string schema_version = Files.Schema, batch_id = Files.Id(), submitted_at = Files.Now();
        public List<string> attempts = new List<string>();
    }

    internal sealed class Record
    {
        public string schema_version = Files.Schema, app_version = Files.Version, standard_version = Files.Standard;
        public string parser_version = Files.Version, plot_version = Files.Version;
        public string app_sha256 = Files.AppHash, core_version = "2.2.005", core_build_id, engine_sha256;
        public string radii_id = "rad/simple.rad", radii_sha256, input_sha256, control_sha256;
        // input_sha256 always identifies what HOLE consumed. source_sha256 identifies the selection.
        public string source_format, source_sha256;
        public Conversion conversion;
        public string run_id = Files.Id(), attempt_id = Files.Id(), parent_attempt_id, batch_id, submitted_at;
        public string source_path, snapshot_path = "input.pdb", output_root, cwd, control;
        public string[] argv;
        public Parameters parameters;
        public string status, message, error_code, error_detail;
        public int sequence;
        public string updated_at, started_at, finished_at, process_start;
        public int? pid, exit_code, actual_seed, rand_initial_seed;
        public string seed_note = "尚无可读的核心种子记录。";
        public string engine_status = "pending", parse_status = "pending", export_status = "pending";
        public bool normal_completion;
        public Dictionary<string, string> outputs = new Dictionary<string, string>();
    }

    internal sealed class Profile
    {
        public string schema_version = Files.Schema, run_id, attempt_id, source_output_sha256;
        public int raw_row_count;
        public List<ProfilePoint> records = new List<ProfilePoint>();
        public List<string> warnings = new List<string>();
    }

    internal sealed class ProfilePoint
    {
        public int source_line, row_index;
        public double channel_coordinate_angstrom, radius_angstrom, centerline_distance_angstrom;
        public string point_kind, raw_line;
    }
}
