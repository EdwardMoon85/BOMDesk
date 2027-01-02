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

// Hidden actual WPF events with generated local fixtures only. Distinct from the
// direct selected-origin storage assertions; no modal, physical input or user data.
internal static class SelectedOriginHistoryUiQa
{
    static readonly Type Win=typeof(BomDeskWindow);
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static Type T(string name)=>Win.Assembly.GetType(name,true)!;
    static object? P(object? o,string name)=>o?.GetType().GetProperty(name,F)?.GetValue(o);
    static object? Field(object o,string name)=>o.GetType().GetField(name,F)!.GetValue(o);
    static string S(object? o,string name)=>P(o,name)?.ToString()??"";
    static object? Call(Type t,object? o,string m,params object?[] a){
        try{return t.GetMethod(m,F)!.Invoke(o,a);}
        catch(TargetInvocationException e) when(e.InnerException!=null)
        {System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();throw;}
    }
    static string Sha(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    static IDisposable Db(string path,bool create)=>(IDisposable)Activator.CreateInstance(T("Db"),F,null,[path,false,create],null)!;
    static void E(IDisposable d,string sql,params object[] args)=>Call(T("Db"),d,"Exec",sql,args);
    static void Tx(IDisposable d,Action a)=>Call(T("Db"),d,"Transaction",a);
    static void Verify(string path)=>Call(T("DatabaseSnapshot"),null,"Verify",path);
    static TControl C<TControl>(Window w,string name) where TControl:FrameworkElement=>(TControl)w.FindName(name);
    static ListBox Projects(Window w)=>C<ListBox>(w,"Projects");
    static ComboBox History(Window w)=>C<ComboBox>(w,"History");
    static object? Doc(Window w)=>P(w,"CurrentDoc");
    static object[] ProjectItems(Window w)=>Projects(w).Items.Cast<object>().ToArray();
    static object[] HistoryItems(Window w)=>History(w).Items.Cast<object>().ToArray();
    static object[] Rows(Window w)=>((IEnumerable)Field(w,"rows")!).Cast<object>().ToArray();
    static object Project(Window w,string id)=>ProjectItems(w).Single(x=>S(x,"Id")==id);
    static object Hist(Window w,string id)=>HistoryItems(w).Single(x=>S(x,"Id")==id);
    static string Caption(string key)=>(string)Call(T("CertDesk.Client.UiText"),null,"Get",key)!;
    static bool IsDoc(Window w,string id,string family,int rev,string part,string qty,bool archived){
        var d=Doc(w);var v=Rows(w);
        return S(d,"Id")==id&&S(d,"Family")==family&&S(d,"Revision")==rev.ToString(CultureInfo.InvariantCulture)&&
          Equals(P(d,"Archived"),archived)&&v.Length==1&&S(v[0],"Number")==part&&S(v[0],"Quantity")==qty;
    }
    static bool FHead(Window w,string qty="3")=>IsDoc(w,"f-head","f-root",3,"PX-F-HEAD",qty,false)&&
        S(Projects(w).SelectedItem,"Id")=="f-head"&&S(History(w).SelectedItem,"Id")=="f-head";
    static bool ArchivedF(Window w,string id,int rev,string part,string qty)=>IsDoc(w,id,"f-root",rev,part,qty,true)&&
        S(Projects(w).SelectedItem,"Id")=="f-head"&&S(History(w).SelectedItem,"Id")==id&&!C<Button>(w,"EditBtn").IsEnabled;
    static bool Independent(Window w)=>IsDoc(w,"independent","independent",1,"PX-INDEPENDENT","6",false)&&
        S(Projects(w).SelectedItem,"Id")=="independent";
    static void Wait(Task task){
        if(!task.IsCompleted){
            var sw=Stopwatch.StartNew();var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
            timer.Tick+=(_,_)=>{if(task.IsCompleted||sw.Elapsed>TimeSpan.FromSeconds(15))frame.Continue=false;};
            timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
            if(!task.IsCompleted)throw new TimeoutException("Selected origin hidden QA timed out.");
        }
        task.GetAwaiter().GetResult();
    }
    static void Settle(Window w)=>Wait((Task)P(w,"Last")!);
    static void Click(Window w,string name){C<Button>(w,name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Settle(w);}
    static void Select(Window w,string id){Projects(w).SelectedItem=Project(w,id);Settle(w);}
    static void Pick(Window w,object item){History(w).SelectedItem=item;Settle(w);}
    static void Pick(Window w,string id)=>Pick(w,Hist(w,id));
    // The old product can have a different document while still highlighting F.
    // Recover through another actual current item before F; never set private selection.
    static void ReturnF(Window w){if(!FHead(w)){Select(w,"independent");if(!Independent(w))throw new InvalidOperationException("Independent recovery control not qualified.");Select(w,"f-head");}
        if(!FHead(w))throw new InvalidOperationException("F current recovery control not qualified.");
    }
    sealed record View(object? Doc,object? Project,object? History,object[] Projects,object[] HistoryRows,
                       object[] Rows,object? Tag,string Search);
    static View Capture(Window w)=>new(Doc(w),Projects(w).SelectedItem,History(w).SelectedItem,ProjectItems(w),HistoryItems(w),Rows(w),Projects(w).Tag,C<TextBox>(w,"ProjectSearch").Text);
    static bool Retained(Window w,View v,string notice)=>ReferenceEquals(Doc(w),v.Doc)&&ReferenceEquals(Projects(w).SelectedItem,v.Project)&&
        ReferenceEquals(History(w).SelectedItem,v.History)&&ProjectItems(w).SequenceEqual(v.Projects,ReferenceEqualityComparer.Instance)&&
        HistoryItems(w).SequenceEqual(v.HistoryRows,ReferenceEqualityComparer.Instance)&&Rows(w).SequenceEqual(v.Rows,ReferenceEqualityComparer.Instance)&&
        ReferenceEquals(Projects(w).Tag,v.Tag)&&C<TextBox>(w,"ProjectSearch").Text==v.Search&&Equals(Field(w,"notice"),"ProjectIdentityInvalid")&&
        C<TextBlock>(w,"Notice").Text==notice&&!w.IsVisible&&!Equals(Field(w,"working"),true)&&!Equals(Field(w,"editing"),true);
    static void SafeClose(Window w){
        if(Equals(Field(w,"working"),true)||Equals(Field(w,"editing"),true)||w.IsVisible)
            throw new InvalidOperationException("Selected origin hidden window did not settle; no Close confirmation attempted.");
        w.Close();
    }
    const string Historical="Fictional F historical R2",UpdatedHistorical="Fictional F historical updated",
       UpdatedHead="Fictional same identity updated",MovedHead="Fictional moved head";
    const string AliasSuffix="fictional history suffix";
    static void MakeFixture(string file){
        if(File.Exists(file)||Directory.Exists(file))throw new IOException("Selected origin generated fixture must be new.");
        using(var d=Db(file,true)){
            Call(T("LocalSchema"),null,"Init",d);Call(T("LocalDrawingStore"),null,"Init",d);
            Tx(d,()=>{
                void Proj(string id,string name,int order)=>E(d,"INSERT INTO projects(id,name,created) VALUES(?,?,?)",id,name,order.ToString("D5",CultureInfo.InvariantCulture));
                void Part(string id,string project,string number,string qty,bool hidden=false){
                    string value=hidden?"?||char(0)||'fictional history suffix'":"?";
                    E(d,"INSERT INTO parts(id,project_id,number,name,vendor,model,kind,revision,drawing) VALUES(?,"+value+",?,?,?,?,?,?,?)",id,project,number,"Fictional part","Fictional maker","M1","구매품","A","");
                    E(d,"INSERT INTO bom_quantities(part_id,record_number,quantity,unit,issue) VALUES(?,1,?,'EA',NULL)",id,qty);
                    E(d,"INSERT INTO bom_source_drawing(part_id,drawing) VALUES(?,'')",id);
                }
                Proj("f-root","Fictional F family",1);
                E(d,"INSERT INTO projects(id,name,created) VALUES(?||char(0)||'fictional history suffix',?,?)","alias",Historical,"00002");
                Proj("f-head","Fictional F current R3",9);Proj("g-root","Fictional G family",3);Proj("alias","Fictional G R2",4);
                Proj("independent","Fictional independent family",0);
                E(d,"INSERT INTO bom_revision_links VALUES(?||char(0)||'fictional history suffix',?,?,?,?,?)","alias","f-root","f-root",2,"F synthetic revision","2");
                E(d,"INSERT INTO bom_revision_links VALUES(?,?,?||char(0)||'fictional history suffix',?,?,?)","f-head","f-root","alias",3,"F synthetic revision","3");
                E(d,"INSERT INTO bom_revision_links VALUES(?,?,?,?,?,?)","alias","g-root","g-root",2,"G synthetic revision","2");
                Part("f-part-root","f-root","PX-F-ROOT","1");Part("f-part-r2","alias","PX-HIDDEN","9",true);Part("f-part-head","f-head","PX-F-HEAD","3");
                Part("g-part-root","g-root","PX-G-ROOT","4");Part("g-part-r2","alias","PX-GENUINE","7");Part("independent-part","independent","PX-INDEPENDENT","6");
            });
        }
        Verify(file);
    }
    static void Exactify(string file){
        using(var d=Db(file,false))Tx(d,()=>{
            E(d,"DELETE FROM bom_revision_links WHERE project_id='f-head' OR project_id='alias' OR project_id='alias'||char(0)||'fictional history suffix'");
            E(d,"DELETE FROM bom_source_drawing WHERE part_id IN('f-part-r2','g-part-r2')");
            E(d,"DELETE FROM bom_quantities WHERE part_id IN('f-part-r2','g-part-r2')");
            E(d,"DELETE FROM parts WHERE id IN('f-part-r2','g-part-r2')");
            E(d,"DELETE FROM projects WHERE id='alias' OR id='alias'||char(0)||'fictional history suffix'");
            E(d,"INSERT INTO projects(id,name,created) VALUES('alias',?,'00002')",Historical);
            E(d,"INSERT INTO bom_revision_links VALUES('alias','f-root','f-root',2,'F synthetic revision','2')");
            E(d,"INSERT INTO bom_revision_links VALUES('f-head','f-root','alias',3,'F synthetic revision','3')");
            E(d,"INSERT INTO parts(id,project_id,number,name,vendor,model,kind,revision,drawing) VALUES('f-part-new-r2','alias','PX-NEW-EXACT','Fictional new source','Fictional maker','M1',?,'A','')","구매품");
            E(d,"INSERT INTO bom_quantities(part_id,record_number,quantity,unit,issue) VALUES('f-part-new-r2',1,'11','EA',NULL)");
            E(d,"INSERT INTO bom_source_drawing(part_id,drawing) VALUES('f-part-new-r2','')");
        });
        Verify(file);
    }
    static void Change(string file,string kind){
        using(var d=Db(file,false))Tx(d,()=>{
            if(kind=="history-name")E(d,"UPDATE projects SET name=? WHERE id='alias'",UpdatedHistorical);
            else if(kind=="same-origin"){
                E(d,"UPDATE projects SET name=? WHERE id='f-head'",UpdatedHead);
                E(d,"UPDATE bom_quantities SET quantity='5' WHERE part_id='f-part-head'");
            }else if(kind=="move"){
                E(d,"DELETE FROM bom_revision_links WHERE project_id='f-head'");
                E(d,"INSERT INTO bom_revision_links VALUES('f-head','g-root','g-root',2,'Fictional reassignment','4')");
                E(d,"UPDATE projects SET name=? WHERE id='f-head'",MovedHead);
            }else throw new InvalidOperationException("Unknown generated transition.");
        });
        Verify(file);
    }
    static string[] Raw(string file){
        using var d=(IDisposable)Activator.CreateInstance(T("Db"),F,null,[file,true,false],null)!;
        var st=T("Db+Statement");var p=System.Linq.Expressions.Expression.Parameter(st,"r");
        var expr=System.Linq.Expressions.Expression.Call(p,st.GetMethod("Text",F)!,System.Linq.Expressions.Expression.Constant(0));
        var read=System.Linq.Expressions.Expression.Lambda(typeof(Func<,>).MakeGenericType(st,typeof(string)),expr,p).Compile();
        var q=T("Db").GetMethods(F).Single(m=>m.Name=="Query"&&m.IsGenericMethodDefinition).MakeGenericMethod(typeof(string));
        const string sql="SELECT hex(CAST(p.id AS BLOB))||'|'||hex(CAST(p.name AS BLOB))||'|'||hex(CAST(COALESCE(b.family_id,p.id) AS BLOB))||'|'||hex(CAST(COALESCE(b.parent_id,'') AS BLOB))||'|'||COALESCE(b.rev,1)||'|'||r.number||'|'||COALESCE(q.quantity,'') FROM projects p LEFT JOIN bom_revision_links b ON b.project_id=p.id JOIN parts r ON r.project_id=p.id LEFT JOIN bom_quantities q ON q.part_id=r.id ORDER BY hex(CAST(p.id AS BLOB))";
        return ((IEnumerable)q.Invoke(d,[sql,read,Array.Empty<object>()])!).Cast<string>().ToArray();
    }
    static string Hex(string s)=>Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(s));
    static bool RawHas(string[] raw,string id,string title,string family,string parent,int rev,string part,string qty)=>
        raw.Contains(string.Join("|",Hex(id),Hex(title),Hex(family),Hex(parent),rev.ToString(CultureInfo.InvariantCulture),part,qty),StringComparer.Ordinal);
    static bool Same(string file,string sha,string[] raw)=>Sha(file)==sha&&Raw(file).SequenceEqual(raw);
    static Window Open(string file,string lang,string before,string[] raw){
        var db=Activator.CreateInstance(T("EmbeddedDatabase"),F,null,[file],null)!;
        if(!Same(file,before,raw))throw new IOException("Generated fixture changed during startup.");
        var w=(Window)Activator.CreateInstance(Win,F,null,[db],null)!;
        try{
            C<ComboBox>(w,"Lang").SelectedIndex=lang=="en"?1:0;
            Click(w,"RefreshBtn");
            // Establish explicit F current through actual list events even if startup selected it.
            Select(w,"independent");if(!Independent(w))throw new InvalidOperationException("Synthetic initial independent current not qualified.");
            Select(w,"f-head");
            if(!FHead(w)||w.IsVisible||!Same(file,before,raw))throw new InvalidOperationException("Synthetic initial F current not qualified.");
            return w;
        }catch{SafeClose(w);throw;}
    }
    internal static void Run(string freshSettingsRoot,Action<bool,string> check){
        const string variable="BOMDESK_REVIEW_SETTINGS";
        string? originalEnvironment=Environment.GetEnvironmentVariable(variable);
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(originalEnvironment)||
            !string.Equals(Path.GetFullPath(originalEnvironment),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated selected-origin hidden QA settings root required.");
        string child=Path.Combine(freshSettingsRoot,"selected-origin-history-hidden-settings");
        if(File.Exists(child)||Directory.Exists(child))throw new IOException("Generated selected-origin hidden settings must be fresh.");
        var ui=T("CertDesk.Client.UiText");var theme=T("CertDesk.Client.BomTheme");
        string originalLanguage=(string)ui.GetProperty("Code",F)!.GetValue(null)!;
        string originalTheme=(string)theme.GetProperty("Current",F)!.GetValue(null)!;
        byte[]? Pref(string n){string f=Path.Combine(freshSettingsRoot,n);return File.Exists(f)?File.ReadAllBytes(f):null;}
        bool Exact(byte[]? a,byte[]? b)=>a==null?b==null:b!=null&&a.SequenceEqual(b);
        var langBefore=Pref("language-v1.json");var themeBefore=Pref("theme-v1.json");var context=SynchronizationContext.Current;
        Directory.CreateDirectory(child);Environment.SetEnvironmentVariable(variable,child);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        try{
            foreach(string lang in new[]{"en","ko"}){
                if(!(bool)Call(ui,null,"Apply",lang,true)!)throw new IOException("Generated locale setup failed.");
                string label="selected origin hidden "+lang;
                string notice=Caption("ProjectIdentityInvalid");if(notice.Length==0||!Equals(ui.GetProperty("Code",F)!.GetValue(null),lang))throw new IOException("Generated locale qualification failed.");
                string NewFile(string kind)=>Path.Combine(child,lang+"-"+kind+".sqlite");
                // A: cross-family historical identity and true independent controls.
                {
                    string f=NewFile("history-alias");MakeFixture(f);string sha=Sha(f);var raw=Raw(f);var w=Open(f,lang,sha,raw);
                    try{
                        var wrong=Hist(w,"alias");var prior=Capture(w);
                        check(FHead(w)&&S(wrong,"Name")==Historical&&S(wrong,"Revision")=="2"&&S(Project(w,"alias"),"Revision")=="2"&&
                            RawHas(raw,"alias\0"+AliasSuffix,Historical,"f-root","f-root",2,"PX-HIDDEN","9")&&
                            RawHas(raw,"alias","Fictional G R2","g-root","g-root",2,"PX-GENUINE","7")&&Same(f,sha,raw),label+" actual F current and distinct raw F-history/G-current same decoded identity qualified");
                        Pick(w,wrong);
                        check(Retained(w,prior,notice)&&FHead(w)&&Same(f,sha,raw),label+" malformed actual F historical item refuses rather than publishing different family");
                        ReturnF(w);Pick(w,"f-root");bool root=ArchivedF(w,"f-root",1,"PX-F-ROOT","1");Pick(w,"f-head");
                        check(root&&FHead(w)&&Same(f,sha,raw),label+" legitimate exact F archived root and current head preserve F highlight and read-only source");
                        Select(w,"alias");bool genuine=IsDoc(w,"alias","g-root",2,"PX-GENUINE","7",false)&&S(Projects(w).SelectedItem,"Id")=="alias";
                        Select(w,"f-head");
                        check(genuine&&FHead(w)&&Same(f,sha,raw),label+" legitimate unrelated exact G current and explicit F return still available");
                    }finally{SafeClose(w);}
                }
                // B: stale unverified history ref cannot inherit fresh exact equal-by-value origin.
                {
                    string f=NewFile("stale-unverified");MakeFixture(f);string sha=Sha(f);var raw=Raw(f);var w=Open(f,lang,sha,raw);
                    try{
                        var stale=Hist(w,"alias");var prior=Capture(w);Exactify(f);string stage=Sha(f);var after=Raw(f);
                        bool transition=stage!=sha&&RawHas(after,"alias",Historical,"f-root","f-root",2,"PX-NEW-EXACT","11");
                        Pick(w,stale);
                        check(transition&&Retained(w,prior,notice)&&FHead(w)&&Same(f,stage,after),label+" stale previously unverified history ref cannot acquire equal fresh exact identity");
                        ReturnF(w);Click(w,"RefreshBtn");var fresh=Hist(w,"alias");bool newRef=Equals(stale,fresh)&&!ReferenceEquals(stale,fresh);Pick(w,fresh);
                        check(newRef&&ArchivedF(w,"alias",2,"PX-NEW-EXACT","11")&&Same(f,stage,after),label+" actual refresh obtains fresh equal-signature verified history item and opens exact archive");
                        Pick(w,"f-head");
                        check(FHead(w)&&Same(f,stage,after),label+" current head return and all reads preserve generated transition bytes");
                    }finally{SafeClose(w);}
                }
                // C: stale formerly verified signature, then current refreshed signature.
                {
                    string f=NewFile("stale-verified");MakeFixture(f);Exactify(f);string sha=Sha(f);var raw=Raw(f);var w=Open(f,lang,sha,raw);
                    try{
                        var stale=Hist(w,"alias");var prior=Capture(w);Change(f,"history-name");string stage=Sha(f);var after=Raw(f);
                        Pick(w,stale);
                        check(stage!=sha&&S(stale,"Name")==Historical&&RawHas(after,"alias",UpdatedHistorical,"f-root","f-root",2,"PX-NEW-EXACT","11")&&Retained(w,prior,notice)&&FHead(w)&&Same(f,stage,after),label+" stale previously verified history signature refuses after generated display title change");
                        ReturnF(w);Click(w,"RefreshBtn");var fresh=Hist(w,"alias");bool exactFresh=!ReferenceEquals(stale,fresh)&&S(fresh,"Name")==UpdatedHistorical;Pick(w,fresh);
                        check(exactFresh&&ArchivedF(w,"alias",2,"PX-NEW-EXACT","11")&&S(Doc(w),"Name")==UpdatedHistorical&&Same(f,stage,after),label+" actual fresh verified changed-signature history exact archive remains available");
                    }finally{SafeClose(w);}
                }
                // D: known prior document refresh publication versus a genuine same-origin update.
                {
                    string f=NewFile("moved-known");MakeFixture(f);Exactify(f);string sha=Sha(f);var raw=Raw(f);var w=Open(f,lang,sha,raw);
                    try{
                        var prior=Capture(w);Change(f,"move");string stage=Sha(f);var after=Raw(f);Click(w,"RefreshBtn");
                        check(stage!=sha&&RawHas(after,"f-head",MovedHead,"g-root","g-root",2,"PX-F-HEAD","3")&&Retained(w,prior,notice)&&FHead(w)&&Same(f,stage,after),label+" actual refresh refuses moved prior identity before new document or project list publication");
                        Select(w,"independent");
                        check(Independent(w)&&!Equals(Field(w,"confirmedNoProjects"),true)&&C<FrameworkElement>(w,"Welcome").Visibility==Visibility.Collapsed&&Same(f,stage,after),label+" after moved-origin refusal legitimate independent exact current selection remains available");
                    }finally{SafeClose(w);}
                }
                {
                    string f=NewFile("same-origin");MakeFixture(f);Exactify(f);string sha=Sha(f);var raw=Raw(f);var w=Open(f,lang,sha,raw);
                    try{
                        var prior=Capture(w);Change(f,"same-origin");string stage=Sha(f);var after=Raw(f);Click(w,"RefreshBtn");
                        check(stage!=sha&&RawHas(after,"f-head",UpdatedHead,"f-root","alias",3,"PX-F-HEAD","5")&&!ReferenceEquals(Doc(w),prior.Doc)&&
                            FHead(w,"5")&&S(Doc(w),"Name")==UpdatedHead&&Same(f,stage,after),label+" actual refresh of same exact document origin publishes legitimate updated title and row");
                    }finally{SafeClose(w);}
                }
            }
        }finally{
            SynchronizationContext.SetSynchronizationContext(context);
            Environment.SetEnvironmentVariable(variable,originalEnvironment);
            Call(ui,null,"Apply",originalLanguage,false);Call(theme,null,"Apply",originalTheme,false);
        }
        check(ReferenceEquals(SynchronizationContext.Current,context)&&Equals(Environment.GetEnvironmentVariable(variable),originalEnvironment)&&
            Equals(ui.GetProperty("Code",F)!.GetValue(null),originalLanguage)&&Equals(theme.GetProperty("Current",F)!.GetValue(null),originalTheme)&&
            Exact(langBefore,Pref("language-v1.json"))&&Exact(themeBefore,Pref("theme-v1.json"))&&
            !Directory.EnumerateFiles(child,"pre-embedded-migration-*.sqlite",SearchOption.AllDirectories).Any(),
            "selected origin hidden QA restores generated parent settings/resources and dispatcher with no startup migration");
    }
}
