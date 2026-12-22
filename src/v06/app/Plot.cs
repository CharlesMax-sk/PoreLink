using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;

namespace HoleWindows
{
    internal static partial class Plot
    {
        static readonly Color Ink = Color.FromArgb(20,42,79), Grey = Color.FromArgb(72,94,131);
        static readonly Color Curve = Color.FromArgb(24,94,221);
        static readonly Color Minimum = Color.FromArgb(173,74,12);

        internal sealed class Interaction
        {
            public readonly Profile Data;
            public readonly int MinimumIndex;
            public int Selected = -1, Hover = -1;
            RectangleF body;
            double start, range;

            public Interaction(Profile data)
            {
                Data = data;
                // Include mid-points. Ties use the first occurrence in HOLE's output.
                for (int i = 1; i < data.records.Count; i++)
                    if (data.records[i].radius_angstrom < data.records[MinimumIndex].radius_angstrom)
                        MinimumIndex = i;
            }

            public void SetGeometry(RectangleF deviceBounds, double axisStart, double axisRange)
            {
                body = deviceBounds;
                start = axisStart;
                range = axisRange;
            }

            public int Nearest(Point cursor)
            {
                if (!body.Contains(cursor.X, cursor.Y)) return -1;
                double target = start + (cursor.X - body.Left) * range / body.Width;
                double distance = Double.PositiveInfinity;
                int index = -1;
                // The physical coordinate is not necessarily unique or monotonic.
                for (int i = 0; i < Data.records.Count; i++)
                {
                    double d = Math.Abs(Data.records[i].channel_coordinate_angstrom - target);
                    if (d < distance) { distance = d; index = i; }
                }
                return index;
            }
        }

        static string Angstrom(double number)
        {
            return number.ToString("0.00000##########", Files.Invariant) + " Å";
        }

        static RectangleF TooltipBounds(RectangleF body, PointF[] points, int index, int minimum, float width)
        {
            // Prefer an empty region and never hide either marker if there is room.
            float left = body.Left + 7, right = body.Right - width - 7;
            bool onLeft = points[index].X < body.Left + body.Width / 2;
            var best = RectangleF.Empty;
            int fewest = Int32.MaxValue;
            foreach (float y in new[] { body.Top + 7, body.Bottom - 60 })
            foreach (float x in new[] { (left + right) / 2, onLeft ? right : left, onLeft ? left : right })
            {
                var box = new RectangleF(x, y, width, 53);
                var margin = RectangleF.Inflate(box, 7, 7);
                int hits = margin.Contains(points[index]) ? 3 * points.Length : 0;
                if (margin.Contains(points[minimum])) hits += 2 * points.Length;
                for (int i = 0; i < points.Length && hits < fewest; i++)
                    if (margin.Contains(points[i])) hits++;
                if (hits == 0) return box;
                if (hits < fewest) { fewest = hits; best = box; }
            }
            return best;
        }

