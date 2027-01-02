using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CertDesk.Client;

// Hidden actual local repository and actual Save event only. No physical input, real DB,
// real company/network, screenshots, or raw synthetic inputs/results/errors in output.
internal static class ManualDraftUnitQa
{
    static readonly Type Win=typeof(BomDeskWindow);
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static Type T(string n)=>Win.Assembly.GetType(n,true)!;
    static object? Prop(object? x,string n)=>x?.GetType().GetProperty(n,F)?.GetValue(x);
    static string S(object? x,string n)=>Prop(x,n)?.ToString()??"";
    static object? Field(Window w,string n)=>Win.GetField(n,F)!.GetValue(w);
    static object New(string n,params object?[] a)=>Activator.CreateInstance(T(n),F,null,a,null)!;
    static object? Call(Type t,object? o,string n,params object?[] a)=>t.GetMethod(n,F)!.Invoke(o,a);
    static TControl C<TControl>(Window w,string n) where TControl:FrameworkElement=>(TControl)w.FindName(n);
    static string Caption(string k)=>(string)Call(T("CertDesk.Client.UiText"),null,"Get",k)!;
    static void Put(object x,string n,string v)=>x.GetType().GetProperty(n,F)!.SetValue(x,v);
    static string Sha(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    static string Hex(string x)=>Convert.ToHexString(Encoding.UTF8.GetBytes(x));
    static object[] Rows(Window w)=>((IEnumerable)Field(w,"rows")!).Cast<object>().ToArray();
    static object? Doc(Window w)=>Prop(w,"CurrentDoc");
    static object[] DocRows(Window w)=>Prop(Doc(w),"Rows") is IEnumerable v?v.Cast<object>().ToArray():[];
    static bool Editing(Window w)=>Equals(Field(w,"editing"),true);
    static bool IsNew(Window w)=>Equals(Field(w,"isNew"),true);
    static bool Dirty(Window w)=>Equals(Prop(w,"HasChanges"),true);
    static string[] Fields(object x)=>new[]{"Number","Name","Vendor","Model","Kind","Revision","Drawing","Quantity","Unit"}.Select(n=>S(x,n)).ToArray();
    static void Require(bool x){if(!x)throw new InvalidOperationException("Generated hidden manual draft QA fixture did not qualify.");}
    static void Wait(Task task)
    {
        if(!task.IsCompleted)
        {
            var sw=Stopwatch.StartNew();var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
            timer.Tick+=(_,_)=>{if(task.IsCompleted||sw.Elapsed>TimeSpan.FromSeconds(15))frame.Continue=false;};
            timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
            if(!task.IsCompleted)throw new TimeoutException("Generated hidden manual draft QA did not settle.");
        }
        task.GetAwaiter().GetResult();
    }
    static void Click(Window w,string n)
    {
        var b=C<Button>(w,n);Require(b.IsEnabled);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Wait((Task)Prop(w,"Last")!);
    }
    static string[] Query(IDisposable d,string sql)
    {
        var st=T("Db+Statement");var p=System.Linq.Expressions.Expression.Parameter(st,"s");
        var body=System.Linq.Expressions.Expression.Call(p,st.GetMethod("Text",F)!,System.Linq.Expressions.Expression.Constant(0));
        var map=System.Linq.Expressions.Expression.Lambda(typeof(Func<,>).MakeGenericType(st,typeof(string)),body,p).Compile();
        var method=T("Db").GetMethods(F).Single(m=>m.Name=="Query"&&m.IsGenericMethodDefinition).MakeGenericMethod(typeof(string));
        return ((IEnumerable)method.Invoke(d,[sql,map,Array.Empty<object>()])!).Cast<string>().ToArray();
    }
    static int Count(IDisposable d,string table)=>int.Parse(Query(d,"SELECT CAST(count(*) AS TEXT) FROM "+table).Single(),CultureInfo.InvariantCulture);
    sealed record State(string Sha,int Projects,int Parts,int History,int Quantities,string[] Projection);
    static State Read(string file)
    {
        string before=Sha(file);State state;
        using(var d=(IDisposable)New("Db",file,true,false))
        {
            state=new(before,Count(d,"projects"),Count(d,"parts"),Count(d,"history"),Count(d,"bom_quantities"),
                Query(d,"SELECT hex(CAST(p.id AS BLOB))||'|'||hex(CAST(p.project_id AS BLOB))||'|'||hex(CAST(COALESCE(q.quantity,'') AS BLOB))||'|'||hex(CAST(COALESCE(q.unit,'') AS BLOB))||'|'||hex(CAST(COALESCE(q.issue,'') AS BLOB))||'|'||CAST(q.quantity IS NULL AS TEXT)||'|'||CAST(q.unit IS NULL AS TEXT) FROM parts p LEFT JOIN bom_quantities q ON q.part_id=p.id ORDER BY p.id"));
        }
        Require(Sha(file)==before);Call(T("DatabaseSnapshot"),null,"Verify",file);Require(Sha(file)==before);return state;
    }
    static bool Same(State a,State b)=>a.Sha==b.Sha&&a.Projects==b.Projects&&a.Parts==b.Parts&&a.History==b.History&&a.Quantities==b.Quantities&&a.Projection.SequenceEqual(b.Projection,StringComparer.Ordinal);
    static bool Stores(State state,object? row,string qty,string unit,string issue)
    {
        if(row==null||S(row,"Quantity")!=qty||S(row,"Unit")!=unit||S(row,"QuantityIssue")!=issue)return false;
        string key=Hex(S(row,"Id"))+"|";
        string tail="|"+Hex(qty)+"|"+Hex(unit)+"|"+Hex(issue)+"|"+(qty==""?"1":"0")+"|"+(unit==""?"1":"0");
        return state.Projection.Count(x=>x.StartsWith(key,StringComparison.Ordinal)&&x.EndsWith(tail,StringComparison.Ordinal))==1;
    }
    static bool Created(State before,State after,Window w,int count)=>after.Sha!=before.Sha&&after.Projects==before.Projects+1&&after.Parts==before.Parts+count&&after.Quantities==before.Quantities+count&&after.History>before.History&&!Editing(w)&&!IsNew(w)&&!Dirty(w)&&Equals(Prop(Doc(w),"Revision"),1)&&DocRows(w).Length==count;
    static Window Open(string file)
    {
        Require(!File.Exists(file));var database=New("EmbeddedDatabase",file);
        var before=Read(file);Require(before.Projects==0&&before.Parts==0&&before.History==0&&before.Quantities==0);
        var w=(Window)New("CertDesk.Client.BomDeskWindow",database);
        try
        {
            Wait((Task)Call(Win,w,"LoadProjects",new object?[]{null})!);
            Require(Same(before,Read(file))&&!w.IsVisible&&!Editing(w)&&!Dirty(w)&&Doc(w)==null&&C<Button>(w,"NewBtn").IsEnabled);
            return w;
        }
        catch(Exception)
        {
            if(!w.IsVisible&&!Editing(w)&&!Dirty(w)&&!Equals(Field(w,"working"),true)&&!Equals(Field(w,"mayWriteInFlight"),true))w.Close();
            throw new InvalidOperationException("Generated hidden manual draft QA startup did not qualify.");
        }
    }
    static void Close(Window w)
    {
        if(Editing(w))Click(w,"CancelBtn");
        Require(!Editing(w)&&!Dirty(w)&&!w.IsVisible&&!Equals(Field(w,"working"),true)&&!Equals(Field(w,"mayWriteInFlight"),true));
        w.Close();
    }
    static void Fill(object row,string suffix,string qty,string unit)
    {
        Put(row,"Number","PX-FICTIONAL-"+suffix);Put(row,"Name","Fictional part "+suffix);
        Put(row,"Vendor","Fictional vendor");Put(row,"Model","M-"+suffix);
        Put(row,"Kind","\uAD6C\uB9E4\uD488");Put(row,"Revision","A");Put(row,"Drawing","");
        Put(row,"Quantity",qty);Put(row,"Unit",unit);
    }
    static object Begin(Window w,string qty,string unit)
    {
        Call(Win,w,"BeginNew","Fictional local BOM");var row=Rows(w).Single();Fill(row,"A",qty,unit);
        Require(Editing(w)&&IsNew(w)&&Dirty(w)&&C<Button>(w,"SaveBtn").IsEnabled);
        return row;
    }
    static string Notice(string lang)=>lang=="en"
        ?"Unit must be at most 32 characters after trimming surrounding whitespace, with no internal tabs, line breaks, or other control characters. Your draft is still here."
        :"\uB2E8\uC704\uB294 \uC55E\uB4A4 \uACF5\uBC31\uC744 \uC81C\uC678\uD558\uACE0 32\uC790 \uC774\uD558\uC5EC\uC57C \uD558\uBA70, \uC911\uAC04\uC5D0 \uD0ED\u00B7\uC904\uBC14\uAFC8 \uB4F1 \uC81C\uC5B4 \uBB38\uC790\uB97C \uC0AC\uC6A9\uD560 \uC218 \uC5C6\uC2B5\uB2C8\uB2E4. \uCD08\uC548\uC740 \uADF8\uB300\uB85C \uC720\uC9C0\uB429\uB2C8\uB2E4.";
    static bool Refused(Window w,State before,State after,object[] old,string[][] values,object? selected,int promptCount,string lang)
    {
        var current=Rows(w);
        return Same(before,after)&&Editing(w)&&IsNew(w)&&Dirty(w)&&current.SequenceEqual(old,ReferenceEqualityComparer.Instance)&&
            current.Select(Fields).Zip(values).All(x=>x.First.SequenceEqual(x.Second,StringComparer.Ordinal))&&
            ReferenceEquals(C<DataGrid>(w,"Sheet").SelectedItem,selected)&&C<Button>(w,"SaveBtn").IsEnabled&&C<Button>(w,"CancelBtn").IsEnabled&&promptCount==0&&
            Caption("InvalidDraftUnit")==Notice(lang)&&C<TextBlock>(w,"Notice").Text==Notice(lang);
    }
    static int NoPrompt(Window w,Action set)
    {
        int calls=0;Win.GetProperty("QaPrompt",F)!.SetValue(w,new Func<string,string,string?>((_,_)=>{calls++;return null;}));
        set();return calls;
    }
    static (bool refused,bool corrected) Mixed(string file,string lang)
    {
        var w=Open(file);
        try
        {
            var a=Begin(w,"12.5","EA");Click(w,"AddBtn");var two=Rows(w);Require(two.Length==2&&ReferenceEquals(two[0],a));var b=two[1];Fill(b,"B","2.5",new string('X',33));
            var sheet=C<DataGrid>(w,"Sheet");sheet.SelectedItems.Clear();sheet.SelectedItem=a;Require(ReferenceEquals(sheet.SelectedItem,a));
            var raw=two.Select(Fields).ToArray();var before=Read(file);int prompt=NoPrompt(w,()=>Click(w,"SaveBtn"));var after=Read(file);
            bool refused=Refused(w,before,after,two,raw,a,prompt,lang);bool corrected=false;
            if(refused)
            {
                Put(b,"Unit","PC");Require(Rows(w).SequenceEqual(two,ReferenceEqualityComparer.Instance)&&C<Button>(w,"SaveBtn").IsEnabled);
                int again=NoPrompt(w,()=>Click(w,"SaveBtn"));var end=Read(file);var rows=DocRows(w);
                corrected=again==0&&Created(before,end,w,2)&&Stores(end,rows.SingleOrDefault(x=>S(x,"Number")=="PX-FICTIONAL-A"),"12.5","EA","")&&Stores(end,rows.SingleOrDefault(x=>S(x,"Number")=="PX-FICTIONAL-B"),"2.5","PC","");
            }
            return(refused,corrected);
        }
        finally{Close(w);}
    }
    static bool SingleRefusal(string file,string lang,string qty,string unit)
    {
        var w=Open(file);
        try
        {
            var row=Begin(w,qty,unit);var sheet=C<DataGrid>(w,"Sheet");sheet.SelectedItem=row;var before=Read(file);var fields=Fields(row);
            int prompt=NoPrompt(w,()=>Click(w,"SaveBtn"));return Refused(w,before,Read(file),[row],[fields],row,prompt,lang);
        }
        finally{Close(w);}
    }
    static bool Valid(string file)
    {
        var w=Open(file);
        try
        {
            var unit=new string('X',32);Begin(w,"0.500000","  "+unit+"  ");var before=Read(file);Click(w,"SaveBtn");var after=Read(file);
            return Created(before,after,w,1)&&Stores(after,DocRows(w).SingleOrDefault(),"0.5",unit,"");
        }
        finally{Close(w);}
    }
    static bool External(string file)
    {
        var w=Open(file);
        try
        {
            string csv=Path.Combine(Path.GetDirectoryName(file)!,"fictional-import.csv");
            File.WriteAllText(csv,"Part number,Part name,Manufacturer,Model,Type,Revision,Drawing,Quantity,Unit\r\n\"PX-FICTIONAL-A\",\"Fictional part\",\"Fictional vendor\",\"M-A\",\"Buy\",\"A\",\"\",\"12.5\",\""+new string('X',33)+"\"\r\n",new UTF8Encoding(false));
            string source=Sha(csv);Win.GetProperty("QaFile",F)!.SetValue(w,new Func<bool,string?>(save=>save?null:csv));
            Win.GetProperty("QaPrompt",F)!.SetValue(w,new Func<string,string,string?>((_,_)=>"Fictional imported BOM"));
            var before=Read(file);Click(w,"ImportBtn");var after=Read(file);
            return Created(before,after,w,1)&&Stores(after,DocRows(w).SingleOrDefault(),"","","unit-required")&&Sha(csv)==source;
        }
        finally{Close(w);}
    }
    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        const string variable="BOMDESK_REVIEW_SETTINGS";string? originalEnv=Environment.GetEnvironmentVariable(variable);
        Require(Path.IsPathFullyQualified(freshSettingsRoot)&&!string.IsNullOrWhiteSpace(originalEnv)&&
            string.Equals(Path.GetFullPath(originalEnv),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase));
        string child=Path.Combine(freshSettingsRoot,"manual-draft-unit-hidden");Require(!File.Exists(child)&&!Directory.Exists(child));Directory.CreateDirectory(child);
        var ui=T("CertDesk.Client.UiText");var theme=T("CertDesk.Client.BomTheme");var context=SynchronizationContext.Current;
        string originalLanguage=(string)ui.GetProperty("Code",F)!.GetValue(null)!;string originalTheme=(string)theme.GetProperty("Current",F)!.GetValue(null)!;
        byte[]? Pref(string name){string f=Path.Combine(freshSettingsRoot,name);return File.Exists(f)?File.ReadAllBytes(f):null;}
        bool Exact(byte[]? a,byte[]? b)=>a==null?b==null:b!=null&&a.SequenceEqual(b);
        var app=Application.Current??throw new InvalidOperationException("Generated hidden manual QA application required.");
        Color? ResourceColor()=>app.TryFindResource("tone.Sidebar") is SolidColorBrush b?b.Color:null;
        string? ResourceText()=>app.TryFindResource("ui.CompanyOffline") as string;
        Color? color=ResourceColor();string? text=ResourceText();
        byte[]? language=Pref("language-v1.json"),themePref=Pref("theme-v1.json");
        Environment.SetEnvironmentVariable(variable,child);SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        try
        {
            foreach(string lang in new[]{"en","ko"})
            {
                string parent=Path.Combine(child,lang);Directory.CreateDirectory(parent);
                Require((bool)Call(ui,null,"Apply",lang,true)!&&(bool)Call(theme,null,"Apply","dark",true)!);
                string FileFor(string name){string dir=Path.Combine(parent,name);Directory.CreateDirectory(dir);return Path.Combine(dir,"generated.sqlite");}
                string label="manual draft Unit hidden "+lang;
                var mixed=Mixed(FileFor("mixed"),lang);
                check(mixed.refused,label+" invalid mixed unit refuses entire draft with same rows selection and exact localized notice");
                check(mixed.corrected,label+" only after no-write refusal correction creates one BOM with two exact rows");
                check(SingleRefusal(FileFor("blank"),lang,"",new string('X',33)),label+" blank quantity and overlong typed Unit refuse no-write with same draft");
                check(SingleRefusal(FileFor("control"),lang,"12.5","P\tC"),label+" known quantity and internal Unit control refuse no-write with same draft");
                check(Valid(FileFor("valid")),label+" legitimate trimmed32 Unit and decimal roundtrip");
                check(External(FileFor("external")),label+" actual external import retains permissive unknown quantity policy");
            }
        }
        catch(Exception){throw new InvalidOperationException("Generated hidden manual draft Unit QA did not settle.");}
        finally
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(context);
                Environment.SetEnvironmentVariable(variable,originalEnv);
                Call(ui,null,"Apply",originalLanguage,false);Call(theme,null,"Apply",originalTheme,false);
            }
            catch(Exception){throw new InvalidOperationException("Generated hidden manual draft Unit QA restoration did not settle.");}
        }
        try
        {
            check(ReferenceEquals(SynchronizationContext.Current,context)&&Equals(Environment.GetEnvironmentVariable(variable),originalEnv)&&
                Equals(ui.GetProperty("Code",F)!.GetValue(null),originalLanguage)&&Equals(theme.GetProperty("Current",F)!.GetValue(null),originalTheme)&&
                color.HasValue&&color==ResourceColor()&&!string.IsNullOrEmpty(text)&&text==ResourceText()&&
                Exact(language,Pref("language-v1.json"))&&Exact(themePref,Pref("theme-v1.json")),
                "manual draft Unit hidden restores generated parent preferences resources and dispatcher");
        }
        catch(Exception){throw new InvalidOperationException("Generated hidden manual draft Unit QA restoration verification failed.");}
    }
}
