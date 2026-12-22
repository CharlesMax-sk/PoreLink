// External smoke test for the actual package. No input injection into the user's desktop.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using H = System.IntPtr;

internal static partial class GuiCheck
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Startup {
        public int size;
        public string reserved, desktop, title;
        public uint x,y,w,h,cols,rows,fill,flags;
        public short show, size2;
        public H reserved2, stdin, stdout, stderr;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Child { public H process, thread; public uint pid, tid; }
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int left,top,right,bottom; }
    delegate bool EnumProc(H window, H data);
    const string U = "user32.dll", K = "kernel32.dll";
    [DllImport(U, CharSet=CharSet.Unicode, SetLastError=true)] static extern H CreateDesktop(
        string name, H device, H settings, uint flags, uint access, H attributes);
    [DllImport(U)] static extern bool CloseDesktop(H desktop);
    [DllImport(U,SetLastError=true)] static extern bool SetThreadDesktop(H desktop);
    [DllImport(U)] static extern H GetThreadDesktop(uint thread);
    [DllImport(K)] static extern uint GetCurrentThreadId();
    [DllImport(U)] static extern bool SetProcessDPIAware();
    [DllImport(K, CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcess(
        string file, string command, H proc, H thread, bool inherit, uint flags, H env,
        string cwd, ref Startup si, out Child info);
    [DllImport(K)] static extern bool CloseHandle(H h);
    [DllImport(K)] static extern uint WaitForSingleObject(H h, int timeout);
    [DllImport(K)] static extern bool TerminateProcess(H h, int code);
    [DllImport(U)] static extern bool EnumDesktopWindows(H desktop, EnumProc proc, H data);
    [DllImport(U)] static extern bool EnumChildWindows(H parent, EnumProc proc, H data);
    [DllImport(U)] static extern uint GetWindowThreadProcessId(H window, out uint pid);
    [DllImport(U)] static extern bool IsWindowVisible(H window);
    [DllImport(U)] static extern bool IsWindowEnabled(H window);
    [DllImport(U)] static extern bool GetWindowRect(H window, out Rect rect);
    [DllImport(U)] static extern H GetParent(H window);
    [DllImport(U)] static extern int GetDlgCtrlID(H window);
    [DllImport(U)] static extern bool PrintWindow(H window, H dc, uint flags);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern int GetClassName(H window,StringBuilder name,int limit);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern H SendMessageTimeout(
        H window,int message,H w,H l,int flags,int timeout,out H result);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern H SendMessageTimeout(
        H window,int message,H w,StringBuilder l,int flags,int timeout,out H result);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern bool PostMessage(H window,int message,H w,H l);

    static string folder, output, exe, name;
    static H desk, prior, main;
    static Child app;
    static readonly H Zero = H.Zero;
    static readonly JavaScriptSerializer json = new JavaScriptSerializer();
    static void Log(string s) {
        File.AppendAllText(Path.Combine(folder,"trace.txt"), DateTime.UtcNow.ToString("o") + " " + s + "\n",
            new UTF8Encoding(false));
        Console.WriteLine(s);
    }
    static void Check(bool ok,string why) { if(!ok) throw new InvalidOperationException(why); }
    static bool Mine(H h) {
        uint pid;
        return h!=Zero && GetWindowThreadProcessId(h,out pid)!=0 && pid==app.pid;
    }
    static List<H> Windows(H parent) {
        var items = new List<H>();
        EnumProc add = delegate(H h, H _) { if(Mine(h) && IsWindowVisible(h)) items.Add(h); return true; };
        if(parent == Zero) EnumDesktopWindows(desk,add,Zero);
        else { Check(Mine(parent),"wrong process"); EnumChildWindows(parent,add,Zero); }
        return items;
    }
    static string Class(H h) {
        var b=new StringBuilder(256);
        GetClassName(h,b,b.Capacity);
        return b.ToString();
    }
    static int Send(H h,int msg,int w,int l) {
        H r=Zero;
        Check(Mine(h) && SendMessageTimeout(h,msg,(H)w,(H)l,2,4000,out r)!=Zero,"Control unavailable");
        return r.ToInt32();
    }
    static string Text(H h) {
        H r;
        var b=new StringBuilder(2048);
        if(!Mine(h) || SendMessageTimeout(h,13,(H)b.Capacity,b,2,1000,out r)==Zero) return "";
        return b.ToString();
    }
    static void Set(H h,string value) {
        H r;
        Check(Mine(h) && SendMessageTimeout(h,12,Zero,new StringBuilder(value),2,2000,out r)!=Zero &&
              Text(h)==value,"Cannot set field");
    }
    static void Until(Func<bool> ready,string why,int ms=20000) {
        var clock=Stopwatch.StartNew();
        while(!ready()) {
            Check(WaitForSingleObject(app.process,0)!=0,"Unexpected exit: "+why);
            Check(clock.ElapsedMilliseconds<ms,"Timeout: "+why);
            Thread.Sleep(45);
        }
    }
    static H Find(string part) {
        return Windows(main).FirstOrDefault(h => Class(h).StartsWith("WindowsForms10.BUTTON") &&
            Text(h).StartsWith(part,StringComparison.Ordinal));
    }
    static bool Enabled(string name) {
        H h=Find(name);
        return h!=Zero && IsWindowEnabled(h);
    }
    static void Click(string name) {
        H h=Find(name);
        Check(h!=Zero && IsWindowEnabled(h),"Disabled or missing button "+name);
        Log("click "+Text(h));
        Check(PostMessage(h,0xf5,Zero,Zero),"BM_CLICK failed");
    }
    static H Queue() {
        return Windows(main).FirstOrDefault(h=>Class(h).StartsWith("WindowsForms10.LISTBOX"));
    }
    static int Count() { H q=Queue(); return q==Zero ? 0 : Send(q,0x18b,0,0); }
    static void Choose(int index) {
        H q=Queue(), v;
        Check(Send(q,0x186,index,0)==index,"Cannot select row");
        H p=GetParent(q);
        Check(Mine(p) && SendMessageTimeout(p,0x111,(H)(0x10000 | (GetDlgCtrlID(q)&0xffff)),q,2,2000,out v)!=Zero,
            "Queue selection event failed");
        Check(Send(q,0x188,0,0)==index,"Wrong row");
        Log("selected "+index);
    }
    static void Shot(string label) { Capture(label,main); }
    static void Capture(string label, H target) {
        Thread.Sleep(160);
        Rect r=new Rect();
        Check(Mine(target) && GetWindowRect(target,out r),"Window bounds unavailable");
        using(var b=new Bitmap(r.right-r.left,r.bottom-r.top,PixelFormat.Format24bppRgb)) {
            using(var g=Graphics.FromImage(b)) {
                H dc=g.GetHdc();
                try { Check(PrintWindow(target,dc,2),"PrintWindow failed"); }
                finally { g.ReleaseHdc(dc); }
            }
            b.Save(Path.Combine(folder,label+".png"),ImageFormat.Png);
            var colours=new HashSet<int>();
            for (int x=10;x<b.Width;x+=17)
                for (int y=10;y<b.Height;y+=17) colours.Add(b.GetPixel(x,y).ToArgb());
            Check(colours.Count>12,"Blank PrintWindow");
        }
        Log(label+" "+String.Join(" | ",Windows(main).Select(Text).Where(t=>t!="")));
    }
    static void Launch() {
        if(desk==Zero) {
            name="HOLE_QA_"+Guid.NewGuid().ToString("N");
            desk=CreateDesktop(name,Zero,Zero,0,0x1ff,Zero);
            if(desk==Zero) throw new Win32Exception();
            prior=GetThreadDesktop(GetCurrentThreadId());
            if(!SetThreadDesktop(desk)) throw new Win32Exception();
        }
        var si=new Startup { size=Marshal.SizeOf(typeof(Startup)), desktop=name };
        if(!CreateProcess(exe,null,Zero,Zero,false,0,Zero,Path.GetDirectoryName(exe),ref si,out app))
            throw new Win32Exception();
        Log("started "+exe+" pid "+app.pid+" desktop "+name);
        Until(()=> (main=Windows(Zero).FirstOrDefault(w=>Text(w).StartsWith("PoreLink")))!=Zero,"main");
        Until(()=>Enabled("载入示例") || Enabled("Load example"),"ready");
    }
    static void CloseApp() {
        Check(Mine(main) && PostMessage(main,0x10,Zero,Zero),"Cannot close test window");
        Check(WaitForSingleObject(app.process,6000)==0,"Window did not close");
        CloseHandle(app.thread);
        CloseHandle(app.process);
        app=new Child();
        main=Zero;
        Log("normal close");
    }
    static void Finish() {
        if(app.process!=Zero) {
            if(Mine(main)) PostMessage(main,0x10,Zero,Zero);
            if(WaitForSingleObject(app.process,3500)!=0) {
                Log("Closing stuck test process");
                TerminateProcess(app.process,1);
                WaitForSingleObject(app.process,2000);
            }
            CloseHandle(app.thread);
            CloseHandle(app.process);
        }
        if(prior!=Zero) SetThreadDesktop(prior);
        if(desk!=Zero) CloseDesktop(desk);
    }
    static string[] Records() {
        return Directory.GetFiles(output,"run.json",SearchOption.AllDirectories)
            .OrderBy(f=>f,StringComparer.Ordinal).ToArray();
    }
    static Dictionary<string,object> Read(string path) {
        // The UI atomically publishes a new record while the cancellation test polls.
        // Permit replacements and retry a short-lived sharing conflict, never bad JSON.
        for(int i=0;;i++) {
            try {
                using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                using(var text=new StreamReader(input,Encoding.UTF8))
                    return json.Deserialize<Dictionary<string,object>>(text.ReadToEnd());
            }
            catch(IOException) { if(i>=10) throw; Thread.Sleep(10); }
        }
    }
    static int ScreenY(H h) {
        Rect r;
        Check(GetWindowRect(h,out r),"Missing bounds");
        return r.top;
    }
    static int ScreenX(H h) {
        Rect r;
        Check(GetWindowRect(h,out r),"Missing bounds");
        return r.left;
    }
    static void Pick(string action,string value) {
        Click(action);
        H dialog=Zero, field=Zero, accept=Zero;
        Until(()=> (dialog=Windows(Zero).FirstOrDefault(w=>Class(w)=="#32770"))!=Zero,"file dialog",10000);
        Until(()=> {
            var children=Windows(dialog);
            field=children.Where(w=>Class(w)=="Edit").OrderByDescending(ScreenY).FirstOrDefault();
            accept=children.FirstOrDefault(w=>Class(w)=="Button" && GetDlgCtrlID(w)==1);
            return field!=Zero && accept!=Zero;
        },"file picker controls",7000);
        Thread.Sleep(350);
        Set(field,value);
        Log("dialog "+Text(dialog)+" "+value);
        Check(PostMessage(accept,0xf5,Zero,Zero),"accept file");
        Until(()=>!Mine(dialog) || !IsWindowVisible(dialog),"file picker close",7000);
    }
    static void Test() {
        H edit=Windows(main).Single(h=>Class(h).StartsWith("WindowsForms10.EDIT"));
        Set(edit,output);
        Click("载入示例");
        Until(()=>Count()==1 && Enabled("开始计算"),"example");
        Shot("01-queued");
        Click("开始计算");
        Until(()=>Enabled("载入示例") && Enabled("另存 PNG") && Enabled("重试此项"),"first result");
        Shot("02-profile");
        Check(Records().Length==1 && (string)Read(Records()[0])["status"]=="succeeded","no result");
        Click("载入示例");
        Until(()=>Count()==2,"batch row 1");
        Click("载入示例");
        Until(()=>Count()==3,"batch row 2");
        Click("开始计算");
        Until(()=> {
            if(!Enabled("停止队列") || Records().Length!=3) return false;
            var states=Records().Select(p=>(string)Read(p)["status"]).ToList();
            return states.Contains("running") && states.Contains("queued");
        },"batch running");
        Click("停止队列");
        Until(()=>Enabled("载入示例") && Enabled("重试此项"),"cancel");
        var cancelled=Records().Where(p=>(string)Read(p)["status"]=="cancelled").ToArray();
        Check(cancelled.Length>0,"no cancellation");
        Shot("03-cancelled");
        Choose(2);
        Check(!Enabled("另存 PNG"),"Cancelled item shows an old profile");
        Click("重试此项");
        Until(()=>Count()==4 && Enabled("载入示例") && Enabled("另存 PNG"),"retry");
        var retry=Records().Single(p=>Read(p)["parent_attempt_id"]!=null);
        var record=Read(retry);
        Check((string)record["status"]=="succeeded" && cancelled.Any(p=>
            (string)Read(p)["attempt_id"]==(string)record["parent_attempt_id"] &&
            (string)Read(p)["run_id"]==(string)record["run_id"]),"invalid retry lineage");
        Shot("04-retry");
        Choose(0);
        Check(Enabled("另存 PNG") && Enabled("另存 TSV"),"old result");
        Shot("05-selected");
        string first=Records().Single(p=>(string)Read(p)["status"]=="succeeded" &&
            Read(p)["parent_attempt_id"]==null);
        foreach(string ext in new[]{"png","tsv"}) {
            string file=Path.Combine(folder,"另存 结果."+ext);
            Pick("另存 "+ext.ToUpperInvariant(),file);
            Until(()=>File.Exists(file),"saved "+ext);
            Check(File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(Path.Combine(
                Path.GetDirectoryName(first),"profile."+ext))),"export changed");
        }
        Pick("打开已有结果",first);
        Until(()=>Count()==5 && Enabled("另存 PNG") && Enabled("载入示例"),"open run");
        Shot("06-reopened");
        string source=Path.Combine(Path.GetDirectoryName(exe),"examples","1grm_single.pdb");
        string a=Path.Combine(folder,"甲 样本.pdb"), b=Path.Combine(folder,"乙 样本.pdb");
        File.Copy(source,a); File.Copy(source,b);
        Pick("＋", "\""+a+"\" \""+b+"\"");
        Until(()=>Count()==7 && Enabled("开始计算"),"multi-select");
        Click("计算参数");
        Until(()=>Enabled("全部留空"),"options");
        var fields=Windows(main).Where(h=>Class(h).StartsWith("WindowsForms10.EDIT") && h!=edit)
            .OrderBy(ScreenY).ThenBy(ScreenX).ToList();
        Check(fields.Count==6,"missing input fields");
        Set(fields[3],"5");
        Shot("07-options");
        Click("收起参数");
        Until(()=>Enabled("计算参数"),"collapse");
        Click("开始计算");
        Until(()=>Enabled("载入示例") && Enabled("另存 PNG") && Records().Length==6,"batch results");
        Check(Records().Count(p=>(string)Read(p)["status"]=="succeeded")==6-cancelled.Length,
            "batch output incomplete");
        Choose(6);
        Shot("08-batch");
        var saved=Records().Where(p=>(string)Read(p)["source_path"]==a || (string)Read(p)["source_path"]==b)
            .ToArray();
        Check(saved.Length==2 && saved.All(p=>((string)Read(p)["control"]).Contains("ENDRAD 5")),
            "Multi-select/control mismatch");
        string index=Path.Combine(Directory.GetParent(saved[0]).Parent.Parent.FullName,"batch.json");
        CloseApp();
        Launch();
        Check(Count()==0,"Unexpected startup state");
        Set(Windows(main).Single(h=>Class(h).StartsWith("WindowsForms10.EDIT")),output);
        Pick("打开已有结果",index);
        Until(()=>Count()==2 && Enabled("另存 PNG") && Enabled("载入示例"),"reload batch after restart");
        Choose(1);
        Shot("09-restart");
        CloseApp();
    }
    static int Main(string[] args) {
        exe=args[0]; folder=args[1]; output=Path.Combine(folder,"中文 结果");
        Directory.CreateDirectory(output);
        SetProcessDPIAware();
        try {
            Launch();
            if(args[2]=="legacy") Test(); else Bilingual(args[2]);
            Log("Completed");
            return 0;
        }
        catch(Exception e) {
            Log(e.ToString());
            if(Mine(main)) {
                foreach(H w in Windows(Zero)) {
                    Log("window "+Class(w)+" "+Text(w));
                    if(Class(w)=="#32770") foreach(H c in Windows(w))
                        if(Class(c)=="Button" || Class(c)=="Edit" || Class(c)=="Static")
                            Log(Class(c)+" "+GetDlgCtrlID(c)+" "+Text(c));
                }
                foreach(H w in Windows(main)) Log(Class(w)+" "+Text(w));
            }
            return 1;
        }
        finally { Finish(); }
    }
}
