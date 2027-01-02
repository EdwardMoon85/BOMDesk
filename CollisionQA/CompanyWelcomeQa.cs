using System.Collections;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CertDesk.Client;

// Test-only hidden windows and a fictional in-process read repository.
// Existing normal monitor action is invoked through Gate/VerifyRemote;
// this is not a native timer tick, visible surface, transport, or actual database.
public class CompanyWelcomeFake : OfflineRowNoticeFake
{
    public int UnexpectedCalls, DisposeCount;
    static Type T(string name)=>typeof(BomDeskWindow).Assembly.GetType("CertDesk.Client."+name,true)!;
    static object SessionValue()=>Activator.CreateInstance(T("DeskSession"),F,null,
        ["Fictional scope","fictional-account",true],null)!;
    static object Result(Type type,object value)=>typeof(Task).GetMethods()
        .Single(x=>x.Name=="FromResult"&&x.IsGenericMethodDefinition)
        .MakeGenericMethod(type).Invoke(null,[value])!;

    protected override object? Invoke(MethodInfo? method,object?[]? args)
    {
        if(method?.Name=="Session")
        {
            if(OfflineNextSession)return base.Invoke(method,args);
            Calls.Add("Session");
            return Result(method.ReturnType.GenericTypeArguments[0],SessionValue());
        }
        if(method?.Name=="Projects")
        {
            if(OfflineNextProjects)return base.Invoke(method,args);
            Calls.Add("Projects");
            return Result(method.ReturnType.GenericTypeArguments[0],Array.CreateInstance(T("DeskProject"),0));
        }
        if(method?.Name=="Dispose"){DisposeCount++;return null;}
        UnexpectedCalls++;
        throw new InvalidOperationException("Unexpected generated hidden welcome repository request.");
    }
}

