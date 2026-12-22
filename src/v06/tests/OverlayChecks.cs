// Run the actual program's viewer on a private Windows desktop and capture its WebView.
using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal static partial class GuiCheck
{
    static int Driver() {
        string n="HOLE_Viewer_"+Guid.NewGuid().ToString("N");
        var d=CreateDesktop(n,Zero,Zero,0,0x1ff,Zero);
        if (d==Zero) throw new Exception("Desktop");
        try {
            Environment.SetEnvironmentVariable("HOLE_TEST_CHILD","1");
            var si=new Startup{size=Marshal.SizeOf(typeof(Startup)),desktop=n};
            Child child;
            if(!CreateProcess(Application.ExecutablePath,null,Zero,Zero,false,0,Zero,Environment.CurrentDirectory,ref si,out child))
                throw new Exception("Process");
            CloseHandle(child.thread);
            if(WaitForSingleObject(child.process,90000)!=0) { TerminateProcess(child.process,2); throw new Exception("Timeout"); }
            CloseHandle(child.process);
            return File.Exists("ok") ? 0 : 1;
        } finally { CloseDesktop(d); }
    }
    static WebView2 web;
    static Form form;
    static Assembly prod;
    static void Write(string msg) { File.AppendAllText("screen.txt",DateTime.Now.ToString("HH:mm:ss.fff")+" "+msg+"\n"); }
    static object Job(string file) {
        return prod.GetType("HoleWindows.Archive").GetMethod("Load").Invoke(null,new object[]{file});
    }
    static async Task<string> Script(string code) {
        return await web.CoreWebView2.ExecuteScriptAsync(code);
    }
    static async Task Expect(string code,string desc) {
        string actual = await Script("(function(){try{return ("+code+");}catch(e){return String(e)}})()");
        Check(actual=="true",desc+": "+actual);
        Write("PASS "+desc);
    }
    static async Task WaitFor(string code) {
        for(int i=0;i<160;i++) {
            await Task.Delay(80);
            var status=form.Controls.OfType<Label>().Single();
            if(status.Visible && i%15==2) Write(status.Text);
            if(web.CoreWebView2==null) continue;
            if (i%40==15) Write("web: "+await Script("JSON.stringify({url:location.href,ready:document.readyState,webgl:!!document.createElement('canvas').getContext('webgl'),v:typeof viewer,i:typeof index,txt:document.body.innerText.slice(0,200)})"));
            if(await Script(code)=="true") return;
        }
        throw new Exception("Not ready: "+code+" "+form.Text);
    }
    static object Field(object obj,string name) {
        return obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).GetValue(obj);
    }
    static void Call(object o,string method,params object[] values) {
        o.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(o,values);
    }
    static async Task Picture(string key) {
        await Task.Delay(400);
        using (var stream=File.Create(key+".png"))
            await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
        File.WriteAllText(key+".json",await Script(@"({generation, current, view:viewer.getView(),
          layers:layers.map(l=>({name:l.scene.name,id:l.scene.id,colour:l.colour,visible:l.visible,
          atoms:l.protein.selectedAtoms({}).length,vertices:l.pore?.selectedAtoms({}).length,
          count:l.scene.points.length,min:l.scene.min,point:l.scene.points[l.scene.min]}))})"));
    }
    static async Task Integrated(Form parent) {
        var list=(ListBox)Field(parent,"queue");
        var rowType=parent.GetType().GetNestedType("Item",BindingFlags.NonPublic);
        string second = File.ReadAllText("second.txt");
        var paths=File.ReadAllLines("records.txt");
        foreach(var file in paths) {
            var item=Activator.CreateInstance(rowType,true);
            rowType.GetField("State").SetValue(item,"succeeded");
            rowType.GetField("Job").SetValue(item,Job(file));
            rowType.GetField("Path").SetValue(item,Read(file)["source_path"]);
            list.Items.Add(item);
        }
        list.SelectedIndex=0;
        Call(parent,"SetChoice",list.Items[0],true);
        Call(parent,"SetChoice",list.Items[1],true);
        Call(parent,"RebuildComparison");
        ((Button)Field(parent,"view3d")).PerformClick();
        form=(Form)Field(parent,"overlay");
        web=form.Controls.OfType<WebView2>().Single();
        await WaitFor("typeof layers!=='undefined' && layers.length===2 && !!current");
        await Expect("layers.every(l=>l.protein.selectedAtoms({}).length>100 && l.pore.selectedAtoms({}).length>200 && l.visible)","two real models and two real meshes");
        await Expect("layers[0].colour==='#2067DB' && layers[1].colour==='#DD5123' && layers[0].scene.id!==layers[1].scene.id","separate result IDs and colours");
        await Expect("layers[0].scene.points.length+layers[1].scene.points.length===" + (second=="4DW1" ? "1974" : "562") + " && el('legend').children.length===2","complete point lists and legend");
        await Picture("overlay");
        await Script("el('legend').children[1].querySelector('button').click()");
        await Expect("current.line===1 && current.row===layers[1].scene.min && el('radius').innerText===layers[1].scene.points[current.row][4].toFixed(5)","pick second minimum");
        await Script("el('legend').children[1].lastElementChild.click()");
        await Expect("!layers[0].visible && layers[1].visible && current.line===1","isolate second structure");
        await Script("el('all').click();el('protein').click();el('path').click()");
        await Expect("layers.every(l=>l.visible) && !state.protein && !state.path && state.pore","restore and isolate meshes");
        await Picture("meshes");
        await Script("el('path').click();el('protein').click();el('pore').click()");
        await Expect("state.protein && !state.pore && state.path","structures and paths");
        await Picture("structures");
        await Script("el('pore').click();viewer.zoom(1.17);window.camera=viewer.getView()");
        ((Button)Field(parent,"language")).PerformClick();
        await Expect("english && el('fit').innerText==='Fit all' && current.line===1","English labels retain selection");
        rowType.GetField("Colour").SetValue(list.Items[1],Color.FromArgb(0,143,123));
        Call(parent,"RebuildComparison");
        await WaitFor("layers.length===2 && layers[1].colour==='#008F7B' && !!current");
        await Expect("viewer.getView().every((v,i)=>Math.abs(v-window.camera[i])<1e-5) && current.line===1","recolour preserves camera and point");
        await Picture("recoloured");
        var chart=(Control)Field(parent,"chart");
        chart.Refresh();
        var cursor=Field(parent,"cursor");
        var positions=(PointF[][])Field(cursor,"Positions");
        Call(parent,"HoverChart",Point.Round(positions[0][75]));
        int line=(int)Field(cursor,"Line"),row=(int)Field(cursor,"Row");
        Check(line==0 && row>=0,"Chart lookup");
        await WaitFor("current.line===0 && current.row==="+row);
        await Expect("el('position').innerText===layers[0].scene.points[current.row][3].toFixed(5)+' Å'","chart hover locates exact 3D row");
        Call(parent,"SetChoice",list.Items[2],true);
        Call(parent,"RebuildComparison");
        Call(parent,"SetChoice",list.Items[0],false);
        Call(parent,"RebuildComparison");
        await WaitFor("layers.length===2 && layers[0].number===2 && layers[1].number===3 && !!current");
        await Task.Delay(300);
        await Expect("layers[1].scene.id==='"+Read(paths[2])["attempt_id"]+"' && layers[0].scene.id==='"+Read(paths[1])["attempt_id"]+"'","cancel stale load and keep the newest selection");
        form.Size=form.MinimumSize;
        await Task.Delay(300);
        await Expect("document.documentElement.scrollWidth<=innerWidth && el('legend').scrollWidth<=el('legend').clientWidth+1","small window");
        await Picture("small");
        // Redirect one in-memory test job to a deliberately incomplete folder.
        var job=Field(list.Items[1],"Job");
        var original=Field(job,"Directory");
        job.GetType().GetField("Directory").SetValue(job,Environment.CurrentDirectory);
        Call(parent,"RebuildComparison");
        var status=form.Controls.OfType<Label>().Single();
        for(int j=0;j<120 && !status.Text.Contains(second);++j) await Task.Delay(50);
        Check(status.Visible && status.Text.Contains(second) && ((Button)Field(parent,"png")).Enabled,"Missing data message");
        await Expect("layers.length===0 && !current","broken scene clears all layers and leaves 2D export enabled");
        job.GetType().GetField("Directory").SetValue(job,original);
        Call(parent,"RebuildComparison");
        await WaitFor("layers.length===2 && !!current");
        await Expect("layers.every(l=>l.visible)","recover after correcting files");
        Call(parent,"ClearComparison");
        Check(Field(parent,"overlay")==null && Field(parent,"comparison")==null,"Overlay still live");
        Write("PASS close and release");
        File.WriteAllText("ok","overlay");
    }
    [STAThread] public static int ScreenTest() {
        if(Environment.GetEnvironmentVariable("HOLE_TEST_CHILD")!="1") return Driver();
        try {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            prod=Assembly.LoadFrom(File.ReadAllText("exe-path.txt"));
            var parent=(Form)Activator.CreateInstance(prod.GetType("HoleWindows.MainWindow"),true);
                parent.Shown+=async delegate {
                    try { await Integrated(parent); }
                    catch(Exception ex) { Write(ex.ToString()); }
                    finally { parent.Close(); }
                };
                Application.Run(parent);

        } catch(Exception ex) { Write(ex.ToString()); }
        return 0;
    }
}
internal static class OverlayDriver {
    [STAThread] static int Main(){ return GuiCheck.ScreenTest(); }
}
