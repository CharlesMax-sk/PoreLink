// Compile alongside the unmodified 0.2 GUI driver, using the new entry point below.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using H = System.IntPtr;

internal static class LinkageDriver
{
    static int Main(string[] args) { return GuiCheck.Run03(args); }
}

internal static partial class GuiCheck
{
    [DllImport(U)] static extern bool GetClientRect(H h, out Rect rect);
    [DllImport(U)] static extern H GetWindow(H h, uint relation);
    [DllImport(U)] static extern bool SetWindowPos(H h, H after, int x, int y, int w, int height, uint flags);
    static readonly List<object> observations = new List<object>();
    static readonly CultureInfo inv = CultureInfo.InvariantCulture;

    sealed class RawPoint {
        public int Line, Number;
        public decimal X, Radius;
        public string Kind;
    }

    // Parse the engine log independently of the WinForms profile reader.
    static List<RawPoint> ReadRaw(string path) {
        var points=new List<RawPoint>();
        var lines=File.ReadAllLines(Sibling(path,"hole_out.txt"));
        for(int i=0;i<lines.Length;i++) {
            string line=lines[i].Trim();
            if(!line.EndsWith("(sampled)") && !line.EndsWith("(mid-point)")) continue;
            var cells=Regex.Split(line,@"\s+");
            Check(cells.Length==5,"Unexpected result line "+(i+1));
            points.Add(new RawPoint { Line=i+1, Number=points.Count+1, X=Decimal.Parse(cells[0],inv),
                Radius=Decimal.Parse(cells[1],inv), Kind=cells[4] });
        }
        Check(points.Count>0 && points.Count==(int)Read(Sibling(path,"profile.json"))["raw_row_count"],
            "Profile row count mismatch");
        return points;
    }

    static H FindViewer() {
        // Windows() only includes the process we started on our own desktop.
        return Windows(Zero).SingleOrDefault(w=>Text(w).StartsWith("PoreLink 3D",StringComparison.Ordinal));
    }

    static RawPoint Observe(string operation,string path,H required,bool expectMinimum,int changedFrom=0) {
        string file=Path.GetFileName(OriginOf(path));
        var points=ReadRaw(path);
        var pattern=new Regex(@"^PoreLink 3D\s*·\s*"+Regex.Escape(file)+
            @"\s*·\s*#(\d+)\s*/\s*(\d+)\s*·\s*(-?\d+\.\d{5})\s*Å\s*$");
        string title="";
        H window=Zero;
        Match match=null;
        Until(()=> {
            window=FindViewer();
            if(window==Zero) return false;
            title=Text(window);
            match=pattern.Match(title);
            return match.Success && int.Parse(match.Groups[1].Value,inv)!=changedFrom;
        },"viewer "+operation+" "+file,45000);
        Check(required==Zero || window==required,"Viewer was unexpectedly replaced");
        Check(IsWindowEnabled(main) && window!=main && Mine(window) && GetWindow(window,4)==main, // GW_OWNER
            "Expected an owned non-modal viewer");
        int number=int.Parse(match.Groups[1].Value,inv);
        Check(number>=1 && number<=points.Count && int.Parse(match.Groups[2].Value,inv)==points.Count,
            "Viewer point index or row count disagrees with raw HOLE output: "+title);
        var pt=points[number-1];
        Check(decimal.Parse(match.Groups[3].Value,inv)==pt.Radius,"Wrong radius in viewer title: "+title);
        var minimum=points.OrderBy(p=>p.Radius).First();
        Check(!expectMinimum || pt.Number==minimum.Number,"Default point is not the first printed minimum: "+title);
        observations.Add(new { operation, title, handle=window.ToInt64(), record=path,
            point=number, count=points.Count, raw_line=pt.Line, position_A=pt.X, radius_A=pt.Radius,
            type=pt.Kind, minimum_point=minimum.Number, at_printed_minimum=pt.Radius==minimum.Radius });
        Log("VIEW "+operation+" "+title+" raw line "+pt.Line+" x="+pt.X.ToString(inv));
        return pt;
    }

