using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace HoleWindows
{
    internal sealed partial class MainWindow
    {
        static readonly Color[] Palette = {
            Color.FromArgb(32,103,219), Color.FromArgb(221,81,35), Color.FromArgb(0,146,117),
            Color.FromArgb(143,77,200), Color.FromArgb(190,44,104), Color.FromArgb(180,120,6),
            Color.FromArgb(0,146,183), Color.FromArgb(104,119,29), Color.FromArgb(88,62,148),
            Color.FromArgb(70,97,117)
        };

        Comparison comparison;
        Plot.CompareGraph cursor;
        Form overlay;
        Action<Comparison> presentOverlay;
        Action<bool> overlayLanguage;
        Action<int,int> overlayPoint;

        bool AllChecked
        {
            get { return comparison != null && !queue.Items.Cast<Item>().Any(i => i.Available && !i.Included); }
        }

        void SetChoice(Item item, bool include)
        {
            if (!item.Available) return;
            if (include && item.Colour.IsEmpty)
            {
                var used = new HashSet<int>(queue.Items.Cast<Item>().Where(i => i.Included).Select(i => i.Colour.ToArgb()));
                item.Colour = Palette.FirstOrDefault(c => !used.Contains(c.ToArgb()));
                if (item.Colour.IsEmpty) item.Colour = Palette[queue.Items.IndexOf(item) % Palette.Length];
            }
            item.Included = include;
        }

        void ClearComparison()
        {
            foreach (Item i in queue.Items) i.Included = false;
            RebuildComparison();
        }

        void SelectAllResults()
        {
            if (AllChecked) { ClearComparison(); return; }
            foreach (Item i in queue.Items) if (i.Available) SetChoice(i, true);
            RebuildComparison();
        }

        void RebuildComparison()
        {
            var lines = new List<ProfileSeries>();
            for (int k = 0; k < queue.Items.Count; k++)
            {
                var item = (Item)queue.Items[k];
                if (item.Included && item.Available) lines.Add(new ProfileSeries(item.Job, k + 1, item.Colour));
            }
            comparison = lines.Count == 0 ? null : new Comparison(lines.ToArray());
            cursor = comparison == null ? null : new Plot.CompareGraph();
            chart.Cursor = Cursors.Default;
            if (graph != null) graph.Hover = -1;
            UpdateState();
            if (overlay == null) return;
            if (lines.Count < 2) overlay.Close();
            else try { presentOverlay(comparison); } catch (Exception e) { OverlayError(e); }
        }

        void EditColour(Item item)
        {
            if (!item.Included) return;
            using (var picker = new ColorDialog { FullOpen = true, AnyColor = true, Color = item.Colour,
                CustomColors = Palette.Select(c => ColorTranslator.ToWin32(c)).ToArray() })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                item.Colour = picker.Color;
                RebuildComparison();
            }
        }

        void CompareKey(object sender, KeyEventArgs e)
        {
            var item = Selected;
            if (item == null || !item.Available || e.Modifiers != Keys.None) return;
            if (e.KeyCode == Keys.Space)
            {
                e.SuppressKeyPress = true;
                SetChoice(item, !item.Included);
                RebuildComparison();
            }
            else if (e.KeyCode == Keys.C && item.Included) { e.SuppressKeyPress = true; EditColour(item); }
            else if (e.KeyCode == Keys.Escape && comparison != null) { e.SuppressKeyPress = true; ClearComparison(); }
        }

        bool OnColour(Rectangle box, Point point)
        {
            return point.X >= box.Right - Px(93) && point.Y >= box.Top + Px(29);
        }

        void CompareClick(object sender, MouseEventArgs e)
        {
            int k = queue.IndexFromPoint(e.Location);
            if (e.Button != MouseButtons.Left || k < 0) return;
            var item = (Item)queue.Items[k];
            if (!item.Available) return;
            if (e.X < Px(40))
            {
                SetChoice(item, !item.Included);
                RebuildComparison();
            }
            else if (item.Included && OnColour(queue.GetItemRectangle(k), e.Location)) EditColour(item);
        }

        string QueueTip(int k, Point point)
        {
            if (k < 0) return "";
            var item = (Item)queue.Items[k];
            if (!item.Available) return item.Path;
            if (point.X < Px(40)) return T("勾选或按空格加入对比，再次勾选可移除。", "Click or press Space to include or remove this result.");
            if (item.Included && OnColour(queue.GetItemRectangle(k), point))
                return T("点击选择线条与结构颜色 (C)", "Choose the curve and structure colour (C)");
            return item.Path + "\n#" + (k+1) + "    " + item.Job.Info.attempt_id + "\n" +
                String.Join("   ", item.Job.Info.parameters.cards) + "\n" +
                String.Join("\n", item.Job.Data.warnings.Select(w => Lang.Translate(w)));
        }

        void DrawChoice(Graphics g, Rectangle area, Item item, int index, TextFormatFlags flags)
        {
            int x = Px(14), y = area.Top + Px(21), side = Px(17);
            using (var border = new Pen(item.Included ? Blue : Color.FromArgb(128,153,194), 1.4f * scale))
            {
                g.DrawRectangle(border, x, y, side, side);
                if (item.Included)
                {
                    using (var fill = new SolidBrush(Blue)) g.FillRectangle(fill, x, y, side, side);
                    var saved = g.Save();
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    border.Color = Color.White;
                    border.Width = 2.1f * scale;
                    g.DrawLines(border, new []{new Point(x+Px(3),y+Px(8)),new Point(x+Px(7),y+Px(12)),new Point(x+Px(14),y+Px(4))});
                    g.Restore(saved);
                }
            }
            string name = "#" + (index + 1) + "  " + item.ToString();
            int badge = Px(Lang.English ? 92 : 66);
            TextRenderer.DrawText(g, name, bold, new Rectangle(Px(40), area.Top+Px(5), area.Width-Px(43)-badge, Px(24)), Ink, flags);
            TextRenderer.DrawText(g, Status(item.State), small, new Rectangle(area.Right-badge, area.Top+Px(5), badge-Px(10),Px(24)), Blue, flags|TextFormatFlags.Right);
            bool warnings = item.Job.Data.warnings.Count > 0;
            string sub = System.IO.Path.GetDirectoryName(item.Path);
            if (item.Included)
            {
                var s = comparison.Lines.FirstOrDefault(line => line.Number == index + 1 && line.Job == item.Job);
                if (s != null) sub = T("最小半径 ", "Min ") + s.Bottom.ToString("0.00000", Files.Invariant) + " Å";
                int right = area.Right - Px(13);
                using (var fill = new SolidBrush(item.Colour))
                    g.FillRectangle(fill, right - Px(75), area.Y + Px(35), Px(28), Px(15));
                g.DrawRectangle(Pens.LightSlateGray, right - Px(75), area.Y+Px(35), Px(28), Px(15));
                TextRenderer.DrawText(g, T("改色","Edit"), small,
                    new Rectangle(right-Px(43), area.Y+Px(30), Px(43), Px(25)), Blue, flags|TextFormatFlags.Right);
            }
            if (warnings) sub = "⚠  " + sub;
            TextRenderer.DrawText(g, sub, small, new Rectangle(Px(40),area.Y+Px(31),Math.Max(1,area.Width-Px(item.Included ? 139 : 53)),Px(23)),
                warnings ? Red : Muted, item.Included ? flags : flags|TextFormatFlags.PathEllipsis);
        }

        void ComparisonState()
        {
            bool active = comparison != null;
            compareAll.Enabled = queue.Items.Cast<Item>().Any(i => i.Available);
            compareAll.Text = AllChecked ? T("清空勾选", "Clear ticks") : T("全选对比", "Compare all");
            help.SetToolTip(compareAll, T("勾选已完成的结果进行对比。点击色块可更改颜色。", "Tick completed results to compare. Click a swatch to change its colour."));
            exitComparison.Text = T("退出对比", "End comparison");
            exitComparison.Visible = active;
            folder.Visible = !active;
            heading.Text = active ? T("孔径对比  ·  ", "Compare  ·  ") + comparison.Lines.Length :
                T("孔道半径曲线", "Pore radius profile");
            chart.AccessibleName = heading.Text;
            view3d.Text = active ? T("3D 叠加", "3D overlay") : T("3D 联动", "3D view");
            help.SetToolTip(view3d, active ? T("在同一坐标系叠加勾选的结构，不自动对齐。", "Overlay the checked structures in their original coordinates. No automatic alignment.") :
                T("打开三维结构。也可直接点击曲线上的位置。", "Open the 3D structure. You can also click a position on the plot."));
            help.SetToolTip(png, active ? T("保存含图例的合并曲线图", "Save the combined plot with its legend") : "");
            help.SetToolTip(tsv, active ? T("按勾选项逐行保存全部原始曲线点", "Save all profile rows from the checked results") : "");
            if (!active) return;
            png.Enabled = tsv.Enabled = !busy;
            view3d.Enabled = comparison.Lines.Length >= 2;
            view3d.BackColor = view3d.Enabled ? Blue : Color.FromArgb(217,228,247);
            view3d.FlatAppearance.BorderColor = view3d.BackColor;
            help.SetToolTip(chart, "");
            ComparisonDetail();
        }

        void ComparisonDetail()
        {
            string message;
            if (cursor.Line < 0)
                message = comparison.Lines.Length == 1 ? T("请再勾选一项进行对比。点击色块可改色。", "Tick another result to compare. Click a swatch to change colour.") :
                    T("使用原始坐标，未自动对齐。请确认各结构的原点和孔道方向一致。", "Original coordinates. Check the origin and pore direction before comparing.");
            else
            {
                var line = comparison.Lines[cursor.Line];
                var p = line.Data.records[cursor.Row];
                message = "#" + line.Number + T("    坐标 ", "    Position ") + p.channel_coordinate_angstrom.ToString("0.00000", Files.Invariant) +
                    T(" Å    半径 ", " Å    Radius ") + p.radius_angstrom.ToString("0.00000", Files.Invariant) + " Å    " +
                    (p.point_kind == "sampled" ? T("采样点", "Sampled") : T("中点", "Mid-point")) + "    " + line.Job.Name;
            }
            detail.Text = message;
            help.SetToolTip(detail, message);
        }

        void ComparisonSummary()
        {
            int duplicates = comparison.CoincidentWith.Count(n => n != 0);
            summary.Text = duplicates > 0 ? T("≡ 表示曲线完全重合", "≡ indicates identical curves") :
                comparison.Count.ToString("N0", Files.Invariant) + T(" 个点  ·  点色块改色", " points  ·  Click a swatch to edit");
            summary.ForeColor = Muted;
            summary.Cursor = Cursors.Default;
            help.SetToolTip(summary, T("另存 PNG / TSV 只包含勾选项。批量另存仍导出所有成功项的单图与数据。",
                "Save PNG / TSV uses checked results. Export all saves individual files for every completed result."));
        }

        void HoverChart(Point location)
        {
            if (comparison == null) { HoverProfile(location); return; }
            if (!cursor.Move(location)) return;
            chart.Cursor = cursor.Line < 0 ? Cursors.Default : Cursors.Cross;
            ComparisonDetail();
            chart.Invalidate();
            if (overlayPoint != null && cursor.Line >= 0)
                try { overlayPoint(cursor.Line, cursor.Row); } catch (Exception ex) { OverlayError(ex); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void CreateOverlay()
        {
            var child = new ViewerWindow(true);
            overlay = child;
            presentOverlay = child.PresentOverlay;
            overlayLanguage = child.SetEnglish;
            overlayPoint = child.PickOverlay;
            child.Disposed += delegate {
                if (overlay != child) return;
                overlay = null;
                presentOverlay = null;
                overlayLanguage = null;
                overlayPoint = null;
            };
            child.Show(this);
            presentOverlay(comparison);
        }

        void OpenOverlay()
        {
            if (comparison == null || comparison.Lines.Length < 2) return;
            try
            {
                if (overlay == null) CreateOverlay();
                if (overlay.WindowState == FormWindowState.Minimized) overlay.WindowState = FormWindowState.Normal;
                overlay.Activate();
                if (cursor.Line >= 0) overlayPoint(cursor.Line, cursor.Row);
            }
            catch (Exception e) { OverlayError(e); }
        }

        void SyncOverlayLanguage()
        {
            if (overlayLanguage != null)
                try { overlayLanguage(Lang.English); } catch (Exception e) { OverlayError(e); }
        }

        void OverlayError(Exception ex)
        {
            if (overlay != null) overlay.Dispose();
            notice.Text = T("无法显示三维叠加。仍可使用对比图及导出。", "3D overlay unavailable. Comparison plots and export remain available.")
                + "  " + Lang.Translate(ex.GetBaseException().Message);
            help.SetToolTip(notice, notice.Text);
        }
    }
}
