using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CertDesk.Client;

// A test-only response gate around the existing fictional repositories.
// No visible window, real database, OS dialogs, or company/network calls.
public class MayWriteCloseGateFake : DispatchProxy
{
    public object Inner = null!;
    public readonly List<string> Calls = [];
    public int Disposes;
    private string? armed;
    private object? completion;
    private Task? actual;
    public bool Pending => completion!=null && actual?.IsCompletedSuccessfully==true;
    public void Arm(string name)
    {
        if(armed!=null||completion!=null)throw new InvalidOperationException("Synthetic response gate already armed.");
        armed=name;
    }
    public void Release(bool failure=false)
    {
        if(!Pending)throw new InvalidOperationException("Synthetic result is not ready.");
        var source=completion!;
        var value=actual!.GetType().GetProperty("Result")!.GetValue(actual);
        completion=null;actual=null;
        if(failure)source.GetType().GetMethod("SetException",[typeof(Exception)])!.Invoke(source,[new IOException("Synthetic held response failure.")]);
        else source.GetType().GetMethod("SetResult")!.Invoke(source,[value]);
    }
    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if(method==null)return null;
        Calls.Add(method.Name);
        if(method.Name=="Dispose")Disposes++;
        try
        {
            var result=method.Invoke(Inner,args);
            if(method.Name!=armed)return result;
            armed=null;actual=(Task)result!;
            completion=Activator.CreateInstance(typeof(TaskCompletionSource<>).MakeGenericType(method.ReturnType.GenericTypeArguments[0]),
                [TaskCreationOptions.RunContinuationsAsynchronously])!;
            return completion.GetType().GetProperty("Task")!.GetValue(completion);
        }
        catch(TargetInvocationException e)when(e.InnerException!=null)
        { ExceptionDispatchInfo.Capture(e.InnerException).Throw();throw; }
    }
}

