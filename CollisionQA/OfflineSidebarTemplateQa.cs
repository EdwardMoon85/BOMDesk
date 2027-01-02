using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CertDesk.Client;

// Hidden generated repository and actual Projects template realization only.
// No company transport, visible desktop, physical input, screenshot or user DB.
public class OfflineSidebarTemplateFake : SampleFreshnessFake
{
    public bool OfflineNextProjects, DeniedNextSession;
    const string Account="fictional-account";
    static Type T(string n)=>typeof(BomDeskWindow).Assembly.GetType("CertDesk.Client."+n,true)!;
    static object Make(string n,params object?[] a)=>Activator.CreateInstance(T(n),F,null,a,null)!;
    static object Result(Type t,object value)=>typeof(Task).GetMethods().Single(x=>x.Name=="FromResult"&&x.IsGenericMethodDefinition)
        .MakeGenericMethod(t).Invoke(null,[value])!;
    static object Failed(Type t,Exception value)=>typeof(Task).GetMethods().Single(x=>x.Name=="FromException"&&x.IsGenericMethodDefinition)
        .MakeGenericMethod(t).Invoke(null,[value])!;
    protected override object? Invoke(MethodInfo? method,object?[]? args)
    {
        if(method?.Name=="Session")
        {
            Calls.Add("Session");
            Type t=method.ReturnType.GenericTypeArguments[0];
            if(DeniedNextSession)
            {
                DeniedNextSession=false;
                return Failed(t,(Exception)Make("DeskAccessException",403));
            }
            return Result(t,Make("DeskSession","Fictional scope",Account,false));
        }
        if(method?.Name=="Projects"&&OfflineNextProjects)
        {
            OfflineNextProjects=false;
            Calls.Add("Projects");
            return Failed(method.ReturnType.GenericTypeArguments[0],new HttpRequestException("Fictional offline Projects result."));
        }
        return base.Invoke(method,args);
    }
}

