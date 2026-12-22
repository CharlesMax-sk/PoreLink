// PoreLink 0.2.x tests. The same external driver operates the actual package.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using H = System.IntPtr;

internal static partial class GuiCheck
{
    static string PdbFixture;
    static H OutputField;
    static readonly List<string> Passed = new List<string>();
    static string Preference { get { return Path.Combine(Path.GetDirectoryName(exe),"language.txt"); } }
    static string ReadSetting() {
        return File.Exists(Preference) ? File.ReadAllText(Preference).Trim() : "";
    }
    static string Digest(string path) {
        using (var algorithm=SHA256.Create())
        using (var input=File.OpenRead(path))
            return BitConverter.ToString(algorithm.ComputeHash(input)).Replace("-","").ToLowerInvariant();
    }
    static void Verified(string test) {
        Passed.Add(test);
        Log("PASS "+test);
    }
    static bool HasText(string text) {
        return Windows(main).Any(w=>Text(w).Contains(text));
    }
    static string StatusOf(string record) { return (string)Read(record)["status"]; }
    static string OriginOf(string record) { return (string)Read(record)["source_path"]; }
    static string Sibling(string record,string name) {
        return Path.Combine(Path.GetDirectoryName(record),name);
    }
    static int Selection() { return Count()==0 ? -1 : Send(Queue(),0x188,0,0); }
    static void SetOutput() {
        OutputField=Windows(main).Single(h=>Class(h).StartsWith("WindowsForms10.EDIT"));
        Set(OutputField,output);
    }
    static H[] Fields() {
        return Windows(main).Where(h=>Class(h).StartsWith("WindowsForms10.EDIT") && h!=OutputField)
            .OrderBy(ScreenY).ThenBy(ScreenX).ToArray();
    }
    static void CheckLanguage(bool english) {
        var expected = english
            ? new[]{"中文","Load example","Settings","Open results","Save PNG","Save TSV","Export all",
                "Start","Stop queue","Retry","Remove"}
            : new[]{"English","载入示例","打开已有结果","另存 PNG","另存 TSV","批量另存",
                "开始计算","停止队列","重试此项","移出列表"};
        foreach (var s in expected) Check(Find(s)!=Zero,"Missing localised control "+s);
        Check(Text(main).Contains(english ? "Pore radius analysis" : "孔道半径分析"),"Wrong title");
        Check(HasText(english ? "File queue" : "文件队列"),"Wrong queue label");
    }
    static void Switch(bool english,string result=null) {
        string target=english ? "en" : "zh";
        int count=Count(), selected=Selection();
        string[] values=Fields().Select(Text).ToArray();
        string[] before=Records().Select(Digest).ToArray();
        Click(english ? "English":"中文");
        Until(()=>Enabled(english ? "Load example" : "载入示例") && ReadSetting()==target,"switch "+target);
        CheckLanguage(english);
        Check(count==Count() && selected==Selection(),"Language switch changed queue");
        Check(values.SequenceEqual(Fields().Select(Text)) && Text(OutputField)==output,"Settings lost on switch");
        Check(before.SequenceEqual(Records().Select(Digest)),"Language switch wrote or lost records");
        if(result!=null) CheckVisibleResult(result,english);
        Verified("switch "+target+", rows "+count+", selected "+selected+", settings and records intact");
    }
    static void CheckVisibleResult(string record,bool english) {
        var stored=Read(record);
        var profile=Read(Sibling(record,"profile.json"));
        Check(Enabled(english ? "Save PNG" : "另存 PNG") && Enabled(english ? "Save TSV" : "另存 TSV"),
            "Selected result lost its exports");
        Check(HasText(stored["actual_seed"].ToString()) && HasText(profile["raw_row_count"].ToString()),
            "Wrong seed or point count in view");
    }
    static IEnumerable<decimal> Coordinates(string file) {
        foreach(string line in File.ReadLines(file)) {
            if(!line.StartsWith("ATOM  ") && !line.StartsWith("HETATM")) continue;
            for(int i=30;i<=46;i+=8) yield return Decimal.Parse(line.Substring(i,8),CultureInfo.InvariantCulture);
        }
    }
    static void CheckResult(string record) {
        var stored=Read(record);
        string source=OriginOf(record), consumed=Sibling(record,"input.pdb");
        bool cif=!source.EndsWith(".pdb",StringComparison.OrdinalIgnoreCase);
        Check(StatusOf(record)=="succeeded" && (bool)stored["normal_completion"] &&
              (int)stored["exit_code"]==0,"Incomplete result "+record);
        Check(((string)stored["control"]).Contains("ENDRAD 5"),"Requested parameter absent");
        Check((string)stored["input_sha256"]==Digest(consumed) && (string)stored["source_sha256"]==Digest(source),
              "Source or engine input identity mismatch");
        if(cif) {
            Check(stored["conversion"]!=null,"Missing conversion record");
            var xyz=Coordinates(consumed).ToArray();
            Check(xyz.Length==3*272 && xyz.SequenceEqual(Coordinates(PdbFixture)),
                "Unexpected coordinate count, order or values in converted CIF");
        } else Check(Digest(source)==Digest(consumed),"PDB copy changed");
        Check((int)Read(Sibling(record,"profile.json"))["raw_row_count"]>0 &&
              File.Exists(Sibling(record,"profile.png")) && File.Exists(Sibling(record,"profile.tsv")),
              "Missing result data");
        Log("result "+source+" "+stored["source_format"]+" "+stored["actual_seed"]+" "+record);
    }
    static string[] StartNew(bool english,int total,int previous) {
        var old=Records();
        Check(old.Length==previous,"Unexpected attempt count");
        Click(english ? "Start":"开始计算");
        Until(()=>Records().Length==total && Enabled(english ? "Load example":"载入示例"),"run completion",40000);
        var current=Records().Except(old).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
        foreach(string p in current) CheckResult(p);
        return current;
    }
    static void SaveBoth(string record,bool english,string prefix) {
        foreach(string ext in new[]{"png","tsv"}) {
            string file=Path.Combine(folder,prefix+"."+ext);
            Pick((english ? "Save ":"另存 ")+ext.ToUpperInvariant(),file);
            Until(()=>File.Exists(file),"save "+ext);
            Check(Digest(file)==Digest(Sibling(record,"profile."+ext)),"Saved bytes differ");
        }
        Verified("save PNG and TSV "+prefix);
    }
    static void ExportBatch(List<string> items) {
        Click("Export all");
        H dialog=Zero, accept=Zero;
        Until(()=> (dialog=Windows(Zero).FirstOrDefault(h=>Class(h)=="#32770"))!=Zero,"folder picker");
        // The app has already selected the dedicated output folder. No global keystrokes.
        Until(()=> (accept=Windows(dialog).FirstOrDefault(w=>Class(w)=="Button" &&
             GetDlgCtrlID(w)==1 && IsWindowEnabled(w)))!=Zero,"folder picker accept");
        Thread.Sleep(400);
        Check(Mine(accept) && PostMessage(accept,0xf5,Zero,Zero),"cannot accept output location");
        Until(()=>!Mine(dialog) || !IsWindowVisible(dialog),"folder picker close");
        Until(()=>HasText("Exported "+items.Count+" "), "batch export status");
        var dir=Directory.GetDirectories(output,"HOLE_export_*").Single();
        var pairs=Directory.GetFiles(dir).Where(f=>f.EndsWith(".png") || f.EndsWith(".tsv")).ToArray();
        Check(pairs.Length==2*items.Count,"Wrong export count");
        for(int i=0;i<items.Count;i++) {
            string prefix=(i+1).ToString("D3",CultureInfo.InvariantCulture)+"_";
            foreach(string ext in new[]{"png","tsv"}) {
                string file=pairs.Single(f=>Path.GetFileName(f).StartsWith(prefix) && f.EndsWith("."+ext));
                Check(Digest(file)==Digest(Sibling(items[i],"profile."+ext)),
                    "Export order or bytes differ "+file);
                Log("batch-output "+file+" from "+items[i]);
            }
        }
        Verified("batch save "+items.Count+" complete pairs, including same names, retry and reopened result");
    }
    static void CancelAndRetry(string cif,List<string> results) {
        string dir=Directory.CreateDirectory(Path.Combine(folder,"stop")).FullName;
        string a=Path.Combine(dir,"first.cif"), b=Path.Combine(dir,"retry.mmcif");
        File.Copy(cif,a); File.Copy(cif,b);
        Pick("＋","\""+a+"\" \""+b+"\"");
        Until(()=>Count()==6 && Enabled("Start"),"add cancellation pair");
        Click("Start");
        Until(()=> {
            if(!Enabled("Stop queue") || Records().Length!=6) return false;
            var states=Records().Select(StatusOf).ToList();
            return states.Contains("running") && states.Contains("queued");
        },"active job and waiting job");
        Click("Stop queue");
        Until(()=>Enabled("Load example") && Enabled("Retry"),"cancelled");
        var stopped=Records().Where(p=>StatusOf(p)=="cancelled").ToArray();
        Check(stopped.Length==2 && stopped.Any(p=>Read(p)["pid"]!=null) && stopped.Any(p=>Read(p)["pid"]==null),
            "Expected cancellation of the active and waiting jobs");
        Choose(5);
        Check(!Enabled("Save PNG") && !Enabled("Save TSV"),"Stale cancelled profile");
        Shot("08-cancelled-en");
        var prior=Records();
        Click("Retry");
        Until(()=>Count()==7 && Enabled("Load example") && Enabled("Save PNG"),"retry");
        string retry=Records().Except(prior).Single();
        var record=Read(retry);
        CheckResult(retry);
        Check(stopped.Any(p=>(string)Read(p)["attempt_id"]==(string)record["parent_attempt_id"] &&
            (string)Read(p)["run_id"]==(string)record["run_id"] && OriginOf(p)==OriginOf(retry)),
            "Wrong retry lineage");
        CheckVisibleResult(retry,true);
        results.Add(retry);
        Verified("cancel active and waiting items, retry original snapshot");
        Shot("09-retry-en");
    }
    static void CheckCitation(bool en) {
        H dialog=Zero;
        Click(en ? "Cite":"引用");
        Until(()=> (dialog=Windows(Zero).SingleOrDefault(w=>Text(w)==
            (en?"Citing PoreLink and HOLE":"引用 PoreLink 与 HOLE")))!=Zero, "Citation window");
        var captions = Windows(dialog).Select(Text).ToList();
        Check(captions.Any(t=>t.Contains("Cheng Ma, Zhejiang University")) &&
              captions.Any(t=>t.Contains("PoreLink") && t.Contains("0.6.0") &&
                  t.Contains("[computer software]") && t.Contains("https://doi.org/10.5281/zenodo.25518157") && !t.Contains("zenodo.25474633") &&
                  t.Contains("https://github.com/CharlesMax-sk/PoreLink") &&
                  t.Contains("81293-1") && t.Contains("00009-X")) &&
              captions.Contains(en?"GitHub repository":"GitHub 仓库") &&
              captions.Contains(en?"Copy citations":"复制引文"), "Cite authors and publications");
        Capture(en?"cite-en":"cite-zh",dialog);
        H close=Windows(dialog).Single(w=>Text(w)==(en?"Close":"关闭"));
        Check(PostMessage(close,0xf5,Zero,Zero), "Close citation");
        Until(()=>IsWindowEnabled(main),"Citation dialog still open");
        Verified("Citation window "+(en?"en":"zh"));
    }
    static void Bilingual(string cif) {
        PdbFixture=Path.Combine(Path.GetDirectoryName(exe),"examples","1grm_single.pdb");
        var results=new List<string>();
        SetOutput();
        if(Enabled("中文")) Switch(false);
        CheckLanguage(false);
        Click("载入示例");
        Until(()=>Count()==1 && Enabled("开始计算"),"example");
        Click("计算参数");
        Until(()=>Enabled("全部留空") && Fields().Length==6,"options");
        Set(Fields()[3],"5");
        Shot("01-options-zh");
        Switch(true);
        Check(Text(Fields()[3])=="5","ENDRAD lost");
        Shot("02-options-en");
        Click("Settings");
        Until(()=>Fields().Length==0,"collapse settings");
        string first=StartNew(true,1,0).Single();
        results.Add(first);
        CheckVisibleResult(first,true);
        Shot("03-result-en");
        CheckCitation(true);
        Switch(false,first);
        Shot("04-result-zh");
        CheckCitation(false);
        SaveBoth(first,false,"中文 结果副本");

        string same=Directory.CreateDirectory(Path.Combine(folder,"同名")).FullName;
        string pdb=Path.Combine(folder,"1GRM.pdb"), mm=Path.Combine(folder,"1GRM.cif");
        string second=Path.Combine(same,"1GRM.cif");
        File.Copy(PdbFixture,pdb); File.Copy(cif,mm); File.Copy(cif,second);
        Pick("＋","\""+pdb+"\" \""+mm+"\"");
        Until(()=>Count()==3 && Enabled("开始计算"),"mixed file selection");
        Pick("＋",second);
        Until(()=>Count()==4 && Enabled("开始计算"),"another file with identical name");
        Click("计算参数");
        Until(()=>Fields().Length==6,"expand settings");
        Check(Text(Fields()[3])=="5","Lost ENDRAD during calculation");
        Switch(true);
        Click("Settings");
        Until(()=>Fields().Length==0,"collapse");
        var mixed=StartNew(true,4,1);
        Check(new[]{pdb,mm,second}.All(s=>mixed.Count(p=>OriginOf(p)==s)==1),"Wrong batch membership");
        results.AddRange(mixed);
        Verified("mixed PDB and CIF selection, two distinct paths with identical names, 272 coordinates each");
        string selected=mixed.Single(p=>OriginOf(p)==mm);
        Choose(1+Array.IndexOf(mixed,selected));
        CheckVisibleResult(selected,true);
        Shot("05-cif-en");
        Switch(false,selected);
        Shot("06-cif-zh");
        Switch(true,selected);
        SaveBoth(selected,true,"English CIF");
        Shot("07-saved-en");
        CancelAndRetry(cif,results);
        Pick("Open results",selected);
        Until(()=>Count()==8 && Enabled("Save PNG") && Enabled("Load example"),"open CIF result");
        CheckVisibleResult(selected,true);
        results.Add(selected);
        ExportBatch(results);
        Shot("10-exported-en");
        string index=Path.Combine(Directory.GetParent(selected).Parent.Parent.FullName,"batch.json");
        CloseApp();
        Check(ReadSetting()=="en","Language preference not retained on close");
        Launch();
        CheckLanguage(true);
        SetOutput();
        Check(Count()==0,"Unexpected startup state");
        Pick("Open results",index);
        Until(()=>Count()==3 && Enabled("Save PNG") && Enabled("Load example"),"open mixed batch");
        Choose(Array.IndexOf(mixed,selected));
        CheckVisibleResult(selected,true);
        Shot("11-restart-en");
        Switch(false,selected);
        Shot("12-restart-zh");
        CloseApp();
        Check(ReadSetting()=="zh","Chinese preference lost on close");
        Verified("open CIF record, restart in English, reload mixed batch, switch to Chinese");
        File.WriteAllText(Path.Combine(folder,"checks.json"),json.Serialize(new {
            saved_application=Digest(exe), fixture=Digest(cif), tests=Passed,
            attempts=Records().Length, successful=Records().Count(p=>StatusOf(p)=="succeeded"),
            cancelled=Records().Count(p=>StatusOf(p)=="cancelled"), exported=results.Count
        })+"\n",new UTF8Encoding(false));
    }
}