internal static class MayWriteCloseQa
{
    private const BindingFlags F=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    private static readonly Type WindowType=typeof(BomDeskWindow);
    private static Type T(string name)=>WindowType.Assembly.GetType("CertDesk.Client."+name,true)!;
    private static object? Field(object w,string name)=>w.GetType().GetField(name,F)!.GetValue(w);
    private static object? Prop(object? w,string name)=>w?.GetType().GetProperty(name,F)?.GetValue(w);
    private static string? Id(object? value)=>Prop(value,"Id") as string;
    private static object? Doc(Window w)=>Prop(w,"CurrentDoc");
    private static TextBlock Notice(Window w)=>(TextBlock)w.FindName("Notice");
    private static string Caption(string key)=>(string)T("UiText").GetMethod("Get",F)!.Invoke(null,[key])!;
    private static bool Working(Window w)=>Equals(Field(w,"working"),true);
    private static string WaitText(bool english)=>english
        ?"A BOM operation is still in progress. Wait for it to finish before closing."
        :"BOM 처리 중입니다. 작업이 완료된 후 창을 닫아 주세요.";
    private static void Pump(Func<bool> condition)
    {
        if(condition())return;
        var frame=new DispatcherFrame();var elapsed=Stopwatch.StartNew();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
        timer.Tick+=(_,_)=>{if(condition()||elapsed.Elapsed>TimeSpan.FromSeconds(15))frame.Continue=false;};
        timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
        if(!condition())throw new TimeoutException("Synthetic hidden Close response timed out.");
    }
    private static void Wait(Task task){Pump(()=>task.IsCompleted);task.GetAwaiter().GetResult();}
    private static Task Last(Window w)=>(Task)Prop(w,"Last")!;
    private static void Click(Window w,string name)
        =>((Button)w.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void LoadOther(Window w,string id)
        =>Wait((Task)WindowType.GetMethod("LoadProjects",F)!.Invoke(w,[id])!);
    private static void GateReady(MayWriteCloseGateFake gate)=>Pump(()=>gate.Pending);
    private static (Window Window,MayWriteCloseGateFake Gate) Create(object inner,bool english,string? selected)
    {
        var iface=T("IDeskRepository");
        var handle=DispatchProxy.Create(iface,typeof(MayWriteCloseGateFake));var gate=(MayWriteCloseGateFake)handle;gate.Inner=inner;
        var w=(Window)WindowType.GetConstructors(F).Single(c=>c.GetParameters() is [{ParameterType:var t},_]&&t==iface).Invoke([handle,null]);
        ((ComboBox)w.FindName("Lang")).SelectedIndex=english?1:0;
        if(selected!=null)LoadOther(w,selected);
        gate.Calls.Clear();return(w,gate);
    }
    private static (Window Window,MayWriteCloseGateFake Gate,SampleFreshnessFake Repo) Sample(bool english)
    {
        var handle=DispatchProxy.Create(T("IDeskRepository"),typeof(SampleFreshnessFake));var fake=(SampleFreshnessFake)handle;
        fake.SampleName=english?"Sample BOM · Assembly station":"비전 검사 스테이션 · 예시";
        fake.ExpectedCsvSha=english?"41278EC31191E9ADB18978734111C848C9A74DEA4FAE33193F08A64AFFD9CB9F":"E25F3A4709DB7B3F045DA5A47B1FC038EE2861481E3BC4123A6B6358B767078C";
        var(w,gate)=Create(handle,english,SampleFreshnessFake.Other);fake.Calls.Clear();return(w,gate,fake);
    }
    private static (Window Window,MayWriteCloseGateFake Gate,FakeDesk Repo) Other(bool english,bool revisions)
    {
        var handle=DispatchProxy.Create(T("IDeskRepository"),typeof(FakeDesk));var fake=(FakeDesk)handle;
        fake.RevisionMode=revisions;fake.Created=!revisions;fake.FileImport=!revisions;fake.Returned=FakeDesk.New;
        var(w,gate)=Create(handle,english,FakeDesk.Other);return(w,gate,fake);
    }
    private sealed class CloseProbe
    {
        private readonly Window w;private readonly MayWriteCloseGateFake gate;
        public int Closing,Closed;public bool Cancelled;
        public CloseProbe(Window window,MayWriteCloseGateFake repository)
        {
            w=window;gate=repository;
            w.Closing+=(_,e)=>{Closing++;Cancelled=e.Cancel;};
            w.Closed+=(_,_)=>Closed++;
        }
        public bool Veto=>Closing>0&&Closed==0&&Cancelled&&gate.Disposes==0;
        public bool Attempt()
        {
            if(Closed!=0)return false;
            int before=Closing;w.Close();
            // A real Closing event is indispensable; never infer Close from hidden visibility.
            if(Closing!=before+1)throw new InvalidOperationException("Actual headless Closing event did not occur.");
            return Veto;
        }
        public bool SettledClose()
        {
            if(Closed!=0)return false;
            Attempt();return Closed==1&&!Cancelled&&gate.Disposes==1&&!w.IsVisible;
        }
        public void Cleanup()
        {
            if(gate.Pending)gate.Release();
            if(!Last(w).IsCompleted)Wait(Last(w));
            if(Closed==0)
            {
                if(Equals(Field(w,"editing"),true))
                {
                    var cancel=(Button)w.FindName("CancelBtn");
                    if(cancel.IsEnabled){Click(w,"CancelBtn");Wait(Last(w));}
                }
                if(Equals(Field(w,"editing"),true)&&Equals(Prop(w,"HasChanges"),true))
                    throw new InvalidOperationException("Synthetic cleanup must not open a dirty-draft prompt.");
                w.Close();
            }
        }
    }
    private static bool ExactCreated(Window w,string id)
        =>Id(Doc(w))==id&&Equals(Prop(Doc(w),"Family"),id)&&Equals(Prop(Doc(w),"Revision"),1)&&
          Id(Field(w,"displayedReceipt"))==id&&Field(w,"savedReceipt")==null&&Notice(w).Text==Caption("NewCreated");
    private static bool ExactPending(Window w,string id,string family,int revision)
        =>Id(Field(w,"savedReceipt"))==id&&Equals(Prop(Field(w,"savedReceipt"),"Family"),family)&&
          Equals(Prop(Field(w,"savedReceipt"),"Revision"),revision)&&Notice(w).Text==Caption("SavedWaiting");

    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        const string variable="BOMDESK_REVIEW_SETTINGS";
        string? environment=Environment.GetEnvironmentVariable(variable);
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(environment)||
            !string.Equals(Path.GetFullPath(environment),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated QA settings root required.");
        string child=Path.Combine(freshSettingsRoot,"may-write-close-headless-settings");
        if(File.Exists(child)||Directory.Exists(child))throw new IOException("Generated Close QA settings root must be fresh.");
        string originalLanguage=(string)T("UiText").GetProperty("Code",F)!.GetValue(null)!;
        string originalTheme=(string)T("BomTheme").GetProperty("Current",F)!.GetValue(null)!;
        string parentLanguage=Path.Combine(freshSettingsRoot,"language-v1.json"),parentTheme=Path.Combine(freshSettingsRoot,"theme-v1.json");
        byte[]? ReadPref(string p)=>File.Exists(p)?File.ReadAllBytes(p):null;
        bool Same(byte[]? a,byte[]? b)=>a==null?b==null:b!=null&&a.SequenceEqual(b);
        byte[]? previousLanguage=ReadPref(parentLanguage),previousTheme=ReadPref(parentTheme);
        var context=SynchronizationContext.Current;
        Directory.CreateDirectory(child);string csv=Path.Combine(child,"fictional-close-lifecycle.csv");
        File.WriteAllText(csv,"0015,typed row 0015\r\n",new UTF8Encoding(false));
        Environment.SetEnvironmentVariable(variable,child);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        try
        {
            foreach(bool english in new[]{true,false})
            {
                string label="may-write close "+(english?"EN":"KO")+" ";
                // Fresh-zero Sample. Before actual fake Import, no close or disposal is allowed.
                {
                    var(w,gate,repo)=Sample(english);var probe=new CloseProbe(w,gate);
                    try
                    {
                        gate.Arm("Projects");Click(w,"SampleBtn");GateReady(gate);
                        bool veto=probe.Attempt();
                        check(veto&&Working(w)&&repo.Imports==0&&Id(Doc(w))==SampleFreshnessFake.Other&&
                              gate.Calls.SequenceEqual(new[]{"Projects"})&&Notice(w).Text==WaitText(english)&&!w.IsVisible,
                              label+"sample prewrite: actual hidden Close veto, exact prior view, no Import/Dispose and wait");
                        gate.Calls.Add(veto?"TEST:VETO":"TEST:CLOSED");
                        gate.Release();Wait(Last(w));
                        check(probe.Closed==0&&gate.Disposes==0&&repo.Imports==1&&repo.ExactImportPayload&&
                              ExactCreated(w,SampleFreshnessFake.Created)&&!Working(w)&&
                              gate.Calls.SequenceEqual(new[]{"Projects","TEST:VETO","Import","Projects","Snapshot"}),
                              label+"sample prewrite: exact single fake create and receipt before accepted Close");
                        check(probe.SettledClose()&&repo.Imports==1&&gate.Calls.Last()=="Dispose",
                              label+"sample prewrite: settled ordinary Close exactly once");
                    }
                    finally{probe.Cleanup();}
                }
                // Simulated committed create held; then hold the receipt read and deliberately fail it.
                {
                    var(w,gate,repo)=Sample(english);var probe=new CloseProbe(w,gate);
                    try
                    {
                        gate.Arm("Import");Click(w,"SampleBtn");GateReady(gate);
                        bool veto=probe.Attempt();
                        check(veto&&repo.Imports==1&&repo.ExactImportPayload&&Working(w)&&Field(w,"savedReceipt")==null&&
                              Id(Doc(w))==SampleFreshnessFake.Other&&Notice(w).Text==WaitText(english),
                              label+"sample response: close veto while fake committed response pending");
                        gate.Release();gate.Arm("Projects");GateReady(gate);
                        bool receiptVeto=probe.Attempt();
                        check(receiptVeto&&Working(w)&&ExactPending(w,SampleFreshnessFake.Created,SampleFreshnessFake.Created,1)&&repo.Imports==1,
                              label+"sample receipt: active Close veto retains exact SavedWaiting priority");
                        gate.Release(failure:true);Wait(Last(w));
                        check(!Working(w)&&ExactPending(w,SampleFreshnessFake.Created,SampleFreshnessFake.Created,1)&&
                              repo.Imports==1&&probe.SettledClose(),
                              label+"sample receipt failure: pending ticket settled, ordinary Close allowed and no duplicate");
                    }
                    finally{probe.Cleanup();}
                }
                // Ordinary file import uses the same actual handler and established generated fake input.
                {
                    var(w,gate,repo)=Other(english,false);var probe=new CloseProbe(w,gate);
                    try
                    {
                        WindowType.GetProperty("QaFile",F)!.SetValue(w,new Func<bool,string?>(save=>save?null:csv));
                        WindowType.GetProperty("QaPrompt",F)!.SetValue(w,new Func<string,string,string?>((_,_)=>repo.Name));
                        gate.Arm("Import");Click(w,"ImportBtn");GateReady(gate);bool veto=probe.Attempt();
                        check(veto&&Working(w)&&repo.Imports==1&&Id(Doc(w))==FakeDesk.Other&&Field(w,"savedReceipt")==null&&Notice(w).Text==WaitText(english),
                              label+"ordinary import: actual hidden Close veto while response pending");
                        gate.Release();Wait(Last(w));
                        check(probe.Closed==0&&gate.Disposes==0&&ExactCreated(w,FakeDesk.New)&&repo.Imports==1&&!Working(w),
                              label+"ordinary import: exact created receipt before accepted Close");
                        check(probe.SettledClose()&&repo.Imports==1&&repo.Commits==0,
                              label+"ordinary import: settled ordinary Close without duplicate");
                    }
                    finally{probe.Cleanup();}
                }
                // Revision Save: existing dirty/working veto plus exact post-commit receipt protection.
                {
                    var(w,gate,repo)=Other(english,true);var probe=new CloseProbe(w,gate);
                    try
                    {
                        WindowType.GetProperty("QaPrompt",F)!.SetValue(w,new Func<string,string,string?>((_,_)=>"Fictional change"));
                        Click(w,"EditBtn");var row=((IList)Field(w,"rows")!)[0]!;
                        row.GetType().GetProperty("Quantity")!.SetValue(row,"2");
                        gate.Arm("Commit");Click(w,"SaveBtn");GateReady(gate);bool veto=probe.Attempt();
                        check(veto&&Working(w)&&Equals(Field(w,"editing"),true)&&repo.Commits==1&&repo.Imports==0&&Notice(w).Text==WaitText(english),
                              label+"revision save: actual existing Commit veto and neutral wait");
                        gate.Release();gate.Arm("Projects");GateReady(gate);bool receiptVeto=probe.Attempt();
                        check(receiptVeto&&ExactPending(w,FakeDesk.New,FakeDesk.Other,2)&&Working(w)&&repo.Commits==1,
                              label+"revision save: actual receipt Close veto preserves exact R2 ticket");
                        gate.Release();Wait(Last(w));
                        check(probe.Closed==0&&Id(Doc(w))==FakeDesk.New&&Equals(Prop(Doc(w),"Family"),FakeDesk.Other)&&
                              Equals(Prop(Doc(w),"Revision"),2)&&Id(Field(w,"displayedReceipt"))==FakeDesk.New&&
                              Field(w,"savedReceipt")==null&&!Working(w)&&repo.Commits==1&&repo.Imports==0&&probe.SettledClose(),
                              label+"revision save: exact R2 receipt and settled ordinary Close once");
                    }
                    finally{probe.Cleanup();}
                }
                // Ordinary Refresh is read-only and can be closed during its response.
                {
                    var(w,gate,repo)=Sample(english);var probe=new CloseProbe(w,gate);
                    try
                    {
                        gate.Arm("Projects");Click(w,"RefreshBtn");GateReady(gate);probe.Attempt();
                        check(probe.Closed==1&&!probe.Cancelled&&gate.Disposes==1&&repo.Imports==0&&Working(w),
                              label+"read-only refresh: actual hidden Close accepted while read pending");
                        gate.Release();Wait(Last(w));
                        check(repo.Imports==0&&gate.Calls.SequenceEqual(new[]{"Projects","Dispose","Snapshot"})&&Id(Doc(w))==SampleFreshnessFake.Other,
                              label+"read-only refresh: only reads after accepted Close, no Import");
                    }
                    finally{probe.Cleanup();}
                }
                // Pre-write refusal must not trap a window after the action has failed.
                {
                    var(w,gate,repo)=Sample(english);var probe=new CloseProbe(w,gate);
                    try
                    {
                        gate.Arm("Projects");Click(w,"SampleBtn");GateReady(gate);bool veto=probe.Attempt();
                        check(veto&&Working(w)&&repo.Imports==0&&Notice(w).Text==WaitText(english),
                              label+"failed fresh read: actual Close veto and transient wait before response");
                        gate.Release(failure:true);Wait(Last(w));
                        check(!Working(w)&&Id(Doc(w))==SampleFreshnessFake.Other&&repo.Imports==0&&
                              Notice(w).Text==Caption("Unknown")&&probe.SettledClose(),
                              label+"failed fresh read: prior exact view, ordinary error, settled Close");
                    }
                    finally{probe.Cleanup();}
                }
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(context);
            Environment.SetEnvironmentVariable(variable,environment);
            T("UiText").GetMethod("Apply",F)!.Invoke(null,[originalLanguage,false]);
            T("BomTheme").GetMethod("Apply",F)!.Invoke(null,[originalTheme,false]);
            if(!ReferenceEquals(context,SynchronizationContext.Current)||!Equals(Environment.GetEnvironmentVariable(variable),environment)||
               !Equals(T("UiText").GetProperty("Code",F)!.GetValue(null),originalLanguage)||
               !Equals(T("BomTheme").GetProperty("Current",F)!.GetValue(null),originalTheme)||
               !Same(previousLanguage,ReadPref(parentLanguage))||!Same(previousTheme,ReadPref(parentTheme)))
                throw new InvalidOperationException("Parent generated QA preferences/resource or dispatcher context changed.");
        }
    }
}
