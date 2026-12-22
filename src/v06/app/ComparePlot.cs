using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace HoleWindows
{
    internal static partial class Plot
    {
        internal sealed class CompareGraph
        {
            public int Line = -1, Row = -1;
            public RectangleF Area;
            public PointF[][] Positions;

            // Selection is always a real sample or mid-point, never an interpolated value.
            public bool Move(Point location)
            {
                int next = -1, row = -1;
                if (Positions != null && Area.Contains(location))
                {
                    double distance = Double.PositiveInfinity;
                    for (int line = 0; line < Positions.Length; ++line)
                    {
                        var points = Positions[line];
                        for (int i = 0; i < points.Length; ++i)
                        {
                            double dx = points[i].X - location.X, dy = points[i].Y - location.Y;
                            double d = dx * dx + dy * dy;
                            if (d < distance) { next = line; row = i; distance = d; }
                        }
                    }
                }
                if (next == Line && row == Row) return false;
                Line = next;
                Row = row;
                return true;
            }
        }

        const int LegendColumns = 3;
        static int LegendExtra(int count) { return 26 * ((count - 1) / LegendColumns); }

        public static void SaveComparison(string path, Comparison comparison)
        {
            int height = 1500 + LegendExtra(comparison.Lines.Length) * 3;
            if (height > 12000) throw new InvalidDataException(Lang.T(
                "图例过长，请分组另存 PNG。全部数据仍可另存为 TSV。",
                "Save smaller groups as PNG. TSV export still includes the full selection."));
            Files.Atomic(path, delegate(Stream stream)
            {
                using (var bitmap = new Bitmap(2400, height, PixelFormat.Format24bppRgb))
                using (var g = Graphics.FromImage(bitmap))
                {
                    bitmap.SetResolution(300, 300);
                    Draw(g, bitmap.Size, null, null, 3f, true, null, comparison);
                    bitmap.Save(stream, ImageFormat.Png);
                }
            });
        }

        static void Legend(Graphics g, Comparison comparison, float width, bool export, Brush ink, StringFormat centre)
        {
            var lines = comparison.Lines;
            int columns = export ? LegendColumns : Math.Max(2, (int)((width - 24) / 160));
            int shown = export ? lines.Length : Math.Min(columns, lines.Length);
            float cell = (width - 24) / Math.Min(shown, columns);
            using (var font = new Font("Microsoft YaHei UI", 13, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var format = new StringFormat(centre) { Alignment = StringAlignment.Near })
            using (var pen = new Pen(Curve, 3.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                for (int i = 0; i < shown; ++i)
                {
                    float x = 12 + (i % columns) * cell, y = 19 + 26 * (i / columns);
                    if (i == shown - 1 && shown < lines.Length)
                    {
                        g.DrawString("+ " + (lines.Length - i), font, ink, x + 23, y, centre);
                        break;
                    }
                    pen.Color = lines[i].Colour;
                    int same = comparison.CoincidentWith[i];
                    pen.DashStyle = same > 0 ? DashStyle.Dash : DashStyle.Solid;
                    if (same > 0) pen.DashPattern = new float[] { 2f, 1.4f };
                    if (NeedsOutline(pen.Color))
                        using (var edge = new Pen(Grey, 5f)) g.DrawLine(edge, x + 4, y, x + 25, y);
                    g.DrawLine(pen, x + 4, y, x + 25, y);
                    string label = same > 0 ? "#" + lines[i].Number + " ≡ #" + same + "  " + lines[i].Job.Name : lines[i].Label;
                    g.DrawString(label, font, ink, new RectangleF(x + 33, y - 13, cell - 39, 26), format);
                }
            }
        }

        static bool NeedsOutline(Color c) { return .213 * c.R + .715 * c.G + .072 * c.B > 210; }

        static void DrawSeries(Graphics g, Comparison comparison, CompareGraph cursor, RectangleF area, Axis x, Axis y, float scale)
        {
            var lines = comparison.Lines;
            if (cursor != null)
            {
                cursor.Area = new RectangleF(area.X * scale, area.Y * scale, area.Width * scale, area.Height * scale);
                cursor.Positions = new PointF[lines.Length][];
            }
            // Keep the exact printed coordinates. A dashed duplicate reveals the first curve.
            for (int i = 0; i < lines.Length; ++i)
            {
                var s = lines[i];
                var points = s.Data.records.Select(p => new PointF(area.Left + area.Width * x.At(p.channel_coordinate_angstrom),
                    area.Bottom - area.Height * y.At(p.radius_angstrom))).ToArray();
                if (cursor != null) cursor.Positions[i] = points.Select(p => new PointF(p.X * scale, p.Y * scale)).ToArray();
                using (var pen = new Pen(s.Colour, 2.25f) { LineJoin = LineJoin.Round })
                {
                    if (comparison.CoincidentWith[i] > 0) pen.DashPattern = new float[] { 4f, 3f };
                    if (NeedsOutline(s.Colour))
                    {
                        using (var edge = new Pen(Grey, 3.8f) { LineJoin = LineJoin.Round })
                        {
                            if (comparison.CoincidentWith[i] > 0) edge.DashPattern = new float[] { 9f / edge.Width, 6.75f / edge.Width };
                            if (points.Length == 1) g.FillEllipse(edge.Brush, points[0].X - 4, points[0].Y - 4, 8, 8);
                            else g.DrawLines(edge, points);
                        }
                    }
                    if (points.Length == 1) g.FillEllipse(pen.Brush, points[0].X - 3, points[0].Y - 3, 6, 6);
                    else g.DrawLines(pen, points);
                }
            }
            if (cursor == null || cursor.Line < 0) return;
            PointF device = cursor.Positions[cursor.Line][cursor.Row];
            float px = device.X / scale, py = device.Y / scale;
            using (var pen = new Pen(lines[cursor.Line].Colour, 1.25f) { DashStyle = DashStyle.Dash })
            {
                g.DrawLine(pen, px, area.Top, px, area.Bottom);
                g.FillEllipse(Brushes.White, px - 6, py - 6, 12, 12);
                g.FillEllipse(pen.Brush, px - 4.5f, py - 4.5f, 9, 9);
            }
        }
    }
}
