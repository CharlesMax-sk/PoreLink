using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace HoleWindows
{
    // Modeless, read-only viewer. The page has no filesystem or native object API.
    internal sealed class ViewerWindow : Form
    {
        const string Origin = "https://viewer.hole.invalid/";
        readonly WebView2 browser;
        readonly Label message;
        readonly string page;
        readonly bool overlayMode;
        Comparison group;
        int pickedLine = -1, pickedRow;
        bool overlayReady;
        bool ready, english, failed, renderingFailure;
        int generation, selected = -1;
        string pendingJson, problem;
        Scene scene;
        Attempt current;
        CancellationTokenSource cancel;
        int slot, total;
        public event Action<int> PointSelected;
        public event Action<int> Browse;

        public void SetQueue(int position, int count)
        {
            if (slot == position && total == count) return;
            slot = position;
            total = count;
            Post(new { slot, total });
        }

        public ViewerWindow() : this(false) { }

        public ViewerWindow(bool overlay)
        {
            overlayMode = overlay;
            page = Origin + (overlay ? "overlay.html" : "index.html");
            Text = overlay ? "PoreLink 3D · " + Lang.T("结构叠加", "Structure overlay") : "PoreLink 3D";
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            BackColor = Color.FromArgb(241,246,255);
            english = Lang.English;
            float scale;
            using (Graphics g = CreateGraphics()) scale = g.DpiX / 96f;
            Rectangle area = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Math.Min(area.Width, (int)(820 * scale)), Math.Min(area.Height,(int)(540 * scale)));
            Size = new Size(Math.Min(area.Width, (int)(1230 * scale)), Math.Min(area.Height,(int)(858 * scale)));
            browser = new WebView2 { Dock = DockStyle.Fill, Name = "SceneBrowser", AllowExternalDrop = false };
            message = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.FromArgb(12,38,88), UseMnemonic = false, Padding = new Padding(28),
                Font = new Font("Microsoft YaHei UI", 11f) };
            Controls.Add(browser);
            Controls.Add(message);
            message.BringToFront();
            RefreshMessage();
            Shown += Initialise;
        }

        void RefreshMessage()
        {
            if (overlayMode)
                Text = "PoreLink 3D  ·  " + (english ? "Structure overlay" : "结构叠加") +
                    (group == null ? "" : "  ·  " + group.Lines.Length);
            if (renderingFailure)
            {
                message.Text = (english ?
                    "Cannot display the 3D scene. Check WebGL support and the graphics driver, then reopen this window. Calculation and 2D export remain available." :
                    "无法启动三维视图。请检查 WebGL 支持和显卡驱动后重新打开窗口。仍可计算和导出二维结果。") + "\n\n" + problem;
                return;
            }
            message.Text = failed ? (english ?
                "Cannot start the 3D view. Check Microsoft Edge WebView2 Runtime and reopen this window. Calculation and 2D export remain available." :
                "无法启动三维视图。请检查 Microsoft Edge WebView2 运行时后重新打开窗口。仍可计算和导出二维结果。") + "\n\n" + problem :
                problem ?? (current == null && !overlayMode ? (english ? "Select a successful result in the main window." : "请在主窗口选择一条成功的结果。") :
                (english ? "Loading structure and profile…" : "正在载入结构和孔径曲线…"));
        }

        void Fail(string reason)
        {
            if (IsDisposed || Disposing) return;
            failed = true;
            ready = false;
            problem = reason;
            message.Visible = true;
            RefreshMessage();
        }

        async void Initialise(object sender, EventArgs args)
        {
            try
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PoreLink", "Viewer");
                var env = await CoreWebView2Environment.CreateAsync(null, folder);
                if (IsDisposed || Disposing) return;
                await browser.EnsureCoreWebView2Async(env);
                if (IsDisposed || Disposing) return;
                var core = browser.CoreWebView2;
                var settings = core.Settings;
                settings.AreDevToolsEnabled = settings.AreDefaultContextMenusEnabled = false;
                settings.AreHostObjectsAllowed = settings.IsZoomControlEnabled = false;
                settings.AreBrowserAcceleratorKeysEnabled = false;
                core.NewWindowRequested += (s,e) => e.Handled = true;
                core.PermissionRequested += (s,e) => e.State = CoreWebView2PermissionState.Deny;
                core.NavigationStarting += (s,e) => e.Cancel = e.Uri != page || ready;
                core.NavigationCompleted += (s,e) => { if (!e.IsSuccess && !ready) Fail(e.WebErrorStatus.ToString()); };
                core.ProcessFailed += (s,e) => Fail(e.ProcessFailedKind.ToString());
                core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                core.WebResourceRequested += (s,e) => Serve(env,e);
                core.WebMessageReceived += Receive;
                core.Navigate(page);
            }
            catch (Exception ex) { Fail(ex.GetBaseException().Message); }
        }

        static void Serve(CoreWebView2Environment env, CoreWebView2WebResourceRequestedEventArgs e)
        {
            string url = e.Request.Uri;
            string file = url.StartsWith(Origin, StringComparison.Ordinal) ? url.Substring(Origin.Length) : "";
            string type;
            switch (file)
            {
                case "index.html": case "overlay.html": type = "text/html"; break;
                case "viewer.css": case "overlay.css": type = "text/css"; break;
                case "mesh.js": case "viewer.js": case "overlay.js": case "3Dmol-min.js": type = "text/javascript"; break;
                default: e.Response = env.CreateWebResourceResponse(null, 403, "Blocked", ""); return;
            }
            var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(file);
            e.Response = env.CreateWebResourceResponse(stream, 200, "OK",
                "Content-Type: " + type + "; charset=utf-8\r\nCache-Control: no-store\r\n" +
                "Content-Security-Policy: default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src data: blob:; base-uri 'none'; frame-ancestors 'none'");
        }

        void Receive(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (failed || IsDisposed || e.Source != page) return;
            try
            {
                string input = e.TryGetWebMessageAsString();
                if (input == "ready") { ready = true; Post(new { slot, total }); Publish(); return; }
                string[] fields = input.Split(':');
                int index;
                if (fields.Length != 3 || fields[1] != generation.ToString(Files.Invariant)) return;
                if (overlayMode)
                {
                    if (fields[0] == "error")
                    {
                        problem = fields[2];
                        message.Visible = true;
                        RefreshMessage();
                    }
                    if (fields[0] == "shown" && group != null && fields[2] == group.Lines.Length.ToString(Files.Invariant))
                    {
                        overlayReady = true;
                        message.Visible = false;
                        if (pickedLine >= 0) PickOverlay(pickedLine, pickedRow);
                    }
                    return;
                }
                if (scene == null) return;
                if (fields[0] == "browse" && Browse != null && (fields[2] == "1" || fields[2] == "-1"))
                {
                    Browse(fields[2] == "1" ? 1 : -1);
                    return;
                }
                if (fields[0] == "error") { renderingFailure = true; Fail(fields[2]); return; }
                if (fields[0] != "pick" || !Int32.TryParse(fields[2], out index) || index < 0 || index >= scene.points.Length) return;
                message.Visible = false;
                selected = index;
                Text = "PoreLink 3D  ·  " + scene.name + "  ·  #" + (index + 1) + "/" + scene.points.Length +
                    "  ·  " + scene.points[index][4].ToString("0.00000", Files.Invariant) + " Å";
                if (PointSelected != null) PointSelected(index);
            }
            catch (Exception ex) { Fail(ex.GetBaseException().Message); }
        }

        void Post(object payload)
        {
            if (ready && !IsDisposed) browser.CoreWebView2.PostWebMessageAsJson(Files.Json(payload));
        }

        void Publish()
        {
            if (!ready || pendingJson == null || (scene == null && group == null)) return;
            browser.CoreWebView2.PostWebMessageAsJson("{\"generation\":" + generation + ",\"english\":" +
                (english ? "true" : "false") + ",\"index\":" + selected +
                (overlayMode ? ",\"layers\":" : ",\"scene\":") + pendingJson + "}");
            pendingJson = null;
        }

        public void PickOverlay(int line, int row)
        {
            if (failed || group == null || line < 0 || line >= group.Lines.Length ||
                row < 0 || row >= group.Lines[line].Data.records.Count) return;
            pickedLine = line;
            pickedRow = row;
            if (overlayReady) Post(new { generation, line, row });
        }

        public async void PresentOverlay(Comparison selection)
        {
            if (IsDisposed || failed) return;
            if (cancel != null) { cancel.Cancel(); cancel.Dispose(); }
            cancel = new CancellationTokenSource();
            var token = cancel.Token;
            int ticket = ++generation;
            group = selection;
            overlayReady = false;
            pickedLine = -1;
            pendingJson = problem = null;
            message.Visible = true;
            RefreshMessage();
            try
            {
                Post(new { clear = true, generation });
                string json = await Task.Run(() => selection.OverlayJson(token), token);
                if (ticket != generation || IsDisposed || failed) return;
                pendingJson = json;
                Publish();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (ticket != generation || IsDisposed || failed) return;
                problem = Lang.Translate(ex.GetBaseException().Message);
                RefreshMessage();
            }
        }

        public void SetEnglish(bool value)
        {
            english = value;
            RefreshMessage();
            Post(new { english = value });
        }

        public async void Present(Attempt job, int index = -1)
        {
            if (IsDisposed || failed) return;
            if (current == job)
            {
                if (job == null || index < 0 || index == selected || index >= job.Data.records.Count) return;
                selected = index;
                if (scene != null) Post(new { generation, index });
                return;
            }
            if (cancel != null) { cancel.Cancel(); cancel.Dispose(); cancel = null; }
            int ticket = ++generation;
            current = job;
            scene = null;
            pendingJson = problem = null;
            selected = index;
            Text = "PoreLink 3D" + (job == null ? "" : "  ·  " + job.Name);
            message.Visible = true;
            RefreshMessage();
            try
            {
                Post(new { clear = true, generation });
                if (job == null) return;
                cancel = new CancellationTokenSource();
                var token = cancel.Token;
                var result = await Task.Run(delegate
                {
                    var data = SceneReader.Read(job, token);
                    token.ThrowIfCancellationRequested();
                    return new { Data = data, Json = Files.Json(data) };
                }, token);
                if (ticket != generation || IsDisposed || failed) return;
                scene = result.Data;
                if (selected < 0 || selected >= scene.points.Length) selected = scene.min;
                pendingJson = result.Json;
                Publish();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (ticket != generation || IsDisposed || failed) return;
                problem = Lang.Translate(ex.GetBaseException().Message);
                RefreshMessage();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ++generation;
                ready = false;
                if (cancel != null) { cancel.Cancel(); cancel.Dispose(); cancel = null; }
            }
            base.Dispose(disposing);
        }
    }
}
