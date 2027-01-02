using System.Collections;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using CertDesk.Client;

public class FakeDesk : DispatchProxy
{
    public string Name = "Demo Assembly";
    public bool Created;
    public bool FileImport, Cancelled;
    public bool RevisionMode; public int Commits;
    public string ListMode="visible"; public string SnapshotMode="valid";
    public string? Returned, FailSnapshotId, MalformedHistoryId;
    public readonly List<string> Snapshots = [];
    public int Imports, ProjectLists;
    public const string Other = "11111111111111111111111111111111";
    public const string New = "22222222222222222222222222222222";
    public const string Successor = "33333333333333333333333333333333";
    public const BindingFlags B = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static Type T(string name) => typeof(BomDeskWindow).Assembly.GetType("CertDesk.Client." + name, true)!;
    static object C(string name, params object?[] args) => Activator.CreateInstance(T(name), B, null, args, null)!;
    static Array A(string name, params object[] items) {var result=Array.CreateInstance(T(name),items.Length); for(int i=0;i<items.Length;i++) result.SetValue(items[i],i);return result;}
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method == null || method.Name == "Dispose") return null;
        object value;
        switch(method.Name)
        {
            case "Import":
                Imports++; if (!Equals(args![0],Name) || !(args[1] as string ?? "").Contains("typed row 0015")) throw new InvalidDataException("unexpected submitted draft");
                value=C("ImportOutcome",Returned,Created,"");
                if(FileImport && Cancelled)value.GetType().GetProperty("Cancelled",B)!.SetValue(value,true);break;
            case "Commit":
                Commits++; if(!RevisionMode)throw new InvalidOperationException("unexpected commit");value=New;break;
            case "Projects":
                ProjectLists++;
                if(ListMode=="fail")throw new IOException("synthetic list read failure");
                if(ListMode=="latest-only"){value=A("DeskProject",C("DeskProject",New,Name,2,1));break;}
                if(ListMode=="archived-other-head"){value=A("DeskProject",C("DeskProject","44444444444444444444444444444444","Unrelated",1,1),C("DeskProject",Successor,Name,3,1));break;}
                if(ListMode=="successor"){value=A("DeskProject",C("DeskProject",Successor,Name,3,1));break;}
                if(ListMode=="mismatched-revision"){value=A("DeskProject",C("DeskProject",New,Name,5,1));break;}
                if(ListMode=="missing"){value=A("DeskProject",C("DeskProject",Other,"Other BOM",1,1));break;}
                if(ListMode=="duplicate"){value=A("DeskProject",C("DeskProject",New,Name,1,1),C("DeskProject",New,Name,1,1));break;}
                value=A("DeskProject",C("DeskProject",Other,"First, not new",1,1),C("DeskProject",New,"Saved as alias",RevisionMode?2:1,1));break;
            case "Snapshot":
                var id=(string)args![0]!;Snapshots.Add(id);
                if(id==FailSnapshotId||(SnapshotMode=="fail" && id==New))throw new IOException("synthetic snapshot failure");
                if(SnapshotMode=="wrong")id=Other;
                if(RevisionMode){
                    var first=C("DeskHistory",Other,"Versioned",1,"","","2001-01-01");
                    var history=id==New?A("DeskHistory",first,C("DeskHistory",New,"Versioned",2,Other,"Revision","2001-01-02")):A("DeskHistory",first);
                    bool archived=SnapshotMode=="archived" && id==New;
                    if(archived)history=A("DeskHistory",first,C("DeskHistory",New,"Versioned",2,Other,"Saved","2001-01-02"),C("DeskHistory",Successor,"Versioned",3,New,"Concurrent change","2001-01-03"));
                    var row=C("DeskRow","01","0015","typed row 0015","","","구매품","","","1","EA","",1L);
                    value=C("DeskSnapshot",id,"Versioned",Other,id==New?2:1,1L,archived,history,A("DeskRow",row));break;
                }
                value=C("DeskSnapshot",id,"Saved as alias",id,1,1L,false,
                    A("DeskHistory",C("DeskHistory",id==MalformedHistoryId?Other:id,"Saved as alias",1,"","","2001-01-01")),A("DeskRow"));break;
            default:throw new InvalidOperationException("Unexpected repository call "+method.Name);
        }
        return typeof(Task).GetMethod("FromResult")!.MakeGenericMethod(method.ReturnType.GenericTypeArguments[0]).Invoke(null,[value]);
    }
}
class Program
{
    static int checks,failed;
    static void Check(bool b,string n){checks++;Console.WriteLine((b?"PASS ":"FAIL ")+n);if(!b)failed++;}
    static object? Field(object o,string field)=>o.GetType().GetField(field,FakeDesk.B)!.GetValue(o);
    static object? Prop(object o,string key)=>o.GetType().GetProperty(key,FakeDesk.B)!.GetValue(o);
    [STAThread] static int Main(string[] args)
    {
        if(args.Length!=1||!Path.IsPathFullyQualified(args[0])||Directory.Exists(args[0])||File.Exists(args[0]))return 2;
        Environment.SetEnvironmentVariable("BOMDESK_REVIEW_SETTINGS",args[0]); // No access to the user's settings.
        var a=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var t=typeof(BomDeskWindow);var iface=t.Assembly.GetType("CertDesk.Client.IDeskRepository",true)!;
        foreach(var scenario in new[]{("existing",false,(string?)FakeDesk.Other),("cancel",false,(string?)null),("created",true,(string?)FakeDesk.New)}){
            var instance=DispatchProxy.Create(iface,typeof(FakeDesk));var repo=(FakeDesk)instance;repo.Created=scenario.Item2;repo.Returned=scenario.Item3;
            var w=(Window)t.GetConstructors(FakeDesk.B).Single(c=>c.GetParameters() is [{ParameterType:var p},_]&&p==iface).Invoke([instance,null]);
            t.GetMethod("BeginNew",FakeDesk.B)!.Invoke(w,[repo.Name]);var rows=(IList)Field(w,"rows")!;var original=rows[0]!;
            original.GetType().GetProperty("Number")!.SetValue(original,"0015");
            original.GetType().GetProperty("Name")!.SetValue(original,"typed row 0015");
            var save=(Button)w.FindName("SaveBtn");Check(save.IsEnabled,scenario.Item1+": real WPF Save enabled");
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));((Task)Prop(w,"Last")!).GetAwaiter().GetResult();
            Check(repo.Imports==1,scenario.Item1+": one call to synthetic repository");
            if(!repo.Created){
                Check(repo.Snapshots.Count==0&&repo.ProjectLists==0,scenario.Item1+": no project reload");
                Check((bool)Field(w,"isNew")!&&(bool)Prop(w,"HasChanges")!&&Equals(Field(w,"newName"),repo.Name),scenario.Item1+": name and dirty draft kept");
                Check(rows.Count==1&&ReferenceEquals(original,rows[0])&&Equals(Prop(original,"Number"),"0015")&&Equals(Prop(original,"Name"),"typed row 0015"),scenario.Item1+": input row identity and content kept");
                Check(Equals(Field(w,"notice"),"DraftNotSaved")&&((TextBlock)w.FindName("Notice")).Text.Contains("Your draft rows"),scenario.Item1+": localized notice is not saved");
            }else{
                Check(repo.ProjectLists==1&&repo.Snapshots.SequenceEqual([FakeDesk.New]),"created: open written project, not first list item");
                Check(Equals(Prop(Prop(w,"CurrentDoc")!,"Id"),FakeDesk.New)&&!(bool)Prop(w,"HasChanges")!&&Equals(Field(w,"notice"),"SavedRev"),"created: saved revision displayed");
            }
            Check(!w.IsVisible,scenario.Item1+": headless throughout");
        }
        foreach (var scenario in new[]{"missing","duplicate","list-failure","snapshot-failure","wrong-snapshot","manual-other","mismatched-revision"}){
            var instance=DispatchProxy.Create(iface,typeof(FakeDesk));var repo=(FakeDesk)instance;repo.Created=true;repo.Returned=FakeDesk.New;
            repo.ListMode=scenario switch{"missing" or "manual-other"=>"missing","duplicate"=>"duplicate","list-failure"=>"fail","mismatched-revision"=>"mismatched-revision",_=>"visible"};
            repo.SnapshotMode=scenario switch{"snapshot-failure" or "manual-other" or "missing"=>"fail","wrong-snapshot"=>"wrong",_=>"valid"};
            var win=(Window)t.GetConstructors(FakeDesk.B).Single(c=>c.GetParameters() is [{ParameterType:var p},_] && p==iface).Invoke([instance,null]);
            t.GetMethod("BeginNew",FakeDesk.B)!.Invoke(win,[repo.Name]);
            var rows=(IList)Field(win,"rows")!;var item=rows[0]!;
            item.GetType().GetProperty("Number")!.SetValue(item,"0015");item.GetType().GetProperty("Name")!.SetValue(item,"typed row 0015");
            void Click(string name){var b=(Button)win.FindName(name);b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));((Task)Prop(win,"Last")!).GetAwaiter().GetResult();}
            Click("SaveBtn");
            Check(repo.Imports==1 && Prop(win,"CurrentDoc")==null && !repo.Snapshots.Contains(FakeDesk.Other),scenario+": do not display an unrelated BOM after save");
            Check(!(bool)Prop(win,"HasChanges")! && !((Button)win.FindName("SaveBtn")).IsEnabled && Equals(Field(win,"notice"),"SavedWaiting"),scenario+": committed and readback pending (no false revision)");
            Click("SaveBtn"); Click("RefreshBtn");
            Check(repo.Imports==1 && Prop(win,"CurrentDoc")==null && !repo.Snapshots.Contains(FakeDesk.Other),scenario+": retry only reads");
            if(scenario=="manual-other"){
                var projects=(ListBox)win.FindName("Projects");projects.SelectedIndex=0;((Task)Prop(win,"Last")!).GetAwaiter().GetResult();
                Check(Equals(Prop(Prop(win,"CurrentDoc")!,"Id"),FakeDesk.Other) && Field(win,"savedReceipt")==null,scenario+": explicit user choice can leave pending state");
            }else{
                repo.ListMode="visible";repo.SnapshotMode="valid";Click("RefreshBtn");
                Check(repo.Imports==1 && Equals(Prop(Prop(win,"CurrentDoc")!,"Id"),FakeDesk.New) && Equals(Field(win,"notice"),"SavedRev"),scenario+": exact saved BOM shown after recovery");
            }
            Check(!win.IsVisible,scenario+": did not show a window");
        }
        {
            var instance=DispatchProxy.Create(iface,typeof(FakeDesk));var repo=(FakeDesk)instance;repo.RevisionMode=true;repo.ListMode="missing";repo.SnapshotMode="fail";
            var w=(Window)t.GetConstructors(FakeDesk.B).Single(c=>c.GetParameters() is [{ParameterType:var p},_]&&p==iface).Invoke([instance,null]);
            t.GetProperty("QaPrompt",FakeDesk.B)!.SetValue(w,new Func<string,string,string?>((_,_)=>"fixture change"));
            ((Task)t.GetMethod("Open",FakeDesk.B)!.Invoke(w,[FakeDesk.Other])!).GetAwaiter().GetResult();
            void Click(string n){((Button)w.FindName(n)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));((Task)Prop(w,"Last")!).GetAwaiter().GetResult();}
            Click("EditBtn");var row=((IList)Field(w,"rows")!)[0]!;row.GetType().GetProperty("Quantity")!.SetValue(row,"2");
            Click("SaveBtn");Check(repo.Commits==1&&repo.Imports==0&&Prop(w,"CurrentDoc")==null&&Equals(Field(w,"notice"),"SavedWaiting"),"revision Save: no fallback to previous revision");
            Click("SaveBtn");Click("RefreshBtn");Check(repo.Commits==1&&repo.Imports==0,"revision pending: no repeat commit");
            repo.ListMode="visible";repo.SnapshotMode="valid";Click("RefreshBtn");var doc=Prop(w,"CurrentDoc");
            Check(doc!=null&&Equals(Prop(doc,"Id"),FakeDesk.New)&&Equals(Prop(doc,"Family"),FakeDesk.Other)&&Equals(Prop(doc,"Revision"),2)&&Equals(Field(w,"notice"),"SavedRev"),"revision recovery: exact successor and family");
        }
        {
            var instance=DispatchProxy.Create(iface,typeof(FakeDesk));var repo=(FakeDesk)instance;
            repo.RevisionMode=true;repo.ListMode="successor";repo.SnapshotMode="archived";
            var w=(Window)t.GetConstructors(FakeDesk.B).Single(c=>c.GetParameters() is [{ParameterType:var p},_]&&p==iface).Invoke([instance,null]);
            t.GetProperty("QaPrompt",FakeDesk.B)!.SetValue(w,new Func<string,string,string?>((_,_)=>"saved before concurrent change"));
            ((Task)t.GetMethod("Open",FakeDesk.B)!.Invoke(w,[FakeDesk.Other])!).GetAwaiter().GetResult();
            void Click(string n){((Button)w.FindName(n)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));((Task)Prop(w,"Last")!).GetAwaiter().GetResult();}
            Click("EditBtn");var row=((IList)Field(w,"rows")!)[0]!;row.GetType().GetProperty("Quantity")!.SetValue(row,"2");Click("SaveBtn");
            var doc=Prop(w,"CurrentDoc");
            Check(doc!=null&&Equals(Prop(doc,"Id"),FakeDesk.New)&&Equals(Prop(doc,"Family"),FakeDesk.Other)&&Equals(Prop(doc,"Revision"),2)&&Equals(Prop(doc,"Archived"),true),"concurrent R3: exact R2 snapshot opens read-only");
            Check(!((Button)w.FindName("EditBtn")).IsEnabled&&((ListBox)w.FindName("Projects")).SelectedIndex<0,"concurrent R3: no auto-selection of R3 and no editing archived R2");
            Check(Equals(Field(w,"notice"),"SavedRev")&&repo.Commits==1&&!repo.Snapshots.Contains(FakeDesk.Successor),"concurrent R3: acknowledged R2 revision only");
            Click("RefreshBtn");doc=Prop(w,"CurrentDoc");
            Check(doc!=null&&Equals(Prop(doc,"Id"),FakeDesk.New)&&repo.Commits==1&&!repo.Snapshots.Contains(FakeDesk.Successor),"refresh on archived R2 stays on R2 without issuing another write");
            repo.SnapshotMode="fail";Click("RefreshBtn");
            Check(Prop(w,"CurrentDoc")==null&&Equals(Field(w,"notice"),"SavedWaiting")&&repo.Commits==1,"missing R2 snapshot: clears view and waits without repeating save");
            repo.SnapshotMode="archived";Click("RefreshBtn");doc=Prop(w,"CurrentDoc");
            Check(doc!=null&&Equals(Prop(doc,"Id"),FakeDesk.New)&&repo.Commits==1,"delayed R2 snapshot recovers with R3-only list");
        }
        ArchivedSqliteQa.Run(args[0],Check);
        // A real file read may queue the remainder of the Click handler on the WPF dispatcher.
        // Do not block that dispatcher while waiting for the import or its read-only refresh.
        static void AwaitClick(Window w,string button){
            ((Button)w.FindName(button)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var run=(Task)Prop(w,"Last")!;if(!run.IsCompleted){
                var frame=new System.Windows.Threading.DispatcherFrame();
                var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
                timer.Tick+=(_,_)=>frame.Continue=false;
                _=run.ContinueWith(_=>w.Dispatcher.BeginInvoke(new Action(()=>frame.Continue=false)),TaskScheduler.Default);
                timer.Start();try{System.Windows.Threading.Dispatcher.PushFrame(frame);}finally{timer.Stop();}
                if(!run.IsCompleted)throw new TimeoutException("Import event did not complete.");
            }
            run.GetAwaiter().GetResult();
        }
        Directory.CreateDirectory(args[0]);
        string fixture=Path.Combine(args[0],"synthetic-file-import.csv");
        using(var fs=new FileStream(fixture,FileMode.CreateNew,FileAccess.Write))using(var sw=new StreamWriter(fs))sw.WriteLine("0015,typed row 0015");
        foreach(var scenario in new[]{"created","existing","existing-historical","cancel","failure","wrong-snapshot","created-delayed"}){
            var instance=DispatchProxy.Create(iface,typeof(FakeDesk));var repo=(FakeDesk)instance;
            repo.FileImport=true;repo.Created=scenario.StartsWith("created");repo.Cancelled=scenario=="cancel";
            repo.Returned=scenario switch{"cancel" or "failure"=>null,"existing-historical"=>FakeDesk.Other,_=>FakeDesk.New};
            if(scenario=="existing-historical"){repo.RevisionMode=true;repo.ListMode="latest-only";}
            if(scenario=="wrong-snapshot")repo.SnapshotMode="wrong";
            if(scenario=="created-delayed"){repo.ListMode="missing";repo.SnapshotMode="fail";}
            var w=(Window)t.GetConstructors(FakeDesk.B).Single(c=>c.GetParameters() is [{ParameterType:var q},_]&&q==iface).Invoke([instance,null]);
            t.GetProperty("QaFile",FakeDesk.B)!.SetValue(w,new Func<bool,string?>(_=>fixture));
            t.GetProperty("QaPrompt",FakeDesk.B)!.SetValue(w,new Func<string,string,string?>((_,_)=>repo.Name));
            AwaitClick(w,"ImportBtn");
            string expected=scenario switch{"created"=>"NewCreated","existing" or "existing-historical"=>"ImportOpenedExisting","cancel"=>"ImportCancelled","failure"=>"ImportFail","wrong-snapshot"=>"ImportNotOpened",_=>"SavedWaiting"};
            Check(Equals(Field(w,"notice"),expected),scenario+": precise file import notice");
            var doc=Prop(w,"CurrentDoc");
            Check(scenario is "created" or "existing" or "existing-historical" ? doc!=null&&Equals(Prop(doc,"Id"),repo.Returned):doc==null,scenario+": only the chosen BOM may be shown");
            Check(repo.Imports==1 && repo.Commits==0 && (scenario is not ("cancel" or "failure") || (repo.ProjectLists==0 && repo.Snapshots.Count==0)),scenario+": one import with no cancellation/error navigation");
            if(scenario=="created-delayed"){
                repo.Created=false;repo.Cancelled=true;repo.Returned=null;AwaitClick(w,"ImportBtn");
                Check(repo.Imports==2&&Field(w,"savedReceipt")!=null&&Equals(Field(w,"notice"),"ImportCancelled"),"cancelled second import keeps prior read-only receipt");
                repo.ListMode="visible";repo.SnapshotMode="valid";AwaitClick(w,"RefreshBtn");doc=Prop(w,"CurrentDoc");
                Check(repo.Imports==2&&doc!=null&&Equals(Prop(doc,"Id"),FakeDesk.New)&&Equals(Field(w,"notice"),"NewCreated"),"import readback: refresh opens only the written BOM without importing again");
            }
        }
        NavigationQa.Run(Check);
        RevisionPairQa.Run(Check);
        DraftStateQa.Run(Check);
        DraftRowTransactionQa.Run(Check);
        MultilineStorageQa.Run(args[0],Check);
        XlsxCoordinateQa.Run(typeof(BomDeskWindow).Assembly,Check);
        NotesRawIntegrityQa.Run(typeof(BomDeskWindow).Assembly,args[0],Check);
        XlsxCoordinateQa.RunNoticeContract(typeof(BomDeskWindow).Assembly,Check);
        ReservedMarkerQa.Run(typeof(BomDeskWindow).Assembly,args[0],Check);
        MultilineStorageQa.RunCatalogProjection(args[0],Check);
        CatalogPresentationQa.Run(typeof(BomDeskWindow).Assembly,args[0],Check);
        MultilineStorageQa.RunCollisionChoiceIdentity(args[0],Check);
        SampleFreshnessQa.Run(args[0],Check);
        MayWriteCloseQa.Run(args[0],Check);
        SampleRawNameIdentityQa.Run(args[0],Check);
        CentralTitleProjectionQa.Run(args[0],Check);
        OrdinaryNavigationIdentityQa.Run(args[0],Check);
        OrdinaryNavigationUiQa.Run(args[0],Check);
        LocalSelectedOriginQa.Run(args[0],Check);
        SelectedOriginHistoryUiQa.Run(args[0],Check);
        SessionPreferenceInitializationQa.Run(args[0],Check);
        SessionPreferenceInitializationQa.RunNoticeRecovery(args[0],Check);
        SessionPreferenceInitializationQa.RunCompanyLoginNoticeRecovery(args[0],Check);
        LocalTitleInputQa.Run(args[0],Check);
        OfflineSidebarTemplateQa.Run(args[0],Check);
        ManualDraftUnitQa.Run(args[0],Check);
        SavedQuantityIssueQa.Run(args[0],Check);
        OfflineRowNoticeQa.Run(args[0],Check);
        CompanyWelcomeQa.Run(args[0],Check);
        Console.WriteLine($"Checks {checks}, failed {failed}");return failed==0?0:1;
    }
}
