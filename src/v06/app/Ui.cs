using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security;
using System.Windows.Forms;

namespace HoleWindows
{
    internal static class LanguagePreference
    {
        // This portable preference is optional. Leave unknown contents and read-only packages alone.
        static readonly string PathName = Path.Combine(Files.Home, "language.txt");

        static string Value()
        {
            var file = new FileInfo(PathName);
            if (!file.Exists) return null;
            if (file.Length > 16 || (file.Attributes & FileAttributes.ReparsePoint) != 0) return "";
            return File.ReadAllText(PathName).Trim();
        }

        public static bool Read()
        {
            try { return Value() == "en"; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
            return false;
        }

        public static void Save()
        {
            try
            {
                string previous = Value();
                if (previous == null || previous == "en" || previous == "zh")
                    Files.WriteText(PathName, Lang.English ? "en" : "zh");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
        }
    }

    internal sealed partial class MainWindow
    {
        static string T(string zh, string en) { return Lang.T(zh, en); }

        void RefreshSummary()
        {
            if (comparison != null)
            {
                ComparisonSummary();
                return;
            }
            var item = Selected;
            var data = item != null && item.State == "succeeded" ? item.Job.Data : null;
            bool warnings = data != null && data.warnings.Count > 0;
            string text, tip;
            if (data == null)
            {
                string x = T("横轴  孔道坐标 (Å)", "X  Channel coordinate (Å)");
                string y = T("纵轴  半径 (Å)", "Y  Pore radius (Å)");
                text = x + "     " + y;
                if (TextRenderer.MeasureText(text, small).Width > summary.Width) text = x + "\n" + y;
                tip = text;
            }
            else
            {
                string countText = data.raw_row_count + T(" 个点", data.raw_row_count == 1 ? " point" : " points");
                string message = warnings ? String.Join(T("，", " · "), data.warnings.Select(w => Lang.Translate(w))) :
                    T("已保存 PNG 和 TSV", "PNG and TSV saved");
                text = countText + "   ·   " + message;
                tip = warnings ? message + T("\n点击查看详情。", "\nClick for details.") : text;
                if (TextRenderer.MeasureText(text, small).Width > summary.Width)
                {
                    text = countText + "\n" + message;
                    if (warnings && TextRenderer.MeasureText(message, small).Width > summary.Width)
                        text = countText + "\n" + T("查看 " + data.warnings.Count + " 条提示",
                            "View " + data.warnings.Count + (data.warnings.Count == 1 ? " notice" : " notices"));
                }
            }
            summary.Text = text;
            summary.ForeColor = warnings ? Red : Muted;
            summary.Cursor = warnings ? Cursors.Hand : Cursors.Default;
            help.SetToolTip(summary, tip);
        }

        void SwitchLanguage()
        {
            Lang.English = !Lang.English;
            ApplyLanguage();
            SyncViewerLanguage();
            SyncOverlayLanguage();
            LanguagePreference.Save();
        }

        void ApplyLanguage()
        {
            Text = "PoreLink " + Files.Version + "  ·  " + T("孔道半径分析", "Pore radius analysis");
            cite.Text = T("引用", "Cite");
            language.Text = T("English", "中文");
            open.Text = T("打开已有结果", "Open results");
            add.Text = T("＋  添加结构", "＋  Add files");
            load.Text = T("载入示例", "Load example");
            destination.Text = T("结果目录", "Results in");
            root.AccessibleName = destination.Text;
            browse.Text = T("浏览…", "Browse…");
            queue.AccessibleName = T("文件队列", "File queue");
            remove.Text = T("移出列表", "Remove");
            retry.Text = T("重试此项", "Retry");
            heading.Text = T("孔道半径曲线", "Pore radius profile");
            chart.AccessibleName = heading.Text;
            view3d.Text = T("3D 联动", "3D view");
            help.SetToolTip(view3d, T("打开三维结构。也可直接点击曲线上的位置。", "Open the 3D structure. You can also click a position on the plot."));
            folder.Text = T("打开结果目录", "Open folder");
            png.Text = T("另存 PNG", "Save PNG");
            tsv.Text = T("另存 TSV", "Save TSV");
            exportAll.Text = T("批量另存", "Export all");
            stop.Text = T("停止队列", "Stop queue");
            reset.Text = T("全部留空", "Clear all");
            blank.Text = T("可以多选，也可拖入文件\nPDB、CIF 或 mmCIF", "Select or drop one or more files\nPDB, CIF or mmCIF");
            fieldHint.Text = T("留空使用 HOLE 默认值。三维坐标、方向和残基名用空格分隔。半径表为 simple.rad。",
                "Leave fields blank for HOLE defaults. Separate coordinates, vectors and residue names with spaces.");
            string[] captions = {
                T("起点  CPOINT (Å)", "Start  CPOINT (Å)"), T("方向  CVECT", "Axis  CVECT"),
                T("步长  SAMPLE (Å)", "Step  SAMPLE (Å)"), T("末端  ENDRAD (Å)", "End  ENDRAD (Å)"),
                T("种子  RASEED", "Seed  RASEED"), T("忽略  IGNORE", "Skip  IGNORE")
            };
            string[] tips = {
                T("起点的三个坐标。示例  -14.285 47.809 82.707", "Start coordinates, e.g. -14.285 47.809 82.707"),
                T("非零方向向量。示例  0 0 1", "Non-zero direction vector, e.g. 0 0 1"),
                T("相邻采样平面的距离。默认 0.25 Å", "Distance between sampling planes. Default 0.25 Å."),
                T("判定孔道末端的半径。默认 15 Å，1GRM 官网示例用 5 Å", "End radius. Default 15 Å. The official 1GRM example uses 5 Å."),
                T("含符号最多 10 位。留空或 0 由 HOLE 自动取值。", "Integer up to 10 characters including the sign. Leave blank or enter 0 for an automatic seed."),
                T("残基名用空格分隔。示例  FRU GLC MG HOH", "Space-separated residue names, e.g. FRU GLC MG HOH")
            };
            for (int i = 0; i < fields.Length; i++)
            {
                labels[i].Text = captions[i];
                help.SetToolTip(fields[i], tips[i]);
            }
            help.SetToolTip(remove, T("仅移出当前列表，磁盘上的文件不变。", "Remove from the list without deleting any files."));
            help.SetToolTip(retry, T("使用本项原有输入快照和参数，生成一份新结果。", "Run again with the saved input and settings. Keep the original results."));
            help.SetToolTip(open, T("选择批次目录中的 batch.json，或单个结果中的 run.json。", "Select batch.json for a batch or run.json for one result."));
            help.SetToolTip(load, T("添加随包 1grm_single.pdb。官网示例的 ENDRAD 为 5 Å，默认值为 15 Å。",
                "Add 1grm_single.pdb. The official example uses ENDRAD 5 Å. The default is 15 Å."));
            help.SetToolTip(exportAll, T("按列表顺序将全部成功项的 PNG 和 TSV 另存到新文件夹。", "Copy the PNG and TSV files of all successful jobs to a new folder in list order."));
            Arrange();
            UpdateState();
        }
    }
}
