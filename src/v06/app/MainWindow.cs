using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HoleWindows
{
    internal sealed partial class MainWindow : Form
    {
        static readonly Color Ink = Color.FromArgb(19,40,77), Navy = Color.FromArgb(9,28,72);
        static readonly Color Muted = Color.FromArgb(69,91,129), Line = Color.FromArgb(201,216,240);
        static readonly Color Blue = Color.FromArgb(25,91,218), Pale = Color.FromArgb(230,240,255);
        static readonly Color Red = Color.FromArgb(176,57,37), Paper = Color.FromArgb(241,245,253);
        readonly ToolTip help = new ToolTip { AutoPopDelay = 20000 };
        readonly float scale;
        readonly Font regular, small, bold, title;
        readonly Panel page, header, settings, files, results, footer;
        readonly TextBox root;
        readonly TextBox[] fields = new TextBox[6];
        readonly Label[] labels = new Label[6];
        readonly Label destination, count, blank, detail, summary, notice, fieldHint, heading;
        readonly Button add, load, browse, options, start, stop, remove, retry, open, folder, png, tsv, reset, cite, language, exportAll, view3d;
        readonly ListBox queue;
        readonly Button compareAll, exitComparison;
        readonly Canvas chart;
        bool expanded, busy, closing, stopping, exporting, savingComparison;
        BatchRunner runner;
        int pending;

        sealed class Item
        {
            public string Path, State, Note;
            public Attempt Job;
            public bool Included;
            public Color Colour;
            public bool Available { get { return State == "succeeded" && Job != null && Job.Data != null; } }
            public override string ToString() { return System.IO.Path.GetFileName(Path); }
        }

        sealed class Canvas : Panel
        {
            public Canvas() { DoubleBuffered = true; ResizeRedraw = true; }
        }

        Item Selected { get { return queue.SelectedItem as Item; } }
        int Px(float units) { return (int)Math.Round(units * scale); }
        Font Face(float size, bool strong)
        {
            return new Font("Microsoft YaHei UI", size * scale, strong ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        T Add<T>(Control parent, T child) where T : Control
        {
            parent.Controls.Add(child);
            return child;
        }

        Panel Block(Control parent, Color colour)
        {
            return Add(parent, new Canvas { BackColor = colour });
        }

        Label LabelAt(Control parent, string text, Font font, Color colour)
        {
            return Add(parent, new Label { Text = text, Font = font, ForeColor = colour, AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, BackColor = Color.Transparent });
        }

        Button ActionButton(Control parent, string id, Action action, bool primary = false)
        {
            var button = Add(parent, new Button { Name = id, FlatStyle = FlatStyle.Flat,
                Font = primary ? bold : regular, Cursor = Cursors.Hand, BackColor = primary ? Blue : Color.White,
                ForeColor = primary ? Color.White : Ink, UseVisualStyleBackColor = false });
            button.FlatAppearance.BorderColor = primary ? Blue : Line;
            button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(12,66,180) : Pale;
            button.Click += delegate { try { action(); } catch (Exception e) { Alert(e.Message); } };
            return button;
        }

        TextBox Field(Control parent, string name)
        {
            return Add(parent, new TextBox { Name = name, AccessibleName = name, Font = regular, ForeColor = Ink,
                BorderStyle = BorderStyle.FixedSingle, MaxLength = 1024 });
        }

        void Place(Control c, int x, int y, int w, int h)
        {
            c.SetBounds(Px(x), Px(y), Px(w), Px(h));
        }

        public MainWindow()
        {
            Lang.English = LanguagePreference.Read();
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode = AutoScaleMode.None;
            using (var g = CreateGraphics()) scale = g.DpiX / 96f;
            regular = Face(14, false);
            small = Face(12.5f, false);
            bold = Face(14, true);
            title = Face(17, true);
            Font = regular;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Paper;
            AutoScroll = true;
            var screen = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Math.Min(Px(922), screen.Width), Math.Min(Px(632), screen.Height));
            ClientSize = new Size(Math.Min(Px(1140), screen.Width - Px(30)), Math.Min(Px(734), screen.Height - Px(58)));
            if (screen.Width < Px(990) || screen.Height < Px(695)) WindowState = FormWindowState.Maximized;
            page = Block(this, Paper);
            header = Block(page, Navy);
            header.Paint += DrawHeader;
            open = ActionButton(header, "OpenResult", OpenResult);
            language = ActionButton(header, "Language", SwitchLanguage);
            cite = ActionButton(header, "Cite", ShowCitation);
            foreach (Button button in new []{open, language, cite})
            {
                button.BackColor = Color.FromArgb(21,61,137);
                button.ForeColor = Color.White;
                button.FlatAppearance.BorderColor = Color.FromArgb(88,141,220);
                button.FlatAppearance.MouseOverBackColor = Blue;
            }
            add = ActionButton(page, "AddPdb", Choose, true);
            load = ActionButton(page, "LoadExample", delegate { Append(new [] { Files.Example }); });
            options = ActionButton(page, "Options", delegate { expanded = !expanded; Arrange(); });
            destination = LabelAt(page, "", regular, Muted);
            root = Field(page, "OutputRoot");
            root.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PoreLink");
            browse = ActionButton(page, "BrowseOutput", Browse);
            settings = Block(page, Color.White);
            for (int i = 0; i < fields.Length; i++)
            {
                labels[i] = LabelAt(settings, "", small, Ink);
                fields[i] = Field(settings, Parameters.Names[i]);
                fields[i].TextChanged += delegate { UpdateState(); };
            }
            fieldHint = LabelAt(settings, "", small, Muted);
            reset = ActionButton(settings, "Defaults", delegate { foreach (var f in fields) f.Clear(); });
            files = Block(page, Color.White);
            count = LabelAt(files, "", title, Ink);
            compareAll = ActionButton(files, "CompareAll", SelectAllResults);
            queue = Add(files, new ListBox { Name = "Queue", DrawMode = DrawMode.OwnerDrawFixed,
                BorderStyle = BorderStyle.None, IntegralHeight = false, ItemHeight = Px(63), BackColor = Color.White });
            queue.DrawItem += DrawItem;
            queue.MouseClick += CompareClick;
            queue.KeyDown += CompareKey;
            queue.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                int index = queue.IndexFromPoint(e.Location);
                string tip = QueueTip(index, e.Location);
                if (help.GetToolTip(queue) != tip) help.SetToolTip(queue, tip);
            };
            queue.SelectedIndexChanged += delegate { UpdateState(); };
            queue.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Delete && remove.Enabled) Remove(); };
            blank = LabelAt(files, "", regular, Muted);
            blank.TextAlign = ContentAlignment.MiddleCenter;
            remove = ActionButton(files, "Remove", Remove);
            retry = ActionButton(files, "Retry", delegate { Run(true); });
            results = Block(page, Color.White);
            heading = LabelAt(results, "", title, Ink);
            Place(heading, 20, 7, 248, 39);
            detail = LabelAt(results, "", small, Muted);
            folder = ActionButton(results, "OpenFolder", OpenFolder);
            exitComparison = ActionButton(results, "EndComparison", ClearComparison);
            view3d = ActionButton(results, "View3D", delegate { if (comparison != null) OpenOverlay(); else OpenViewer(-1); }, true);
            chart = Add(results, new Canvas { BackColor = Color.White, Name = "Profile" });
            chart.Paint += DrawPlot;
            chart.MouseMove += delegate(object sender, MouseEventArgs e) { HoverChart(e.Location); };
            chart.MouseLeave += delegate { HoverChart(new Point(-1, -1)); };
            chart.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                if (comparison != null) { HoverChart(e.Location); if (cursor.Line >= 0 && comparison.Lines.Length >= 2) OpenOverlay(); return; }
                if (graph == null) return;
                int point = graph.Nearest(e.Location);
                if (point >= 0) OpenViewer(point);
            };
            summary = LabelAt(results, "", small, Muted);
            summary.Click += delegate
            {
                if (comparison != null) return;
                var selected = Selected;
                if (selected != null && selected.State == "succeeded" && selected.Job.Data.warnings.Count > 0)
                    MessageBox.Show(this, String.Join("\n", selected.Job.Data.warnings.Select(w => Lang.Translate(w))),
                        selected.ToString(), MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            png = ActionButton(results, "ExportPng", delegate { Export("png"); });
            tsv = ActionButton(results, "ExportTsv", delegate { Export("tsv"); });
            exportAll = ActionButton(results, "ExportAll", ExportQueue);
            footer = Block(page, Color.White);
            notice = LabelAt(footer, "", regular, Muted);
            stop = ActionButton(footer, "Stop", Stop);
            start = ActionButton(footer, "Start", delegate { Run(false); }, true);
            AllowDrop = true;
            DragEnter += delegate(object s, DragEventArgs e) { if (!busy && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += delegate(object s, DragEventArgs e) { if (!busy) Append((string[])e.Data.GetData(DataFormats.FileDrop)); };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!busy) return;
                e.Cancel = true;
                string message = runner != null ? T("停止当前操作并在保存记录后退出？", "Stop the queue and close after saving the logs?")
                    : T("当前操作结束后退出？", "Close when the current operation finishes?");
                if (!closing && MessageBox.Show(this, message, "PoreLink",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) { closing = true; Stop(); }
            };
            SizeChanged += delegate { Arrange(); };
            Shown += delegate { Arrange(); add.Focus(); };
            ApplyLanguage();
        }

        void Arrange()
        {
            if (WindowState == FormWindowState.Minimized) return;
            int w = Math.Max(898, (int)(ClientSize.Width / scale));
            int h = Math.Max(expanded ? 660 : 538, (int)(ClientSize.Height / scale));
            int left = Math.Min(410, Math.Max(278, (w - 52) * 30 / 100));
            int right = w - left - 54;
            int top = expanded ? 267 : 144, body = h - top - 86;
            page.SuspendLayout();
            page.Size = new Size(Px(w), Px(h));
            Place(header, 0, 0, w, 68);
            Place(cite, w - 347, 16, 82, 36);
            Place(language, w - 255, 16, 93, 36);
            Place(open, w - 152, 16, 132, 36);
            Place(add, 20, 87, 128, 38);
            Place(load, 157, 87, 126, 38);
            Place(options, 292, 87, 115, 38);
            Place(destination, 428, 87, 77, 38);
            Place(root, 511, 106 - (int)Math.Round(root.PreferredHeight / scale / 2), w - 628, 28);
            Place(browse, w - 107, 87, 87, 38);
            options.Text = expanded ? T("收起参数  ▴", "Settings  ▴") : T("计算参数  ▾", "Settings  ▾");
            settings.Visible = expanded;
            Place(settings, 20, 139, w - 40, 114);
            int group = (w - 68) / 3;
            for (int j = 0; j < fields.Length; j++)
            {
                int x = 14 + (j % 3)*group, y = 9 + (j / 3)*35;
                Place(labels[j], x, y, 129, 26);
                Place(fields[j], x + 133, y, group - 149, 26);
            }
            Place(fieldHint, 14, 75, w - 190, 29);
            Place(reset, w - 153, 74, 97, 30);
            Place(files, 20, top, left, body);
            Place(count, 16, 7, left - 143, 40);
            Place(compareAll, left - 121, 11, 108, 33);
            Place(queue, 1, 55, left - 2, body - 120);
            Place(blank, 5, 55, left - 10, body - 120);
            Place(remove, 14, body - 50, (left-38)/2, 35);
            Place(retry, 24+(left-38)/2, body - 50, (left-38)/2, 35);
            Place(results, 34 + left, top, right, body);
            Place(view3d, right - 265, 13, 110, 35);
            Place(folder, right - 145, 13, 128, 35);
            Place(exitComparison, right - 145, 13, 128, 35);
            Place(detail, 20, 50, right - 42, 26);
            Place(chart, 16, 80, right - 32, body - 147);
            Place(summary, 18, body - 57, right - 365, 49);
            Place(png, right - 334, body - 50, 98, 35);
            Place(tsv, right - 228, body - 50, 98, 35);
            Place(exportAll, right - 122, body - 50, 105, 35);
            Place(footer, 0, h - 69, w, 69);
            Place(notice, 22, 8, w - 326, 53);
            Place(stop, w - 293, 14, 108, 41);
            Place(start, w - 174, 14, 154, 41);
            page.ResumeLayout();
            // Reducing the list height can move the active file out of sight.
            if (queue.SelectedIndex >= 0 && queue.IsHandleCreated)
            {
                int visible = Math.Max(1, queue.ClientSize.Height / queue.ItemHeight);
                if (queue.SelectedIndex < queue.TopIndex) queue.TopIndex = queue.SelectedIndex;
                else if (queue.SelectedIndex >= queue.TopIndex + visible)
                    queue.TopIndex = queue.SelectedIndex - visible + 1;
            }
            RefreshSummary();
            header.Invalidate();
            chart.Invalidate();
        }

        void DrawHeader(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var box = header.ClientRectangle;
            if (box.Width == 0 || box.Height == 0) return;
            using (var sky = new LinearGradientBrush(box, Navy, Color.FromArgb(19,71,169), 0f))
            using (var dots = new SolidBrush(Color.FromArgb(47,126,208,255)))
            using (var stroke = new Pen(Color.FromArgb(67,215,255), 3.4f * scale))
            using (var divider = new Pen(Color.FromArgb(105,143,195,255), scale))
            using (var brand = Face(26, true))
            {
                g.FillRectangle(sky, box);
                for (int x = Px(474); x < box.Width - Px(360); x += Px(15))
                    for (int y = Px(12); y <= Px(56); y += Px(11))
                        g.FillEllipse(dots, x, y, Px(2), Px(2));
                g.DrawEllipse(stroke, Px(22), Px(27), Px(23), Px(23));
                stroke.Color = Color.FromArgb(117,153,255);
                g.DrawEllipse(stroke, Px(31), Px(18), Px(23), Px(23));
                g.FillEllipse(Brushes.White, Px(35), Px(31), Px(6), Px(6));
                TextRenderer.DrawText(g, "PoreLink", brand, new Point(Px(61), Px(14)), Color.White);
                var skyText = Color.FromArgb(151,220,255);
                TextRenderer.DrawText(g, "v" + Files.Version, small, new Point(Px(190), Px(26)), skyText);
                g.DrawLine(divider, Px(249), Px(15), Px(249), Px(53));
                TextRenderer.DrawText(g, T("孔道半径分析", "Pore radius analysis"), title,
                    new Point(Px(265), Px(10)), Color.White);
                TextRenderer.DrawText(g, "powered by HOLE 2.2.005", small,
                    new Point(Px(266), Px(36)), skyText);
            }
        }

        static string Status(string state)
        {
            switch (state)
            {
                case "preparing": return T("准备中", "Preparing");
                case "queued": return T("排队中", "Queued");
                case "running": return T("计算中", "Running");
                case "postprocessing": return T("导出中", "Processing");
                case "succeeded": return T("已完成", "Completed");
                case "failed": return T("失败", "Failed");
                case "cancelled": return T("已取消", "Cancelled");
                case "cancelling": return T("停止中", "Stopping");
                case "interrupted": return T("已中断", "Interrupted");
                default: return T("待提交", "Ready");
            }
        }

        void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= queue.Items.Count) return;
            var item = (Item)queue.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            var area = e.Bounds;
            var g = e.Graphics;
            Color status = item.State == "failed" ? Red : item.State == null || item.State == "cancelled" ? Muted : Blue;
            using (var fill = new SolidBrush(selected ? Pale : Color.White)) g.FillRectangle(fill, area);
            if (selected) using (var edge = new SolidBrush(Blue)) g.FillRectangle(edge, 0, area.Y, Px(3), area.Height);
            var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
            int badge = Px(Lang.English ? 97 : 78);
            if (item.Available)
            {
                DrawChoice(g, area, item, e.Index, flags);
                if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
                return;
            }
            TextRenderer.DrawText(g, item.ToString(), bold, new Rectangle(Px(12),area.Y+Px(6),area.Width-badge-Px(13),Px(24)), Ink, flags);
            TextRenderer.DrawText(g, Status(item.State), small, new Rectangle(area.Width-badge,area.Y+Px(6),badge-Px(12),Px(24)),status,flags|TextFormatFlags.Right);
            string note = item.State == "failed" ? Lang.Translate(item.Note ?? "").Split('\n')[0] : Path.GetDirectoryName(item.Path);
            TextRenderer.DrawText(g, note, small, new Rectangle(Px(12),area.Y+Px(31),area.Width-Px(24),Px(23)),
                item.State == "failed" ? Red : Muted, flags | TextFormatFlags.PathEllipsis);
            if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
        }

        void DrawPlot(object sender, PaintEventArgs e)
        {
            if (comparison != null)
            {
                Plot.Draw(e.Graphics, chart.ClientSize, null, null, scale, Lang.English, null, comparison, cursor);
                return;
            }
            Item item = Selected;
            if (item != null && item.Job != null && item.State == "succeeded" && item.Job.Data != null)
            {
                Plot.Draw(e.Graphics, chart.ClientSize, item.Job.Data, item.ToString(), scale, Lang.English, graph);
                return;
            }
            string text = item == null ? T("添加已定向的结构文件", "Add oriented structures") :
                item.State == null ? T("准备就绪，可开始计算", "Ready to run") : Status(item.State);
            string line = item == null ? T("可混选 PDB、CIF 和 mmCIF，也可载入随包示例。", "Select PDB, CIF and mmCIF files together or load the example.") :
                item.State != null ? Lang.Translate(item.Note ?? "") :
                String.Equals(Path.GetFullPath(item.Path), Files.Example, StringComparison.OrdinalIgnoreCase) ?
                T("官网 1GRM 示例用 ENDRAD 5 Å，可在计算参数中填写。\n留空则使用默认值 15 Å。",
                    "The official 1GRM example uses ENDRAD 5 Å.\nSet it in Settings or leave it blank for the default 15 Å.") :
                T("每个结构单独计算，完成后自动保存 PNG 和 TSV。", "Each structure runs separately. PNG and TSV files are saved automatically.");
            var bounds = chart.ClientRectangle;
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
            int mid = bounds.Height / 2;
            if (bounds.Height > Px(208) && (item == null || item.State == null))
            {
                var g = e.Graphics;
                int cx = bounds.Width/2;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var linePen = new Pen(Blue, Px(2)))
                using (var bg = new SolidBrush(Pale))
                {
                    g.FillEllipse(bg, cx-Px(36),mid-Px(99),Px(72),Px(72));
                    for (int i = -1; i <= 1; i+=2)
                        g.DrawBezier(linePen,cx+i*Px(18),mid-Px(83),cx+i*Px(2),mid-Px(70),cx+i*Px(2),mid-Px(56),cx+i*Px(18),mid-Px(43));
                    g.DrawEllipse(linePen,cx-Px(4),mid-Px(67),Px(8),Px(8));
                }
                mid += Px(22);
            }
            TextRenderer.DrawText(e.Graphics,text,title,new Rectangle(0,mid-Px(37),bounds.Width,Px(36)),
                item != null && item.State == "failed" ? Red : Ink,flags|TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics,line,regular,new Rectangle(Px(15),mid+Px(4),bounds.Width-Px(30),mid-Px(6)),
                Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }

        void Alert(string text) { MessageBox.Show(this, Lang.Translate(text), "PoreLink", MessageBoxButtons.OK, MessageBoxIcon.Information); }

        void UpdateState()
        {
            if (start == null) return;
            var item = Selected;
            var a = item == null ? null : item.Job;
            bool success = a != null && item.State == "succeeded";
            pending = queue.Items.Cast<Item>().Count(i => i.State == null);
            int done = queue.Items.Cast<Item>().Count(i => Attempt.IsFinal(i.State));
            int failed = queue.Items.Cast<Item>().Count(i => i.State == "failed");
            int cancelled = queue.Items.Cast<Item>().Count(i => i.State == "cancelled" || i.State == "interrupted");
            blank.Visible = queue.Items.Count == 0;
            queue.Visible = queue.Items.Count > 0;
            count.Text = T("文件队列   ", "File queue   ") + queue.Items.Count;
            start.Enabled = !busy && pending > 0;
            start.BackColor = start.Enabled ? Blue : Color.FromArgb(217,228,247);
            start.FlatAppearance.BorderColor = start.BackColor;
            start.Text = T("开始计算", "Start") + (pending > 0 ? " (" + pending + ")" : "");
            stop.Enabled = busy && runner != null && !stopping;
            remove.Enabled = !busy && item != null;
            retry.Enabled = !busy && a != null && Attempt.IsFinal(item.State)
                && (a.Info.input_sha256 != null || a.Info.source_sha256 != null);
            add.Enabled = open.Enabled = browse.Enabled = load.Enabled = root.Enabled = settings.Enabled = !busy;
            folder.Enabled = a != null && a.Directory != null && Directory.Exists(a.Directory);
            view3d.Enabled = success;
            view3d.BackColor = success ? Blue : Color.FromArgb(217,228,247);
            view3d.FlatAppearance.BorderColor = view3d.BackColor;
            png.Enabled = tsv.Enabled = success && !exporting;
            exportAll.Enabled = !busy && done > failed + cancelled;
            string cards = a == null ? String.Join("   ", fields.Select((f,i) => f.Text.Trim() == "" ? "" : Parameters.Names[i]+" "+f.Text.Trim()).Where(t => t.Length > 0)) :
                String.Join("   ", a.Info.parameters.cards);
            detail.Text = "simple.rad    ·    " + (cards.Length == 0 ?
                T("HOLE 默认参数    SAMPLE 0.25 Å    ENDRAD 15 Å", "Defaults    SAMPLE 0.25 Å    ENDRAD 15 Å") : cards);
            if (success) detail.Text += T("    ·    日志种子 ", "    ·    Seed ") +
                (a.Info.actual_seed.HasValue ? a.Info.actual_seed.Value.ToString() : T("未记录", "not recorded"));
            help.SetToolTip(detail, detail.Text);
            help.SetToolTip(chart, item == null || success ? "" : (item.State == "failed" ? Lang.Translate(item.Note ?? "") : item.Path));
            ComparisonState();
            RefreshSummary();
            if (savingComparison) notice.Text = T("正在保存所选对比结果…", "Saving the checked profiles…");
            else if (stopping) notice.Text = T("正在停止并保存已有日志…", "Stopping the queue and saving logs…");
            else if (exporting) notice.Text = T("正在校验并另存全部成功项…", "Verifying and copying all successful results…");
            else if (busy && runner == null) notice.Text = T("正在检查结果文件…", "Checking result files…");
            else if (queue.Items.Count == 0) notice.Text = T("选择结构文件和结果目录后开始计算", "Select structures and a results folder to start.");
            else notice.Text = T("已结束 ", "Finished ") + done + " / " + queue.Items.Count + T("    ·    成功 ", "    ·    Succeeded ") + (done-failed-cancelled)
                + (failed > 0 ? T("    ·    失败 ", "    ·    Failed ") + failed : "")
                + (cancelled > 0 ? T("    ·    取消或中断 ", "    ·    Stopped ") + cancelled : "")
                + (busy ? T("    ·    按文件依次处理", "    ·    Running in order") : pending > 0 ? T("    ·    待提交 ", "    ·    Ready ") + pending : "");
            help.SetToolTip(notice, notice.Text);
            SyncViewer(success ? a : null);
            queue.Invalidate();
            chart.Invalidate();
        }

        void Choose()
        {
            using (var dlg = new OpenFileDialog { Filter = T("结构文件", "Structures") +
                " (*.pdb;*.cif;*.mmcif)|*.pdb;*.cif;*.mmcif|PDB (*.pdb)|*.pdb|CIF / mmCIF (*.cif;*.mmcif)|*.cif;*.mmcif",
                Multiselect = true, Title = T("选择已定向的结构文件", "Select oriented structures") })
                if (dlg.ShowDialog(this) == DialogResult.OK) Append(dlg.FileNames);
        }

        void Append(string[] paths)
        {
            if (paths == null || paths.Length == 0) return;
            if (paths.Any(x => !File.Exists(Files.Full(x)) || !Files.IsStructure(x)))
            {
                Alert(T("请选择存在的 .pdb、.cif 或 .mmcif 文件。使用示例时请确认已完整解压。",
                    "Select existing .pdb, .cif or .mmcif files. To load the example, extract the entire package."));
                return;
            }
            int first = queue.Items.Count;
            foreach (string path in paths) queue.Items.Add(new Item { Path = path });
            queue.SelectedIndex = first;
            UpdateState();
        }

        void Remove()
        {
            int index = queue.SelectedIndex;
            if (index < 0) return;
            queue.Items.RemoveAt(index);
            queue.SelectedIndex = Math.Min(index, queue.Items.Count - 1);
            RebuildComparison();
        }

        void Browse()
        {
            using (var dlg = new FolderBrowserDialog { Description = T("请选择结果目录，每次提交都会建立新批次。",
                "Choose a results folder. Each run creates a separate batch."), SelectedPath = root.Text })
                if (dlg.ShowDialog(this) == DialogResult.OK) root.Text = dlg.SelectedPath;
        }

        void OpenFolder()
        {
            string full = Path.GetFullPath(Selected.Job.Directory);
            if (!Directory.Exists(full)) throw new DirectoryNotFoundException(T("找不到结果目录，请重新打开已移动的结果。",
                "Results folder not found. If it has moved, reopen the results."));
            Process.Start(new ProcessStartInfo { FileName = full, UseShellExecute = true });
        }

        void Export(string ext)
        {
            var group = comparison;
            var a = group == null ? Selected.Job : null;
            string source = a == null ? null : a.PathOf("profile." + ext);
            using (var save = new SaveFileDialog { Filter = ext.ToUpperInvariant() + " (*." + ext + ")|*." + ext,
                Title = T("另存 ", "Save ") + ext.ToUpperInvariant(), DefaultExt = ext,
                FileName = (group == null ? Path.GetFileNameWithoutExtension(a.Name) : "PoreLink-comparison") + "." + ext, OverwritePrompt = true })
            {
                if (save.ShowDialog(this) != DialogResult.OK) return;
                if (!Path.GetExtension(save.FileName).Equals("." + ext, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(T("请使用 ." + ext + " 扩展名。", "Use the ." + ext + " extension."));
                if (String.Equals(source, save.FileName, StringComparison.OrdinalIgnoreCase)) return;
                if (File.Exists(save.FileName) && Path.GetFileName(save.FileName).Equals("profile." + ext, StringComparison.OrdinalIgnoreCase)
                    && File.Exists(Path.Combine(Path.GetDirectoryName(save.FileName), "run.json")))
                    throw new IOException(T("请换一个文件名，避免覆盖已有任务记录。", "Choose a different name to protect the existing results."));
                if (group != null) { ExportComparison(group, save.FileName, ext); return; }
                BatchExport.Copy(a, ext, Files.Full(save.FileName));
                notice.Text = T("已另存到 ", "Saved to ") + save.FileName;
                help.SetToolTip(notice, notice.Text);
            }
        }

        async void ExportComparison(Comparison snapshot, string path, string extension)
        {
            if (busy) return;
            busy = exporting = savingComparison = true;
            UpdateState();
            bool saved = false;
            try
            {
                await Task.Run(() => snapshot.Save(Files.Full(path), extension));
                saved = true;
            }
            catch (Exception ex) { Alert(ex.Message); }
            finally
            {
                savingComparison = false;
                Finish();
                if (saved && !closing)
                {
                    notice.Text = T("已另存到 ", "Saved to ") + path;
                    help.SetToolTip(notice, notice.Text);
                }
            }
        }

        async void ExportQueue()
        {
            if (busy) return;
            var jobs = queue.Items.Cast<Item>().Where(i => i.State == "succeeded").Select(i => i.Job).ToArray();
            if (jobs.Length == 0) return;
            string output = null;
            try
            {
                string parent;
                using (var dialog = new FolderBrowserDialog {
                    Description = T("选择目标目录，全部成功项的 PNG 和 TSV 将存入一个新文件夹。",
                        "Choose a destination. A new folder will hold the PNG and TSV files for all successful jobs."),
                    SelectedPath = Directory.Exists(root.Text) ? root.Text : "" })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    parent = dialog.SelectedPath;
                }
                busy = exporting = true;
                UpdateState();
                output = await Task.Run(() => BatchExport.Save(parent, jobs));
            }
            catch (Exception e) { Alert(T("批量另存失败。\n", "Export failed.\n") + Lang.Translate(e.Message)); }
            finally
            {
                if (exporting) Finish();
                if (output != null && !closing)
                {
                    notice.Text = T("已导出 " + jobs.Length + " 组 PNG 和 TSV 到 ", "Exported " + jobs.Length + " PNG and TSV pairs to ") + output;
                    help.SetToolTip(notice, notice.Text);
                }
            }
        }

        async void OpenResult()
        {
            using (var dialog = new OpenFileDialog { Title = T("打开批次或单项结果", "Open a batch or a single result"),
                Filter = T("HOLE 结果", "HOLE results") + " (batch.json, run.json)|batch.json;run.json|JSON (*.json)|*.json" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                busy = true;
                UpdateState();
                try
                {
                    string path = dialog.FileName;
                    var jobs = await Task.Run(() => Archive.Open(path));
                    int first = queue.Items.Count;
                    foreach (var job in jobs)
                        queue.Items.Add(new Item { Path = job.Info.source_path, State = job.Info.status, Note = job.Info.message, Job = job });
                    queue.SelectedIndex = first;
                }
                catch (Exception e) { Alert(T("读取失败。可单独打开完整任务的 run.json。\n",
                    "Could not open results. Try the run.json file of an intact job.\n") + Lang.Translate(e.Message)); }
                finally { Finish(); }
            }
        }

        void Stop()
        {
            if (runner == null) return;
            stopping = true;
            runner.Stop();
            UpdateState();
        }

        void Finish()
        {
            busy = stopping = exporting = false;
            runner = null;
            UpdateState();
            if (closing) Close();
        }

        async void Run(bool isRetry)
        {
            if (busy) return;
            try
            {
                if (String.IsNullOrWhiteSpace(root.Text)) throw new ArgumentException(T("请先选择结果目录。", "Choose a results folder first."));
                string destinationPath = Path.GetFullPath(root.Text.Trim());
                Item[] items;
                if (isRetry)
                {
                    var previous = Selected.Job;
                    var current = new Item { Path = previous.Info.source_path, Job = new Attempt(previous.Info.source_path, null, previous) };
                    queue.SelectedIndex = queue.Items.Add(current);
                    items = new []{current};
                }
                else
                {
                    var settingsSnapshot = Parameters.Parse(fields.Select(f => f.Text).ToArray());
                    items = queue.Items.Cast<Item>().Where(i => i.State == null).ToArray();
                    foreach (var i in items) i.Job = new Attempt(i.Path, settingsSnapshot, null);
                    queue.SelectedItem = items[0];
                }
                var map = items.ToDictionary(item => item.Job.Info.attempt_id);
                var jobs = items.Select(i => i.Job).ToList();
                busy = true;
                runner = new BatchRunner(delegate(Attempt job)
                {
                    // Synchronous UI handoff orders state changes and avoids stale plot updates.
                    Invoke(new Action(delegate
                    {
                        var item = map[job.Info.attempt_id];
                        item.State = job.Info.status;
                        item.Note = job.Info.message;
                        UpdateState();
                    }));
                });
                UpdateState();
                await Task.Run(() => runner.Run(destinationPath, jobs));
            }
            catch (Exception e) { Alert(e.Message); }
            finally { Finish(); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { help.Dispose(); regular.Dispose(); small.Dispose(); bold.Dispose(); title.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
