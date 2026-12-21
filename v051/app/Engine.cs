using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HoleWindows
{
    internal static class Engine
    {
        public const long LogLimit = 256L * 1024 * 1024;

        public static void CopyInput(string source, string destination, string expected, CancellationToken token)
        {
            using (var file = File.OpenRead(source))
            {
                if (file.Length > 256L * 1024 * 1024) throw new InvalidDataException("单个输入超过 256 MiB，请检查结构。");
                string digest = Files.Hash(file);
                if (expected != null && digest != expected)
                    throw new InvalidDataException("原始快照或随包半径表校验失败，请检查文件后重新提交。");
                file.Position = 0;
                Files.Atomic(destination, delegate(Stream stream)
                {
                    var buffer = new byte[65536];
                    int n;
                    while ((n = file.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        token.ThrowIfCancellationRequested();
                        stream.Write(buffer, 0, n);
                    }
                });
                Files.Verify(destination, digest);
            }
        }

        public static void CheckPdb(string file, CancellationToken token)
        {
            int models = 0, atoms = 0, lineNumber = 0;
            foreach (string line in File.ReadLines(file, Encoding.ASCII))
            {
                lineNumber++;
                token.ThrowIfCancellationRequested();
                if (line.StartsWith("MODEL ", StringComparison.Ordinal) && ++models > 1)
                    throw new InvalidDataException("包含多个 MODEL。请为每个结构单独准备已定向的 PDB。");
                if (!line.StartsWith("ATOM  ", StringComparison.Ordinal) && !line.StartsWith("HETATM", StringComparison.Ordinal)) continue;
                atoms++;
                for (int pos = 30; pos < 54; pos += 8)
                {
                    double n;
                    if (line.Length < 54 || !Double.TryParse(line.Substring(pos, 8), System.Globalization.NumberStyles.Float,
                        Files.Invariant, out n) || Double.IsNaN(n) || Double.IsInfinity(n))
                        throw new InvalidDataException("请检查 PDB 第 " + lineNumber + " 行的坐标（第 31 至 54 列）。");
                }
            }
            if (atoms == 0) throw new InvalidDataException("未找到 ATOM 或 HETATM，请检查 PDB 格式。");
        }

        static async Task Pipe(Stream source, string destination)
        {
            using (var file = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            {
                var bytes = new byte[65536];
                int count;
                while ((count = await source.ReadAsync(bytes, 0, bytes.Length).ConfigureAwait(false)) != 0)
                {
                    if (file.Length + count > LogLimit) throw new IOException("单个日志超过 256 MiB，已停止。");
                    file.Write(bytes, 0, count);
                }
            }
        }

        public static void Execute(Attempt a, Action started, CancellationToken token)
        {
            if (!a.Directory.StartsWith(@"\\?\", StringComparison.Ordinal))
            {
                Run(a, started, token);
                return;
            }
            // CreateProcess cannot use a long lpCurrentDirectory on all systems.
            // Only the two Fortran inputs are staged. Logs still stream to the archive.
            string temp = Path.GetFullPath(Path.GetTempPath());
            string scratch = Path.Combine(temp, "hole_" + a.Info.attempt_id);
            if (scratch.Length > 230 || Directory.Exists(scratch))
                throw new IOException("临时目录无法用于计算。请缩短结果目录或 TEMP 路径。");
            string pdb = Path.Combine(scratch, "input.pdb"), radius = Path.Combine(scratch, "radii.rad");
            Directory.CreateDirectory(scratch);
            bool copiedPdb = false, copiedRad = false;
            try
            {
                File.Copy(a.PathOf("input.pdb"), pdb, false);
                copiedPdb = true;
                File.Copy(a.PathOf("radii.rad"), radius, false);
                copiedRad = true;
                a.Info.cwd = scratch;
                Run(a, started, token);
            }
            finally
            {
                if (copiedRad) File.Delete(radius);
                if (copiedPdb) File.Delete(pdb);
                Directory.Delete(scratch, false);
            }
        }

        static void Run(Attempt a, Action started, CancellationToken token)
        {
            Record r = a.Info;
            // Keep these files open read-only, closing the gap between validation and use.
            using (var exe = File.OpenRead(Files.Engine))
            using (var input = File.OpenRead(Path.Combine(r.cwd, "input.pdb")))
            using (var radius = File.OpenRead(Path.Combine(r.cwd, "radii.rad")))
            using (var control = File.OpenRead(a.PathOf("hole.inp")))
            using (var child = new Process())
            {
                if (Files.Hash(input) != r.input_sha256 || Files.Hash(radius) != r.radii_sha256 ||
                    Files.Hash(control) != r.control_sha256 || Files.Hash(exe) != r.engine_sha256)
                    throw new IOException("执行前校验失败，程序或快照已更改，请重新提交。");
                control.Position = 0;
                var start = child.StartInfo;
                start.FileName = Files.Engine;
                start.WorkingDirectory = r.cwd;
                start.UseShellExecute = false;
                start.RedirectStandardInput = start.RedirectStandardOutput = start.RedirectStandardError = true;
                start.CreateNoWindow = true;
                start.EnvironmentVariables["PATH"] = Path.GetDirectoryName(Files.Engine) + ";" + Environment.SystemDirectory;
                // Inherited gfortran options can change record formatting and stdin/stdout units.
                foreach (var key in start.EnvironmentVariables.Keys.Cast<string>().Where(
                    k => k.StartsWith("GFORTRAN_", StringComparison.OrdinalIgnoreCase)).ToArray())
                    start.EnvironmentVariables.Remove(key);

                token.ThrowIfCancellationRequested();
                r.started_at = Files.Now();
                child.Start();
                Task output = Pipe(child.StandardOutput.BaseStream, a.PathOf("hole_out.txt"));
                Task error = Pipe(child.StandardError.BaseStream, a.PathOf("stderr.txt"));
                try
                {
                    r.pid = child.Id;
                    r.process_start = child.StartTime.ToUniversalTime().ToString("o", Files.Invariant);
                    started();
                    using (Stream stdin = child.StandardInput.BaseStream) control.CopyTo(stdin);
                    while (!child.WaitForExit(60))
                    {
                        token.ThrowIfCancellationRequested();
                        if (output.IsFaulted || error.IsFaulted) throw (output.Exception ?? error.Exception).GetBaseException();
                    }
                }
                finally
                {
                    if (!child.HasExited)
                    {
                        try { child.Kill(); }
                        catch (InvalidOperationException) { if (!child.HasExited) throw; }
                    }
                    child.WaitForExit();
                    r.exit_code = child.ExitCode;
                    r.finished_at = Files.Now();
                    try { Task.WhenAll(output, error).GetAwaiter().GetResult(); }
                    finally { a.Register("hole_out.txt", "stderr.txt"); }
                }
                token.ThrowIfCancellationRequested();
                ProfileReader.Inspect(a.PathOf("hole_out.txt"), r);
                if (r.exit_code != 0) throw new InvalidDataException("HOLE 退出码 " + r.exit_code + "，请检查 stderr.txt。");
            }
        }
    }
}
