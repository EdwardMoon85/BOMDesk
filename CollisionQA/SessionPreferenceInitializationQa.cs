using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CertDesk.Client;

// Actual hidden local window initialization with generated settings and databases.
// The failed write is an ordinary file-sharing result, not a mocked return.
internal static class SessionPreferenceInitializationQa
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
    static string Lang()=>(string)T("CertDesk.Client.UiText").GetProperty("Code",F)!.GetValue(null)!;
    static string Theme()=>(string)T("CertDesk.Client.BomTheme").GetProperty("Current",F)!.GetValue(null)!;
    static string Caption(string key)=>(string)Call(T("CertDesk.Client.UiText"),null,"Get",key)!;
    static void Init(){Call(T("CertDesk.Client.UiText"),null,"Init");Call(T("CertDesk.Client.BomTheme"),null,"Init");}
    static bool Apply(string lang,string theme){
        bool l=(bool)Call(T("CertDesk.Client.UiText"),null,"Apply",lang,false)!;
        bool t=(bool)Call(T("CertDesk.Client.BomTheme"),null,"Apply",theme,false)!;
        return l&&t;
    }
    static string Sha(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    static byte[]? Optional(string f)=>File.Exists(f)?File.ReadAllBytes(f):null;
    static bool Exact(byte[]? a,byte[]? b)=>a==null?b==null:b!=null&&a.SequenceEqual(b);
    static string Preference(string root,string file,string key){
        using var j=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,file)));
        return j.RootElement.GetProperty(key).GetString()!;
    }
    static string L(string root)=>Path.Combine(root,"language-v1.json");
    static string Th(string root)=>Path.Combine(root,"theme-v1.json");
    static void Prefs(string root,string lang,string theme){
        if(File.Exists(root)||Directory.Exists(root))throw new IOException("Fresh fictional preference scope required.");
        Directory.CreateDirectory(root);
        File.WriteAllText(L(root),JsonSerializer.Serialize(new{language=lang}));
        File.WriteAllText(Th(root),JsonSerializer.Serialize(new{theme}));
    }
    static bool Saved(string root,string lang,string theme)=>Preference(root,"language-v1.json","language")==lang&&Preference(root,"theme-v1.json","theme")==theme;
    static IDisposable Db(string path,bool create)=>(IDisposable)Activator.CreateInstance(T("Db"),F,null,[path,false,create],null)!;
    static void E(IDisposable d,string sql,params object[] args)=>Call(T("Db"),d,"Exec",sql,args);
    static void MakeFixture(string file,string id,string name,string number,string qty){
        if(File.Exists(file)||Directory.Exists(file))throw new IOException("New generated local fixture required.");
        using(var d=Db(file,true)){
            Call(T("LocalSchema"),null,"Init",d);Call(T("LocalDrawingStore"),null,"Init",d);
            Call(T("Db"),d,"Transaction",(Action)(()=>{
                E(d,"INSERT INTO projects(id,name,created) VALUES(?,?,?)",id,name,"2027-01-01 00:00:00");
                E(d,"INSERT INTO parts(id,project_id,number,name,vendor,model,kind,revision,drawing) VALUES(?,?,?,?,?,?,?,?,?)",
                    id+"-part",id,number,"Fictional part","Fictional maker","M1","\uad6c\ub9e4\ud488","A","");
                E(d,"INSERT INTO bom_quantities(part_id,record_number,quantity,unit,issue) VALUES(?,1,?,'EA',NULL)",id+"-part",qty);
                E(d,"INSERT INTO bom_source_drawing(part_id,drawing) VALUES(?,'')",id+"-part");
            }));
        }
        Call(T("DatabaseSnapshot"),null,"Verify",file);
    }
    static TControl C<TControl>(Window w,string name) where TControl:FrameworkElement=>(TControl)w.FindName(name);
    static object? Doc(Window w)=>P(w,"CurrentDoc");
    static object[] Rows(Window w)=>((IEnumerable)Field(w,"rows")!).Cast<object>().ToArray();
    static string Picker(Window w,string name)=>((ComboBoxItem)C<ComboBox>(w,name).SelectedItem).Tag.ToString()!;
    static string Notice(Window w)=>C<TextBlock>(w,"Notice").Text;
    static bool LangIs(Window w,string lang)=>Lang()==lang&&Picker(w,"Lang")==lang&&C<DataGrid>(w,"Sheet").Columns[0].Header?.ToString()==Caption("RowNo");
    static bool ThemeIs(Window w,string theme)=>Theme()==theme&&Picker(w,"ThemePick")==theme&&
        Color(w.Background)!=""&&Color(w.Background)==Color(Application.Current.Resources["tone.Base"]);
    static bool IsDoc(Window w,string id,string number,string qty){
        var doc=Doc(w);var rows=Rows(w);
        return S(doc,"Id")==id&&S(doc,"Family")==id&&S(doc,"Revision")=="1"&&Equals(P(doc,"Archived"),false)&&
            rows.Length==1&&S(rows[0],"Number")==number&&S(rows[0],"Quantity")==qty&&
            S(C<ListBox>(w,"Projects").SelectedItem,"Id")==id&&S(C<ComboBox>(w,"History").SelectedItem,"Id")==id&&
            !Equals(Field(w,"working"),true)&&!Equals(Field(w,"editing"),true)&&!w.IsVisible;
    }
    static void Wait(Task task){
        if(!task.IsCompleted){
            var sw=Stopwatch.StartNew();var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
            timer.Tick+=(_,_)=>{if(task.IsCompleted||sw.Elapsed>TimeSpan.FromSeconds(15))frame.Continue=false;};
            timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
            if(!task.IsCompleted)throw new TimeoutException("Session preference hidden QA timed out.");
        }
        task.GetAwaiter().GetResult();
    }
    static void Settle(Window w)=>Wait((Task)P(w,"Last")!);
    static void PickLang(Window w,string lang){C<ComboBox>(w,"Lang").SelectedIndex=lang=="en"?1:0;Settle(w);}
    static void PickTheme(Window w,string theme){C<ComboBox>(w,"ThemePick").SelectedIndex=theme=="dark"?1:0;Settle(w);}
    static bool Close(ref Window? w){
        if(w==null)return true;
        if(w.IsVisible||Equals(Field(w,"working"),true)||Equals(Field(w,"editing"),true))
            throw new InvalidOperationException("Generated hidden window not settled; no close confirmation attempted.");
        int count=0;w.Closed+=(_,_)=>count++;w.Close();w=null;return count==1;
    }
    static Window Open(string file,string hash){
        var db=Activator.CreateInstance(T("EmbeddedDatabase"),F,null,[file],null)!;
        if(Sha(file)!=hash)throw new IOException("Fixture changed during local startup.");
        Window? w=(Window)Activator.CreateInstance(Win,F,null,[db],null)!;
        try{
            C<Button>(w,"RefreshBtn").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Settle(w);
            if(Sha(file)!=hash||w.IsVisible)throw new IOException("Generated hidden local read changed fixture.");
            return w;
        }catch{Close(ref w);throw;}
    }
    static string Color(object? v)=>v is SolidColorBrush b?b.Color.ToString():"";
    internal static void Run(string freshSettingsRoot,Action<bool,string> check){
        const string variable="BOMDESK_REVIEW_SETTINGS";
        string? parent=Environment.GetEnvironmentVariable(variable);
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(parent)||
           !string.Equals(Path.GetFullPath(parent),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated session preference QA scope required.");
        string child=Path.Combine(freshSettingsRoot,"session-preference-init-hidden");
        if(File.Exists(child)||Directory.Exists(child))throw new IOException("Session preference QA child must be fresh.");
        var app=Application.Current??throw new InvalidOperationException("Expected one existing QA Application.");
        string priorLang=Lang(),priorTheme=Theme(),priorCaption=Caption("RowNo"),priorBrush=Color(app.Resources["tone.Base"]);
        byte[]? parentLang=Optional(L(freshSettingsRoot)),parentTheme=Optional(Th(freshSettingsRoot));
        var context=SynchronizationContext.Current;
        string pa=Path.Combine(child,"scope-a"),pb=Path.Combine(child,"scope-b");
        string da=Path.Combine(child,"local-a.sqlite"),db=Path.Combine(child,"local-b.sqlite");
        Directory.CreateDirectory(child);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        Window? a=null,b=null;bool allClosed=true;
        try{
            Prefs(pa,"en","dark");Prefs(pb,"en","light");
            var oldL=File.ReadAllBytes(L(pa));var oldT=File.ReadAllBytes(Th(pa));
            var otherL=File.ReadAllBytes(L(pb));var otherT=File.ReadAllBytes(Th(pb));
            MakeFixture(da,"fixture-session-a","Fictional session A","PX-SESSION-A","2");
            MakeFixture(db,"fixture-session-b","Fictional session B","PX-SESSION-B","3");
            string ha=Sha(da),hb=Sha(db);bool SameDb()=>Sha(da)==ha&&Sha(db)==hb;
            bool A(Window w)=>IsDoc(w,"fixture-session-a","PX-SESSION-A","2");
            bool B(Window w)=>IsDoc(w,"fixture-session-b","PX-SESSION-B","3");
            bool OldPrefs()=>Exact(oldL,Optional(L(pa)))&&Exact(oldT,Optional(Th(pa)));
            bool OtherPrefs()=>Exact(otherL,Optional(L(pb)))&&Exact(otherT,Optional(Th(pb)));
            Environment.SetEnvironmentVariable(variable,pa);Init();
            check(Lang()=="en"&&Theme()=="dark"&&Saved(pa,"en","dark")&&OldPrefs(),
                "session preference hidden explicit disk Init loads generated scope A exact saved values");
            a=Open(da,ha);b=Open(db,hb);object? docA=Doc(a),docB=Doc(b);
            check(A(a)&&B(b)&&LangIs(a,"en")&&LangIs(b,"en")&&ThemeIs(a,"dark")&&ThemeIs(b,"dark")&&SameDb(),
                "session preference hidden two initialized local windows present distinct exact saved documents and initial preferences");
            object? noticeB=Field(b,"notice");string priorError;bool failedLanguage,failedTheme;
            using(var lockLang=new FileStream(L(pa),FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var lockTheme=new FileStream(Th(pa),FileMode.Open,FileAccess.Read,FileShare.Read)){
                PickLang(a,"ko");Settle(b);
                failedLanguage=LangIs(a,"ko")&&LangIs(b,"ko")&&Equals(Field(a,"notice"),"ErrLang")&&Notice(a)==Caption("ErrLang")&&Equals(Field(b,"notice"),noticeB);
                PickTheme(a,"light");Settle(b);priorError=Notice(a);
                failedTheme=ThemeIs(a,"light")&&ThemeIs(b,"light")&&Equals(Field(a,"notice"),"ErrTheme")&&priorError==Caption("ErrTheme")&&Equals(Field(b,"notice"),noticeB);
            }
            check(failedLanguage&&failedTheme,
                "session preference hidden held file replacements fail, both live preferences apply and only origin reports localized errors");
            check(OldPrefs()&&SameDb()&&ReferenceEquals(Doc(a),docA)&&ReferenceEquals(Doc(b),docB)&&A(a)&&B(b),
                "session preference hidden failed writes leave original preference bytes and exact document/database identities unchanged");
            int closedA=0;a.Closed+=(_,_)=>closedA++;
            bool closedB=Close(ref b);allClosed &= closedB;
            check(closedB&&closedA==0&&LangIs(a,"ko")&&ThemeIs(a,"light")&&A(a)&&SameDb(),
                "session preference hidden actual close of B alone keeps A and both live selections");
            b=Open(db,hb);
            check(A(a)&&B(b)&&ReferenceEquals(Doc(a),docA)&&SameDb(),
                "session preference hidden reopen B selects exact original document without creating BOM or changing DB");
            check(LangIs(a,"ko")&&LangIs(b,"ko"),
                "session preference hidden same-scope reopen retains failed-but-applied session language");
            check(ThemeIs(a,"light")&&ThemeIs(b,"light"),
                "session preference hidden same-scope reopen retains failed-but-applied session theme");
            check(Equals(Field(a,"notice"),"ErrTheme")&&Notice(a)==priorError&&priorError==Caption("ErrTheme"),
                "session preference hidden origin session-only error remains localized in applied language after reopen");
            check(OldPrefs()&&SameDb()&&A(a)&&B(b)&&ReferenceEquals(Doc(a),docA),
                "session preference hidden same-scope reopen rewrites neither persisted preferences nor databases");
            // Both locks are disposed. Force ordinary selection changes on both old/new A/B paths.
            PickLang(a,"en");PickTheme(a,"dark");PickLang(a,"ko");PickTheme(a,"light");Settle(b);
            var savedL=File.ReadAllBytes(L(pa));var savedT=File.ReadAllBytes(Th(pa));
            allClosed &= Close(ref b);b=Open(db,hb);
            bool NewPrefs()=>Exact(savedL,Optional(L(pa)))&&Exact(savedT,Optional(Th(pa)));
            check(Saved(pa,"ko","light")&&!Exact(savedL,oldL)&&!Exact(savedT,oldT)&&NewPrefs()&&
                LangIs(a,"ko")&&LangIs(b,"ko")&&ThemeIs(a,"light")&&ThemeIs(b,"light")&&A(a)&&B(b)&&SameDb(),
                "session preference hidden unlocked ordinary retry saves exact preferences and subsequent reopen preserves both documents");
            bool opposite=Apply("en","dark")&&LangIs(a,"en")&&LangIs(b,"en")&&ThemeIs(a,"dark")&&ThemeIs(b,"dark")&&NewPrefs();
            Init();
            check(opposite&&LangIs(a,"ko")&&LangIs(b,"ko")&&ThemeIs(a,"light")&&ThemeIs(b,"light")&&NewPrefs()&&SameDb(),
                "session preference hidden explicit same-scope Init force reloads actual persisted values with no writes");
            allClosed &= Close(ref b);
            bool applied=Apply("en","dark")&&LangIs(a,"en")&&ThemeIs(a,"dark")&&NewPrefs();
            b=Open(db,hb);
            check(applied&&LangIs(a,"en")&&LangIs(b,"en")&&A(a)&&B(b)&&NewPrefs()&&SameDb(),
                "session preference hidden direct no-save before new same-scope window retains session language");
            check(applied&&ThemeIs(a,"dark")&&ThemeIs(b,"dark")&&NewPrefs()&&SameDb(),
                "session preference hidden direct no-save before new same-scope window retains session theme");
            // Different logical scope has its own initial preferences, distinct from A saved/live.
            bool temporary=Apply("ko","dark")&&LangIs(a,"ko")&&ThemeIs(a,"dark")&&NewPrefs();
            allClosed &= Close(ref b);allClosed &= Close(ref a);
            Environment.SetEnvironmentVariable(variable,pb);b=Open(db,hb);
            check(temporary&&LangIs(b,"en")&&ThemeIs(b,"light")&&B(b)&&OtherPrefs()&&NewPrefs()&&SameDb(),
                "session preference hidden distinct generated scope B initializes own persisted values and exact document");
            allClosed &= Close(ref b);Environment.SetEnvironmentVariable(variable,pa);a=Open(da,ha);
            check(LangIs(a,"ko")&&ThemeIs(a,"light")&&A(a)&&NewPrefs()&&OtherPrefs()&&SameDb(),
                "session preference hidden return to scope A initializes its own persisted values again without source writes");
        }finally{
            try{allClosed &= Close(ref b);allClosed &= Close(ref a);}
            finally{
                Environment.SetEnvironmentVariable(variable,parent);
                try{if(!Apply(priorLang,priorTheme))throw new InvalidOperationException("Parent in-memory preference restore failed.");}
                finally{SynchronizationContext.SetSynchronizationContext(context);}
            }
        }
        check(allClosed&&ReferenceEquals(SynchronizationContext.Current,context)&&Equals(Environment.GetEnvironmentVariable(variable),parent)&&
            Lang()==priorLang&&Theme()==priorTheme&&Equals(app.Resources["ui.RowNo"],priorCaption)&&Color(app.Resources["tone.Base"])==priorBrush&&
            Exact(parentLang,Optional(L(freshSettingsRoot)))&&Exact(parentTheme,Optional(Th(freshSettingsRoot)))&&
            !Directory.EnumerateFiles(child,"pre-embedded-migration-*.sqlite",SearchOption.AllDirectories).Any(),
            "session preference hidden restores parent generated preferences and resources, dispatcher and own closed windows with no migration");
    }
    // Distinct matching-origin notice coverage; the prior initialization Run is unchanged.
    internal static void RunNoticeRecovery(string freshSettingsRoot,Action<bool,string> check){
        const string variable="BOMDESK_REVIEW_SETTINGS";
        string? parent=Environment.GetEnvironmentVariable(variable);
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(parent)||
           !string.Equals(Path.GetFullPath(parent),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated preference notice QA scope required.");
        string child=Path.Combine(freshSettingsRoot,"session-preference-notice-hidden");
        if(File.Exists(child)||Directory.Exists(child))throw new IOException("Preference notice QA child must be fresh.");
        var app=Application.Current??throw new InvalidOperationException("Expected one existing QA Application.");
        string priorLang=Lang(),priorTheme=Theme(),priorCaption=Caption("RowNo"),priorBrush=Color(app.Resources["tone.Base"]);
        byte[]? parentLang=Optional(L(freshSettingsRoot)),parentTheme=Optional(Th(freshSettingsRoot));
        var context=SynchronizationContext.Current;
        string prefs=Path.Combine(child,"prefs"),da=Path.Combine(child,"local-a.sqlite"),db=Path.Combine(child,"local-b.sqlite");
        Directory.CreateDirectory(child);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        Window? a=null,b=null;bool allClosed=true;
        try{
            Prefs(prefs,"en","dark");Environment.SetEnvironmentVariable(variable,prefs);Init();
            var initialL=File.ReadAllBytes(L(prefs));var initialT=File.ReadAllBytes(Th(prefs));
            MakeFixture(da,"fixture-notice-a","Fictional notice A","PX-NOTICE-A","2");
            MakeFixture(db,"fixture-notice-b","Fictional notice B","PX-NOTICE-B","3");
            string ha=Sha(da),hb=Sha(db);
            a=Open(da,ha);b=Open(db,hb);Window wa=a,wb=b;
            object? docA=Doc(a),docB=Doc(b);
            string Key(Window w)=>Field(w,"notice")?.ToString()??"";
            string Available()=>string.Format(Caption("Available"),1);
            bool Passive()=>Key(wb)=="Available"&&Notice(wb)==Available();
            bool Same()=>Sha(da)==ha&&Sha(db)==hb&&ReferenceEquals(Doc(wa),docA)&&ReferenceEquals(Doc(wb),docB)&&
                IsDoc(wa,"fixture-notice-a","PX-NOTICE-A","2")&&IsDoc(wb,"fixture-notice-b","PX-NOTICE-B","3");
            bool Live(string language,string theme)=>LangIs(wa,language)&&LangIs(wb,language)&&ThemeIs(wa,theme)&&ThemeIs(wb,theme);
            bool Error(string key)=>Key(wa)==key&&Notice(wa)==Caption(key);
            bool InitialPrefs()=>Exact(initialL,Optional(L(prefs)))&&Exact(initialT,Optional(Th(prefs)));
            check(Live("en","dark")&&Same()&&Saved(prefs,"en","dark")&&InitialPrefs()&&Key(a)=="Available"&&Notice(a)==Available()&&Passive(),
                "preference notice hidden initial persisted preferences and two actual independent local documents qualified");
            PickTheme(a,"light");Settle(b);PickTheme(a,"dark");Settle(b);
            check(Live("en","dark")&&Saved(prefs,"en","dark")&&InitialPrefs()&&Key(a)=="Available"&&Notice(a)==Available()&&Passive()&&Same(),
                "preference notice hidden ordinary successful changes without matching error preserve prior notices");
            bool failedLang,unrelatedTheme;
            using(var held=new FileStream(L(prefs),FileMode.Open,FileAccess.Read,FileShare.Read)){
                PickLang(a,"ko");Settle(b);
                failedLang=Live("ko","dark")&&Error("ErrLang")&&Exact(initialL,Optional(L(prefs)))&&Passive();
                PickTheme(a,"light");Settle(b);
                unrelatedTheme=Live("ko","light")&&Error("ErrLang")&&Exact(initialL,Optional(L(prefs)))&&
                    Preference(prefs,"theme-v1.json","theme")=="light"&&!Exact(initialT,Optional(Th(prefs)))&&Passive();
            }
            check(failedLang&&unrelatedTheme&&Preference(prefs,"language-v1.json","language")=="en"&&Same(),
                "preference notice hidden actual held language failure and unrelated successful theme preserve outstanding error and source bytes");
            PickLang(a,"en");Settle(b);PickLang(a,"ko");Settle(b);
            var savedL=File.ReadAllBytes(L(prefs));var savedT=File.ReadAllBytes(Th(prefs));
            const string languageSavedKo="\ud45c\uc2dc \uc5b8\uc5b4 \uc124\uc815\uc744 \uc800\uc7a5\ud588\uc2b5\ub2c8\ub2e4.";
            check(Live("ko","light")&&Saved(prefs,"ko","light")&&!Exact(savedL,initialL)&&
                Key(a)=="LanguagePreferenceSaved"&&Notice(a)==languageSavedKo&&Notice(a)==Caption("LanguagePreferenceSaved")&&Same(),
                "preference notice hidden unlocked matching language retry persists changed bytes and exact localized saved notice");
            check(Passive()&&Live("ko","light")&&Same()&&Exact(savedL,Optional(L(prefs)))&&Exact(savedT,Optional(Th(prefs))),
                "preference notice hidden passive window keeps independent status, exact choices and local documents after language success");
            bool failedTheme,unrelatedLang;
            using(var held=new FileStream(Th(prefs),FileMode.Open,FileAccess.Read,FileShare.Read)){
                PickTheme(a,"dark");Settle(b);
                failedTheme=Live("ko","dark")&&Error("ErrTheme")&&Exact(savedT,Optional(Th(prefs)))&&Passive();
                PickLang(a,"en");Settle(b);
                unrelatedLang=Live("en","dark")&&Error("ErrTheme")&&Exact(savedT,Optional(Th(prefs)))&&
                    Preference(prefs,"language-v1.json","language")=="en"&&!Exact(savedL,Optional(L(prefs)))&&Passive();
            }
            check(failedTheme&&unrelatedLang&&Preference(prefs,"theme-v1.json","theme")=="light"&&Same(),
                "preference notice hidden actual held theme failure and unrelated successful language preserve localized outstanding error and source bytes");
            PickTheme(a,"light");Settle(b);PickTheme(a,"dark");Settle(b);
            check(Live("en","dark")&&Saved(prefs,"en","dark")&&!Exact(savedT,Optional(Th(prefs)))&&
                Key(a)=="ThemePreferenceSaved"&&Notice(a)=="Theme preference saved."&&Notice(a)==Caption("ThemePreferenceSaved")&&Same(),
                "preference notice hidden unlocked matching theme retry persists changed bytes and exact localized saved notice");
            check(Passive()&&Live("en","dark")&&Same()&&InitialPrefs(),
                "preference notice hidden passive independent status, exact final preferences and both local documents preserved");
        }finally{
            try{allClosed &= Close(ref b);allClosed &= Close(ref a);}
            finally{
                Environment.SetEnvironmentVariable(variable,parent);
                try{if(!Apply(priorLang,priorTheme))throw new InvalidOperationException("Parent in-memory preference restore failed.");}
                finally{SynchronizationContext.SetSynchronizationContext(context);}
            }
        }
        check(allClosed&&ReferenceEquals(SynchronizationContext.Current,context)&&Equals(Environment.GetEnvironmentVariable(variable),parent)&&
            Lang()==priorLang&&Theme()==priorTheme&&Equals(app.Resources["ui.RowNo"],priorCaption)&&Color(app.Resources["tone.Base"])==priorBrush&&
            Exact(parentLang,Optional(L(freshSettingsRoot)))&&Exact(parentTheme,Optional(Th(freshSettingsRoot)))&&
            !Directory.EnumerateFiles(child,"pre-embedded-migration-*.sqlite",SearchOption.AllDirectories).Any(),
            "preference notice hidden restores parent generated preferences/resources, dispatcher and own closed windows with no migration");
    }
    // Separate hidden preference-only login surface. No Connect, address, key or certificate access.
    internal static void RunCompanyLoginNoticeRecovery(string freshSettingsRoot,Action<bool,string> check){
        const string variable="BOMDESK_REVIEW_SETTINGS";
        string? parent=Environment.GetEnvironmentVariable(variable);
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(parent)||
           !string.Equals(Path.GetFullPath(parent),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated login preference notice QA scope required.");
        string child=Path.Combine(freshSettingsRoot,"company-login-preference-notice-hidden");
        if(File.Exists(child)||Directory.Exists(child))throw new IOException("Login preference notice QA child must be fresh.");
        var app=Application.Current??throw new InvalidOperationException("Expected one existing QA Application.");
        string priorLang=Lang(),priorTheme=Theme(),priorCaption=Caption("RowNo"),priorBrush=Color(app.Resources["tone.Base"]);
        byte[]? parentLang=Optional(L(freshSettingsRoot)),parentTheme=Optional(Th(freshSettingsRoot));
        var context=SynchronizationContext.Current;
        string prefs=Path.Combine(child,"prefs"),db=Path.Combine(child,"local-passive.sqlite");
        Directory.CreateDirectory(child);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        Window? a=null,login=null;bool allClosed=true;
        bool NoConnect(Window w)=>!w.IsVisible&&P(w,"Connection")==null&&Equals(Field(w,"busy"),false)&&
            P(w,"Last") is Task t&&t.IsCompletedSuccessfully;
        bool CloseLogin(ref Window? w){
            if(w==null)return true;
            if(!NoConnect(w))throw new InvalidOperationException("Generated preference-only login was not settled.");
            Window own=w;int count=0;own.Closed+=(_,_)=>count++;own.Close();w=null;
            return count==1&&NoConnect(own);
        }
        try{
            Prefs(prefs,"en","dark");Environment.SetEnvironmentVariable(variable,prefs);Init();
            var initialL=File.ReadAllBytes(L(prefs));var initialT=File.ReadAllBytes(Th(prefs));
            MakeFixture(db,"fictional-login-passive","Fictional login preference passive","PX-LOGIN-PREF","2");string hash=Sha(db);
            a=Open(db,hash);Window wa=a;object? doc=Doc(wa);var rows=Rows(wa);
            login=(Window)Activator.CreateInstance(T("CertDesk.Client.CompanyLoginWindow"))!;Window wl=login;
            string Key()=>Field(wl,"noticeKey")?.ToString()??"";
            bool NoticeIs(string key,bool bad)=>Key()==key&&Equals(Field(wl,"error"),bad)&&Notice(wl)==Caption(key)&&
                Color(C<Border>(wl,"NoticePanel").Background)==Color(app.Resources[bad?"tone.DangerBg":"tone.Status"])&&
                Color(C<TextBlock>(wl,"Notice").Foreground)==Color(app.Resources[bad?"tone.DangerInk":"tone.Muted"]);
            bool Active(string button,bool yes)=>Color(C<Button>(wl,button).Background)==Color(app.Resources[yes?"tone.Accent":"tone.Header"]);
            bool Passive()=>Field(wa,"notice")?.ToString()=="Available"&&Notice(wa)==string.Format(Caption("Available"),1)&&
                ReferenceEquals(Doc(wa),doc)&&Rows(wa).Length==rows.Length&&Rows(wa).Zip(rows).All(p=>ReferenceEquals(p.First,p.Second))&&
                IsDoc(wa,"fictional-login-passive","PX-LOGIN-PREF","2")&&Sha(db)==hash;
            bool Live(string lang,string theme)=>LangIs(wa,lang)&&ThemeIs(wa,theme)&&Active("KoreanBtn",lang=="ko")&&
                Active("EnglishBtn",lang=="en")&&Active("LightBtn",theme=="light")&&Active("DarkBtn",theme=="dark")&&NoConnect(wl);
            void Pick(string button){var b=C<Button>(wl,button);if(!b.IsEnabled||!NoConnect(wl))throw new InvalidOperationException("Generated preference button unavailable.");
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));Settle(wl);Settle(wa);}
            bool InitialPrefs()=>Exact(initialL,Optional(L(prefs)))&&Exact(initialT,Optional(Th(prefs)));
            check(Live("en","dark")&&NoticeIs("LoginReady",false)&&Saved(prefs,"en","dark")&&InitialPrefs()&&Passive(),
                "company preference notice hidden initial actual blank no-connect login and passive independent local document qualified");
            Pick("LightBtn");Pick("DarkBtn");
            check(Live("en","dark")&&NoticeIs("LoginReady",false)&&InitialPrefs()&&Saved(prefs,"en","dark")&&Passive(),
                "company preference notice hidden ordinary successful preference actions preserve login ready and passive prior notice");
            bool failedLang,unrelatedTheme;
            using(var held=new FileStream(L(prefs),FileMode.Open,FileAccess.Read,FileShare.Read)){
                Pick("KoreanBtn");
                failedLang=Live("ko","dark")&&NoticeIs("ErrLang",true)&&Exact(initialL,Optional(L(prefs)))&&Passive();
                Pick("LightBtn");
                unrelatedTheme=Live("ko","light")&&NoticeIs("ErrLang",true)&&Exact(initialL,Optional(L(prefs)))&&
                    Preference(prefs,"theme-v1.json","theme")=="light"&&!Exact(initialT,Optional(Th(prefs)))&&Passive();
            }
            check(failedLang&&unrelatedTheme&&Preference(prefs,"language-v1.json","language")=="en"&&Passive(),
                "company preference notice hidden actual held language failure and unrelated successful theme preserve localized danger notice and original language bytes");
            // The actual selected login button is clickable again even when its preference is already active.
            Pick("KoreanBtn");
            var savedL=File.ReadAllBytes(L(prefs));var savedT=File.ReadAllBytes(Th(prefs));
            const string savedLanguageKo="\ud45c\uc2dc \uc5b8\uc5b4 \uc124\uc815\uc744 \uc800\uc7a5\ud588\uc2b5\ub2c8\ub2e4.";
            check(Live("ko","light")&&Saved(prefs,"ko","light")&&!Exact(savedL,initialL)&&NoticeIs("LanguagePreferenceSaved",false)&&
                Notice(wl)==savedLanguageKo&&Passive(),
                "company preference notice hidden unlocked same-active language retry persists changed bytes and exact localized neutral saved notice");
            check(Passive()&&Live("ko","light")&&Exact(savedL,Optional(L(prefs)))&&Exact(savedT,Optional(Th(prefs))),
                "company preference notice hidden passive local document and independent prior notice preserved after language retry");
            bool failedTheme,unrelatedLang;
            using(var held=new FileStream(Th(prefs),FileMode.Open,FileAccess.Read,FileShare.Read)){
                Pick("DarkBtn");
                failedTheme=Live("ko","dark")&&NoticeIs("ErrTheme",true)&&Exact(savedT,Optional(Th(prefs)))&&Passive();
                Pick("EnglishBtn");
                unrelatedLang=Live("en","dark")&&NoticeIs("ErrTheme",true)&&Exact(savedT,Optional(Th(prefs)))&&
                    Preference(prefs,"language-v1.json","language")=="en"&&!Exact(savedL,Optional(L(prefs)))&&Passive();
            }
            check(failedTheme&&unrelatedLang&&Preference(prefs,"theme-v1.json","theme")=="light"&&Passive(),
                "company preference notice hidden actual held theme failure and unrelated successful language preserve localized danger notice and original theme bytes");
            Pick("DarkBtn");
            check(Live("en","dark")&&Saved(prefs,"en","dark")&&!Exact(savedT,Optional(Th(prefs)))&&
                NoticeIs("ThemePreferenceSaved",false)&&Notice(wl)=="Theme preference saved."&&Passive(),
                "company preference notice hidden unlocked same-active theme retry persists changed bytes and exact localized neutral saved notice");
            allClosed &= CloseLogin(ref login);
            check(allClosed&&Passive()&&InitialPrefs()&&Saved(prefs,"en","dark")&&LangIs(wa,"en")&&ThemeIs(wa,"dark"),
                "company preference notice hidden actual normal no-connect login closes while passive local document and final preferences are preserved");
        }finally{
            try{allClosed &= CloseLogin(ref login);allClosed &= Close(ref a);}
            finally{
                Environment.SetEnvironmentVariable(variable,parent);
                try{if(!Apply(priorLang,priorTheme))throw new InvalidOperationException("Parent in-memory preference restore failed.");}
                finally{SynchronizationContext.SetSynchronizationContext(context);}
            }
        }
        check(allClosed&&ReferenceEquals(SynchronizationContext.Current,context)&&Equals(Environment.GetEnvironmentVariable(variable),parent)&&
            Lang()==priorLang&&Theme()==priorTheme&&Equals(app.Resources["ui.RowNo"],priorCaption)&&Color(app.Resources["tone.Base"])==priorBrush&&
            Exact(parentLang,Optional(L(freshSettingsRoot)))&&Exact(parentTheme,Optional(Th(freshSettingsRoot)))&&
            !Directory.EnumerateFiles(child,"pre-embedded-migration-*.sqlite",SearchOption.AllDirectories).Any(),
            "company preference notice hidden restores parent generated preferences/resources, dispatcher and own closed windows with no migration");
    }

}
