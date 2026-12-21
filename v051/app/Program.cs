using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace HoleWindows
{
    internal static class Program
    {
        const string Usage = @"PoreLink " + Files.Version + @"  ·  powered by HOLE 2.2.005
PoreLink.exe            打开窗口
  --run OUTPUT [--cpoint ""X Y Z""] [--cvect ""X Y Z""] [--sample A] [--endrad A] [--raseed N] [--ignore ""RES RES""] FILE.pdb|FILE.cif|FILE.mmcif [...]
  --cite
  --retry RUN.JSON OUTPUT
  --check BATCH.JSON|RUN.JSON
  --parse HOLE_OUT.TXT NEW_DIRECTORY
用 --en 置于命令前切换英文。参数未填即省略控制卡。PowerShell 下使用 & .\PoreLink.exe --help | Out-String 等待并读取输出。
退出码 0 成功，1 至少一个任务未成功，2 参数、输入或存储错误。";

        const string UsageEnglish = @"PoreLink " + Files.Version + @"  ·  powered by HOLE 2.2.005
PoreLink.exe            Open the desktop application
  --run OUTPUT [--cpoint ""X Y Z""] [--cvect ""X Y Z""] [--sample A] [--endrad A] [--raseed N] [--ignore ""RES RES""] FILE.pdb|FILE.cif|FILE.mmcif [...]
  --cite
  --retry RUN.JSON OUTPUT
  --check BATCH.JSON|RUN.JSON
  --parse HOLE_OUT.TXT NEW_DIRECTORY
Use --en before a command for English. Omitted options use HOLE defaults.
Exit codes 0 success, 1 one or more jobs did not finish, 2 input, storage or command error.";

        [STAThread]
        static int Main(string[] args)
        {
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling", false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths", false);
            if (args.Length != 0)
            {
                if (args[0] == "--en")
                {
                    Lang.English = true;
                    args = args.Skip(1).ToArray();
                }
                using (var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)))
                {
                    try { return Command(args, output); }
                    catch (Exception e)
                    {
                        output.Write(Files.Json(new { error = Lang.Translate(e.Message), help = "PoreLink.exe --help" }));
                        return 2;
                    }
                }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainWindow());
            return 0;
        }

        static int Summary(List<Attempt> jobs, string index, TextWriter output)
        {
            output.Write(Files.Json(new
            {
                index = index,
                results = jobs.Select(a => new { a.Info.run_id, a.Info.attempt_id, file = a.Name, a.Info.status,
                    message = Lang.Translate(a.Info.message), a.Info.actual_seed, a.Info.source_format, a.Info.source_sha256, points = a.Data == null ? 0 : a.Data.raw_row_count,
                    record = a.PathOf("run.json") }).ToArray()
            }));
            return jobs.All(a => a.Info.status == "succeeded") ? 0 : 1;
        }

        static int Command(string[] args, TextWriter output)
        {
            var jobs = new List<Attempt>();
            string root;
            if (args.Length == 1 && args[0] == "--cite") { output.WriteLine(Citation.Text); return 0; }
            if (args.Length == 1 && args[0] == "--help") { output.WriteLine(Lang.English ? UsageEnglish : Usage); return 0; }
            if (args.Length == 2 && args[0] == "--check")
                return Summary(Archive.Open(args[1]), Path.GetFullPath(args[1]), output);
            if (args.Length == 3 && args[0] == "--parse")
            {
                string file = Files.Full(args[1]), folder = Files.Full(args[2]);
                if (Directory.Exists(folder)) throw new IOException("请选择尚不存在的导出目录。");
                if (new FileInfo(file).Length > Engine.LogLimit) throw new IOException("日志超过 256 MiB。");
                var r = new Record();
                ProfileReader.Inspect(file, r);
                var profile = ProfileReader.Parse(file, r, CancellationToken.None);
                Directory.CreateDirectory(folder);
                BatchRunner.Export(folder, profile, Path.GetFileName(file), CancellationToken.None);
                output.Write(Files.Json(new { folder, profile.raw_row_count, profile.warnings, r.actual_seed }));
                return 0;
            }
            if (args.Length == 3 && args[0] == "--retry")
            {
                var old = Archive.Load(args[1]);
                jobs.Add(new Attempt(old.Info.source_path, null, old));
                root = args[2];
            }
            else if (args.Length >= 3 && args[0] == "--run")
            {
                root = args[1];
                var values = new string[Parameters.Names.Length];
                int i = 2;
                while (i < args.Length && args[i].StartsWith("--", StringComparison.Ordinal))
                {
                    int n = Array.IndexOf(Parameters.Names, args[i].Substring(2).ToUpperInvariant());
                    if (n < 0 || values[n] != null || i + 1 >= args.Length) throw new ArgumentException("参数无效或重复 " + args[i]);
                    values[n] = args[i + 1];
                    i += 2;
                }
                var parameters = Parameters.Parse(values);
                for (; i < args.Length; i++) jobs.Add(new Attempt(args[i], parameters, null));
            }
            else throw new ArgumentException("无法识别命令，请查看 --help。");
            var runner = new BatchRunner(delegate { });
            runner.Run(root, jobs);
            return Summary(jobs, runner.IndexPath, output);
        }
    }
}
