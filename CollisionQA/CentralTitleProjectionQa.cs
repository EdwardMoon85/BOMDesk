// Durable hidden central title projection and shared Fold contract. No visible window, popup, physical input, user DB or network.
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CertDesk.Client;

internal static class CentralTitleProjectionQa
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static readonly Type Win=typeof(BomDeskWindow);
    static Type T(string n)=>Win.Assembly.GetType("CertDesk.Client."+n,true)!;
    static object? Field(Window w,string n)=>Win.GetField(n,F)!.GetValue(w);
    static object? Prop(object? o,string n)=>o?.GetType().GetProperty(n,F)?.GetValue(o);
    static object? Doc(Window w)=>Prop(w,"CurrentDoc");
    static string? RootName(Window w)=>(Prop(Doc(w),"History") as Array)?.GetValue(0) is object h?Prop(h,"Name") as string:null;
    static TextBlock Title(Window w)=>(TextBlock)w.FindName("TitleText");
    static string Caption(string key)=>(string)T("UiText").GetMethod("Get",F)!.Invoke(null,[key])!;
    static object? Call(Window w,string n,params object?[] args)=>Win.GetMethod(n,F)!.Invoke(w,args);
    static void Load(Window w,string id)=>((Task)Call(w,"LoadProjects",id)!).GetAwaiter().GetResult();
    static bool ExactTitle(Window w,string shown)=>Title(w).Text==shown&&Title(w).TextWrapping==TextWrapping.NoWrap&&
        Title(w).TextTrimming==TextTrimming.CharacterEllipsis;
    static bool ExactTooltip(Window w,string raw)=>Title(w).ToolTip is ToolTip tip&&tip.Content is ScrollViewer scroll&&
        scroll.Content is TextBlock text&&text.Text==raw&&text.TextWrapping==TextWrapping.Wrap&&
        scroll.MaxWidth<=520&&scroll.MaxHeight<=250&&tip.MaxWidth<=560&&tip.MaxHeight<=300&&
        AutomationProperties.GetName(Title(w))==raw;
    static string AttachedOrDisplayedTitle(Window w)
    {
        string name=AutomationProperties.GetName(Title(w));
        return string.IsNullOrEmpty(name)?Title(w).Text:name;
    }
    static (Window,SampleFreshnessFake) Make(string lang,string legacy,bool fictionalSession)
    {
        var iface=T("IDeskRepository");
        var proxy=DispatchProxy.Create(iface,typeof(SampleFreshnessFake));var repo=(SampleFreshnessFake)proxy;
        repo.HasExisting=true;repo.SampleName=legacy;
        object? session=fictionalSession?Activator.CreateInstance(T("DeskSession"),F,null,["Fictional scope","fictional-account",true],null):null;
        var w=(Window)Win.GetConstructors(F).Single(c=>c.GetParameters() is [{ParameterType:var t},_]&&t==iface).Invoke([proxy,session]);
        ((ComboBox)w.FindName("Lang")).SelectedIndex=lang=="en"?1:0;
        repo.Calls.Clear();return(w,repo);
    }
    static void Cancel(Window w)
    {
        ((Button)w.FindName("CancelBtn")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ((Task)Prop(w,"Last")!).GetAwaiter().GetResult();
    }
    static void SafeClose(Window w)
    {
        // Only the synthetic hidden draft can be active. Never invoke the dirty Close confirmation.
        if(Equals(Field(w,"editing"),true))Cancel(w);
        if(Equals(Field(w,"editing"),true)||Equals(Field(w,"working"),true)||w.IsVisible)
            throw new InvalidOperationException("Hidden central-title QA did not settle; no Close dialog attempted.");
        w.Close();
    }
    static bool HelperExact()
    {
        var fold=Win.Assembly.GetType("CertDesk.Client.CompactTextPreview",false)?.GetMethod("Fold",F);
        (string? Raw,string Display)[] cases=[
            (null,""),("",""),("plain 한글 ↵ ☃\t ", "plain 한글 ↵ ☃\t "),
            ("A\r\nB","A ↵ B"),("A\rB","A ↵ B"),("A\nB","A ↵ B"),
            ("A\u0085B","A ↵ B"),("A\u2028B","A ↵ B"),("A\u2029B","A ↵ B"),
            ("A\vB","A ↵ B"),("A\fB","A ↵ B"),("A\r\r\nB","A ↵  ↵ B"),
            ("\r\nA\n"," ↵ A ↵ "),("A\n\rB","A ↵  ↵ B"),
            ("A ↵ B","A ↵ B"),("A\t B","A\t B"),("A\r"+"\nB","A ↵ B")];
        return fold!=null&&cases.All(x=>Equals(fold.Invoke(null,new object?[]{x.Raw}),x.Display));
    }
    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        const string variable="BOMDESK_REVIEW_SETTINGS";
        string? originalEnvironment=Environment.GetEnvironmentVariable(variable);
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(originalEnvironment)||
           !string.Equals(Path.GetFullPath(originalEnvironment),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated central-title QA settings root is required.");
        string child=Path.Combine(freshSettingsRoot,"central-title-projection-headless-settings");
        if(File.Exists(child)||Directory.Exists(child))throw new IOException("Central-title QA child root is not fresh.");
        var ui=T("UiText");var theme=T("BomTheme");
        string originalLanguage=(string)ui.GetProperty("Code",F)!.GetValue(null)!;
        string originalTheme=(string)theme.GetProperty("Current",F)!.GetValue(null)!;
        byte[]? Preference(string n){string path=Path.Combine(freshSettingsRoot,n);return File.Exists(path)?File.ReadAllBytes(path):null;}
        bool Exact(byte[]? a,byte[]? b)=>a==null?b==null:b!=null&&a.SequenceEqual(b);
        byte[]? beforeLanguage=Preference("language-v1.json"),beforeTheme=Preference("theme-v1.json");
        Directory.CreateDirectory(child);Environment.SetEnvironmentVariable(variable,child);
        try
        {
            check(HelperExact(),"central title shared Fold explicit null, ordinary, hard-break and adjacent literal contract");
            foreach(string lang in new[]{"en","ko"})
            {
                string label="central title "+lang;
                if(!(bool)ui.GetMethod("Apply",F)!.Invoke(null,[lang,true])!)
                    throw new IOException("Synthetic child locale setup failed.");
                string first=lang=="en"?"Fictional legacy BOM":"여러 줄 합성 BOM";
                string tail=new string('X',126)+"-END";
                string legacy=first+"\r\nB\rC\nD\u0085E\u2028F\u2029G\vH\f"+tail;
                string folded=first+" ↵ B ↵ C ↵ D ↵ E ↵ F ↵ G ↵ H ↵ "+tail;
                string draft="Fictional draft\r\n둘째 줄\u2028END",draftFolded="Fictional draft ↵ 둘째 줄 ↵ END";
                const string other="Fictional unrelated BOM";
                var(w,repo)=Make(lang,legacy,false);
                try
                {
                    check(Title(w).Text==Caption("Choose")&&Title(w).ToolTip==null&&Doc(w)==null,
                        label+" hidden empty workspace localized title without stale tooltip");
                    Load(w,SampleFreshnessFake.Head);
                    var head=Doc(w);
                    check(Equals(Prop(head,"Id"),SampleFreshnessFake.Head)&&Equals(Prop(head,"Family"),SampleFreshnessFake.Root)&&
                        Equals(Prop(head,"Revision"),2)&&RootName(w)==legacy&&repo.Calls.SequenceEqual(new[]{"Projects","Snapshot"}),
                        label+" exact saved R2 root title stays raw and read-only");
                    check(ExactTitle(w,folded),label+" hidden saved title folded preview only with NoWrap and ellipsis");
                    check(ExactTooltip(w,legacy),label+" hidden saved raw tooltip and attached accessibility text exact and bounded");
                    var originalTip=Title(w).ToolTip;int calls=repo.Calls.Count;
                    Call(w,"Update");Call(w,"Update");
                    check(originalTip!=null&&ReferenceEquals(originalTip,Title(w).ToolTip)&&ReferenceEquals(head,Doc(w))&&
                        RootName(w)==legacy&&repo.Calls.Count==calls,label+" same raw title repeated Update retains tooltip object and source");
                    Load(w,SampleFreshnessFake.Other);var otherTip=Title(w).ToolTip;
                    check(Equals(Prop(Doc(w),"Id"),SampleFreshnessFake.Other)&&RootName(w)==other&&ExactTitle(w,other)&&
                        otherTip!=null&&!ReferenceEquals(otherTip,originalTip)&&ExactTooltip(w,other),
                        label+" switching confirmed ordinary title replaces exact tooltip");
                    calls=repo.Calls.Count;
                    Call(w,"BeginNew",draft);
                    check(Equals(Field(w,"isNew"),true)&&Equals(Field(w,"newName"),draft)&&Doc(w)==null&&
                        ExactTitle(w,draftFolded)&&ExactTooltip(w,draft)&&repo.Calls.Count==calls,
                        label+" hidden direct new-draft title raw kept and preview folded without repository request");
                    Cancel(w);
                    check(Equals(Prop(Doc(w),"Id"),SampleFreshnessFake.Other)&&!Equals(Field(w,"editing"),true)&&
                        RootName(w)==other&&ExactTitle(w,other)&&ExactTooltip(w,other),
                        label+" actual cancel route restores confirmed saved title and exact tooltip");
                    check(repo.Imports==0&&repo.Calls.SequenceEqual(new[]{"Projects","Snapshot","Projects","Snapshot","Projects","Snapshot"})&&
                        !w.IsVisible,label+" synthetic local routes only expected reads, no visible window or write");
                }finally{SafeClose(w);}
                var(c,crepo)=Make(lang,legacy,true);
                try
                {
                    ((Task)Call(c,"Open",SampleFreshnessFake.Head)!).GetAwaiter().GetResult();
                    Call(c,"LockRemote");Call(c,"Update");
                    check(Title(c).Text==Caption("CompanyDenied")&&AttachedOrDisplayedTitle(c)==Caption("CompanyDenied")&&
                        Title(c).ToolTip==null&&((DataGrid)c.FindName("Sheet")).ItemsSource==null&&
                        Equals(Field(c,"blocked"),true)&&crepo.Calls.SequenceEqual(new[]{"Snapshot"})&&crepo.Imports==0&&!c.IsVisible,
                        label+" hidden direct fictional-session lock clears prior raw title, tooltip and rows without further calls");
                }finally{SafeClose(c);}
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable,originalEnvironment);
            ui.GetMethod("Apply",F)!.Invoke(null,[originalLanguage,false]);
            theme.GetMethod("Apply",F)!.Invoke(null,[originalTheme,false]);
        }
        check(Equals(Environment.GetEnvironmentVariable(variable),originalEnvironment)&&Equals(ui.GetProperty("Code",F)!.GetValue(null),originalLanguage)&&
            Equals(theme.GetProperty("Current",F)!.GetValue(null),originalTheme)&&Exact(beforeLanguage,Preference("language-v1.json"))&&
            Exact(beforeTheme,Preference("theme-v1.json")),"central title projection restores generated parent settings and resource state exactly");
    }
}
