using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace HoleWindows
{
    internal sealed class Attempt
    {
        public readonly Record Info;
        public string Directory;
        public Profile Data;
        public Attempt Parent;
        public Attempt(string path, Parameters settings, Attempt retry)
        {
            Info = new Record { source_path = Path.GetFullPath(path), parameters = settings };
            if (retry == null) return;
            if (!retry.Terminal || (retry.Info.input_sha256 == null && retry.Info.source_sha256 == null)) throw new InvalidOperationException("缺少可重试的输入快照，请重新添加结构。");
            Parent = retry;
            Info.run_id = retry.Info.run_id;
            Info.parent_attempt_id = retry.Info.attempt_id;
            Info.parameters = Parameters.Restore(retry.Info.parameters);
        }
        internal Attempt(Record info, string folder) { Info = info; Directory = folder; }
        public string Name { get { return Path.GetFileName(Info.source_path); } }
        public string PathOf(string file) { return Path.Combine(Directory, file); }
        public bool Terminal { get { return IsFinal(Info.status); } }
        public static bool IsFinal(string state)
        {
            return state == "succeeded" || state == "failed" || state == "cancelled" || state == "interrupted";
        }

        public void Register(params string[] names)
        {
            foreach (string file in names)
                if (File.Exists(PathOf(file))) Info.outputs[file] = Files.Hash(PathOf(file));
        }
    }

    internal sealed class BatchRunner
    {
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly object commit = new object();
        readonly Action<Attempt> progress;
        public string IndexPath { get; private set; }
        public BatchRunner(Action<Attempt> changed) { progress = changed; }
        public void Stop() { lock (commit) stop.Cancel(); }

        void Save(Attempt a, string state, string message)
        {
            var r = a.Info;
            r.status = state;
            r.message = message;
            r.sequence++;
            r.updated_at = Files.Now();
            Files.WriteText(a.PathOf("run.json"), Files.Json(r));
        }

        void Publish(Attempt a, string state, string message)
        {
            Save(a, state, message);
            progress(a);
        }

        void Fail(Attempt a, Exception e)
        {
            var r = a.Info;
            var cancelled = stop.IsCancellationRequested || e is OperationCanceledException;
            var state = cancelled ? "cancelled" : "failed";
            var stage = r.export_status == "running" ? "EXPORT" : r.parse_status == "running" ? "PARSE" :
                r.engine_status == "running" ? "ENGINE" : "PREPARE";
            if (r.engine_status == "running") r.engine_status = state;
            if (r.parse_status == "running") r.parse_status = state;
            if (r.export_status == "running") r.export_status = state;
            if (cancelled) r.status = "cancelling";
            if (r.status == "cancelling") progress(a);
            r.error_code = cancelled ? "CANCELLED" : e.Message.Contains("PROFILE_MULTIPLE_BLOCKS") ? "PROFILE_MULTIPLE_BLOCKS" : stage;
            r.error_detail = e.ToString();
            a.Data = null;
            try { Publish(a, state, cancelled ? "已停止，已生成的文件保留在原目录。" : e.Message); }
            catch (IOException io) { StorageError(a, io); }
            catch (UnauthorizedAccessException denied) { StorageError(a, denied); }
        }

        void StorageError(Attempt a, Exception e)
        {
            a.Info.status = "failed";
            a.Info.error_code = "STORAGE";
            a.Info.message = "无法保存任务记录，请检查可写权限与剩余空间。\n" + e.Message;
            progress(a);
        }

        void Snapshot(Attempt a)
        {
            var r = a.Info;
            Directory.CreateDirectory(a.Directory);
            Publish(a, "preparing", "正在保存输入快照");
            stop.Token.ThrowIfCancellationRequested();
            if (!Files.IsStructure(r.source_path)) throw new InvalidDataException("请选择 PDB 或 mmCIF 结构文件。");
            bool cif = Files.IsCif(r.source_path);
            r.source_format = cif ? "mmCIF" : "PDB";
            r.snapshot_path = cif ? "source.cif" : "input.pdb";
            // Retry from the checked selection, never from an editable external path.
            string source = a.Parent == null ? Files.Full(r.source_path) : a.Parent.PathOf(r.snapshot_path);
            string expected = a.Parent == null ? null : a.Parent.Info.source_sha256 ?? a.Parent.Info.input_sha256;
            string snapshot = a.PathOf(r.snapshot_path);
            Engine.CopyInput(source, snapshot, expected, stop.Token);
            r.source_sha256 = Files.Hash(snapshot);
            if (cif)
            {
                using (var locked = File.OpenRead(snapshot))
                {
                    if (Files.Hash(locked) != r.source_sha256) throw new IOException("输入快照与转换记录不一致。");
                    r.conversion = Cif.ConvertFile(snapshot, a.PathOf("input.pdb"), stop.Token);
                }
            }
            r.input_sha256 = cif ? Files.Hash(a.PathOf("input.pdb")) : r.source_sha256;
            Engine.CopyInput(Files.Radii, a.PathOf("radii.rad"), Files.RadiiHash, stop.Token);
            r.radii_sha256 = Files.RadiiHash;
            r.control = r.parameters.Control();
            Files.WriteText(a.PathOf("hole.inp"), r.control);
            r.control_sha256 = Files.Hash(a.PathOf("hole.inp"));
            r.argv = new []{Files.Engine};
            r.engine_sha256 = Files.Hash(Files.Engine);
            if (r.engine_sha256 != Build.EngineHash)
                throw new InvalidDataException("HOLE 执行文件与本版不匹配，请重新解压完整程序包。");
            r.core_build_id = r.core_version + "/" + r.engine_sha256;
            Engine.CheckPdb(a.PathOf("input.pdb"), stop.Token);
            Publish(a, "queued", "已保存快照，等待计算");
        }

        void ProcessOne(Attempt a)
        {
            var r = a.Info;
            stop.Token.ThrowIfCancellationRequested();
            r.engine_status = "running";
            Engine.Execute(a, delegate { Publish(a, "running", "HOLE 正在计算"); }, stop.Token);
            r.engine_status = "succeeded";
            r.parse_status = "running";
            Publish(a, "postprocessing", "正在读取孔道半径");
            var profile = ProfileReader.Parse(a.PathOf("hole_out.txt"), r, stop.Token);
            r.parse_status = "succeeded";
            r.export_status = "running";
            Publish(a, "postprocessing", "正在保存 PNG 和 TSV");
            Export(a.Directory, profile, a.Name, stop.Token);
            a.Register("profile.json", "profile.tsv", "profile.png");
            lock (commit)
            {
                stop.Token.ThrowIfCancellationRequested();
                r.export_status = "succeeded";
                Save(a, "succeeded", "已保存原始输出、曲线与数据");
                a.Data = profile;
            }
            progress(a);
        }

        public void Run(string output, IList<Attempt> jobs)
        {
            if (jobs.Count == 0) throw new ArgumentException("请先添加结构文件。");
            string root = Path.GetFullPath(output);
            var batch = new Batch();
            string folder = Files.Full(Path.Combine(root, "batch_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + batch.batch_id.Substring(0, 10)));
            Directory.CreateDirectory(folder);
            IndexPath = Path.Combine(folder, "batch.json");
            using (var lease = new FileStream(Path.Combine(folder, "batch.lock"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                foreach (var a in jobs)
                {
                    string label = Regex.Replace(Path.GetFileNameWithoutExtension(a.Name), @"[^\p{L}\p{Nd}_-]", "_");
                    if (label.Length > 18) label = label.Substring(0, 18);
                    string relative = Path.Combine((batch.attempts.Count + 1).ToString("D3") + "_" + label + "_" +
                        a.Info.run_id.Substring(0, 8), "attempt_" + a.Info.attempt_id.Substring(0, 10));
                    batch.attempts.Add(relative);
                    a.Directory = a.Info.cwd = Files.Full(Path.Combine(folder, relative));
                    a.Info.batch_id = batch.batch_id;
                    a.Info.submitted_at = batch.submitted_at;
                    a.Info.output_root = root;
                }
                Files.WriteText(IndexPath, Files.Json(batch));
                // Acquire the whole batch before starting the first calculation.
                foreach (var a in jobs)
                {
                    try { Snapshot(a); }
                    catch (Exception ex) { Fail(a, ex); }
                }
                foreach (var a in jobs.Where(j => j.Info.status == "queued"))
                {
                    try { ProcessOne(a); }
                    catch (Exception ex) { Fail(a, ex); }
                }
            }
        }

        public static void Export(string directory, Profile profile, string title, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Files.WriteText(Path.Combine(directory, "profile.tsv"), ProfileReader.Tsv(profile));
            Files.WriteText(Path.Combine(directory, "profile.json"), Files.Json(profile));
            token.ThrowIfCancellationRequested();
            Plot.Save(Path.Combine(directory, "profile.png"), profile, title);
            token.ThrowIfCancellationRequested();
        }
    }

    internal static class Archive
    {
        static bool Active(Record record, string directory)
        {
            string file = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(directory)), "batch.lock");
            if (File.Exists(file))
            {
                try { using (File.OpenRead(file)) { } }
                catch (IOException) { return true; }
            }
            if (!record.pid.HasValue) return false;
            try
            {
                using (var process = Process.GetProcessById(record.pid.Value))
                    return !process.HasExited && process.ProcessName == "hole" &&
                        process.StartTime.ToUniversalTime().ToString("o", Files.Invariant) == record.process_start;
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        public static Attempt Load(string path)
        {
            path = Files.Full(path);
            var r = Files.Read<Record>(path);
            var a = new Attempt(r, Path.GetDirectoryName(Path.GetFullPath(path)));
            Guid id;
            if (!Guid.TryParseExact(r.run_id,"N",out id) || !Guid.TryParseExact(r.attempt_id,"N",out id)
                || String.IsNullOrEmpty(r.source_path) || String.IsNullOrEmpty(a.Name) || r.core_version != "2.2.005")
                throw new InvalidDataException("任务标识、版本或来源文件无效。");
            r.parameters = Parameters.Restore(r.parameters);
            if (!a.Terminal)
            {
                if (!new []{"preparing","running","queued","postprocessing","cancelling"}.Contains(r.status))
                    throw new InvalidDataException("未知任务状态。");
                if (Active(r, a.Directory)) throw new IOException("任务仍在运行，请等待它结束后再打开。");
                r.status = "interrupted";
                r.message = "上次任务未完成。请检查保留的文件，确认后可重试。";
            }
            bool cif = Files.IsCif(r.source_path);
            if (r.schema_version == "1.0" && cif) throw new InvalidDataException("输入快照与转换记录不一致。");
            if (r.schema_version == Files.Schema && (r.input_sha256 != null || r.source_sha256 != null || r.status == "succeeded"))
            {
                if (r.source_format != (cif ? "mmCIF" : "PDB") || r.snapshot_path != (cif ? "source.cif" : "input.pdb") ||
                    r.source_sha256 == null || (!cif && r.source_sha256 != r.input_sha256) ||
                    (cif && r.input_sha256 != null && (r.conversion == null || r.conversion.atoms < 1)))
                    throw new InvalidDataException("输入快照与转换记录不一致。");
                if (cif) Files.Verify(a.PathOf("source.cif"), r.source_sha256);
            }
            if (r.input_sha256 != null) Files.Verify(a.PathOf("input.pdb"), r.input_sha256);
            if (r.status != "succeeded") return a;
            if (r.engine_status != "succeeded" || r.parse_status != "succeeded" || r.export_status != "succeeded" ||
                r.exit_code != 0 || !r.normal_completion || r.control != r.parameters.Control() || r.input_sha256 == null ||
                r.radii_sha256 != Files.RadiiHash || r.engine_sha256 == null)
                throw new InvalidDataException("成功记录与步骤状态不一致。");
            Files.Verify(a.PathOf("radii.rad"), r.radii_sha256);
            Files.Verify(a.PathOf("hole.inp"), r.control_sha256);
            if (File.ReadAllText(a.PathOf("hole.inp")) != r.control) throw new InvalidDataException("参数与记录不符。");
            foreach (string name in new []{"hole_out.txt","stderr.txt","profile.tsv","profile.png","profile.json"})
            {
                string digest;
                if (!r.outputs.TryGetValue(name, out digest)) throw new InvalidDataException("缺少输出记录 " + name);
                Files.Verify(a.PathOf(name), digest);
            }
            a.Data = ProfileReader.Parse(a.PathOf("hole_out.txt"), r, CancellationToken.None);
            if (File.ReadAllText(a.PathOf("profile.tsv")) != ProfileReader.Tsv(a.Data))
                throw new InvalidDataException("原始结果与 TSV 不一致。");
            return a;
        }

        public static List<Attempt> Open(string path)
        {
            path = Files.Full(path);
            if (Path.GetFileName(path).Equals("run.json", StringComparison.OrdinalIgnoreCase))
                return new List<Attempt> { Load(path) };
            if (!Path.GetFileName(path).Equals("batch.json", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("请选择 batch.json 或 run.json。");
            var batch = Files.Read<Batch>(path);
            var jobs = new List<Attempt>();
            if (batch.attempts.Count == 0) throw new InvalidDataException("批次没有任务。");
            foreach (string relative in batch.attempts)
            {
                if (!Regex.IsMatch(relative, @"\A[0-9]{3,}_[\p{L}\p{Nd}_-]*_[0-9a-f]{8}\\attempt_[0-9a-f]{10}\z"))
                    throw new InvalidDataException("批次中的路径无效。");
                var a = Load(Path.Combine(Path.GetDirectoryName(path), relative, "run.json"));
                if (a.Info.batch_id != batch.batch_id || !relative.EndsWith(a.Info.attempt_id.Substring(0,10), StringComparison.Ordinal))
                    throw new InvalidDataException("任务与批次记录不符。");
                jobs.Add(a);
            }
            return jobs;
        }
    }
}
