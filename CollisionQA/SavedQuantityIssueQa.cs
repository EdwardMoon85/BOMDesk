using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Expression=System.Linq.Expressions.Expression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CertDesk.Client;

// Hidden actual selected Details and saved-row provenance only. Generated local files,
// shared import fixture setup before hash baseline, no physical popup/cell/hover,
// real company, external access, raw data, raw error text, or screenshot output.
internal static class SavedQuantityIssueQa
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static readonly Type Win=typeof(BomDeskWindow);
    sealed record Case(string Key,string Number,string InputQty,string InputUnit,string Qty,string Unit,string Issue,bool NoRecord=false)
    {
        internal string Name=>"Fictional "+Key;
    }
    static Case Row(string key,string iq,string iu,string q,string u,string issue="",string? duplicate=null,bool legacy=false)
        =>new(key,duplicate??"PX-FICTIONAL-"+key,iq,iu,q,u,issue,legacy);
    static readonly Case Positive=Row("known-positive","2.500000","EA","2.5","EA");
    static readonly Case Zero=Row("known-zero","0.000000","EA","0","EA",duplicate:"PX-FICTIONAL-DUP");
    static readonly Case Blank=Row("blank-qty","","EA","","EA","quantity-cell-blank","PX-FICTIONAL-DUP");
    static readonly Case Invalid=Row("invalid-qty","fictional-not-numeric","EA","","EA","quantity-invalid");
    static readonly Case Unit=Row("unit-required","3.5","","","","unit-required");
    static readonly Case Future=Row("future-code","","EA","","EA","fictional-future-code");
    static readonly Case Contradictory=Row("contradictory-known","4","EA","4","EA","quantity-invalid");
    static readonly Case Absent=Row("column-absent","","EA","","EA","quantity-column-absent");
    static readonly Case Legacy=Row("legacy-no-record","","","","",legacy:true);
    static readonly Case[] Extended=[Positive,Zero,Blank,Invalid,Unit,Future,Contradictory];

    static Type T(string n)=>Win.Assembly.GetType(n,true)!;
    static object? P(object? x,string n)=>x?.GetType().GetProperty(n,F)?.GetValue(x);
    static string S(object? x,string n)=>P(x,n)?.ToString()??"";
    static object? Field(Window w,string n)=>Win.GetField(n,F)!.GetValue(w);
    static object New(string n,params object?[] a)=>Activator.CreateInstance(T(n),F,null,a,null)!;
    static object? Call(Type t,object? o,string n,params object?[] a)=>t.GetMethod(n,F)!.Invoke(o,a);
    static TControl C<TControl>(Window w,string n) where TControl:FrameworkElement=>(TControl)w.FindName(n);
    static object[] Items(object? o)=>o is IEnumerable seq?seq.Cast<object>().ToArray():[];
    static object[] Rows(Window w)=>Items(Field(w,"rows"));
    static object? Doc(Window w)=>P(w,"CurrentDoc");
    static object[] DocRows(Window w)=>Items(P(Doc(w),"Rows"));
    static bool Editing(Window w)=>Equals(Field(w,"editing"),true);
    static bool Dirty(Window w)=>Equals(P(w,"HasChanges"),true);
    static string Sha(string file){using var f=File.OpenRead(file);return Convert.ToHexString(SHA256.HashData(f));}
    static string Hex(string x)=>Convert.ToHexString(Encoding.UTF8.GetBytes(x));
    static void Require(bool ok){if(!ok)throw new InvalidOperationException("Generated hidden quantity fixture not qualified.");}
    static void Wait(Task task)
    {
        if(!task.IsCompleted)
        {
            var sw=Stopwatch.StartNew();var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
            timer.Tick+=(_,_)=>{if(task.IsCompleted||sw.Elapsed>TimeSpan.FromSeconds(15))frame.Continue=false;};
            timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
            Require(task.IsCompleted);
        }
        task.GetAwaiter().GetResult();
    }
    static void Settle(Window w)
    {
        if(P(w,"Last") is Task last)Wait(last);
        w.Dispatcher.Invoke(()=>w.UpdateLayout(),DispatcherPriority.ApplicationIdle);
        Require(!Equals(Field(w,"working"),true));
    }
    static void Click(Window w,string n)
    {
        var b=C<Button>(w,n);Require(b.IsEnabled);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));Settle(w);
    }
    static string[] Query(IDisposable d,string sql)
    {
        var st=T("Db+Statement");var p=Expression.Parameter(st,"s");
        var body=Expression.Call(p,st.GetMethod("Text",F)!,Expression.Constant(0));
        var reader=Expression.Lambda(typeof(Func<,>).MakeGenericType(st,typeof(string)),body,p).Compile();
        var method=T("Db").GetMethods(F).Single(m=>m.Name=="Query"&&m.IsGenericMethodDefinition).MakeGenericMethod(typeof(string));
        return ((IEnumerable)method.Invoke(d,[sql,reader,Array.Empty<object>()])!).Cast<string>().ToArray();
    }
    static int Count(IDisposable d,string name)=>int.Parse(Query(d,"SELECT CAST(count(*) AS TEXT) FROM "+name).Single(),CultureInfo.InvariantCulture);
    sealed record State(string Sha,int Projects,int Parts,int History,int Quantities,string[] Projection);
    static State Read(string file)
    {
        string before=Sha(file);State state;
        using(var d=(IDisposable)New("Db",file,true,false))
        {
            state=new(before,Count(d,"projects"),Count(d,"parts"),Count(d,"history"),Count(d,"bom_quantities"),
                Query(d,"SELECT hex(CAST(p.id AS BLOB))||'|'||hex(CAST(p.project_id AS BLOB))||'|'||hex(CAST(p.name AS BLOB))||'|'||hex(CAST(COALESCE(q.quantity,'') AS BLOB))||'|'||hex(CAST(COALESCE(q.unit,'') AS BLOB))||'|'||hex(CAST(COALESCE(q.issue,'') AS BLOB))||'|'||CAST(q.quantity IS NULL AS TEXT)||'|'||CAST(q.unit IS NULL AS TEXT)||'|'||CAST(q.part_id IS NULL AS TEXT) FROM parts p LEFT JOIN bom_quantities q ON q.part_id=p.id ORDER BY p.id"));
        }
        Require(Sha(file)==before);Call(T("DatabaseSnapshot"),null,"Verify",file);Require(Sha(file)==before);return state;
    }
    static bool Same(State a,State b)=>a.Sha==b.Sha&&a.Projects==b.Projects&&a.Parts==b.Parts&&a.History==b.History&&a.Quantities==b.Quantities&&a.Projection.SequenceEqual(b.Projection,StringComparer.Ordinal);
    static bool Stored(State st,string project,object? row,Case c)
    {
        if(row==null||S(row,"Name")!=c.Name||S(row,"Number")!=c.Number||S(row,"Quantity")!=c.Qty||S(row,"Unit")!=c.Unit||S(row,"QuantityIssue")!=c.Issue)return false;
        string line=Hex(S(row,"Id"))+"|"+Hex(project)+"|"+Hex(c.Name)+"|"+Hex(c.Qty)+"|"+Hex(c.Unit)+"|"+Hex(c.Issue)+"|"+(c.Qty==""?"1":"0")+"|"+(c.Unit==""?"1":"0")+"|"+(c.NoRecord?"1":"0");
        return st.Projection.Count(x=>x==line)==1;
    }
    static string Csv(string mode,Case[] rows)
    {
        string[] header=mode=="extended"?["Part number","Part name","Manufacturer","Model","Type","Revision","Drawing","Quantity","Unit"]:
            mode=="absent"?["Part number","Part name","Manufacturer","Model","Type","Revision","Drawing","Unit"]:["Part number","Part name","Manufacturer","Model","Type","Revision","Drawing"];
        var text=new StringBuilder(string.Join(",",header)+"\r\n");
        foreach(var c in rows)
        {
            string[] f=mode=="extended"?[c.Number,c.Name,"Fictional maker","M","Buy","A","",c.InputQty,c.InputUnit]:
                mode=="absent"?[c.Number,c.Name,"Fictional maker","M","Buy","A","",c.InputUnit]:[c.Number,c.Name,"Fictional maker","M","Buy","A",""];
            text.Append(string.Join(",",f.Select(x=>"\""+x.Replace("\"","\"\"")+"\""))).Append("\r\n");
        }
        return text.ToString();
    }
    static string Import(string file,string title,string mode,Case[] rows)
    {
        var f=typeof(Func<,>).MakeGenericType(T("Db"),T("StorageActor"));
        var local=T("StorageAccess").GetMethod("Local",F)!.CreateDelegate(f);
        var result=Call(T("BomImportCore"),null,"ImportTry",file,local,New("Import",title,Csv(mode,rows)),true)!;
        var v=P(result,"Value");var created=P(v,"Created");string id=S(created,"Id");
        Require(Equals(P(result,"Status"),201)&&Guid.TryParseExact(id,"N",out _)&&S(created,"Name")==title&&Items(P(v,"Conflicts")).Length==0&&!Equals(P(v,"More"),true));
        return id;
    }
    static void PrepareIssues(string file,string project)
    {
        // Only these two generated fixture rows are deliberately adjusted before baseline.
        using var d=(IDisposable)New("Db",file,false,false);
        Call(T("Db"),d,"Exec","UPDATE bom_quantities SET issue=? WHERE part_id IN (SELECT id FROM parts WHERE project_id=? AND name=?)",new object[]{Future.Issue,project,Future.Name});
        Call(T("Db"),d,"Exec","UPDATE bom_quantities SET issue=? WHERE part_id IN (SELECT id FROM parts WHERE project_id=? AND name=?)",new object[]{Contradictory.Issue,project,Contradictory.Name});
    }
    static string Expected(string code,string lang)=>code switch
    {
        "quantity-column-absent"=>lang=="en"?"Quantity unknown: no quantity column in the source.":"\uc218\ub7c9\u0020\ubbf8\ud655\uc778\u003a\u0020\uc6d0\ubcf8\uc5d0\u0020\uc218\ub7c9\u0020\uc5f4\uc774\u0020\uc5c6\uc2b5\ub2c8\ub2e4\u002e",
        "quantity-cell-blank"=>lang=="en"?"Quantity unknown: the source quantity is blank.":"\uc218\ub7c9\u0020\ubbf8\ud655\uc778\u003a\u0020\uc6d0\ubcf8\u0020\uc218\ub7c9\uc774\u0020\ube44\uc5b4\u0020\uc788\uc2b5\ub2c8\ub2e4\u002e",
        "quantity-invalid"=>lang=="en"?"Quantity unknown: the source quantity is not valid.":"\uc218\ub7c9\u0020\ubbf8\ud655\uc778\u003a\u0020\uc6d0\ubcf8\u0020\uc218\ub7c9\uc774\u0020\uc720\ud6a8\ud558\uc9c0\u0020\uc54a\uc2b5\ub2c8\ub2e4\u002e",
        "unit-required"=>lang=="en"?"Quantity unknown: a valid unit is required.":"\uc218\ub7c9\u0020\ubbf8\ud655\uc778\u003a\u0020\uc720\ud6a8\ud55c\u0020\ub2e8\uc704\uac00\u0020\ud544\uc694\ud569\ub2c8\ub2e4\u002e",
        _=>""
    };
    static string? Tooltip(object? value)=>value switch
    {
        null=>"",string s=>s,ToolTip t when t.Content is TextBlock b=>b.Text,ToolTip t when t.Content is string s=>s,_=>null
    };
    static TextBlock? Note(Window w)=>w.FindName("SelQtyIssue") as TextBlock;
    static bool Clear(Window w)=>Note(w) is not {} n||n.Visibility==Visibility.Collapsed&&n.Text==""&&n.ToolTip==null&&AutomationProperties.GetHelpText(n)=="";
    static bool Reason(Window w,Case c,string lang)
    {
        string reason=Expected(c.Issue,lang);var n=Note(w);
        return reason.Length>0&&n!=null&&n.Visibility==Visibility.Visible&&n.TextWrapping!=TextWrapping.NoWrap&&n.Text==reason&&
            n.ToolTip is ToolTip t&&ReferenceEquals(t.PlacementTarget,n)&&Tooltip(t)==reason&&AutomationProperties.GetHelpText(n)==reason;
    }
    static object Saved(Window w,Case c)=>DocRows(w).Single(x=>S(x,"Name")==c.Name);
    static object Item(Window w,Case c)
    {
        var saved=Saved(w,c);var id=S(saved,"Id");Require(id.Length>0);
        return Rows(w).Single(x=>S(x,"Id")==id);
    }
    static void Select(Window w,object row)
    {
        var sheet=C<DataGrid>(w,"Sheet");Require(sheet.Items.Contains(row));sheet.SelectedItems.Clear();sheet.SelectedItem=row;Settle(w);
        Require(ReferenceEquals(sheet.SelectedItem,row)&&sheet.SelectedItems.Count==1);
    }
    static bool Raw(Window w,State state,Case c,object row)
    {
        var sheet=C<DataGrid>(w,"Sheet");var side=C<TextBlock>(w,"SelQty");string combined=(c.Qty+" "+c.Unit).Trim();
        return ReferenceEquals(sheet.SelectedItem,row)&&S(row,"Id")==S(Saved(w,c),"Id")&&S(row,"Number")==c.Number&&S(row,"Name")==c.Name&&
            S(row,"Quantity")==c.Qty&&S(row,"Unit")==c.Unit&&side.Text==combined&&Tooltip(side.ToolTip)==combined&&
            Stored(state,S(Doc(w),"Id"),Saved(w,c),c);
    }
    static bool Observe(Window w,State state,Case c,string lang,bool expectedReason)
    {
        var row=Item(w,c);Select(w,row);
        return Raw(w,state,c,row)&&C<DataGrid>(w,"Sheet").IsReadOnly&&(expectedReason?Reason(w,c,lang):Clear(w));
    }
    static void Switch(Window w,string project)
    {
        if(S(Doc(w),"Id")!=project)
        {
            var list=C<ListBox>(w,"Projects");var chosen=list.Items.Cast<object>().Single(x=>S(x,"Id")==project);
            list.SelectedItem=chosen;Settle(w);
        }
        Require(S(Doc(w),"Id")==project&&!Editing(w)&&!Dirty(w));
    }
    static void Close(Window w)
    {
        if(Editing(w))Click(w,"CancelBtn");
        Require(!w.IsVisible&&!Editing(w)&&!Dirty(w)&&!Equals(Field(w,"working"),true)&&!Equals(Field(w,"mayWriteInFlight"),true));
        w.Close();
    }
    static string Lang()=>(string)T("CertDesk.Client.UiText").GetProperty("Code",F)!.GetValue(null)!;
    static void Language(Window w,string lang)
    {
        C<ComboBox>(w,"Lang").SelectedIndex=lang=="en"?1:0;Settle(w);Require(Lang()==lang);
    }

    static void RunLocale(string folder,string lang,Action<bool,string> check)
    {
        string label="saved quantity reason hidden "+lang;string file=Path.Combine(folder,"generated.sqlite");Require(!File.Exists(file));
        object database=New("EmbeddedDatabase",file);var init=Read(file);Require(init.Projects==0&&init.Parts==0&&init.Quantities==0);
        string ext=Import(file,"Fictional extended quantities","extended",Extended);
        string absent=Import(file,"Fictional absent quantity column","absent",[Absent]);
        string legacy=Import(file,"Fictional no quantity metadata","legacy",[Legacy]);
        Require(ext!=absent&&ext!=legacy&&absent!=legacy);
        PrepareIssues(file,ext);var state=Read(file);
        Require(state.Projects==3&&state.Parts==9&&state.History==3&&state.Quantities==8);
        var w=(Window)New("CertDesk.Client.BomDeskWindow",database);
        try
        {
            Wait((Task)Call(Win,w,"LoadProjects",new object?[]{null})!);Settle(w);
            Require(!w.IsVisible&&Same(state,Read(file))&&C<ListBox>(w,"Projects").Items.Count==3);
            Switch(w,ext);Require(DocRows(w).Length==7&&Rows(w).Length==7);
            var duplicate=Rows(w).Where(x=>S(x,"Number")==Zero.Number).ToArray();
            bool raw=true;
            foreach(var c in Extended){var row=Item(w,c);Select(w,row);raw&=Raw(w,state,c,row)&&C<DataGrid>(w,"Sheet").IsReadOnly;}
            raw&=duplicate.Length==2&&!ReferenceEquals(duplicate[0],duplicate[1])&&S(duplicate[0],"Id")!=S(duplicate[1],"Id");
            Switch(w,absent);var a=Item(w,Absent);Select(w,a);raw&=Raw(w,state,Absent,a);
            Switch(w,legacy);var l=Item(w,Legacy);Select(w,l);raw&=Raw(w,state,Legacy,l);
            check(raw&&Same(state,Read(file)),label+" actual saved source rows exact including same-number distinct references and legacy absence");

            Switch(w,ext);bool all=true;
            foreach(var c in new[]{Blank,Invalid,Unit})all&=Observe(w,state,c,lang,true);
            Switch(w,absent);all&=Observe(w,state,Absent,lang,true);
            check(all&&Same(state,Read(file)),label+" all four exact localized saved Details reason literals and raw Qty retained");

            Switch(w,ext);bool negative=true;
            foreach(var c in new[]{Positive,Zero,Future,Contradictory})negative&=Observe(w,state,c,lang,false);
            Switch(w,legacy);negative&=Observe(w,state,Legacy,lang,false);
            check(negative&&Same(state,Read(file)),label+" known zero known value legacy unknown code and contradictory known add no guidance");

            Switch(w,ext);var rowBlank=Item(w,Blank);var rowZero=Item(w,Zero);Select(w,rowBlank);
            bool first=Raw(w,state,Blank,rowBlank)&&Reason(w,Blank,lang);
            Select(w,rowZero);bool clear=Raw(w,state,Zero,rowZero)&&Clear(w);
            Select(w,rowBlank);bool back=ReferenceEquals(Item(w,Blank),rowBlank)&&Raw(w,state,Blank,rowBlank)&&Reason(w,Blank,lang);
            var sheet=C<DataGrid>(w,"Sheet");var find=C<TextBox>(w,"Find");find.Text="Fictional known-positive";Settle(w);
            bool filtered=!sheet.Items.Contains(rowBlank)&&sheet.Items.Count==1;
            // Verify actual no-selection event even if the hidden WPF view retained a selection.
            sheet.SelectedItems.Clear();Settle(w);bool empty=sheet.SelectedItem==null&&Clear(w);
            find.Text="";Settle(w);Select(w,rowBlank);
            check(first&&clear&&back&&filtered&&empty&&Reason(w,Blank,lang)&&ReferenceEquals(Item(w,Blank),rowBlank)&&Same(state,Read(file)),
                label+" same-number selection and filtered no-selection clear then exact saved reason returns");

            var savedDoc=Doc(w);string savedId=S(Saved(w,Blank),"Id");
            Click(w,"EditBtn");var draft=Item(w,Blank);Select(w,draft);
            bool edit=Editing(w)&&!sheet.IsReadOnly&&ReferenceEquals(savedDoc,Doc(w))&&S(draft,"Id")==savedId&&Raw(w,state,Blank,draft)&&Clear(w)&&!Dirty(w)&&Same(state,Read(file));
            check(edit,label+" actual active Edit suppresses saved reason without changing raw row or data");
            Click(w,"CancelBtn");var restored=Item(w,Blank);Select(w,restored);
            check(!Editing(w)&&!Dirty(w)&&sheet.IsReadOnly&&ReferenceEquals(savedDoc,Doc(w))&&S(restored,"Id")==savedId&&
                !ReferenceEquals(draft,restored)&&Raw(w,state,Blank,restored)&&Reason(w,Blank,lang)&&Same(state,Read(file)),
                label+" actual Cancel restores exact saved reason for same source row without commit");

            Switch(w,legacy);bool legacyClear=Observe(w,state,Legacy,lang,false);
            Switch(w,ext);var same=Item(w,Blank);Select(w,same);var before=Doc(w);bool original=Reason(w,Blank,lang)&&Raw(w,state,Blank,same);
            string alt=lang=="en"?"ko":"en";Language(w,alt);bool change=ReferenceEquals(before,Doc(w))&&ReferenceEquals(Item(w,Blank),same)&&Raw(w,state,Blank,same)&&Reason(w,Blank,alt);
            Language(w,lang);bool returnLang=ReferenceEquals(before,Doc(w))&&ReferenceEquals(Item(w,Blank),same)&&Raw(w,state,Blank,same)&&Reason(w,Blank,lang);
            check(legacyClear&&original&&change&&returnLang&&Same(state,Read(file)),
                label+" independent project and live language move preserve exact reference scope and read-only data");
        }
        finally{Close(w);}
        Require(Same(state,Read(file)));
    }

    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        const string variable="BOMDESK_REVIEW_SETTINGS";string? originalEnv=Environment.GetEnvironmentVariable(variable);
        Require(Path.IsPathFullyQualified(freshSettingsRoot)&&!string.IsNullOrWhiteSpace(originalEnv)&&
            string.Equals(Path.GetFullPath(originalEnv),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase));
        string child=Path.Combine(freshSettingsRoot,"saved-quantity-reason-hidden");Require(!File.Exists(child)&&!Directory.Exists(child));Directory.CreateDirectory(child);
        var ui=T("CertDesk.Client.UiText");var theme=T("CertDesk.Client.BomTheme");var context=SynchronizationContext.Current;
        string originalLanguage=(string)ui.GetProperty("Code",F)!.GetValue(null)!;string originalTheme=(string)theme.GetProperty("Current",F)!.GetValue(null)!;
        byte[]? Pref(string name){string f=Path.Combine(freshSettingsRoot,name);return File.Exists(f)?File.ReadAllBytes(f):null;}
        bool Exact(byte[]? a,byte[]? b)=>a==null?b==null:b!=null&&a.SequenceEqual(b);
        var app=Application.Current??throw new InvalidOperationException("Generated hidden quantity QA application required.");
        Color? ResourceColor()=>app.TryFindResource("tone.Sidebar") is SolidColorBrush b?b.Color:null;
        string? ResourceText()=>app.TryFindResource("ui.CompanyOffline") as string;
        var color=ResourceColor();var text=ResourceText();var language=Pref("language-v1.json");var themePref=Pref("theme-v1.json");
        string phase="initial";
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        try
        {
            foreach(string lang in new[]{"en","ko"})
            {
                phase=lang;string parent=Path.Combine(child,lang);Directory.CreateDirectory(parent);Environment.SetEnvironmentVariable(variable,parent);
                Require((bool)Call(ui,null,"Apply",lang,true)!&&(bool)Call(theme,null,"Apply","dark",true)!);
                RunLocale(parent,lang,check);
            }
        }
        catch(Exception){throw new InvalidOperationException("Generated hidden quantity reason QA did not settle: "+phase);}
        finally
        {
            try
            {
                SynchronizationContext.SetSynchronizationContext(context);Environment.SetEnvironmentVariable(variable,originalEnv);
                Call(ui,null,"Apply",originalLanguage,false);Call(theme,null,"Apply",originalTheme,false);
            }
            catch(Exception){throw new InvalidOperationException("Generated hidden quantity reason QA restoration did not settle.");}
        }
        try
        {
            check(ReferenceEquals(SynchronizationContext.Current,context)&&Equals(Environment.GetEnvironmentVariable(variable),originalEnv)&&
                Equals(ui.GetProperty("Code",F)!.GetValue(null),originalLanguage)&&Equals(theme.GetProperty("Current",F)!.GetValue(null),originalTheme)&&
                color.HasValue&&color==ResourceColor()&&!string.IsNullOrEmpty(text)&&text==ResourceText()&&
                Exact(language,Pref("language-v1.json"))&&Exact(themePref,Pref("theme-v1.json")),
                "saved quantity reason hidden restores generated parent preferences resources and dispatcher");
        }
        catch(Exception){throw new InvalidOperationException("Generated hidden quantity reason QA restoration verification failed.");}
    }
}
