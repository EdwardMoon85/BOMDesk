using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CertDesk.Client;

// Headless, generated repository only. No actual or simulated company transport,
// visible modal, native input, file picker, or user database/settings.
public class SampleFreshnessFake : DispatchProxy
{
    public const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    public const string Other = "a1111111111111111111111111111111";
    public const string Root = "a2222222222222222222222222222222";
    public const string Head = "a3333333333333333333333333333333";
    public const string Created = "a4444444444444444444444444444444";
    public string SampleName = "", ExpectedCsvSha = "", NextProjects = "";
    public bool HasExisting, HasCreated, FailAfterWriteOnce, ExactImportPayload;
    public readonly List<string> Calls = [];
    public int Imports;

    private static Type T(string n) => typeof(BomDeskWindow).Assembly.GetType("CertDesk.Client." + n, true)!;
    private static object C(string n, params object?[] args) => Activator.CreateInstance(T(n), F, null, args, null)!;
    private static Array A(string n, params object?[] items)
    {
        var a = Array.CreateInstance(T(n), items.Length);
        for (int i=0; i<items.Length; i++) a.SetValue(items[i], i);
        return a;
    }
    private object Project(string id, string name, int revision) => C("DeskProject", id, name, revision, 1);
    private Array CurrentProjects()
    {
        var other = Project(Other, "Fictional unrelated BOM", 1);
        if (HasExisting) return A("DeskProject", other, Project(Head, SampleName, 2));
        if (HasCreated) return A("DeskProject", other, Project(Created, SampleName, 1));
        return A("DeskProject", other);
    }
    private object Snapshot(string id)
    {
        string family = id==Head ? Root : id;
        int revision = id==Head ? 2 : 1;
        string title = id==Other ? "Fictional unrelated BOM" : SampleName;
        var history = id==Head
            ? A("DeskHistory", C("DeskHistory", Root, title, 1, "", "", "2001-01-01"),
                C("DeskHistory", Head, title, 2, Root, "Fictional revision", "2001-01-02"))
            : A("DeskHistory", C("DeskHistory", id, title, revision, "", "", "2001-01-01"));
        var row = C("DeskRow", "fictional-row", id==Other?"P-OTHER":"P-SAMPLE",
            "Fictional part", "", "", "구매품", "", "", "1", "EA", "", 1L);
        return C("DeskSnapshot", id, title, family, revision, 1L, false, history, A("DeskRow", row));
    }
    private static object FromResult(Type type, object? value)
        => typeof(Task).GetMethods().Single(m=>m.Name=="FromResult"&&m.IsGenericMethod)
            .MakeGenericMethod(type).Invoke(null,new object?[]{value})!;
    private static object Failed(Type type)
        => typeof(Task).GetMethods().Single(m=>m.Name=="FromException"&&m.IsGenericMethod)
            .MakeGenericMethod(type).Invoke(null,new object[]{new IOException("Synthetic project-list read failure.")})!;
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method==null || method.Name=="Dispose") return null;
        Calls.Add(method.Name);
        Type resultType = method.ReturnType.GenericTypeArguments[0];
        switch(method.Name)
        {
            case "Projects":
                string mode=NextProjects; NextProjects="";
                if (mode=="io" || (FailAfterWriteOnce&&HasCreated))
                {
                    if (HasCreated) FailAfterWriteOnce=false;
                    return Failed(resultType);
                }
                var list=CurrentProjects();
                object? response=mode switch {
                    "null-array"=>null,
                    "null-item"=>A("DeskProject",list.GetValue(0),null),
                    "null-name"=>A("DeskProject",list.GetValue(0),C("DeskProject",Head,null,1,1)),
                    "blank-id"=>A("DeskProject",list.GetValue(0),C("DeskProject","",SampleName,1,1)),
                    "duplicate-match"=>A("DeskProject",list.GetValue(0),Project(Head,SampleName,2),Project(Head,SampleName,2)),
                    ""=>list,
                    _=>throw new InvalidOperationException("Unexpected synthetic list mode.")
                };
                return FromResult(resultType,response);
            case "Import":
                Imports++;
                string csv=args![1] as string ?? "";
                ExactImportPayload=Equals(args[0],SampleName)&&
                    string.Equals(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(csv))),ExpectedCsvSha,StringComparison.OrdinalIgnoreCase);
                if (!ExactImportPayload || HasExisting || HasCreated)
                    throw new InvalidOperationException("Unexpected synthetic sample import.");
                HasCreated=true;
                return FromResult(resultType,C("ImportOutcome",Created,true,""));
            case "Snapshot":
                string id=(string)args![0]!;
                if (id!=Other && id!=Head && id!=Created)
                    throw new InvalidOperationException("Unexpected synthetic snapshot identity.");
                return FromResult(resultType,Snapshot(id));
            default:
                throw new InvalidOperationException("Unexpected synthetic sample repository call "+method.Name);
        }
    }
}