    static Rect Bounds(H h) {
        Rect r=new Rect();
        Check(Mine(h) && GetWindowRect(h,out r),"Window rectangle unavailable");
        return r;
    }
    static H Chart() {
        H resultPanel=GetParent(Find("3D view"));
        var box=Bounds(resultPanel);
        // The chart is the only direct child occupying most of the result panel.
        return Windows(resultPanel).Single(h=> {
            if(GetParent(h)!=resultPanel) return false;
            var r=Bounds(h);
            return r.right-r.left>(box.right-box.left)*0.70 && r.bottom-r.top>(box.bottom-box.top)*0.45;
        });
    }
    static void PressCurve(double fraction,bool hover=false) {
        H chart=Chart();
        Rect r;
        Check(GetClientRect(chart,out r),"Cannot read chart size");
        int x=(int)Math.Round(r.right*fraction), y=r.bottom/2;
        H existing=FindViewer();
        if(existing!=Zero) {
            // Keep this one test process's owned window clear of the chart for hit testing.
            var v=Bounds(existing);
            Check(SetWindowPos(existing,Zero,Bounds(chart).left-(v.right-v.left)-8,v.top,0,0,0x15),
                  "Cannot uncover the test chart");
        }
        Log((hover ? "hover" : "click")+" curve client "+r.right+" x "+r.bottom+" point "+x+","+y);
        H xy=(H)((y<<16)|(x&0xffff));
        if(hover) {
            Check(Mine(chart) && PostMessage(chart,0x200,Zero,xy),"Chart rejected mouse movement");
            return;
        }
        // Send a click directly to the chart. Do not use the cursor or simulate hover first.
        Check(Mine(chart) && PostMessage(chart,0x201,(H)1,xy) && PostMessage(chart,0x202,Zero,xy),
            "Chart rejected mouse button messages");
    }
    static void CloseViewer() {
        H view=FindViewer();
        Check(Mine(view) && view!=main && PostMessage(view,0x10,Zero,Zero),"Cannot close viewer");
        Until(()=>!Mine(view) && FindViewer()==Zero,"viewer close");
        Check(Mine(main) && IsWindowEnabled(main),"Main window unavailable after viewer closed");
    }

