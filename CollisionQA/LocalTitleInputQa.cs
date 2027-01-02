using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using CertDesk.Client;

// Local synthetic import input contract only. No external repository, HTTP,
// settings lookup, application startup, WPF interaction or existing DB.
internal static class LocalTitleInputQa
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    const string Csv="Part number,Part name,Manufacturer,Model,Type,Revision,Drawing,Quantity,Unit\r\nPX-INPUT,Generated QA part,Example vendor,M1,Buy,A,Fictional.pdf,5,EA\r\n";
    const string ExistingName="Fictional existing title";
    static readonly Assembly Product=typeof(BomDeskWindow).Assembly;
    sealed record Fixture(string Key,string? Name,string? Body,bool RequireNewName,int ExpectedStatus,bool Seed=false);
    sealed record Outcome(int? Status,string? Error,string? ErrorCode,object? Value,object? Created,object[] Conflicts,bool More,string? Exception);
    sealed record State(string Sha,int Projects,int Parts,int History,string[] RawTitles,string[] PartKeys,string[] HistoryKeys);
    static Type T(string name)=>Product.GetType(name,true)!;
    static object New(string name,params object?[] args)=>Activator.CreateInstance(T(name),F,null,args,null)!;
    static object? P(object? obj,string name)=>obj?.GetType().GetProperty(name,F)?.GetValue(obj);
    static string S(object? obj,string name)=>P(obj,name)?.ToString()??"";
    static int I(object? obj,string name)=>Convert.ToInt32(P(obj,name),CultureInfo.InvariantCulture);
    static object[] Items(object? seq)=>seq is IEnumerable e?e.Cast<object>().ToArray():[];
    static string Sha(string path){using var f=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(f));}
    static object? Invoke(Type t,object? obj,string name,params object?[] args)
    {
        try{return t.GetMethod(name,F)!.Invoke(obj,args);}
        catch(TargetInvocationException e) when(e.InnerException!=null)
        {System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();throw;}
    }
    static IDisposable Db(string path,bool readOnly,bool create)=>(IDisposable)New("Db",path,readOnly,create);
    static object Local()
    {
        var fun=typeof(Func<,>).MakeGenericType(T("Db"),T("StorageActor"));
        return T("StorageAccess").GetMethod("Local",F)!.CreateDelegate(fun);
    }
    static void Verify(string file)=>Invoke(T("DatabaseSnapshot"),null,"Verify",file);
    static string[] Query(IDisposable db,string sql)
    {
        var st=T("Db+Statement");
        var p=Expression.Parameter(st,"s");
        var body=Expression.Call(p,st.GetMethod("Text",F)!,Expression.Constant(0));
        var reader=Expression.Lambda(typeof(Func<,>).MakeGenericType(st,typeof(string)),body,p).Compile();
        var method=T("Db").GetMethods(F).Single(m=>m.Name=="Query"&&m.IsGenericMethodDefinition).MakeGenericMethod(typeof(string));
        return ((IEnumerable)method.Invoke(db,new object[]{sql,reader,Array.Empty<object>()})!).Cast<string>().ToArray();
    }
    static int Count(IDisposable db,string table)=>int.Parse(Query(db,"SELECT CAST(count(*) AS TEXT) FROM "+table).Single(),CultureInfo.InvariantCulture);
    static State Inspect(string file)
    {
        string before=Sha(file);
        State state;
        using(var db=Db(file,true,false))
        {
            state=new(before,Count(db,"projects"),Count(db,"parts"),Count(db,"history"),
                Query(db,"SELECT id||'|'||hex(CAST(name AS BLOB)) FROM projects ORDER BY id"),
                Query(db,"SELECT id||'|'||project_id||'|'||number FROM parts ORDER BY id"),
                Query(db,"SELECT CAST(id AS TEXT)||'|'||project_id FROM history ORDER BY id"));
        }
        if(Sha(file)!=before)throw new IOException("Read-only generated fixture inspection changed bytes.");
        return state;
    }
    static bool Same(State a,State b)=>a.Sha==b.Sha&&a.Projects==b.Projects&&a.Parts==b.Parts&&a.History==b.History&&
        a.RawTitles.SequenceEqual(b.RawTitles)&&a.PartKeys.SequenceEqual(b.PartKeys)&&a.HistoryKeys.SequenceEqual(b.HistoryKeys);
    static void Initialize(string file)
    {
        if(File.Exists(file)||Directory.Exists(file))throw new IOException("Generated DB already exists.");
        using(var db=Db(file,false,true))
        {
            Invoke(T("Db"),db,"Exec","PRAGMA encoding='UTF-8'",Array.Empty<object>());
            Invoke(T("LocalSchema"),null,"Init",db);
            Invoke(T("LocalDrawingStore"),null,"Init",db);
        }
        Verify(file);
    }
    static Outcome Import(string route,string file,object local,string? name,string? body,bool requireNewName)
    {
        try
        {
            // Global Import record and both actual shared methods are present in the pinned base.
            var request=New("Import",name,body);
            var r=Invoke(T("BomImportCore"),null,route,file,local,request,requireNewName)!;
            object? value=P(r,"Value");
            return new(I(r,"Status"),P(r,"Error") as string,P(r,"ErrorCode") as string,value,
                P(value,"Created"),Items(P(value,"Conflicts")),Equals(P(value,"More"),true),null);
        }
        catch(Exception e)
        {
            return new(null,null,null,null,null,[],false,e.GetType().FullName+": "+e.Message);
        }
    }
    static string HexTitle(string id,string name)=>id+"|"+Convert.ToHexString(Encoding.UTF8.GetBytes(name));
    static string? VerifyStable(string file)
    {
        string before=Sha(file);
        try{Verify(file);}
        catch(Exception e){return e.GetType().FullName+": "+e.Message;}
        return Sha(file)==before?null:"Generated DB verification changed bytes.";
    }
    static bool CreatedExact(string file,object local,Outcome result,State before,State after,string expected)
    {
        if(result.Status!=201||result.Created==null||result.Conflicts.Length!=0||result.More||
            !string.IsNullOrEmpty(result.ErrorCode)||!string.IsNullOrEmpty(result.Error))return false;
        string id=S(result.Created,"Id");
        if(!Guid.TryParseExact(id,"N",out _)||S(result.Created,"Name")!=expected||
            after.Projects!=before.Projects+1||after.Parts!=before.Parts+1||after.History!=before.History+1||
            after.Sha==before.Sha||!after.RawTitles.Contains(HexTitle(id,expected),StringComparer.Ordinal)||
            !before.RawTitles.All(x=>after.RawTitles.Contains(x,StringComparer.Ordinal))||
            !before.PartKeys.All(x=>after.PartKeys.Contains(x,StringComparer.Ordinal))||
            !before.HistoryKeys.All(x=>after.HistoryKeys.Contains(x,StringComparer.Ordinal)))return false;
        var snap=Invoke(T("BomWorkspaceCore"),null,"SnapshotFor",file,local,id)!;
        var value=P(snap,"Value");
        var rows=Items(P(value,"Rows"));
        return I(snap,"Status")==200&&value!=null&&S(value,"Id")==id&&S(value,"Name")==expected&&
            S(value,"Family")==id&&I(value,"Revision")==1&&rows.Length==1&&S(rows[0],"Number")=="PX-INPUT"&&
            S(rows[0],"Quantity")=="5"&&S(rows[0],"Unit")=="EA"&&
            after.PartKeys.Count(x=>x.EndsWith("|"+id+"|PX-INPUT",StringComparison.Ordinal))==1&&
            after.HistoryKeys.Count(x=>x.EndsWith("|"+id,StringComparison.Ordinal))==1&&Sha(file)==after.Sha;
    }
    static bool CollisionExact(string route,Outcome result,State before,State after,Outcome seed)
    {
        if(result.Status!=409||result.Value==null||result.Created!=null||result.Conflicts.Length!=1||result.More||
            !string.IsNullOrEmpty(result.ErrorCode)||!Same(before,after))return false;
        var item=result.Conflicts.Single();
        var entry=route=="ImportTryForNavigation"?P(item,"Project"):item;
        string id=S(seed.Created,"Id");
        return entry!=null&&S(entry,"Id")==id&&S(entry,"Name")==ExistingName&&!string.IsNullOrEmpty(S(entry,"Created"))&&
            (route!="ImportTryForNavigation"||(Equals(P(item,"Verified"),true)&&S(item,"Family")==id&&I(item,"Revision")==1));
    }
    static Fixture[] Cases(string route)=>[
        new("localized-trimmed-crlf",route=="ImportTry"?" \tFictional first\r\nsecond  ":" \t\uAC00\uC0C1 \uAC80\uC0AC\r\n\uAD6C\uC870  ",Csv,true,201),
        new("length-120",new string('F',120),Csv,true,201),
        new("length-121",new string('F',121),Csv,true,400),
        new("body-null-scalar","Fictional valid title",Csv+'\0',true,400),
        new("collision-required",ExistingName,Csv,true,409,true),
        new("title-null-interior","Fictional\0title",Csv,true,400),
        new("title-null-only","\0",Csv,true,400),
        new("title-null-permitted-duplicate","Fictional\0title",Csv,false,400)
    ];

    static string NewRoot(string arg)
    {
        if(!Path.IsPathFullyQualified(arg)||arg.StartsWith(@"\\")||arg.StartsWith("//"))
            throw new IOException("Use a fresh absolute fixed-drive path.");
        string full=Path.GetFullPath(arg);
        string? drive=Path.GetPathRoot(full);
        if(string.IsNullOrEmpty(drive)||new DriveInfo(drive).DriveType!=DriveType.Fixed||
            !Path.GetFileName(full).StartsWith("Synthetic-ImportTitle-",StringComparison.Ordinal)||
            File.Exists(full)||Directory.Exists(full))throw new IOException("Unsafe or existing generated root.");
        string? parent=Path.GetDirectoryName(full);
        if(parent==null||!Directory.Exists(parent))throw new IOException("Parent must already exist.");
        for(string? at=parent;at!=null;at=Path.GetDirectoryName(at))
            if((File.GetAttributes(at)&FileAttributes.ReparsePoint)!=0)throw new IOException("Reparse point rejected.");
        Directory.CreateDirectory(full);
        return full;
    }
    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        const string variable="BOMDESK_REVIEW_SETTINGS";
        string? scoped=Environment.GetEnvironmentVariable(variable);
        if(!OperatingSystem.IsWindows()||!Environment.Is64BitProcess||!Path.IsPathFullyQualified(freshSettingsRoot)||
           string.IsNullOrWhiteSpace(scoped)||!string.Equals(Path.GetFullPath(scoped),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit isolated generated title QA settings root required.");
        string root=NewRoot(Path.Combine(freshSettingsRoot,"Synthetic-ImportTitle-Durable690"));
        object local;
        try{local=Local();}catch(Exception){throw new InvalidOperationException("Generated local title QA route setup failed.");}
        foreach(string route in new[]{"ImportTry","ImportTryForNavigation"})
        foreach(var fixture in Cases(route))
        {
            string label="durable local title input "+route+"/"+fixture.Key;
            bool ok=false;
            try
            {
                string path=Path.Combine(root,route+"-"+fixture.Key+".sqlite");
                Initialize(path);Outcome? seed=null;
                bool seeded=true;
                if(fixture.Seed)
                {
                    State empty=Inspect(path);
                    seed=Import(route,path,local,ExistingName,Csv,true);
                    seeded=CreatedExact(path,local,seed,empty,Inspect(path),ExistingName);
                }
                State before=Inspect(path);
                var result=Import(route,path,local,fixture.Name,fixture.Body,fixture.RequireNewName);
                State after=Inspect(path);
                string? verifyFailure=VerifyStable(path);
                ok=seeded&&result.Exception==null&&verifyFailure==null&&Sha(path)==after.Sha&&(fixture.ExpectedStatus switch
                {
                    201=>CreatedExact(path,local,result,before,after,fixture.Name!.Trim()),
                    409=>seed!=null&&CollisionExact(route,result,before,after,seed),
                    400=>result.Status==400&&result.Value==null&&result.Created==null&&result.Conflicts.Length==0&&!result.More&&
                         result.Error=="장비 이름과 BOM을 확인하세요."&&string.IsNullOrEmpty(result.ErrorCode)&&Same(before,after),
                    _=>false
                });
            }
            catch(Exception){ok=false;} // Fixed label only; never print the unexpected input/output/exception or raw generated DB.
            check(ok,label);
        }
    }
}

