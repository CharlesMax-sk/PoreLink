using System;
using System.Collections.Generic;
using System.IO;

namespace HoleWindows
{
    internal static class BatchExport
    {
        public static void Copy(Attempt a, string extension, string path)
        {
            string file = "profile." + extension;
            string hash;
            if (!a.Info.outputs.TryGetValue(file, out hash))
                throw new InvalidDataException(Lang.T("缺少校验记录 ", "No recorded checksum for ") + file);
            // Keep the verified file open until copying completes, even when Save As
            // has been left open for a long time. Do not rely on the rendered preview.
            using (var source = File.OpenRead(a.PathOf(file)))
            {
                if (Files.Hash(source) != hash)
                    throw new InvalidDataException(file + Lang.T(" 校验不符，请检查原始文件。", " failed its checksum. Check the original files."));
                source.Position = 0;
                Files.Atomic(path, target => source.CopyTo(target));
            }
            Files.Verify(path, hash);
        }

        public static string Save(string parent, IList<Attempt> jobs)
        {
            if (jobs.Count == 0) throw new InvalidOperationException(Lang.T("列表中没有成功项。", "No completed results to export."));
            string name = "HOLE_export_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", Files.Invariant) + "_" + Files.Id().Substring(0, 10);
            string output = Path.Combine(parent, name);
            // Use a sibling staging directory. Only a complete, verified export gets the final name.
            string work = Files.Full(output + ".partial");
            if (Directory.Exists(work) || Directory.Exists(Files.Full(output)))
                throw new IOException(Lang.T("目录已存在，请重试。", "The destination already exists. Please try again."));
            Directory.CreateDirectory(work);
            for (int i = 0; i < jobs.Count; i++)
            {
                Attempt a = jobs[i];
                string stem = Path.GetFileNameWithoutExtension(a.Name);
                if (stem.Length > 128) stem = stem.Substring(0, Char.IsHighSurrogate(stem[127]) ? 127 : 128);
                string prefix = (i+1).ToString("D3", Files.Invariant) + "_" + stem;
                try
                {
                    foreach (string ext in new [] {"png", "tsv"})
                        Copy(a, ext, Files.Full(Path.Combine(work, prefix + "." + ext)));
                }
                catch (Exception e)
                {
                    throw new IOException(a.Name + "\n" + e.Message + "\n" +
                        Lang.T("未完成的副本保留在 ", "The incomplete export is in ") + work, e);
                }
            }
            Directory.Move(work, Files.Full(output));
            return output;
        }
    }
}
