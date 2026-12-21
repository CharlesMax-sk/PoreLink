using System;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace HoleWindows
{
    internal sealed partial class MainWindow
    {
        // Keep WebView2 dependencies behind a user action, including at JIT time.
        Form viewer;
        Action<Attempt, int> present;
        Action<bool> setViewerLanguage;
        Action<int, int> setQueue;
        Attempt shownJob;
        Plot.Interaction graph;

        [MethodImpl(MethodImplOptions.NoInlining)]
        void CreateViewer()
        {
            var child = new ViewerWindow();
            viewer = child;
            present = child.Present;
            setViewerLanguage = child.SetEnglish;
            setQueue = child.SetQueue;
            child.Browse += delegate(int delta)
            {
                if (viewer != child || child.IsDisposed) return;
                // The main queue owns selection, including for changes made in 3D.
                for (int i = queue.SelectedIndex + delta; i >= 0 && i < queue.Items.Count; i += delta)
                {
                    if (((Item)queue.Items[i]).State != "succeeded") continue;
                    queue.SelectedIndex = i;
                    return;
                }
            };
            child.PointSelected += delegate(int index)
            {
                if (viewer != child || child.IsDisposed || graph == null || index < 0 || index >= graph.Data.records.Count)
                    return;
                // The viewer is the source of this event. Do not send the same point back.
                if (graph.Selected == index && graph.Hover < 0) return;
                graph.Selected = index;
                if (graph.Hover != index) graph.Hover = -1;
                chart.Invalidate();
            };
            child.Disposed += delegate { if (viewer == child) ForgetViewer(); };
            child.Show(this);
            UpdateQueuePosition();
            if (viewer == child) child.SetEnglish(Lang.English);
        }

        void ForgetViewer()
        {
            viewer = null;
            present = null;
            setViewerLanguage = null;
            setQueue = null;
            if (graph == null || chart.IsDisposed) return;
            graph.Selected = -1;
            chart.Invalidate();
        }

        void ViewerError(Exception ex)
        {
            Form failed = viewer;
            ForgetViewer();
            try { if (failed != null && !failed.IsDisposed) failed.Dispose(); }
            catch (Exception disposeError) { System.Diagnostics.Debug.WriteLine(disposeError); }
            // A background queue update must never block on a modal diagnostic.
            notice.Text = T("三维窗口不可用，仍可计算和导出。", "3D view unavailable. Calculation and export are still available.")
                + "  " + Lang.Translate(ex.GetBaseException().Message);
            help.SetToolTip(notice, notice.Text);
        }

        void SyncViewerLanguage()
        {
            if (setViewerLanguage == null) return;
            try { setViewerLanguage(Lang.English); }
            catch (Exception e) { ViewerError(e); }
        }

        void UpdateQueuePosition()
        {
            if (setQueue == null) return;
            var entries = queue.Items.Cast<Item>().Where(i => i.State == "succeeded").ToList();
            setQueue(entries.IndexOf(Selected) + 1, entries.Count);
        }

        void SyncViewer(Attempt job)
        {
            try { UpdateQueuePosition(); }
            catch (Exception e) { ViewerError(e); }
            // Only changes to the selected attempt affect the viewer. Other jobs can
            // finish and publish progress without disturbing the active point.
            if (shownJob == job) return;
            shownJob = job;
            graph = job == null ? null : new Plot.Interaction(job.Data);
            chart.Cursor = Cursors.Default;
            if (present == null) return;
            try { present(job, -1); }
            catch (Exception e) { ViewerError(e); }
        }

        void OpenViewer(int index)
        {
            if (shownJob == null || graph == null) return;
            try
            {
                if (viewer == null || viewer.IsDisposed) CreateViewer();
                if (viewer == null) return;
                if (index >= 0) graph.Selected = index;
                present(shownJob, index);
                if (viewer == null) return;
                if (viewer.WindowState == FormWindowState.Minimized) viewer.WindowState = FormWindowState.Normal;
                viewer.Activate();
                chart.Invalidate();
            }
            catch (Exception e) { ViewerError(e); }
        }

        void HoverProfile(Point location)
        {
            if (graph == null) return;
            int index = graph.Nearest(location);
            if (index == graph.Hover) return;
            graph.Hover = index;
            chart.Cursor = index >= 0 ? Cursors.Cross : Cursors.Default;
            chart.Invalidate();
            if (index < 0 || present == null || graph.Selected == index) return;
            graph.Selected = index;
            try { present(shownJob, index); }
            catch (Exception e) { ViewerError(e); }
        }
    }
}
