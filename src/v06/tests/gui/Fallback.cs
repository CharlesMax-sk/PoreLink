using System;
using System.IO;
using System.Linq;

// Only the test copy is incomplete. A simulated missing runtime is scoped to the test process.
internal static partial class GuiCheck
{
    public static int Fallback(string[] args) {
        exe=args[0]; folder=args[1]; output=Path.Combine(folder,"results");
        Directory.CreateDirectory(output);
        SetProcessDPIAware();
        try {
            Launch();
            SetOutput();
            Click("载入示例");
            Until(()=>Count()==1 && Enabled("开始计算"),"first pending");
            Click("开始计算");
            Until(()=>Enabled("3D 联动") && Enabled("另存 PNG") && Enabled("重试此项"),"first result");
            Check(Records().Length==1 && (string)Read(Records()[0])["status"]=="succeeded","first");
            Click("3D 联动");
            if(args[2]=="dll") {
                Until(()=>Windows(main).Any(w=>Text(w).StartsWith("三维窗口不可用")),"DLL notice");
                Check(FindViewer()==Zero,"Viewer window opened");
                Shot("missing-component");
            } else {
                Until(()=>FindViewer()!=Zero && Windows(FindViewer()).Any(w=>Text(w).StartsWith("无法启动三维视图")),"runtime notice");
                Log(String.Join(" ",Windows(FindViewer()).Where(w=>Text(w).StartsWith("无法启动三维视图")).Select(w=>Text(w))));
                CloseViewer();
            }
            SaveBoth(Records()[0],false,"No 3D");
            Click("载入示例");
            Until(()=>Count()==2 && Enabled("开始计算"),"second pending");
            Click("开始计算");
            Until(()=>Records().Length==2 && Enabled("另存 PNG") && Enabled("重试此项"),"second done");
            Check(Records().All(p=>(string)Read(p)["status"]=="succeeded"),"both results");
            Click("全选对比");
            Until(()=>Enabled("3D 叠加"),"Compare when 3D missing");
            Click("3D 叠加");
            if(args[2]=="dll") {
                Until(()=>HasText("无法显示三维叠加"),"Overlay missing DLL notice");
                Check(FindViewer()==Zero,"Overlay opened");
            } else {
                Until(()=>FindViewer()!=Zero && Windows(FindViewer()).Any(w=>Text(w).StartsWith("无法启动三维视图")),"Overlay runtime notice");
                CloseViewer();
            }
            string path=Path.Combine(folder,"without-3d.tsv");
            Pick("另存 TSV",path);
            Until(()=>File.Exists(path)&&Enabled("另存 PNG"),"Comparison export");
            Check(File.ReadLines(path).Count()==1+Records().Sum(p=>File.ReadLines(Sibling(p,"profile.tsv")).Count()-1),"Missing points");
            Log("PASS "+args[2]+" missing. All comparison rows exported.");
            CloseApp();
            Log("PASS "+args[2]+" missing. Saved and ran again.");
            return 0;
        } catch(Exception e) {
            Log(e.ToString());
            if (Mine(main)) foreach(var w in Windows(main)) Log(Text(w));
            return 1;
        } finally { Finish(); }
    }
}
internal static class FallbackDriver
{
    public static int Main(string[] args) { return GuiCheck.Fallback(args); }
}