internal static class CompanyWelcomeQa
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static readonly Type Win=typeof(BomDeskWindow);
    static Type T(string n)=>Win.Assembly.GetType("CertDesk.Client."+n,true)!;
    static object? P(object? o,string n)=>o?.GetType().GetProperty(n,F)?.GetValue(o);
    static object? Field(Window w,string n)=>Win.GetField(n,F)!.GetValue(w);
    static object? Call(Type t,object? o,string n,params object?[] args)=>t.GetMethod(n,F)!.Invoke(o,args);
    static TC C<TC>(Window w,string n) where TC:FrameworkElement=>(TC)(w.FindName(n)
        ??throw new InvalidOperationException("Generated hidden welcome control unavailable."));
    static bool Flag(Window w,string n)=>Equals(Field(w,n),true);
    static string Lang()=>(string)T("UiText").GetProperty("Code",F)!.GetValue(null)!;
    static string Caption(string k)=>(string)Call(T("UiText"),null,"Get",k)!;
    static void Require(bool b){if(!b)throw new InvalidOperationException("Generated hidden welcome precondition failed.");}

    static string Neutral(string lang)=>lang=="en"
        ?"Server unreachable. Refresh to verify the same server before continuing."
        :"\uC11C\uBC84 \uC5F0\uACB0\uC774 \uB04A\uACBC\uC2B5\uB2C8\uB2E4. \uC0C8\uB85C\uACE0\uCE68\uD558\uC5EC \uAC19\uC740 \uC11C\uBC84 \uAD8C\uD55C\uC744 \uD655\uC778\uD55C \uB4A4 \uACC4\uC18D\uD558\uC138\uC694.";
    static (string Title,string Guide) First(string lang)=>lang=="en"
        ?("Start your first BOM","Create a BOM or import a CSV or XLSX file to begin.")
        :("\uCCAB BOM\uC744 \uC900\uBE44\uD558\uC138\uC694",
          "\uC67C\uCABD\uC5D0\uC11C \uC0C8 BOM\uC744 \uB9CC\uB4E4\uAC70\uB098 CSV\u00B7XLSX \uD30C\uC77C\uC744 \uAC00\uC838\uC624\uC138\uC694.");
    static (string Title,string Guide) Offline(string lang)=>lang=="en"
        ?("BOM list unavailable","Reconnect, then Refresh to verify the same server.")
        :("BOM \uBAA9\uB85D\uC744 \uD655\uC778\uD560 \uC218 \uC5C6\uC2B5\uB2C8\uB2E4",
          "\uC5F0\uACB0\uC744 \uBCF5\uAD6C\uD55C \uB4A4 \uC0C8\uB85C\uACE0\uCE68\uC73C\uB85C \uAC19\uC740 \uC11C\uBC84 \uAD8C\uD55C\uC744 \uD655\uC778\uD558\uC138\uC694.");
    static bool NeutralNotice(Window w,string lang)=>Lang()==lang&&C<TextBlock>(w,"Notice").Text==Neutral(lang)
        &&Caption("CompanyOffline")==Neutral(lang);

    // Hidden Window.IsVisible is false by design. Read explicit local Visibility
    // and actual localized Text only; no pixel, viewport or physical-input claim.
    // Identify the old baseline's unnamed children as well as the new named ones.
    static bool Pane(Window w,string lang,bool offline)
    {
        var panel=C<StackPanel>(w,"Welcome");
        if(panel.Visibility!=Visibility.Visible||Lang()!=lang)return false;
        var texts=panel.Children.OfType<TextBlock>().Where(t=>t.Visibility==Visibility.Visible)
            .Select(t=>t.Text).ToArray();
        var wanted=offline?Offline(lang):First(lang);
        string[] known=new[]{First("en"),First("ko"),Offline("en"),Offline("ko")}
            .SelectMany(p=>new[]{p.Title,p.Guide}).ToArray();
        var message=texts.Where(t=>known.Contains(t,StringComparer.Ordinal)).ToArray();
        return message.SequenceEqual(new[]{wanted.Title,wanted.Guide},StringComparer.Ordinal)
            &&texts.Count(t=>t==wanted.Title)==1&&texts.Count(t=>t==wanted.Guide)==1
            &&texts.Length==3; // unchanged icon plus precisely one title/guide pair
    }

    static bool NoDocument(Window w)=>!w.IsVisible&&P(w,"CurrentDoc")==null&&Field(w,"savedReceipt")==null
        &&!Flag(w,"editing")&&!Flag(w,"changed")&&!Flag(w,"isNew")&&!Flag(w,"working")&&!Flag(w,"mayWriteInFlight")
        &&Equals(P(w,"HasChanges"),false)&&Field(w,"rows") is IEnumerable rows&&!rows.Cast<object>().Any()
        &&C<ListBox>(w,"Projects").Items.Count==0&&C<DataGrid>(w,"Sheet").Items.Count==0&&C<DataGrid>(w,"Sheet").IsReadOnly
        &&C<StackPanel>(w,"Welcome").Visibility==Visibility.Visible
        &&C<Button>(w,"WelcomeSampleBtn").Visibility==Visibility.Collapsed;
    static bool OfflineState(Window w,bool confirmed)=>NoDocument(w)&&Flag(w,"offline")&&!Flag(w,"blocked")
        &&Flag(w,"confirmedNoProjects")==confirmed&&!C<Button>(w,"NewBtn").IsEnabled
        &&!C<Button>(w,"ImportBtn").IsEnabled&&C<Button>(w,"RefreshBtn").IsEnabled
        &&!C<ListBox>(w,"Projects").IsEnabled;
    static bool ValidZero(Window w)=>NoDocument(w)&&!Flag(w,"offline")&&!Flag(w,"blocked")
        &&Flag(w,"confirmedNoProjects")&&C<Button>(w,"NewBtn").IsEnabled
        &&C<Button>(w,"ImportBtn").IsEnabled&&C<Button>(w,"RefreshBtn").IsEnabled
        &&C<ListBox>(w,"Projects").IsEnabled;
    static bool ExactCalls(CompanyWelcomeFake f,params string[] names)=>f.Imports==0&&f.UnexpectedCalls==0
        &&f.DisposeCount==0&&f.Calls.SequenceEqual(names,StringComparer.Ordinal);

    static void Wait(Task task)
    {
        if(!task.IsCompleted)
        {
            var dispatcher=Dispatcher.CurrentDispatcher;var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
            timer.Tick+=(_,_)=>frame.Continue=false;
            _=task.ContinueWith(_=>dispatcher.BeginInvoke(new Action(()=>frame.Continue=false)),TaskScheduler.Default);
            timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
            if(!task.IsCompleted)throw new TimeoutException("Generated hidden welcome did not settle.");
        }
        task.GetAwaiter().GetResult();
    }
    static void Settle(Window w)=>Wait(w.Dispatcher.InvokeAsync(()=>w.UpdateLayout(),DispatcherPriority.ApplicationIdle).Task);
    static void Gate(Window w,string n,params object?[] args)
    {
        // Exact existing production Gate dispatch body; no private flags assigned.
        Func<Task> action=()=> (Task)Call(Win,w,n,args)!;
        Wait((Task)Call(Win,w,"Gate",action)!);Settle(w);
    }
    static void Refresh(Window w)
    {
        var button=C<Button>(w,"RefreshBtn");Require(button.IsEnabled);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
        Wait((Task)P(w,"Last")!);Settle(w);
    }
    static bool ChangeLanguage(Window w,string lang)
    {
        var picker=C<ComboBox>(w,"Lang");
        int target=picker.Items.Cast<ComboBoxItem>().Select((item,index)=>(item,index))
            .Single(x=>Equals(x.item.Tag,lang)).index;
        Require(picker.IsEnabled&&picker.SelectedIndex!=target);
        picker.SelectedIndex=target;Settle(w);
        return Lang()==lang&&picker.SelectedItem is ComboBoxItem item&&Equals(item.Tag,lang);
    }
    static (Window W,CompanyWelcomeFake Fake) Open()
    {
        var iface=T("IDeskRepository");var proxy=DispatchProxy.Create(iface,typeof(CompanyWelcomeFake));
        var f=(CompanyWelcomeFake)proxy;
        var session=Activator.CreateInstance(T("DeskSession"),F,null,["Fictional scope","fictional-account",true],null)!;
        var w=(Window)Win.GetConstructors(F)
            .Single(x=>x.GetParameters() is [{ParameterType:var t},_]&&t==iface).Invoke([proxy,session]);
        return(w,f);
    }
    static void Close(Window w,CompanyWelcomeFake f)
    {
        // Neither fixture can create an edit/draft/receipt/modal or reach a write endpoint.
        Require(!w.IsVisible&&!Flag(w,"working")&&!Flag(w,"editing")&&Field(w,"savedReceipt")==null);
        var calls=f.Calls.ToArray();w.Close();
        Require(f.DisposeCount==1&&f.UnexpectedCalls==0&&f.Imports==0&&f.Calls.SequenceEqual(calls,StringComparer.Ordinal));
    }

    static void Case(string lang,Action<bool,string> check)
    {
        string label="company welcome hidden "+lang;
        var (w,f)=Open();
        try
        {
            f.OfflineNextSession=true;
            Gate(w,"LoadProjects",new object?[]{null});
            string[] first=["Session"];
            check(OfflineState(w,false)&&NeutralNotice(w,lang)&&ExactCalls(f,first),
                label+" actual failed Session startup has neutral offline footer, unconfirmed empty controls and one read");
            check(Pane(w,lang,true),
                label+" actual offline startup presents exact localized unavailable center only");

            string other=lang=="en"?"ko":"en";
            bool relocalized=ChangeLanguage(w,other)&&OfflineState(w,false)&&NeutralNotice(w,other)&&Pane(w,other,true)&&ExactCalls(f,first);
            // Always perform the return, even if the old baseline's desired center failed.
            bool returned=ChangeLanguage(w,lang);
            check(relocalized&&returned&&OfflineState(w,false)&&NeutralNotice(w,lang)&&Pane(w,lang,true)&&ExactCalls(f,first),
                label+" actual language picker relocalizes neutral footer and unavailable center both ways without reads");

            Refresh(w);string[] zero=["Session","Session","Projects"];
            check(ValidZero(w)&&Pane(w,lang,false)&&ExactCalls(f,zero),
                label+" actual authorized zero Refresh restores original first BOM center and creation controls");

            f.OfflineNextSession=true;
            Gate(w,"VerifyRemote");
            string[] afterMonitor=["Session","Session","Projects","Session"];
            check(OfflineState(w,true)&&NeutralNotice(w,lang)&&Pane(w,lang,true)&&ExactCalls(f,afterMonitor),
                label+" actual gated monitor read failure retains confirmation and presents unavailable center without another action");

            Refresh(w);string[] recovered=["Session","Session","Projects","Session","Session","Projects"];
            check(ValidZero(w)&&Pane(w,lang,false)&&ExactCalls(f,recovered),
                label+" actual zero Refresh after gated monitor failure returns original center and controls");
        }
        finally{Close(w,f);}

        var (p,g)=Open();
        try
        {
            g.OfflineNextProjects=true;
            Gate(p,"LoadProjects",new object?[]{null});
            check(OfflineState(p,false)&&NeutralNotice(p,lang)&&Pane(p,lang,true)&&ExactCalls(g,"Session","Projects"),
                label+" actual Session success and failed Projects presents unavailable center and exact two-read controls");
        }
        finally{Close(p,g);}
    }

    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        const string variable="BOMDESK_REVIEW_SETTINGS";string? env=Environment.GetEnvironmentVariable(variable);
        Require(Path.IsPathFullyQualified(freshSettingsRoot)&&!string.IsNullOrWhiteSpace(env)
            &&string.Equals(Path.GetFullPath(env),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase));
        string child=Path.Combine(freshSettingsRoot,"company-welcome-hidden");
        Require(!File.Exists(child)&&!Directory.Exists(child));Directory.CreateDirectory(child);
        var ui=T("UiText");var theme=T("BomTheme");var context=SynchronizationContext.Current;
        string originalLanguage=(string)ui.GetProperty("Code",F)!.GetValue(null)!;
        string originalTheme=(string)theme.GetProperty("Current",F)!.GetValue(null)!;
        byte[]? Pref(string n){string p=Path.Combine(freshSettingsRoot,n);return File.Exists(p)?File.ReadAllBytes(p):null;}
        bool Equal(byte[]? a,byte[]? b)=>a==null?b==null:b!=null&&a.SequenceEqual(b);
        var app=Application.Current??throw new InvalidOperationException("Generated hidden welcome QA requires application.");
        Color? ColorResource()=>app.TryFindResource("tone.Sidebar") is SolidColorBrush brush?brush.Color:null;
        string?[] TextResources()=>new[]{"ui.CompanyOffline","ui.FirstWelcome","ui.EmptyGuide","ui.WelcomeOfflineTitle","ui.WelcomeOfflineGuide"}
            .Select(k=>app.TryFindResource(k) as string).ToArray();
        var initialColor=ColorResource();var initialText=TextResources();
        var langPref=Pref("language-v1.json");var themePref=Pref("theme-v1.json");
        string phase="initial";
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        try
        {
            foreach(string lang in new[]{"en","ko"})
            {
                phase=lang;string path=Path.Combine(child,lang);Directory.CreateDirectory(path);
                Environment.SetEnvironmentVariable(variable,path);
                Require((bool)Call(ui,null,"Apply",lang,true)!&&(bool)Call(theme,null,"Apply","dark",true)!);
                Case(lang,check);
            }
        }
        catch(Exception){throw new InvalidOperationException("Generated hidden welcome QA did not settle: "+phase);}
        finally
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(context);
                Environment.SetEnvironmentVariable(variable,env);
                Call(ui,null,"Apply",originalLanguage,false);Call(theme,null,"Apply",originalTheme,false);
            }
            catch(Exception){throw new InvalidOperationException("Generated hidden welcome QA restoration did not settle.");}
        }
        try
        {
            check(ReferenceEquals(context,SynchronizationContext.Current)&&Equals(env,Environment.GetEnvironmentVariable(variable))
                &&Equals(originalLanguage,ui.GetProperty("Code",F)!.GetValue(null))&&Equals(originalTheme,theme.GetProperty("Current",F)!.GetValue(null))
                &&initialColor.HasValue&&initialColor==ColorResource()&&initialText.Take(3).All(x=>!string.IsNullOrEmpty(x))
                &&initialText.SequenceEqual(TextResources())&&Equal(langPref,Pref("language-v1.json"))
                &&Equal(themePref,Pref("theme-v1.json")),
                "company welcome hidden restores generated parent preferences and resources");
        }
        catch(Exception){throw new InvalidOperationException("Generated hidden welcome QA restoration verification failed.");}
    }
}
