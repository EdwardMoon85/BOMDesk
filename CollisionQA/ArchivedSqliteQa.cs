using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CertDesk.Client;

internal static class ArchivedSqliteQa
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Type WindowType = typeof(BomDeskWindow);
    private static object? Prop(object target,string key)=>target.GetType().GetProperty(key,All)!.GetValue(target);
    private static object? Field(object target,string key)=>target.GetType().GetField(key,All)!.GetValue(target);

    private static void Wait(Task task)
    {
        if (!task.IsCompleted) {
            var deadline=Stopwatch.StartNew();
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(20)};
            timer.Tick+=(_,_)=> {if(task.IsCompleted||deadline.Elapsed>TimeSpan.FromSeconds(20))frame.Continue=false;};
            timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
            if(!task.IsCompleted)throw new TimeoutException("Timed out in the generated SQLite fixture.");
        }
        task.GetAwaiter().GetResult();
    }

    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        Directory.CreateDirectory(freshSettingsRoot);
        string db=Path.Combine(freshSettingsRoot,"archived-revision-fixture.sqlite");
        if(File.Exists(db)||Directory.Exists(db))throw new IOException("Fixture path is not fresh.");
        var assembly=WindowType.Assembly;
        var databaseType=assembly.GetType("EmbeddedDatabase",true)!;
        object NewDatabase()=>Activator.CreateInstance(databaseType,All,null,[db],CultureInfo.InvariantCulture)!;
        _=NewDatabase();
        const string rootId="11111111111111111111111111111111";
        var dbType=assembly.GetType("Db",true)!;
        using(var connection=(IDisposable)Activator.CreateInstance(dbType,All,null,[db,false,false],CultureInfo.InvariantCulture)!) {
            void Sql(string statement,params object[] args)=>dbType.GetMethod("Exec",All)!.Invoke(connection,[statement,args]);
            Sql("INSERT INTO projects(id,name,created) VALUES(?,?,?)",rootId,"Generated assembly","2001-01-01");
            Sql("INSERT INTO parts(id,project_id,number,name,vendor,model,kind,revision,drawing) VALUES(?,?,?,?,?,?,?,?,?)","part-1",rootId,"0001","Synthetic bracket","","","구매품","","");
        }
        Window View(string id) {
            var win=(Window)Activator.CreateInstance(WindowType,All,null,[NewDatabase()],CultureInfo.InvariantCulture)!;
            WindowType.GetProperty("QaPrompt",All)!.SetValue(win,new Func<string,string,string?>((_,_)=>"Generated quantity change"));
            Wait((Task)WindowType.GetMethod("Open",All)!.Invoke(win,[id])!);
            return win;
        }
        void Click(Window w,string key){((Button)w.FindName(key)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Wait((Task)Prop(w,"Last")!);}
        object? Current(Window w)=>Prop(w,"CurrentDoc");
        string Write(Window w,string qty) {
            Click(w,"EditBtn");
            var row=((IList)Field(w,"rows")!)[0]!;
            row.GetType().GetProperty("Unit")!.SetValue(row,"EA");row.GetType().GetProperty("Quantity")!.SetValue(row,qty);
            Click(w,"SaveBtn");
            var snap=Current(w)??throw new InvalidOperationException("Expected confirmed synthetic write.");
            return (string)Prop(snap,"Id")!;
        }
        var first=View(rootId);var r2=Write(first,"2");
        var second=View(r2);var r3=Write(second,"3");
        check(r2!=r3&&r2!=rootId&&r3!=rootId,"SQLite: two editors wrote distinct R2 and R3 records");
        Click(first,"RefreshBtn");var confirmed=Current(first);
        check(confirmed!=null&&Equals(Prop(confirmed,"Id"),r2)&&Equals(Prop(confirmed,"Revision"),2)&&Equals(Prop(confirmed,"Archived"),true),"SQLite: first editor still displays archived R2 after R3 commit");
        var list=(IList)Field(first,"list")!;
        check(list.Count==1&&Equals(Prop(list[0]!,"Id"),r3)&&((ListBox)first.FindName("Projects")).SelectedItem==null,"SQLite: list contains only R3, never auto-selects it");
        check(confirmed!=null&&Equals(Prop(((IList)Prop(confirmed,"Rows")!)[0]!,"Quantity"),"2")&&!((Button)first.FindName("EditBtn")).IsEnabled,"SQLite: R2 quantity remains 2 and its Edit button is disabled");
        Click(first,"RefreshBtn");confirmed=Current(first);
        check(confirmed!=null&&Equals(Prop(confirmed,"Id"),r2)&&((IList)Prop(confirmed,"History")!).Count==3,"SQLite: repeat refresh adds no revision and holds R2");
        check(Equals(Prop(Current(second)!,"Id"),r3)&&Equals(Prop(((IList)Prop(Current(second)!,"Rows")!)[0]!,"Quantity"),"3"),"SQLite: second editor retains its own R3");
    }
}
