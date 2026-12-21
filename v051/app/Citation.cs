using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace HoleWindows
{
    // One source for the desktop and the command line. No network or clipboard access at startup.
    internal static class Citation
    {
        // Keep the version DOI and repository in sync with the packaged CITATION.cff.
        public const string Doi = "https://doi.org/10.5281/zenodo.25474633";
        public const string Repository = "https://github.com/CharlesMax-sk/PoreLink";
        public const string Text =
            "Ma C. PoreLink: Interactive pore analysis and structural visualisation powered by HOLE. Version "
            + Files.Version + " [Software]. Zenodo. " + Doi + "\r\n\r\n" +
            "Smart OS, Goodfellow JM, Wallace BA. The pore dimensions of gramicidin A. " +
            "Biophys J. 1993;65(6):2455–2460. https://doi.org/10.1016/S0006-3495(93)81293-1\r\n\r\n" +
            "Smart OS, Neduvelil JG, Wang X, Wallace BA, Sansom MSP. HOLE: a program for the analysis " +
            "of the pore dimensions of ion channel structural models. J Mol Graph. 1996;14(6):354–360, 376. " +
            "https://doi.org/10.1016/S0263-7855(97)00009-X\r\n\r\n" +
            "PoreLink on GitHub  " + Repository;
    }

    internal sealed partial class MainWindow
    {
        void ShowCitation()
        {
            using (var window = new Form { Text = T("引用 PoreLink 与 HOLE", "Citing PoreLink and HOLE"),
                AutoScaleMode = AutoScaleMode.None, StartPosition = FormStartPosition.CenterParent,
                BackColor = Paper, Icon = Icon, Font = regular, ShowInTaskbar = false,
                MaximizeBox = false, MinimizeBox = false, FormBorderStyle = FormBorderStyle.FixedDialog,
                ClientSize = new Size(Px(636), Px(496)), AutoScroll = true })
            {
                var label = LabelAt(window, "PoreLink " + Files.Version + "   ·   Cheng Ma, Zhejiang University", title, Navy);
                Place(label, 22, 13, 590, 31);
                var note = LabelAt(window, T("如用于研究，建议同时引用软件和 HOLE 原作。引用自愿。",
                    "For research, please consider citing the software and the original HOLE work."), regular, Muted);
                Place(note, 22, 48, 594, 30);
                var text = Add(window, new TextBox { Multiline = true, ReadOnly = true, Text = Citation.Text,
                    ScrollBars = ScrollBars.Vertical, BackColor = Color.White, ForeColor = Ink,
                    AccessibleName = T("推荐引文", "Suggested citations"), BorderStyle = BorderStyle.FixedSingle });
                Place(text, 24, 87, 588, 298);
                var credit = LabelAt(window, T("三维渲染采用 3Dmol.js。完整出处见 CITATION.cff。",
                    "3D rendering by 3Dmol.js. See CITATION.cff for credits."), small, Muted);
                Place(credit, 22, 392, 590, 29);
                Button copy = null;
                copy = ActionButton(window, "CopyCitations", delegate {
                    Clipboard.SetText(Citation.Text);
                    copy.Text = T("已复制", "Copied");
                }, true);
                copy.Text = T("复制引文", "Copy citations");
                Place(copy, 24, 435, 160, 38);
                var project = ActionButton(window, "OpenRepository", delegate {
                    Process.Start(new ProcessStartInfo { FileName = Citation.Repository, UseShellExecute = true });
                });
                project.Text = T("GitHub 仓库", "GitHub repository");
                Place(project, 198, 435, 192, 38);
                var done = ActionButton(window, "CloseCitations", window.Close);
                done.Text = T("关闭", "Close");
                Place(done, 504, 435, 108, 38);
                window.CancelButton = done;
                window.Shown += delegate { copy.Focus(); text.Select(0, 0); };
                window.ShowDialog(this);
            }
        }
    }
}