    static void Linkage() {
        var completed=Records().Where(p=>StatusOf(p)=="succeeded").ToArray();
        string one=completed.Single(p=>OriginOf(p)==Path.Combine(folder,"1GRM.pdb"));
        string two=completed.Single(p=>OriginOf(p)==Path.Combine(folder,"1GRM.cif"));
        var batch=completed.Where(p=>Read(p)["batch_id"].Equals(Read(one)["batch_id"]))
            .OrderBy(p=>p,StringComparer.Ordinal).ToArray();
        int a=Array.IndexOf(batch,one), b=Array.IndexOf(batch,two);
        Check(batch.Length==3 && a>=0 && b>=0,"Expected mixed PDB/CIF results");
        string index=Path.Combine(Directory.GetParent(one).Parent.Parent.FullName,"batch.json");
        var baseline=Directory.GetFiles(output,"*",SearchOption.AllDirectories)
            .ToDictionary(p=>p,p=>Digest(p));
        Launch();
        SetOutput();
        CheckLanguage(false);
        Check(!Enabled("3D 联动") && FindViewer()==Zero,"Viewer active without a selection");
        Pick("打开已有结果",index);
        Until(()=>Count()==batch.Length && Enabled("载入示例") && Enabled("3D 联动"),"3D button");
        Choose(a);
        CheckVisibleResult(one,false);
        Shot("13-main-zh");
        Click("3D 联动");
        Observe("open-button",one,Zero,true);
        H view=FindViewer();
        Choose(b);
        CheckVisibleResult(two,false);
        Observe("switch-file",two,view,true);
        Switch(true,two);
        Check(Enabled("3D view") && Selection()==b,"3D view missing after language switch");
        Observe("switch-language",two,view,true);
        Click("Load example");
        Until(()=>Count()==batch.Length+1 && Selection()==batch.Length && Text(view)=="PoreLink 3D","clear viewer");
        Check(FindViewer()==view && !Enabled("3D view") && !Enabled("Save PNG") && !Enabled("Save TSV"),
            "Stale result after selecting a queued file");
        Log("Unsubmitted row has no previous title or exports");
        Click("Remove");
        Until(()=>Count()==batch.Length && Enabled("3D view"),"remove unsubmitted example");
        Choose(b);
        Observe("return-to-cif",two,view,true);
        CloseViewer();
        CheckVisibleResult(two,true);
        Check(Count()==batch.Length && Selection()==b,"Closing viewer changed selection");
        Shot("14-main-en");
        Click("3D view");
        Observe("open-button-en",two,Zero,true);
        CloseViewer();
        Thread.Sleep(250);
        PressCurve(0.37);
        var left=Observe("click-left-position",two,Zero,false);
        view=FindViewer();
        PressCurve(0.66);
        var right=Observe("click-right-position",two,view,false,left.Number);
        Check(right.Number>left.Number && right.X>left.X,"Point selection did not advance along the curve");
        Shot("15-linked-main");
        PressCurve(0.49,true);
        var middle=Observe("hover-centre",two,view,false,right.Number);
        Check(left.X<middle.X && middle.X<right.X,"Hover did not select an intermediate point");
        H chart=Chart();
        Check(Mine(chart) && PostMessage(chart,0x2a3,Zero,Zero),"Chart rejected mouse leave");
        CloseViewer();
        Check(Count()==batch.Length && Selection()==b && Text(OutputField)==output &&
              Enabled("3D view") && Enabled("Export all") && Enabled("Retry"),"State lost after viewer close");
        CheckVisibleResult(two,true);
        Shot("16-after-close");
        SaveBoth(two,true,"After 3D");
        Choose(a);
        CheckVisibleResult(one,true);
        Choose(b);
        CheckVisibleResult(two,true);
        CloseApp();
        Check(baseline.Count==Directory.GetFiles(output,"*",SearchOption.AllDirectories).Length &&
            baseline.All(pair=>File.Exists(pair.Key) && Digest(pair.Key)==pair.Value),
            "Viewer changed the output directory");
        File.WriteAllText(Path.Combine(folder,"linkage.json"),json.Serialize(new {
            schema=1, exe_sha256=Digest(exe), observations, chosen_row=b+1,
            baseline_files_unchanged=baseline.Count, baseline_sha256=baseline, reopened_batch=index,
            non_modal=true, unsubmitted_cleared=true, state_preserved=true, verified_exports_after_close=true,
            scope="WinForms entry points and viewer titles only"
        })+"\n",new UTF8Encoding(false));
    }

    public static int Run03(string[] args) {
        exe=args[0]; folder=args[1]; output=Path.Combine(folder,"中文 结果");
        Directory.CreateDirectory(output);
        SetProcessDPIAware();
        try {
            Launch();
            Bilingual(args[2]);
            Log("Legacy desktop regression complete");
            Linkage();
            Log("3D entry, file change, point selection and return verified");
            return 0;
        } catch(Exception ex) {
            Log(ex.ToString());
            if(Mine(main)) {
                foreach(H w in Windows(Zero)) {
                    Log("window "+Class(w)+" "+Text(w));
                    if(Text(w).StartsWith("PoreLink 3D"))
                        foreach(H c in Windows(w).Where(c=>Class(c).StartsWith("WindowsForms10.STATIC")))
                            Log("viewer notice "+Text(c));
                }
                foreach(H w in Windows(main)) Log(Class(w)+" "+Text(w));
            }
            return 1;
        } finally { Finish(); }
    }
}
