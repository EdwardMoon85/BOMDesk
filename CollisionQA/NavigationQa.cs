using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CertDesk.Client;

internal static class NavigationQa
{
    private static Type WindowType=typeof(BomDeskWindow);
    private static object? Field(object o,string n)=>o.GetType().GetField(n,FakeDesk.B)!.GetValue(o);
    private static object? Prop(object o,string n)=>o.GetType().GetProperty(n,FakeDesk.B)!.GetValue(o);
    private static string? Id(object? o)=>o==null?null:(string?)Prop(o,"Id");
    private static object? Doc(Window w)=>Prop(w,"CurrentDoc");
    private static ListBox Projects(Window w)=>(ListBox)w.FindName("Projects");
    private static ComboBox History(Window w)=>(ComboBox)w.FindName("History");
    private static void Wait(Task t)
    {
        if(!t.IsCompleted){
            var watch=Stopwatch.StartNew();var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
            timer.Tick+=(_,_)=>{if(t.IsCompleted||watch.Elapsed>TimeSpan.FromSeconds(15))frame.Continue=false;};
            timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
            if(!t.IsCompleted)throw new TimeoutException("Navigation fixture timed out.");
        }
        t.GetAwaiter().GetResult();
    }
    private static void Load(Window w,string id)=>Wait((Task)WindowType.GetMethod("LoadProjects",FakeDesk.B)!.Invoke(w,[id])!);
    private static void Done(Window w)=>Wait((Task)Prop(w,"Last")!);
    private static void Click(Window w,string n){((Button)w.FindName(n)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Done(w);}
    private static void Select(ListBox p,string id)=>p.SelectedItem=p.Items.Cast<object>().Single(x=>Id(x)==id);
    private static void Select(ComboBox h,string id)=>h.SelectedItem=h.Items.Cast<object>().Single(x=>Id(x)==id);
    private static bool ViewMatches(Window w,string id)=>Id(Doc(w))==id&&Id(History(w).SelectedItem)==id;
    internal static void Run(Action<bool,string> check)
    {
        var iface=WindowType.Assembly.GetType("CertDesk.Client.IDeskRepository",true)!;
        (Window View,FakeDesk Repo) Make(){
            var proxy=DispatchProxy.Create(iface,typeof(FakeDesk));var repo=(FakeDesk)proxy;
            var w=(Window)WindowType.GetConstructors(FakeDesk.B).Single(c=>c.GetParameters() is [{ParameterType:var t},_]&&t==iface).Invoke([proxy,null]);
            return(w,repo);
        }
        {
            var (w,repo)=Make();Load(w,FakeDesk.Other);
            repo.FailSnapshotId=FakeDesk.New;Select(Projects(w),FakeDesk.New);Done(w);
            check(ViewMatches(w,FakeDesk.Other)&&Id(Field(w,"selected"))==FakeDesk.Other,"navigation: read failure retains the previous confirmed snapshot");
            check(Id(Projects(w).SelectedItem)==FakeDesk.Other&&Equals(Field(w,"notice"),"Unknown"),"navigation: project highlight reverts and reports the read error");
            repo.FailSnapshotId=null;Select(Projects(w),FakeDesk.New);Done(w);
            check(ViewMatches(w,FakeDesk.New)&&Id(Projects(w).SelectedItem)==FakeDesk.New,"navigation: project retry succeeds");
        }
        {
            var (w,repo)=Make();repo.RevisionMode=true;repo.ListMode="latest-only";Load(w,FakeDesk.New);
            repo.FailSnapshotId=FakeDesk.Other;Select(History(w),FakeDesk.Other);Done(w);
            check(ViewMatches(w,FakeDesk.New)&&Id(Projects(w).SelectedItem)==FakeDesk.New,"navigation: valid history selection failure reverts to current revision");
            repo.FailSnapshotId=null;Select(History(w),FakeDesk.Other);Done(w);
            check(ViewMatches(w,FakeDesk.Other),"navigation: historical revision retry opens its exact ID");
        }
        {
            var (w,repo)=Make();Load(w,FakeDesk.Other);repo.FailSnapshotId=FakeDesk.New;
            bool threw=false;try{Load(w,FakeDesk.New);}catch(IOException){threw=true;}
            check(threw&&ViewMatches(w,FakeDesk.Other)&&Id(Projects(w).SelectedItem)==FakeDesk.Other&&Id(Field(w,"selected"))==FakeDesk.Other,"navigation: failed full reload publishes neither new selection nor document");
        }
        {
            var (w,repo)=Make();Load(w,FakeDesk.Other);
            WindowType.GetMethod("BeginNew",FakeDesk.B)!.Invoke(w,[repo.Name]);
            var rows=(IList)Field(w,"rows")!;var row=rows[0]!;
            row.GetType().GetProperty("Number")!.SetValue(row,"0015");
            row.GetType().GetProperty("Name")!.SetValue(row,"typed row 0015");
            repo.FailSnapshotId=FakeDesk.Other;Click(w,"CancelBtn");
            check(Doc(w)==null&&Equals(Field(w,"isNew"),true)&&Equals(Prop(w,"HasChanges"),true)&&ReferenceEquals(rows[0],row)&&Equals(Prop(row,"Name"),"typed row 0015"),"navigation: read failure during cancel preserves a dirty new draft");
            check(((Button)w.FindName("SaveBtn")).IsEnabled&&repo.Imports==0&&repo.Commits==0,"navigation: preserved draft remains savable with no unintended write");
            repo.FailSnapshotId=null;Click(w,"CancelBtn");
            check(ViewMatches(w,FakeDesk.Other)&&Equals(Field(w,"isNew"),false)&&Equals(Prop(w,"HasChanges"),false),"navigation: second explicit cancel succeeds after recovery");
        }
        {
            var (w,repo)=Make();repo.RevisionMode=true;repo.ListMode="latest-only";Load(w,FakeDesk.New);
            repo.ListMode="archived-other-head";repo.SnapshotMode="archived";Click(w,"RefreshBtn");
            check(ViewMatches(w,FakeDesk.New)&&Equals(Prop(Doc(w)!,"Archived"),true)&&Id(Projects(w).SelectedItem)==FakeDesk.Successor,"navigation: refresh reads exact archived ID instead of the first unrelated family");
            check(!((Button)w.FindName("EditBtn")).IsEnabled&&repo.Imports==0&&repo.Commits==0,"navigation: archived refresh remains read-only");
        }
        {
            var (w,repo)=Make();Load(w,FakeDesk.Other);repo.SnapshotMode="wrong";
            Select(Projects(w),FakeDesk.New);Done(w);
            check(ViewMatches(w,FakeDesk.Other)&&Id(Projects(w).SelectedItem)==FakeDesk.Other&&Equals(Field(w,"notice"),"Invalid"),"navigation: unexpected snapshot ID is rejected without changing selection");
        }
        {
            var (w,repo)=Make();Load(w,FakeDesk.Other);repo.MalformedHistoryId=FakeDesk.New;
            Select(Projects(w),FakeDesk.New);Done(w);
            check(ViewMatches(w,FakeDesk.Other)&&Id(Projects(w).SelectedItem)==FakeDesk.Other&&Equals(Field(w,"notice"),"Invalid"),"navigation: malformed history identity rejected before updating WPF controls");
        }
    }
}