internal static class OfflineSidebarTemplateQa
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static readonly Type Win=typeof(BomDeskWindow);
    static Type T(string n)=>Win.Assembly.GetType("CertDesk.Client."+n,true)!;
    static object? P(object? o,string n)=>o?.GetType().GetProperty(n,F)?.GetValue(o);
    static object? Field(Window w,string n)=>Win.GetField(n,F)!.GetValue(w);
    static object? Call(Window w,string n,params object?[] args)=>Win.GetMethod(n,F)!.Invoke(w,args);
    static TControl C<TControl>(Window w,string n) where TControl:FrameworkElement=>(TControl)w.FindName(n);
    static string Caption(string key)=>(string)T("UiText").GetMethod("Get",F)!.Invoke(null,[key])!;
    static object? Doc(Window w)=>P(w,"CurrentDoc");
    static string? Id(Window w)=>P(Doc(w),"Id") as string;
    static IEnumerable<DependencyObject> Walk(DependencyObject d)
    {
        yield return d;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(d);i++)
            foreach(var x in Walk(VisualTreeHelper.GetChild(d,i)))yield return x;
    }
    sealed record TemplateState(Border Border,ScrollViewer Host,bool Transparent,bool StandardHost);
    static TemplateState ActualTemplate(ListBox list)
    {
        // Force only hidden control template realization. Not a visible-window or viewport claim.
        list.ApplyTemplate();list.Measure(new Size(180,160));list.Arrange(new Rect(0,0,180,160));list.UpdateLayout();
        var border=(Border?)list.Template.FindName("Bd",list)??throw new InvalidOperationException("Hidden Projects outer template not realized.");
        var host=Walk(border).OfType<ScrollViewer>().FirstOrDefault()??throw new InvalidOperationException("Hidden Projects scroll host not realized.");
        bool standard=host.CanContentScroll&&VirtualizingPanel.GetIsVirtualizing(list)&&
            host.HorizontalScrollBarVisibility==ScrollBarVisibility.Disabled&&
            Walk(host).OfType<ItemsPresenter>().Any();
        return new(border,host,border.Background is SolidColorBrush color&&color.Color.A==0,standard);
    }
    static bool SameHost(TemplateState a,TemplateState b)=>ReferenceEquals(a.Border,b.Border)&&ReferenceEquals(a.Host,b.Host)&&a.StandardHost&&b.StandardHost;
    static string Sidebar(Window w)=>w.TryFindResource("tone.Sidebar") is SolidColorBrush b?$"{b.Color.R:X2}{b.Color.G:X2}{b.Color.B:X2}":"";
    static void Refresh(Window w){C<Button>(w,"RefreshBtn").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));((Task)P(w,"Last")!).GetAwaiter().GetResult();}
    static void RunCase(string lang,string initial,string alternate,Action<bool,string> check)
    {
        var ui=T("UiText");var theme=T("BomTheme");
        if(!(bool)ui.GetMethod("Apply",F)!.Invoke(null,[lang,true])!||
           !(bool)theme.GetMethod("Apply",F)!.Invoke(null,[initial,true])!)
            throw new IOException("Synthetic hidden template preference setup failed.");
        var iface=T("IDeskRepository");var proxy=DispatchProxy.Create(iface,typeof(OfflineSidebarTemplateFake));var fake=(OfflineSidebarTemplateFake)proxy;
        fake.HasExisting=true;fake.SampleName="Fictional authorized model";
        var session=Activator.CreateInstance(T("DeskSession"),F,null,["Fictional scope","fictional-account",false],null)!;
        var w=(Window)Win.GetConstructors(F).Single(x=>x.GetParameters() is [{ParameterType:var t},_]&&t==iface).Invoke([proxy,session]);
        string label="offline template hidden "+lang;
        try
        {
            ((Task)Call(w,"LoadProjects",SampleFreshnessFake.Other)!).GetAwaiter().GetResult();
            var list=C<ListBox>(w,"Projects");var search=C<TextBox>(w,"ProjectSearch");var pick=C<ComboBox>(w,"ThemePick");var sheet=C<DataGrid>(w,"Sheet");
            var active=ActualTemplate(list);string initialColor=initial=="dark"?"151E28":"F8F9FB";
            var prior=Doc(w);var selection=list.SelectedItem;var items=list.Items.Cast<object>().ToArray();var source=list.ItemsSource;
            var rows=sheet.Items.Cast<object>().ToArray();
            check(!w.IsVisible&&active.Transparent&&active.StandardHost&&Sidebar(w)==initialColor&&list.IsEnabled&&search.IsEnabled&&
                  Id(w)==SampleFreshnessFake.Other&&items.Length==2&&rows.Length==1&&
                  fake.Calls.SequenceEqual(new[]{"Session","Projects","Snapshot"})&&fake.Imports==0,
                  label+" actual valid hidden Projects outer and standard scroll host");
            fake.Calls.Clear();fake.OfflineNextProjects=true;Refresh(w);var offline=ActualTemplate(list);
            bool Preserved()=>!w.IsVisible&&!list.IsEnabled&&search.IsEnabled&&pick.IsEnabled&&ReferenceEquals(prior,Doc(w))&&
                ReferenceEquals(selection,list.SelectedItem)&&ReferenceEquals(source,list.ItemsSource)&&list.Items.Cast<object>().SequenceEqual(items,ReferenceEqualityComparer.Instance)&&
                ReferenceEquals(rows.Single(),sheet.Items.Cast<object>().Single())&&C<TextBlock>(w,"Notice").Text==Caption("CompanyOffline");
            check(Preserved()&&SameHost(active,offline)&&fake.Calls.SequenceEqual(new[]{"Session","Projects"})&&fake.Imports==0,
                  label+" actual synthetic offline preserves exact document/list/selection/notice and scroll host");
            pick.SelectedIndex=alternate=="dark"?1:0;var switched=ActualTemplate(list);string alternateColor=alternate=="dark"?"151E28":"F8F9FB";
            check(offline.Transparent&&switched.Transparent&&SameHost(offline,switched)&&Preserved()&&Sidebar(w)==alternateColor&&
                Equals(theme.GetProperty("Current",F)!.GetValue(null),alternate)&&fake.Calls.SequenceEqual(new[]{"Session","Projects"})&&fake.Imports==0,
                  label+" actual disabled outer retains transparent theme backing during no-request theme switch");
            fake.Calls.Clear();Refresh(w);var recovered=ActualTemplate(list);
            bool recovery=!w.IsVisible&&recovered.Transparent&&SameHost(active,recovered)&&list.IsEnabled&&search.IsEnabled&&
                  Id(w)==SampleFreshnessFake.Other&&list.Items.Count==2&&fake.Calls.SequenceEqual(new[]{"Session","Projects","Snapshot"});
            fake.Calls.Clear();search.Text="Fictional";fake.DeniedNextSession=true;Refresh(w);int calls=fake.Calls.Count;
            search.Text=SampleFreshnessFake.Head;search.Text="";
            bool denied=!w.IsVisible&&!list.IsEnabled&&!search.IsEnabled&&list.Items.Count==0&&sheet.ItemsSource==null&&
                C<TextBlock>(w,"Notice").Text==Caption("CompanyRevoked")&&calls==1&&fake.Calls.SequenceEqual(new[]{"Session"})&&fake.Imports==0;
            check(recovery&&denied,label+" actual valid recovery and fictional 403 retain exact protection without request resurrection");
        }
        finally
        {
            if(w.IsVisible||Equals(Field(w,"working"),true)||Equals(Field(w,"editing"),true))
                throw new InvalidOperationException("Synthetic hidden template test did not settle; unsafe close not attempted.");
            w.Close();
        }
    }
    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        const string variable="BOMDESK_REVIEW_SETTINGS";
        string? originalEnv=Environment.GetEnvironmentVariable(variable);
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(originalEnv)||
           !string.Equals(Path.GetFullPath(originalEnv),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated offline template QA settings root required.");
        string child=Path.Combine(freshSettingsRoot,"offline-sidebar-template-hidden-settings");
        if(File.Exists(child)||Directory.Exists(child))throw new IOException("Hidden template QA child root is not fresh.");
        var ui=T("UiText");var theme=T("BomTheme");
        string originalLanguage=(string)ui.GetProperty("Code",F)!.GetValue(null)!;string originalTheme=(string)theme.GetProperty("Current",F)!.GetValue(null)!;
        byte[]? Preference(string n){string path=Path.Combine(freshSettingsRoot,n);return File.Exists(path)?File.ReadAllBytes(path):null;}
        bool Same(byte[]? x,byte[]? y)=>x==null?y==null:y!=null&&x.SequenceEqual(y);
        var app=Application.Current??throw new InvalidOperationException("Generated hidden QA application required.");
        Color? SidebarResource()=>app.TryFindResource("tone.Sidebar") is SolidColorBrush b?b.Color:null;
        string? LanguageResource()=>app.TryFindResource("ui.CompanyOffline") as string;
        Color? beforeSidebar=SidebarResource();string? beforeCaption=LanguageResource();
        byte[]? beforeLanguage=Preference("language-v1.json"),beforeTheme=Preference("theme-v1.json");
        Directory.CreateDirectory(child);Environment.SetEnvironmentVariable(variable,child);
        try{RunCase("en","dark","light",check);RunCase("ko","light","dark",check);}
        finally
        {
            Environment.SetEnvironmentVariable(variable,originalEnv);
            ui.GetMethod("Apply",F)!.Invoke(null,[originalLanguage,false]);
            theme.GetMethod("Apply",F)!.Invoke(null,[originalTheme,false]);
        }
        check(Equals(Environment.GetEnvironmentVariable(variable),originalEnv)&&Equals(ui.GetProperty("Code",F)!.GetValue(null),originalLanguage)&&
              Equals(theme.GetProperty("Current",F)!.GetValue(null),originalTheme)&&Same(beforeLanguage,Preference("language-v1.json"))&&Same(beforeTheme,Preference("theme-v1.json"))&&
              beforeSidebar.HasValue&&beforeSidebar==SidebarResource()&&!string.IsNullOrEmpty(beforeCaption)&&beforeCaption==LanguageResource(),
              "offline template hidden restores generated parent preferences/resources");
    }
}

