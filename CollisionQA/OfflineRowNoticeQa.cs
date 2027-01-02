using System.Collections;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CertDesk.Client;

// The durable addition uses actual hidden controls on the fictional in-memory
// repository only. No transport, write action, visible desktop or user database.
public class OfflineRowNoticeFake : OfflineSidebarTemplateFake
{
    public bool OfflineNextSession;
    protected override object? Invoke(MethodInfo? method,object?[]? args)
    {
        if(method?.Name=="Session"&&OfflineNextSession)
        {
            OfflineNextSession=false;Calls.Add("Session");
            return typeof(Task).GetMethods().Single(x=>x.Name=="FromException"&&x.IsGenericMethodDefinition)
                .MakeGenericMethod(method.ReturnType.GenericTypeArguments[0])
                .Invoke(null,[new HttpRequestException("Fictional offline session result.")]);
        }
        if(method?.Name is "Dispose" or "Session" or "Projects" or "Snapshot")
            return base.Invoke(method,args);
        throw new InvalidOperationException("Unexpected synthetic status QA repository request.");
    }
}

internal static class OfflineRowNoticeQa
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static readonly Type Win=typeof(BomDeskWindow);
    static Type T(string n)=>Win.Assembly.GetType("CertDesk.Client."+n,true)!;
    static object? P(object? o,string n)=>o?.GetType().GetProperty(n,F)?.GetValue(o);
    static object? Field(Window w,string n)=>Win.GetField(n,F)!.GetValue(w);
    static object? Call(Type t,object? o,string n,params object?[] a)=>t.GetMethod(n,F)!.Invoke(o,a);
    static TC C<TC>(Window w,string n) where TC:FrameworkElement=>(TC)w.FindName(n);
    static object? Doc(Window w)=>P(w,"CurrentDoc");
    static string S(object? o,string n)=>P(o,n)?.ToString()??"";
    static bool Flag(Window w,string n)=>Equals(Field(w,n),true);
    static object[] Items(object? o)=>o is IEnumerable a?a.Cast<object>().ToArray():[];
    static object[] Rows(Window w)=>Items(Field(w,"rows"));
    static DataGrid Grid(Window w)=>C<DataGrid>(w,"Sheet");
    static ListBox List(Window w)=>C<ListBox>(w,"Projects");
    static string[] Values(object row)=>new[]{"Id","Number","Name","Vendor","Model","Kind","Revision","Drawing","Quantity","Unit","Version"}.Select(k=>S(row,k)).ToArray();
    static string Caption(string k)=>(string)Call(T("UiText"),null,"Get",k)!;
    static string Expected(string k,string lang)=>(k,lang) switch
    {
        ("CompanyOffline","en")=>"Server unreachable. Refresh to verify the same server before continuing.",
        ("CompanyOffline","ko")=>"\uC11C\uBC84 \uC5F0\uACB0\uC774 \uB04A\uACBC\uC2B5\uB2C8\uB2E4. \uC0C8\uB85C\uACE0\uCE68\uD558\uC5EC \uAC19\uC740 \uC11C\uBC84 \uAD8C\uD55C\uC744 \uD655\uC778\uD55C \uB4A4 \uACC4\uC18D\uD558\uC138\uC694.",
        ("CompanyOfflineDraft","en")=>"Server unreachable. Draft retained in memory. Refresh to verify the same server.",
        ("CompanyOfflineDraft","ko")=>"\uC11C\uBC84 \uC5F0\uACB0 \uB04A\uAE40. \uCD08\uC548\uC740 \uBA54\uBAA8\uB9AC\uC5D0 \uBCF4\uC874\uB429\uB2C8\uB2E4. \uC0C8\uB85C\uACE0\uCE68\uD558\uC5EC \uAC19\uC740 \uC11C\uBC84 \uAD8C\uD55C\uC744 \uD655\uC778\uD558\uC138\uC694.",
        ("CompanyRevoked","en")=>"Access rights changed. No changes were saved. Workspace is locked; sign in again.",
        ("CompanyRevoked","ko")=>"\uC811\uADFC\uAD8C\uD55C\uC774 \uBCC0\uACBD\uB418\uC5C8\uC2B5\uB2C8\uB2E4. \uC800\uC7A5\uD558\uC9C0 \uC54A\uC558\uC2B5\uB2C8\uB2E4. \uD654\uBA74\uC774 \uC7A0\uACBC\uC73C\uBA70 \uB2E4\uC2DC \uB85C\uADF8\uC778\uD574\uC57C \uD569\uB2C8\uB2E4.",
        ("Filtered","en")=>"A filter is active. Saving and exporting apply to the complete BOM.",
        ("Filtered","ko")=>"\uAC80\uC0C9 \uB610\uB294 \uD544\uD130\uAC00 \uC801\uC6A9\uB418\uC5B4 \uC788\uC2B5\uB2C8\uB2E4. \uC800\uC7A5 \uBC0F \uB0B4\uBCF4\uB0B4\uAE30\uB294 BOM \uC804\uCCB4\uB97C \uB300\uC0C1\uC73C\uB85C \uD569\uB2C8\uB2E4.",
        ("Ready","en")=>"Ready.",
        ("Ready","ko")=>"\uC900\uBE44\uB418\uC5C8\uC2B5\uB2C8\uB2E4.",
        _=>throw new InvalidOperationException("Unexpected fixed status oracle.")
    };
    static bool Status(Window w,string k,string lang)=>C<TextBlock>(w,"Notice").Text==Expected(k,lang)&&Caption(k)==Expected(k,lang);
    static void Require(bool b){if(!b)throw new InvalidOperationException("Generated hidden notice QA precondition failed.");}
    static bool ExactCalls(OfflineRowNoticeFake f,params string[] a)=>f.Imports==0&&f.Calls.SequenceEqual(a,StringComparer.Ordinal);
    static void Wait(Task task)
    {
        // Every intentional fake read is synchronous, but preserve the bounded
        // existing hidden dispatcher pattern if a lawful continuation is queued.
        if(!task.IsCompleted)
        {
            var frame=new DispatcherFrame();var dispatcher=Dispatcher.CurrentDispatcher;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
            timer.Tick+=(_,_)=>frame.Continue=false;
            _=task.ContinueWith(_=>dispatcher.BeginInvoke(new Action(()=>frame.Continue=false)),TaskScheduler.Default);
            timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
            if(!task.IsCompleted)throw new TimeoutException("Generated hidden notice QA did not settle.");
        }
        task.GetAwaiter().GetResult();
    }
    static void Click(Window w,string n)
    {
        var b=C<Button>(w,n);Require(b.IsEnabled);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Wait((Task)P(w,"Last")!);
    }
    static void Close(Window w)
    {
        if(Flag(w,"editing")&&!Flag(w,"working")&&C<Button>(w,"CancelBtn").IsEnabled)Click(w,"CancelBtn");
        Require(!w.IsVisible&&!Flag(w,"working")&&!Flag(w,"editing"));w.Close();
    }
    static (Window Window,OfflineRowNoticeFake Fake) Open()
    {
        var iface=T("IDeskRepository");var proxy=DispatchProxy.Create(iface,typeof(OfflineRowNoticeFake));var fake=(OfflineRowNoticeFake)proxy;
        fake.HasExisting=true;fake.SampleName="Fictional authorized model";
        var session=Activator.CreateInstance(T("DeskSession"),F,null,["Fictional scope","fictional-account",false],null)!;
        var w=(Window)Win.GetConstructors(F).Single(x=>x.GetParameters() is [{ParameterType:var t},_]&&t==iface).Invoke([proxy,session]);
        try
        {
            Wait((Task)Call(Win,w,"LoadProjects",SampleFreshnessFake.Other)!);
            Require(!w.IsVisible&&S(Doc(w),"Id")==SampleFreshnessFake.Other&&Rows(w).Length==1&&List(w).Items.Count==2&&ExactCalls(fake,"Session","Projects","Snapshot"));
            return(w,fake);
        }
        catch(Exception){Close(w);throw new InvalidOperationException("Generated hidden notice initial read did not settle.");}
    }
    sealed record ViewState(object Doc,object Row,string[] Values,object? Selection,object? ListSource,object[] Projects);
    static ViewState Current(Window w)
    {
        var row=Rows(w).Single();return new(Doc(w)!,row,Values(row),List(w).SelectedItem,List(w).ItemsSource,Items(List(w).Items));
    }
    static bool Same(Window w,ViewState a)=>ReferenceEquals(a.Doc,Doc(w))&&Rows(w).Length==1&&ReferenceEquals(a.Row,Rows(w).Single())&&Values(a.Row).SequenceEqual(a.Values,StringComparer.Ordinal)&&
        ReferenceEquals(a.Selection,List(w).SelectedItem)&&ReferenceEquals(a.ListSource,List(w).ItemsSource)&&Items(List(w).Items).SequenceEqual(a.Projects,ReferenceEqualityComparer.Instance);
    static bool Shown(Window w,ViewState a,int count)
    {
        var visible=Items(Grid(w).Items);return visible.Length==count&&(count==0||ReferenceEquals(a.Row,visible.Single()));
    }
    static bool Filter(Window w,string lang,ViewState a,OfflineRowNoticeFake fake,string[] expectedCalls,string? priority,bool draft)
    {
        var find=C<TextBox>(w,"Find");var kind=C<ComboBox>(w,"KindFilter");bool good=true;
        Require(find.IsEnabled&&kind.IsEnabled&&kind.SelectedIndex==0&&find.Text==""&&S(a.Row,"Number")=="P-OTHER");
        int other=kind.Items.Cast<ComboBoxItem>().Select((item,index)=>(item,index)).Single(x=>x.index>0&&x.item.Tag is string val&&val!=S(a.Row,"Kind")).index;
        void Step(int count,string logical,string ordinary)
        {
            good &= Same(w,a)&&Shown(w,a,count)&&ExactCalls(fake,expectedCalls)&&Equals(Field(w,"notice"),logical)&&
                Status(w,priority??ordinary,lang)&&!w.IsVisible&&Grid(w).IsReadOnly&&Flag(w,"offline")== (priority is "CompanyOffline" or "CompanyOfflineDraft")&&!Flag(w,"blocked")&&Flag(w,"editing")==draft&&Equals(P(w,"HasChanges"),draft);
        }
        find.Text="P-OTHER";Step(1,"Filtered","Filtered");find.Text="";Step(1,draft?"EditHint":"Ready","Ready");
        if(!draft){kind.SelectedIndex=other;Step(0,"Filtered","Filtered");kind.SelectedIndex=0;Step(1,"Ready","Ready");}
        return good;
    }
    static void ViewCase(string lang,Action<bool,string> check)
    {
        var (w,f)=Open();string label="offline notice hidden "+lang;
        try
        {
            var first=Current(w);var firstCalls=f.Calls.ToArray();
            check(Filter(w,lang,first,f,firstCalls,null,false)&&List(w).IsEnabled,label+" actual online text and type filter preserve ordinary localized status and exact saved identity");
            f.Calls.Clear();f.OfflineNextProjects=true;Click(w,"RefreshBtn");string[] offlineCalls=["Session","Projects"];
            bool offline=Flag(w,"offline")&&!Flag(w,"blocked")&&Status(w,"CompanyOffline",lang)&&!List(w).IsEnabled&&Same(w,first)&&Shown(w,first,1)&&ExactCalls(f,offlineCalls);
            check(Filter(w,lang,first,f,offlineCalls,"CompanyOffline",false)&&offline,label+" actual offline cached text and type filter preserve localized warning and exact references without requests");
            f.Calls.Clear();Click(w,"RefreshBtn");var returned=Current(w);string[] recoveredCalls=["Session","Projects","Snapshot"];
            bool recovered=!Flag(w,"offline")&&!Flag(w,"blocked")&&List(w).IsEnabled&&S(Doc(w),"Id")==SampleFreshnessFake.Other&&Values(returned.Row).SequenceEqual(first.Values,StringComparer.Ordinal)&&
                Filter(w,lang,returned,f,recoveredCalls,null,false);
            f.Calls.Clear();f.DeniedNextSession=true;Click(w,"RefreshBtn");
            bool Clear()=>Flag(w,"blocked")&&!Flag(w,"offline")&&!List(w).IsEnabled&&List(w).Items.Count==0&&Grid(w).ItemsSource==null&&Grid(w).Items.Count==0&&C<FrameworkElement>(w,"Side").Visibility==Visibility.Collapsed&&ExactCalls(f,"Session")&&!w.IsVisible;
            bool denied=Clear()&&Status(w,"CompanyRevoked",lang);
            var find=C<TextBox>(w,"Find");var kind=C<ComboBox>(w,"KindFilter");
            void Probe(){denied &= Clear()&&Status(w,"CompanyRevoked",lang);}
            find.Text="P-OTHER";Probe();find.Text="";Probe();kind.SelectedIndex=2;Probe();kind.SelectedIndex=0;Probe();
            check(recovered&&denied,label+" actual valid recovery then fictional denial retains revoked warning without visible rows or requests");
        }
        finally{Close(w);}
    }
    static void DraftCase(string lang,Action<bool,string> check)
    {
        var (w,f)=Open();string label="offline notice hidden "+lang;
        try
        {
            var original=Current(w);Click(w,"EditBtn");var edited=Rows(w).Single();
            edited.GetType().GetProperty("Name",F)!.SetValue(edited,"Fictional unsaved edit");var draft=Current(w);
            bool began=Flag(w,"editing")&&Equals(P(w,"HasChanges"),true)&&!Grid(w).IsReadOnly&&ReferenceEquals(original.Doc,draft.Doc)&&!original.Values.SequenceEqual(draft.Values,StringComparer.Ordinal);
            f.Calls.Clear();f.OfflineNextSession=true;Click(w,"RefreshBtn");
            bool offline=began&&Flag(w,"offline")&&!Flag(w,"blocked")&&Flag(w,"editing")&&Equals(P(w,"HasChanges"),true)&&Grid(w).IsReadOnly&&Same(w,draft)&&Status(w,"CompanyOfflineDraft",lang)&&ExactCalls(f,"Session");
            check(Filter(w,lang,draft,f,["Session"],"CompanyOfflineDraft",true)&&offline,label+" actual offline draft text filter preserves localized warning and exact unsaved values without requests");
            Click(w,"CancelBtn");
            bool cancel=Flag(w,"offline")&&!Flag(w,"blocked")&&!Flag(w,"editing")&&Equals(P(w,"HasChanges"),false)&&Grid(w).IsReadOnly&&ReferenceEquals(original.Doc,Doc(w))&&
                Rows(w).Length==1&&Values(Rows(w).Single()).SequenceEqual(original.Values,StringComparer.Ordinal)&&Grid(w).Items.Count==1&&ReferenceEquals(Grid(w).Items[0],Rows(w).Single())&&Equals(Field(w,"notice"),"Discarded")&&ExactCalls(f,"Session");
            check(cancel&&Status(w,"CompanyOffline",lang),label+" actual offline Cancel restores saved row and keeps localized warning without requests");
        }
        finally{Close(w);}
    }
    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        const string variable="BOMDESK_REVIEW_SETTINGS";string? env=Environment.GetEnvironmentVariable(variable);
        Require(Path.IsPathFullyQualified(freshSettingsRoot)&&!string.IsNullOrWhiteSpace(env)&&string.Equals(Path.GetFullPath(env),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase));
        string child=Path.Combine(freshSettingsRoot,"offline-row-notice-hidden");Require(!File.Exists(child)&&!Directory.Exists(child));Directory.CreateDirectory(child);
        var ui=T("UiText");var theme=T("BomTheme");var context=SynchronizationContext.Current;string originalLanguage=(string)ui.GetProperty("Code",F)!.GetValue(null)!;string originalTheme=(string)theme.GetProperty("Current",F)!.GetValue(null)!;
        byte[]? Pref(string n){string path=Path.Combine(freshSettingsRoot,n);return File.Exists(path)?File.ReadAllBytes(path):null;}
        bool Equal(byte[]? a,byte[]? b)=>a==null?b==null:b!=null&&a.SequenceEqual(b);
        var app=Application.Current??throw new InvalidOperationException("Generated hidden notice QA requires application.");
        Color? ColorResource()=>app.TryFindResource("tone.Sidebar") is SolidColorBrush brush?brush.Color:null;
        (string?,string?) TextResource()=>(app.TryFindResource("ui.CompanyOffline") as string,app.TryFindResource("ui.CompanyRevoked") as string);
        var initialColor=ColorResource();var initialText=TextResource();var langPref=Pref("language-v1.json");var themePref=Pref("theme-v1.json");
        string phase="initial";SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        try
        {
            foreach(string lang in new[]{"en","ko"})
            {
                phase=lang;string dir=Path.Combine(child,lang);Directory.CreateDirectory(dir);Environment.SetEnvironmentVariable(variable,dir);
                Require((bool)Call(ui,null,"Apply",lang,true)!&&(bool)Call(theme,null,"Apply","dark",true)!);
                ViewCase(lang,check);DraftCase(lang,check);
            }
        }
        catch(Exception){throw new InvalidOperationException("Generated hidden notice QA did not settle: "+phase);}
        finally
        {
            try{SynchronizationContext.SetSynchronizationContext(context);Environment.SetEnvironmentVariable(variable,env);Call(ui,null,"Apply",originalLanguage,false);Call(theme,null,"Apply",originalTheme,false);}
            catch(Exception){throw new InvalidOperationException("Generated hidden notice QA restoration did not settle.");}
        }
        try
        {
            check(ReferenceEquals(context,SynchronizationContext.Current)&&Equals(env,Environment.GetEnvironmentVariable(variable))&&Equals(originalLanguage,ui.GetProperty("Code",F)!.GetValue(null))&&Equals(originalTheme,theme.GetProperty("Current",F)!.GetValue(null))&&
                initialColor.HasValue&&initialColor==ColorResource()&&!string.IsNullOrEmpty(initialText.Item1)&&!string.IsNullOrEmpty(initialText.Item2)&&initialText==TextResource()&&Equal(langPref,Pref("language-v1.json"))&&Equal(themePref,Pref("theme-v1.json")),
                "offline notice hidden restores generated parent preferences and resources");
        }
        catch(Exception){throw new InvalidOperationException("Generated hidden notice QA restoration verification failed.");}
    }
}