        static void DrawMarkers(Graphics g, RectangleF body, PointF[] points, Interaction graph, bool english)
        {
            PointF min = points[graph.MinimumIndex];
            int index = graph.Hover >= 0 ? graph.Hover : graph.Selected;
            using (var highlight = new SolidBrush(Minimum))
            using (var selected = new SolidBrush(Ink))
            using (var guide = new Pen(Ink, 1.25f) { DashStyle = DashStyle.Dash })
            using (var tipFont = new Font("Microsoft YaHei UI", 13, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                g.FillEllipse(Brushes.White, min.X - 6, min.Y - 6, 12, 12);
                g.FillEllipse(highlight, min.X - 4.5f, min.Y - 4.5f, 9, 9);
                if (index < 0 || index >= points.Length) return;
                var p = points[index];
                var row = graph.Data.records[index];
                g.DrawLine(guide, p.X, body.Top, p.X, body.Bottom);
                g.FillEllipse(Brushes.White, p.X - 6, p.Y - 6, 12, 12);
                g.FillEllipse(index == graph.MinimumIndex ? highlight : selected, p.X - 4.5f, p.Y - 4.5f, 9, 9);
                string kind = row.point_kind == "sampled" ? (english ? "sampled" : "采样点") : (english ? "mid-point" : "中点");
                string line1 = (english ? "Position  " : "坐标  ") + Angstrom(row.channel_coordinate_angstrom);
                string line2 = (english ? "Radius  " : "半径  ") + Angstrom(row.radius_angstrom) + "   ·   " + kind;
                float width = Math.Max(g.MeasureString(line1, tipFont).Width, g.MeasureString(line2, tipFont).Width) + 20;
                var tip = TooltipBounds(body, points, index, graph.MinimumIndex, width);
                g.FillRectangle(selected, tip);
                g.DrawString(line1, tipFont, Brushes.White, tip.X + 9, tip.Y + 6);
                g.DrawString(line2, tipFont, Brushes.White, tip.X + 9, tip.Y + 27);
            }
        }

        sealed class Axis
        {
            public double Start, Range, Step;
            public int Ticks;
            public Axis(double min, double max, int count)
            {
                double pad = min == max ? Math.Max(1, Math.Abs(min) * .05) : (max - min) * .03;
                double target = (max - min + 2 * pad) / count;
                double unit = Math.Pow(10, Math.Floor(Math.Log10(target)));
                if (unit <= 0 || Double.IsInfinity(unit) || Double.IsNaN(unit)) throw new InvalidDataException("坐标范围超出绘图精度。");
                Step = new [] {1.0, 2, 2.5, 5, 10}.First(v => v * unit >= target * .9999999) * unit;
                Start = Math.Floor((min - pad) / Step) * Step;
                Ticks = (int)Math.Ceiling((max + pad - Start) / Step);
                Range = Ticks * Step;
                if (Ticks < 1 || Ticks > 30 || Double.IsInfinity(Range)) throw new InvalidDataException("请检查曲线坐标。");
            }
            public float At(double n) { return (float)((n - Start) / Range); }
            public string Label(int i)
            {
                double n = Start + i * Step;
                return Math.Abs(n) < Step * .00001 ? "0" : n.ToString("G7", Files.Invariant);
            }
        }

        public static void Save(string path, Profile data, string title)
        {
            Files.Atomic(path, delegate(Stream stream)
            {
                using (var bitmap = new Bitmap(2400, 1500, PixelFormat.Format24bppRgb))
                using (var g = Graphics.FromImage(bitmap))
                {
                    bitmap.SetResolution(300, 300);
                    // Exported figures keep English labels independent of the live window language.
                    Draw(g, bitmap.Size, data, title, 2.8f, true);
                    bitmap.Save(stream, ImageFormat.Png);
                }
            });
        }

        public static void Draw(Graphics g, Size size, Profile data, string title, float scale, bool english, Interaction graph = null,
            Comparison comparison = null, CompareGraph cursor = null)
        {
            GraphicsState original = g.Save();
            try
            {
                g.Clear(Color.White);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                scale = Math.Min(scale, Math.Min(size.Width / 415f, size.Height / 236f));
                if (scale <= 0) return;
                g.ScaleTransform(scale, scale);
                float w = size.Width / scale, h = size.Height / scale;
                var rows = data == null ? null : data.records;
                var x = new Axis(comparison != null ? comparison.Left : rows.Min(p=>p.channel_coordinate_angstrom),
                    comparison != null ? comparison.Right : rows.Max(p=>p.channel_coordinate_angstrom),
                    Math.Min(10, (int)(w / 85)));
                float extra = comparison != null && cursor == null ? LegendExtra(comparison.Lines.Length) : 0;
                var y = new Axis(comparison != null ? comparison.Bottom : rows.Min(p=>p.radius_angstrom),
                    comparison != null ? comparison.Top : rows.Max(p=>p.radius_angstrom),
                    Math.Min(8, (int)((h - extra) / 54)));
                using (var label = new Font("Segoe UI", 14, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var caption = new Font(english ? "Segoe UI" : "Microsoft YaHei UI", 16, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var heading = new Font("Microsoft YaHei UI", 19, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                using (var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                using (var dark = new SolidBrush(Ink))
                using (var tick = new SolidBrush(Grey))
                using (var grid = new Pen(Color.FromArgb(222,231,248), 1))
                using (var frame = new Pen(Color.FromArgb(123,144,177), 1.2f))
                using (var stroke = new Pen(Curve, 2.35f) { LineJoin = LineJoin.Round })
                {
                    float left = 40 + Enumerable.Range(0,y.Ticks + 1).Max(i=>g.MeasureString(y.Label(i), label).Width);
                    float top = 51 + extra, bottom = h - 68, width = w - left - 35, height = bottom - top;
                    if (comparison != null) Legend(g, comparison, w, cursor == null, dark, mid);
                    else if (graph == null) g.DrawString(title, heading, dark, new RectangleF(12, 3, w - 24, 32), mid);
                    else
                    {
                        graph.SetGeometry(new RectangleF(left * scale, top * scale, width * scale, height * scale), x.Start, x.Range);
                        string value = (english ? "Min radius  " : "最小半径  ") + Angstrom(rows[graph.MinimumIndex].radius_angstrom);
                        using (var font = new Font("Microsoft YaHei UI", 14, FontStyle.Bold, GraphicsUnit.Pixel))
                        using (var tint = new SolidBrush(Color.FromArgb(255,241,224)))
                        using (var accent = new SolidBrush(Minimum))
                        using (var name = new StringFormat(mid) { Alignment = StringAlignment.Near })
                        {
                            float badge = g.MeasureString(value, font).Width + 34;
                            float edge = w - badge - 10;
                            g.DrawString(title, heading, dark, new RectangleF(6, 3, edge - 14, 32), name);
                            g.FillRectangle(tint, edge, 3, badge, 31);
                            g.FillEllipse(accent, edge + 10, 14, 9, 9);
                            g.DrawString(value, font, accent, new RectangleF(edge + 23, 3, badge - 27, 31), mid);
                        }
                    }
                    for (int i = 0; i <= y.Ticks; i++)
                    {
                        float yy = bottom - height * i / y.Ticks;
                        g.DrawLine(grid, left, yy, left + width, yy);
                        g.DrawString(y.Label(i), label, tick, left - 8, yy, right);
                    }
                    for (int i = 0; i <= x.Ticks; i++)
                    {
                        float xx = left + width * i / x.Ticks;
                        g.DrawLine(grid, xx, top, xx, bottom);
                        g.DrawString(x.Label(i), label, tick, xx, bottom + 16, mid);
                    }
                    g.DrawLine(frame, left, top, left, bottom);
                    g.DrawLine(frame, left, bottom, left + width, bottom);
                    g.DrawString(english ? "Channel coordinate (Å)" : "孔道坐标 (Å)", caption, dark, left + width / 2, h - 22, mid);
                    var saved = g.Save();
                    g.TranslateTransform(16, top + height / 2);
                    g.RotateTransform(-90);
                    g.DrawString(english ? "Pore radius (Å)" : "孔道半径 (Å)", caption, dark, 0, 0, mid);
                    g.Restore(saved);
                    if (comparison != null)
                    {
                        DrawSeries(g, comparison, cursor, new RectangleF(left, top, width, height), x, y, scale);
                        return;
                    }
                    var points = rows.Select(p => new PointF(left + width * x.At(p.channel_coordinate_angstrom),
                        bottom - height * y.At(p.radius_angstrom))).ToArray();
                    if (points.Length == 1) g.FillEllipse(stroke.Brush, points[0].X - 3, points[0].Y - 3, 6, 6);
                    else g.DrawLines(stroke, points);
                    if (graph != null)
                        DrawMarkers(g, new RectangleF(left, top, width, height), points, graph, english);
                }
            }
            finally { g.Restore(original); }
        }
    }
}
