// Exercise the unmodified packaged executable on a private Windows desktop.
using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using H=System.IntPtr;

internal static partial class GuiCheck
{
    static void HitRow(int index, bool swatch) {
        H q=Queue(); int h=Send(q,0x1a1,0,0); Rect r=new Rect();
        Check(h>0 && GetClientRect(q,out r),"Queue geometry");
        int top=Send(q,0x18e,0,0);
        int x=swatch ? r.right-h : h/3, y=(index-top)*h+(swatch ? h*2/3 : h/2);
        Check(y>=0 && y<r.bottom,"Requested row not visible");
        H p=(H)((y<<16)|x);
        Log((swatch?"swatch ":"tick ")+index+" at "+x+","+y);
        Check(PostMessage(q,0x201,(H)1,p)&&PostMessage(q,0x202,Zero,p),"Row click");
        Thread.Sleep(220);
    }
    static void Recolour(int index) {
        HitRow(index,true);
        H dlg=Zero;
        Until(()=> (dlg=Windows(Zero).FirstOrDefault(w=>Class(w)=="#32770"))!=Zero,"Colour picker",4500);
        Thread.Sleep(180);
        var controls=Windows(dlg);
        Log("Colour dialog "+String.Join(" | ",controls.Select(w=>GetDlgCtrlID(w)+"="+Text(w))));
        // Standard Windows colour dialogue RGB fields.
        int[] rgb={0,143,123};
        for(int i=0;i<3;i++) Set(controls.Single(w=>GetDlgCtrlID(w)==706+i),rgb[i].ToString());
        H ok=controls.Single(w=>Class(w)=="Button" && GetDlgCtrlID(w)==1);
        Check(PostMessage(ok,0xf5,Zero,Zero),"Colour accepted");
        Until(()=>!Mine(dlg)||!IsWindowVisible(dlg),"Colour picker close");
        Verified("Windows colour picker");
    }
    static void SaveSet(string ext,string name,bool en) {
        string file=Path.Combine(folder,name+"."+ext);
        Pick((en?"Save ":"另存 ")+ext.ToUpperInvariant(),file);
        Until(()=>File.Exists(file) && HasText(file),"Save "+file);
    }
    static void ReadTable(string file,string[] selected,string[] colours) {
        var lines=File.ReadAllLines(Path.Combine(folder,file+".tsv"));
        int k=1;
        foreach(var path in selected) {
            int i=Array.IndexOf(selected,path);
            var r=Read(path);
            string prefix=(Array.IndexOf(Records(),path)+1)+"\t"+Path.GetFileName(OriginOf(path))+"\t"+colours[i]+"\t"+r["run_id"]+"\t"+r["attempt_id"]+"\t";
            foreach(var line in File.ReadLines(Sibling(path,"profile.tsv")).Skip(1)) {
                Check(lines[k]==prefix+line,"Line "+k+" differs, expected "+prefix+line+" actual "+lines[k]);
                k++;
            }
        }
        Check(lines.Length==k,"Unexpected lines");
        Verified(file+" exact "+(k-1)+" rows, colours, names and IDs");
    }
    static void WaitOverlay(int count) {
        Until(()=>FindViewer()!=Zero && Text(FindViewer()).EndsWith("  "+count) &&
            !Windows(FindViewer()).Any(h=>Class(h).StartsWith("WindowsForms10.STATIC")&& Text(h).Length>0),
            "Show "+count+" structures",45000);
    }
    static void RunComparison(string input,string legacy) {
        Launch();
        SetOutput();
        bool sample = File.Exists(Path.Combine(input,"1grm_single.pdb"));
        string left = Path.Combine(folder,sample ? "1grm-A.pdb" : "4DW0.pdb");
        string right = Path.Combine(folder,sample ? "1grm-B.cif" : "4DW1.cif");
        File.Copy(Path.Combine(input,sample ? "1grm_single.pdb" : @"4DW0\input.pdb"),left);
        File.Copy(Path.Combine(input,sample ? "1grm_single.cif" : @"4DW1\input.cif"),right);
        string copy = Path.Combine(Directory.CreateDirectory(Path.Combine(folder,"同名")).FullName,Path.GetFileName(left));
        File.Copy(left,copy);
        Pick("＋","\""+left+"\" \""+right+"\"");
        Until(()=>Count()==2,"Two inputs");
        Pick("＋",copy);
        Until(()=>Count()==3,"Third input");
        Click("计算参数");
        Until(()=>Fields().Length==6,"Settings");
        var fields=Fields();
        if (sample) { Set(fields[3],"5"); Set(fields[4],"1993"); }
        else { Set(fields[0],"0 0 0"); Set(fields[1],"0 0 1"); Set(fields[2],"0.25"); Set(fields[3],"15"); Set(fields[4],"31415"); }
        Click("收起参数");
        Until(()=>Fields().Length==0,"Settings collapsed");
        Click("开始计算");
        Until(()=>Records().Length==3 && Enabled("重试此项") && Enabled("全选对比") && Enabled("载入示例"),"Three jobs",65000);
        string[] records=Records();
        Check(records.All(p=>StatusOf(p)=="succeeded"),"Calculation");
        var before=Directory.GetFiles(output,"*",SearchOption.AllDirectories).ToDictionary(p=>p,Digest);
        Verified("Mixed PDB/CIF queue with repeated PDB filename");
        Shot("single");
        HitRow(0,false);
        Until(()=>Enabled("退出对比") && !Enabled("3D 叠加") && HasText("再勾选"),"First tick",3500);
        HitRow(1,false);
        Until(()=>Enabled("3D 叠加") && HasText("孔径对比  ·  2"),"Two ticks",3500);
        Verified("Tick two rows and enter comparison");
        Shot("two");
        Click("3D 叠加");
        WaitOverlay(2);
        var view=FindViewer();
        Verified("Open two actual models");
        Recolour(1);
        WaitOverlay(2);
        Shot("recoloured");
        SaveSet("png","comparison",false);
        SaveSet("tsv","comparison",false);
        ReadTable("comparison",records.Take(2).ToArray(),new[]{"#2067DB","#008F7B"});
        Click("English");
        Until(()=>Enabled("3D overlay") && HasText("Compare  ·  2") && Text(view).Contains("Structure overlay"),"Bilingual overlay");
        Shot("english");
        Click("Compare all");
        WaitOverlay(3);
        Check(FindViewer()==view,"Replaced overlay window");
        SaveSet("tsv","all",true);
        SaveSet("png","all",true);
        ReadTable("all",records,new[]{"#2067DB","#008F7B","#DD5123"});
        Shot("all-screen");
        HitRow(0,false);
        WaitOverlay(2);
        SaveSet("tsv","subset",true);
        ReadTable("subset",records.Skip(1).ToArray(),new[]{"#008F7B","#DD5123"});
        HitRow(1,false);
        Until(()=>FindViewer()==Zero && HasText("Compare  ·  1"),"Close stale overlay");
        HitRow(1,false);
        Click("End comparison");
        Until(()=>Enabled("3D view") && HasText("Pore radius profile"),"Back to single");
        Verified("Uncheck, live overlay, single view");
        Click("Load example");
        Until(()=>Count()==4 && Enabled("Start"),"Add pending");
        Click("Compare all");
        Until(()=>HasText("Compare  ·  3"),"Exclude pending");
        Check(!Enabled("Retry"),"Pending row should not be retryable");
        Shot("pending");
        Click("Remove");
        Until(()=>Count()==3,"Remove pending");
        Choose(0);
        Click("Remove");
        Until(()=>Count()==2 && HasText("Compare  ·  2"),"Remove checked");
        Shot("removed");
        Click("Clear ticks");
        Until(()=>Enabled("3D view"),"Clear ticks");
        Verified("Select successes only, remove pending and included entries, clear");
        CloseApp();
        Launch();
        Pick("Open results",Directory.GetFiles(output,"batch.json",SearchOption.AllDirectories).Single());
        Until(()=>Count()==3 && Enabled("Compare all"),"Load archived batch");
        Click("Compare all");
        Until(()=>Enabled("3D overlay"),"Reopened comparison");
        Click("3D overlay");
        WaitOverlay(3);
        CloseViewer();
        CloseApp();
        Check(before.Count==Directory.GetFiles(output,"*",SearchOption.AllDirectories).Length && before.All(p=>Digest(p.Key)==p.Value),"Comparison changed results");
        Verified("Reopen, 3D and close. "+before.Count+" archived files unchanged");
        if(!String.IsNullOrEmpty(legacy)) {
            Launch();
            Pick("Open results",legacy);
            Until(()=>Count()==2 && Enabled("Compare all"),"Open 0.5.1 batch");
            Click("Compare all");
            Until(()=>Enabled("3D overlay"),"Legacy comparison");
            Click("3D overlay");
            WaitOverlay(2);
            SaveSet("tsv","legacy",true);
            Check(File.ReadLines(Path.Combine(folder,"legacy.tsv")).Count()==(sample ? 563 : 1975),"Legacy row count");
            CloseViewer();
            CloseApp();
            Verified("Released 0.5.1 results, chart, 3D and TSV");
        }
        File.WriteAllText(Path.Combine(folder,"compare.json"),json.Serialize(new {tests=Passed,records,exe_sha256=Digest(exe),unchanged=before.Count})+"\n");
    }
    public static int CompareRun(string[] args) {
        exe=args[0]; folder=args[1]; output=Directory.CreateDirectory(Path.Combine(folder,"结果")).FullName;
        SetProcessDPIAware();
        try { RunComparison(args[2],args.Length>3 ? args[3] : null); return 0; }
        catch(Exception ex) {
            Log(ex.ToString());
            if(Mine(main)) {
                foreach(var w in Windows(Zero)) Log("Window "+Class(w)+" "+Text(w)+" "+String.Join(" | ",Windows(w).Select(Text)));
                try { Shot("failed"); } catch(Exception) {}
            }
            return 1;
        }
        finally { Finish(); }
    }
}
internal static class CompareDriver { static int Main(string[] args){ return GuiCheck.CompareRun(args); } }