internal static class SampleFreshnessQa
{
    private static readonly Type WindowType=typeof(BomDeskWindow);
    private static Type T(string name)=>WindowType.Assembly.GetType("CertDesk.Client."+name,true)!;
    private static object? Field(object o,string n)=>o.GetType().GetField(n,SampleFreshnessFake.F)!.GetValue(o);
    private static object? Prop(object? o,string n)=>o?.GetType().GetProperty(n,SampleFreshnessFake.F)?.GetValue(o);
    private static string? Id(object? o)=>Prop(o,"Id") as string;
    private static object? Doc(Window w)=>Prop(w,"CurrentDoc");
    private static ListBox List(Window w)=>(ListBox)w.FindName("Projects");
    private static string?[] VisibleIds(Window w)=>List(w).Items.Cast<object>().Select(Id).ToArray();
    private static string? Notice(Window w)=>Field(w,"notice") as string;
    private static void Wait(Task task)
    {
        if(!task.IsCompleted)
        {
            var sw=Stopwatch.StartNew();
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
            timer.Tick+=(_,_)=>{if(task.IsCompleted||sw.Elapsed>TimeSpan.FromSeconds(15))frame.Continue=false;};
            timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
            if(!task.IsCompleted)throw new TimeoutException("Synthetic sample freshness fixture timed out.");
        }
        task.GetAwaiter().GetResult();
    }
    private static void Click(Window w,string name)
    {
        ((Button)w.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Wait((Task)Prop(w,"Last")!);
    }
    private static void LoadOther(Window w)=>Wait((Task)WindowType.GetMethod("LoadProjects",SampleFreshnessFake.F)!.Invoke(w,[SampleFreshnessFake.Other])!);
    private static (Window,SampleFreshnessFake) Make(bool english,bool existing=false,bool company=false)
    {
        var iface=T("IDeskRepository");var proxy=DispatchProxy.Create(iface,typeof(SampleFreshnessFake));
        var repo=(SampleFreshnessFake)proxy;
        // Expected product label and complete Windows UTF-8 CSV (CRLF) independently pinned from PR76 source.
        repo.SampleName=english?"Sample BOM · Assembly station":"비전 검사 스테이션 · 예시";
        repo.ExpectedCsvSha=english?"41278EC31191E9ADB18978734111C848C9A74DEA4FAE33193F08A64AFFD9CB9F":"E25F3A4709DB7B3F045DA5A47B1FC038EE2861481E3BC4123A6B6358B767078C";
        repo.HasExisting=existing;
        object? session=company?Activator.CreateInstance(T("DeskSession"),SampleFreshnessFake.F,null,["Fictional scope","fictional-account",true],null):null;
        var w=(Window)WindowType.GetConstructors(SampleFreshnessFake.F).Single(c=>c.GetParameters() is [{ParameterType:var t},_]&&t==iface).Invoke([proxy,session]);
        ((ComboBox)w.FindName("Lang")).SelectedIndex=english?1:0;
        if(!company)LoadOther(w);
        repo.Calls.Clear();
        return (w,repo);
    }
    private static bool PriorUnchanged(Window w,object? prior,string?[] ids)
    {
        var rows=(IList)Field(w,"rows")!;
        return ReferenceEquals(Doc(w),prior)&&Id(Doc(w))==SampleFreshnessFake.Other&&
           Id(List(w).SelectedItem)==SampleFreshnessFake.Other&&VisibleIds(w).SequenceEqual(ids)&&
           rows.Count==1&&Equals(Prop(rows[0],"Number"),"P-OTHER");
    }
    private static bool WaitsForExactCreated(Window w,string waitingText)
    {
        var ticket=Field(w,"savedReceipt");
        return Id(ticket)==SampleFreshnessFake.Created&&Equals(Prop(ticket,"Family"),SampleFreshnessFake.Created)&&
            Equals(Prop(ticket,"Revision"),1)&&Equals(Prop(ticket,"Notice"),"NewCreated")&&
            Notice(w)=="SavedWaiting"&&((TextBlock)w.FindName("Notice")).Text==waitingText&&!((Button)w.FindName("SampleBtn")).IsEnabled&&((Button)w.FindName("RefreshBtn")).IsEnabled;
    }
    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        const string variable="BOMDESK_REVIEW_SETTINGS";
        string? originalEnvironment=Environment.GetEnvironmentVariable(variable);
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(originalEnvironment)||
           !string.Equals(Path.GetFullPath(originalEnvironment),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated QA settings root is required.");
        string child=Path.Combine(freshSettingsRoot,"sample-freshness-headless-settings");
        if(File.Exists(child)||Directory.Exists(child))throw new IOException("Sample freshness fixture settings root is not fresh.");
        string originalLanguage=(string)T("UiText").GetProperty("Code",SampleFreshnessFake.F)!.GetValue(null)!;
        string originalTheme=(string)T("BomTheme").GetProperty("Current",SampleFreshnessFake.F)!.GetValue(null)!;
        string parentLanguage=Path.Combine(freshSettingsRoot,"language-v1.json"),parentTheme=Path.Combine(freshSettingsRoot,"theme-v1.json");
        byte[]? ReadPreference(string file)=>File.Exists(file)?File.ReadAllBytes(file):null;
        bool ExactPreference(byte[]? before,byte[]? after)=>before==null?after==null:after!=null&&before.SequenceEqual(after);
        byte[]? originalLanguageBytes=ReadPreference(parentLanguage),originalThemeBytes=ReadPreference(parentTheme);
        Directory.CreateDirectory(child);
        Environment.SetEnvironmentVariable(variable,child);
        try{
        foreach(bool english in new[]{true,false})
        {
            string lang=english?"EN":"KO";
            string unverified=english
                ?"The current sample BOM list could not be verified. Refresh and try again. No new BOM was created."
                :"현재 예제 BOM 목록을 확인하지 못했습니다. 새로고침한 후 다시 시도하세요. 새 BOM은 생성되지 않았습니다.";
            string unknown=english?"The action failed. Refresh and try again.":"처리하지 못했습니다. 새로고침 후 다시 시도하세요.";
            string changedList=english?"The sample BOM list changed. Refresh and try again. No new BOM was created.":"예제 BOM 목록이 변경되었습니다. 새로고침한 후 다시 시도하세요. 새 BOM은 생성되지 않았습니다.";
            string createdText=english?"BOM created.":"BOM을 등록했습니다.";
            string waitingText=english?"Saved, but the saved BOM is not available to display. Refresh to retry or choose another BOM from the list.":"저장은 완료됐지만 저장한 BOM을 아직 확인할 수 없습니다. 새로 고침으로 다시 확인하거나 목록에서 다른 BOM을 선택하세요.";
            foreach(string mode in new[]{"io","null-array","null-item","null-name","blank-id","duplicate-match"})
            {
                var(w,repo)=Make(english);
                try{
                    var prior=Doc(w);var ids=VisibleIds(w);repo.NextProjects=mode;Click(w,"SampleBtn");
                    string key=mode=="io"?"Unknown":"SampleListInvalid";
                    string text=mode=="io"?unknown:unverified;
                    check(repo.Calls.SequenceEqual(new[]{"Projects"})&&repo.Imports==0&&PriorUnchanged(w,prior,ids)&&
                        Notice(w)==key&&((TextBlock)w.FindName("Notice")).Text==text&&!w.IsVisible,
                        "sample freshness "+lang+" "+mode+": refused before import, exact prior view and intended notice");
                }finally{w.Close();}
            }
            {
                var(w,repo)=Make(english,existing:true);
                try{
                    var prior=Doc(w);var ids=VisibleIds(w);repo.HasExisting=false;Click(w,"SampleBtn");
                    check(repo.Calls.SequenceEqual(new[]{"Projects"})&&repo.Imports==0&&PriorUnchanged(w,prior,ids)&&
                        Notice(w)=="SampleListChanged"&&((TextBlock)w.FindName("Notice")).Text==changedList,
                        "sample freshness "+lang+": cached-positive fresh-zero refuses new creation and retains prior view");
                }finally{w.Close();}
            }
            {
                var(w,repo)=Make(english);
                try{
                    repo.HasExisting=true;Click(w,"SampleBtn");
                    check(repo.Calls.SequenceEqual(new[]{"Projects","Projects","Snapshot"})&&repo.Imports==0&&
                        Id(Doc(w))==SampleFreshnessFake.Head&&Equals(Prop(Doc(w),"Family"),SampleFreshnessFake.Root)&&Equals(Prop(Doc(w),"Revision"),2)&&
                        Id(List(w).SelectedItem)==SampleFreshnessFake.Head,
                        "sample freshness "+lang+": newly visible current single opens exact R2 after fresh list, not Import");
                }finally{w.Close();}
            }
            {
                var(w,repo)=Make(english);
                try{
                    Click(w,"SampleBtn");
                    check(repo.Calls.SequenceEqual(new[]{"Projects","Import","Projects","Snapshot"})&&repo.Imports==1&&repo.ExactImportPayload,
                        "sample freshness "+lang+": true fresh-zero reads before exact one 18-row sample Import");
                    check(Id(Doc(w))==SampleFreshnessFake.Created&&Id(List(w).SelectedItem)==SampleFreshnessFake.Created&&
                        Equals(Prop(Doc(w),"Family"),SampleFreshnessFake.Created)&&Equals(Prop(Doc(w),"Revision"),1)&&Field(w,"savedReceipt")==null&&Notice(w)=="NewCreated"&&((TextBlock)w.FindName("Notice")).Text==createdText,
                        "sample freshness "+lang+": true zero exact created R1 receipt readback completes");
                }finally{w.Close();}
            }
            {
                var(w,repo)=Make(english);
                try{
                    repo.FailAfterWriteOnce=true;Click(w,"SampleBtn");var ticket=Field(w,"savedReceipt");
                    check(repo.Calls.SequenceEqual(new[]{"Projects","Import","Projects"})&&repo.Imports==1&&repo.ExactImportPayload&&
                        Doc(w)==null&&VisibleIds(w).Length==0&&List(w).SelectedItem==null&&
                        ((IList)Field(w,"rows")!).Count==0&&WaitsForExactCreated(w,waitingText),
                        "sample freshness "+lang+": post-write failure retains exact pending sample receipt with no unrelated fallback view");
                    repo.Calls.Clear();Click(w,"SampleBtn");bool repeated=repo.Calls.Count==0&&ReferenceEquals(ticket,Field(w,"savedReceipt"));
                    Click(w,"RefreshBtn");
                    check(repeated&&repo.Calls.SequenceEqual(new[]{"Projects","Snapshot"})&&repo.Imports==1&&
                        Id(Doc(w))==SampleFreshnessFake.Created&&Notice(w)=="NewCreated"&&((TextBlock)w.FindName("Notice")).Text==createdText&&Field(w,"savedReceipt")==null,
                        "sample freshness "+lang+": pending repeat no calls and Refresh exact receipt without another write");
                }finally{w.Close();}
            }
            {
                var(w,repo)=Make(english,company:true);
                try{
                    bool hidden=((Button)w.FindName("SampleBtn")).Visibility==Visibility.Collapsed;
                    Click(w,"SampleBtn");
                    check(hidden&&repo.Calls.Count==0&&repo.Imports==0&&!w.IsVisible,
                        "sample freshness "+lang+": company sample guard blocks all repository calls");
                }finally{w.Close();}
            }
        }
        }finally{
            Environment.SetEnvironmentVariable(variable,originalEnvironment);
            T("UiText").GetMethod("Apply",SampleFreshnessFake.F)!.Invoke(null,[originalLanguage,false]);
            T("BomTheme").GetMethod("Apply",SampleFreshnessFake.F)!.Invoke(null,[originalTheme,false]);
            if(!Equals(Environment.GetEnvironmentVariable(variable),originalEnvironment)||
               !Equals(T("UiText").GetProperty("Code",SampleFreshnessFake.F)!.GetValue(null),originalLanguage)||
               !Equals(T("BomTheme").GetProperty("Current",SampleFreshnessFake.F)!.GetValue(null),originalTheme)||
               !ExactPreference(originalLanguageBytes,ReadPreference(parentLanguage))||
               !ExactPreference(originalThemeBytes,ReadPreference(parentTheme)))
                throw new InvalidOperationException("Parent generated QA preferences or resource state changed.");
        }
    }
}
