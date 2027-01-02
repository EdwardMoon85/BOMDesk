using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CertDesk.Client;

// Actual hidden WPF navigation against a concrete local repository and freshly
// generated fixture only. No native input, user settings/database, or company transport.
// Deliberate stale-source transition is confined to the generated SQLite fixture.
internal static class OrdinaryNavigationUiQa
{
    static readonly Type Win=typeof(BomDeskWindow);
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static Type T(string name)=>Win.Assembly.GetType(name,true)!;
    static object? Prop(object? o,string name)=>o?.GetType().GetProperty(name,F)?.GetValue(o);
    static object? Field(object o,string name)=>o.GetType().GetField(name,F)!.GetValue(o);
    static string S(object? o,string name)=>Prop(o,name)?.ToString()??"";
    static object? Call(Type type,object? target,string name,params object?[] args)
    {
        try{return type.GetMethod(name,F)!.Invoke(target,args);}
        catch(TargetInvocationException e) when(e.InnerException!=null)
        {System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();throw;}
    }
    static string Sha(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    static IDisposable Db(string path,bool create)=>(IDisposable)Activator.CreateInstance(T("Db"),F,null,[path,false,create],null)!;
    static void Exec(IDisposable db,string sql,params object[] args)=>Call(T("Db"),db,"Exec",sql,args);
    static void Transaction(IDisposable db,Action action)=>Call(T("Db"),db,"Transaction",action);
    static void Verify(string path)=>Call(T("DatabaseSnapshot"),null,"Verify",path);
    static ListBox List(Window w)=>(ListBox)w.FindName("Projects");
    static TControl Control<TControl>(Window w,string name) where TControl:FrameworkElement=>(TControl)w.FindName(name);
    static object? Doc(Window w)=>Prop(w,"CurrentDoc");
    static object[] Items(Window w)=>List(w).Items.Cast<object>().ToArray();
    static bool Current(Window w,string id,string part,string qty)
    {
        var rows=(IList)Field(w,"rows")!;
        return S(Doc(w),"Id")==id&&rows.Count==1&&S(rows[0],"Number")==part&&S(rows[0],"Quantity")==qty;
    }
    static void Wait(Task task)
    {
        if(!task.IsCompleted)
        {
            var sw=Stopwatch.StartNew();var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
            timer.Tick+=(_,_)=>{if(task.IsCompleted||sw.Elapsed>TimeSpan.FromSeconds(15))frame.Continue=false;};
            timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
            if(!task.IsCompleted)throw new TimeoutException("Synthetic hidden navigation fixture timed out.");
        }
        task.GetAwaiter().GetResult();
    }
    static void Click(Window w,string name)
    {
        ((Button)w.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Wait((Task)Prop(w,"Last")!);
    }
    static void Select(Window w,object item)
    {
        List(w).SelectedItem=item;Wait((Task)Prop(w,"Last")!);
    }
    static void Load(Window w,string id)=>Wait((Task)Call(Win,w,"LoadProjects",id)!);
    static object One(Window w,string id)=>Items(w).Single(x=>S(x,"Id")==id);
    static object Named(Window w,string name)=>Items(w).Single(x=>S(x,"Name")==name);
    static bool Refusal(Window w,string notice)=>Equals(Field(w,"notice"),"ProjectIdentityInvalid")&&Control<TextBlock>(w,"Notice").Text==notice;
    static bool SafeEmpty(Window w,string notice)=>
        Doc(w)==null&&List(w).SelectedItem==null&&List(w).Items.Count==3&&((IList)Field(w,"rows")!).Count==0&&
        Equals(Field(w,"confirmedNoProjects"),false)&&!Equals(Field(w,"isNew"),true)&&!Equals(Field(w,"editing"),true)&&
        Control<FrameworkElement>(w,"Welcome").Visibility==Visibility.Collapsed&&Control<Button>(w,"WelcomeSampleBtn").Visibility==Visibility.Collapsed&&Refusal(w,notice)&&!w.IsVisible;
    static bool Prior(Window w,object? before,object? selected,object[] visible,string notice)=>ReferenceEquals(Doc(w),before)&&Current(w,"prior","PX-PRIOR","3")&&
        ReferenceEquals(List(w).SelectedItem,selected)&&Items(w).SequenceEqual(visible,ReferenceEqualityComparer.Instance)&&Refusal(w,notice)&&!w.IsVisible;
    static void SafeClose(Window w)
    {
        if(Equals(Field(w,"editing"),true))Click(w,"CancelBtn");
        if(Equals(Field(w,"editing"),true)||Equals(Field(w,"working"),true)||w.IsVisible)
            throw new InvalidOperationException("Synthetic hidden ordinary navigation window did not settle; no Close confirmation attempted.");
        w.Close();
    }
    const string Genuine="Fictional genuine BOM",Advertised="Fictional advertised BOM",Other="Fictional unrelated BOM";
    static void Fixture(string file,string kind)
    {
        if(File.Exists(file)||Directory.Exists(file))throw new IOException("Generated ordinary navigation DB must be fresh.");
        using(var d=Db(file,true))
        {
            Call(T("LocalSchema"),null,"Init",d);Call(T("LocalDrawingStore"),null,"Init",d);
            if(kind!="zero")Transaction(d,()=>{
                bool unsafeFirst=kind=="unsafe-first",archive=kind is "stale" or "archive";
                string hidden=kind=="stale"?Genuine:Advertised;
                void Project(string id,string title,int order)=>Exec(d,"INSERT INTO projects(id,name,created) VALUES(?,?,?)",id,title,order.ToString("D5",CultureInfo.InvariantCulture));
                void Part(string id,string project,string number,string qty,bool malformed=false)
                {
                    string expression=malformed?"?||char(0)||'fictional id suffix'":"?";
                    Exec(d,"INSERT INTO parts(id,project_id,number,name,vendor,model,kind,revision,drawing) VALUES(?,"+expression+",?,?,?,?,?,?,?)",id,project,number,"Fictional part","Fictional maker","M1","구매품","A","");
                    Exec(d,"INSERT INTO bom_quantities(part_id,record_number,quantity,unit,issue) VALUES(?,1,?,'EA',NULL)",id,qty);
                    Exec(d,"INSERT INTO bom_source_drawing(part_id,drawing) VALUES(?,'')",id);
                }
                Project("prior",Other,unsafeFirst?2:9);Project("alias",Genuine,1);
                Exec(d,"INSERT INTO projects(id,name,created) VALUES(?||char(0)||'fictional id suffix',?,?)","alias",hidden,unsafeFirst?"00009":"00003");
                Part("part-prior","prior","PX-PRIOR","3");Part("part-genuine","alias","PX-GENUINE","1");Part("part-hidden","alias","PX-HIDDEN","9",true);
                if(archive){Project("head","Fictional current R2",2);Exec(d,"INSERT INTO bom_revision_links VALUES(?,?,?,?,?,?)","head","alias","alias",2,"Synthetic revision","1");Part("part-head","head","PX-HEAD","2");}
            });
        }
        Verify(file);
    }
    static Window Open(string file,string lang,string before)
    {
        var database=Activator.CreateInstance(T("EmbeddedDatabase"),F,null,[file],null)!;
        if(Sha(file)!=before)throw new IOException("Synthetic ordinary fixture changed during initialization.");
        var w=(Window)Activator.CreateInstance(Win,F,null,[database],null)!;
        Control<ComboBox>(w,"Lang").SelectedIndex=lang=="en"?1:0;return w;
    }
    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        const string variable="BOMDESK_REVIEW_SETTINGS";
        string? originalEnvironment=Environment.GetEnvironmentVariable(variable);
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(originalEnvironment)||
            !string.Equals(Path.GetFullPath(originalEnvironment),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated ordinary navigation QA settings root is required.");
        string child=Path.Combine(freshSettingsRoot,"ordinary-navigation-headless-settings");
        if(File.Exists(child)||Directory.Exists(child))throw new IOException("Generated ordinary navigation QA child is not fresh.");
        var ui=T("CertDesk.Client.UiText");var theme=T("CertDesk.Client.BomTheme");
        string originalLanguage=(string)ui.GetProperty("Code",F)!.GetValue(null)!;
        string originalTheme=(string)theme.GetProperty("Current",F)!.GetValue(null)!;
        byte[]? Pref(string n){string p=Path.Combine(freshSettingsRoot,n);return File.Exists(p)?File.ReadAllBytes(p):null;}
        bool Exact(byte[]? a,byte[]? b)=>a==null?b==null:b!=null&&a.SequenceEqual(b);
        byte[]? langBefore=Pref("language-v1.json"),themeBefore=Pref("theme-v1.json");
        var originalContext=SynchronizationContext.Current;
        Directory.CreateDirectory(child);Environment.SetEnvironmentVariable(variable,child);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        try
        {
            foreach(string lang in new[]{"en","ko"})
            {
                if(!(bool)ui.GetMethod("Apply",F)!.Invoke(null,[lang,true])!)throw new IOException("Generated child locale setup failed.");
                string label="ordinary navigation "+lang;
                string notice=lang=="en"?"The BOM to open could not be identified exactly. No different BOM was opened. Refresh the project list or check a known-good backup.":"열려는 BOM을 정확히 식별할 수 없습니다. 다른 BOM은 열지 않았습니다. 프로젝트 목록을 새로고침하거나 확인된 백업을 점검하세요.";
                string FileFor(string kind)=>Path.Combine(child,lang+"-"+kind+".sqlite");
                {
                    string file=FileFor("distinct");Fixture(file,"distinct");string before=Sha(file);var w=Open(file,lang,before);
                    try
                    {
                        Load(w,"prior");var prior=Doc(w);var priorSelected=List(w).SelectedItem;var visible=Items(w);var advertised=Named(w,Advertised);
                        check(Current(w,"prior","PX-PRIOR","3")&&Items(w).Length==3&&Items(w).Count(x=>S(x,"Id")=="alias")==2&&Sha(file)==before&&!w.IsVisible,label+" hidden prior and distinct advertised/genuine decoded alias objects");
                        Select(w,advertised);
                        check(Prior(w,prior,priorSelected,visible,notice)&&Sha(file)==before,label+" local advertised malformed raw ID refuses without opening different genuine current");
                        Select(w,Named(w,Genuine));bool genuine=Current(w,"alias","PX-GENUINE","1")&&S(List(w).SelectedItem,"Name")==Genuine;
                        Select(w,One(w,"prior"));
                        check(genuine&&Current(w,"prior","PX-PRIOR","3")&&Sha(file)==before,label+" distinct genuine exact current and unrelated selection remain read-only");
                    }finally{SafeClose(w);}
                }
                {
                    string file=FileFor("unsafe-first");Fixture(file,"unsafe-first");string before=Sha(file);var w=Open(file,lang,before);
                    try
                    {
                        Click(w,"RefreshBtn");
                        check(SafeEmpty(w,notice)&&Sha(file)==before,label+" unsafe implicit first leaves nonempty unselected list, no false-empty welcome or sample CTA");
                        Win.GetProperty("QaPrompt",F)!.SetValue(w,new Func<string,string,string?>((key,_)=>key=="NamePrompt"?"Fictional cancelled draft":null));
                        Click(w,"NewBtn");bool draft=Equals(Field(w,"isNew"),true)&&Equals(Field(w,"editing"),true);
                        Click(w,"CancelBtn");
                        check(draft&&SafeEmpty(w,notice)&&Sha(file)==before,label+" actual new draft cancel keeps specific identity refusal and no false-empty welcome");
                        Select(w,One(w,"prior"));
                        check(Current(w,"prior","PX-PRIOR","3")&&Sha(file)==before,label+" valid explicitly selected project remains available after unsafe first");
                    }finally{SafeClose(w);}
                }
                {
                    string file=FileFor("stale");Fixture(file,"stale");string before=Sha(file);var w=Open(file,lang,before);
                    try
                    {
                        Load(w,"prior");var prior=Doc(w);var priorSelected=List(w).SelectedItem;var visible=Items(w);var stale=One(w,"alias");
                        using(var d=Db(file,false))Transaction(d,()=>{
                            Exec(d,"DELETE FROM bom_source_drawing WHERE part_id='part-hidden'");Exec(d,"DELETE FROM bom_quantities WHERE part_id='part-hidden'");Exec(d,"DELETE FROM parts WHERE id='part-hidden'");
                            Exec(d,"DELETE FROM projects WHERE id=?||char(0)||'fictional id suffix'","alias");Exec(d,"DELETE FROM bom_revision_links WHERE project_id='head'");
                        });
                        Verify(file);string afterTransition=Sha(file);
                        Select(w,stale);
                        check(before!=afterTransition&&Prior(w,prior,priorSelected,visible,notice)&&Sha(file)==afterTransition,label+" stale unverified returned object cannot inherit newly genuine equal signature");
                        Select(w,One(w,"prior"));Click(w,"RefreshBtn");var fresh=One(w,"alias");
                        bool newObject=Equals(stale,fresh)&&!ReferenceEquals(stale,fresh);
                        Select(w,fresh);
                        check(newObject&&Current(w,"alias","PX-GENUINE","1"),label+" actual refresh verifies fresh genuine object with same signature and exact selection");
                        check(Sha(file)==afterTransition,label+" all selection and refresh after deliberate generated transition preserve DB bytes");
                    }finally{SafeClose(w);}
                }
                {
                    string file=FileFor("archive");Fixture(file,"archive");string before=Sha(file);var w=Open(file,lang,before);
                    try
                    {
                        Load(w,"prior");Select(w,One(w,"head"));bool head=Current(w,"head","PX-HEAD","2");
                        var history=Control<ComboBox>(w,"History");history.SelectedItem=history.Items.Cast<object>().Single(h=>S(h,"Id")=="alias");
                        Wait((Task)Prop(w,"Last")!);
                        check(head&&Current(w,"alias","PX-GENUINE","1")&&Equals(Prop(Doc(w),"Archived"),true)&&S(List(w).SelectedItem,"Id")=="head"&&Sha(file)==before,label+" legitimate R2 current to explicit genuine historical R1 remains read-only");
                    }finally{SafeClose(w);}
                }
                {
                    string file=FileFor("zero");Fixture(file,"zero");string before=Sha(file);var w=Open(file,lang,before);
                    try
                    {
                        Click(w,"RefreshBtn");
                        check(Doc(w)==null&&List(w).Items.Count==0&&Equals(Field(w,"confirmedNoProjects"),true)&&Control<FrameworkElement>(w,"Welcome").Visibility==Visibility.Visible&&Control<Button>(w,"WelcomeSampleBtn").Visibility==Visibility.Visible&&Sha(file)==before,label+" real zero local fixture keeps genuine welcome and sample CTA");
                    }finally{SafeClose(w);}
                }
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(originalContext);
            Environment.SetEnvironmentVariable(variable,originalEnvironment);
            ui.GetMethod("Apply",F)!.Invoke(null,[originalLanguage,false]);theme.GetMethod("Apply",F)!.Invoke(null,[originalTheme,false]);
        }
        check(ReferenceEquals(SynchronizationContext.Current,originalContext)&&Equals(Environment.GetEnvironmentVariable(variable),originalEnvironment)&&Equals(ui.GetProperty("Code",F)!.GetValue(null),originalLanguage)&&Equals(theme.GetProperty("Current",F)!.GetValue(null),originalTheme)&&Exact(langBefore,Pref("language-v1.json"))&&Exact(themeBefore,Pref("theme-v1.json"))&&!Directory.EnumerateFiles(child,"pre-embedded-migration-*.sqlite",SearchOption.AllDirectories).Any(),"ordinary navigation restores generated parent settings/resources and dispatcher context, complete fixtures needed no startup migration");
    }
}
