using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using CertDesk.Client;

// Actual shared storage API on isolated generated local SQLite files.
// The old A/B comparison uses the legacy ordinary Projects path if the
// targeted method did not yet exist. No WPF, server, picker or user DB.
internal static class SampleRawNameIdentityQa
{
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static readonly Assembly Product=typeof(BomDeskWindow).Assembly;
    const string En="Sample BOM · Assembly station",Ko="비전 검사 스테이션 · 예시";
    sealed record Entry(string Id,string Name,int Revision,int RowCount=0);

    static Type T(string name)=>Product.GetType(name,true)!;
    static object New(string name,params object?[] args)=>Activator.CreateInstance(T(name),All,null,args,null)!;
    static object? Prop(object? value,string name)=>value?.GetType().GetProperty(name,All)?.GetValue(value);
    static string Text(object? value,string name)=>Prop(value,name)?.ToString()??"";
    static int Status(object result)=>Convert.ToInt32(Prop(result,"Status"),CultureInfo.InvariantCulture);
    static Entry[] Entries(object result)=>Prop(result,"Value") is IEnumerable rows?rows.Cast<object>()
        .Select(x=>new Entry(Text(x,"Id"),Text(x,"Name"),
            Convert.ToInt32(Prop(x,"Revision"),CultureInfo.InvariantCulture),
            Convert.ToInt32(Prop(x,"RowCount"),CultureInfo.InvariantCulture))).ToArray():[];
    static string Sha(string file){using var f=File.OpenRead(file);return Convert.ToHexString(SHA256.HashData(f));}
    static object? Call(Type type,object? target,string method,params object?[] args)
    {
        try{return type.GetMethod(method,All)!.Invoke(target,args);}
        catch(TargetInvocationException ex)when(ex.InnerException!=null)
        {System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();throw;}
    }
    static IDisposable Db(string path,bool create=false)=>(IDisposable)New("Db",path,false,create);
    static void Exec(IDisposable db,string sql,params object[] args)=>Call(T("Db"),db,"Exec",sql,args);
    static void Transaction(IDisposable db,Action work)=>Call(T("Db"),db,"Transaction",work);
    static object Auth(string policy)
    {
        var db=T("Db");var actor=T("StorageActor");var func=typeof(Func<,>).MakeGenericType(db,actor);
        if(policy=="local")return T("StorageAccess").GetMethod("Local",All)!.CreateDelegate(func);
        var body=Expression.Constant(policy=="none"?null:New("StorageActor","fictional-account",true),actor);
        return Expression.Lambda(func,body,Expression.Parameter(db,"db")).Compile();
    }
    static object Ordinary(string file,object auth)=>Call(T("BomWorkspaceCore"),null,"Projects",file,auth)!;
    static object Target(string file,object auth,string name)=>
        T("BomWorkspaceCore").GetMethod("ProjectsForSample",All)!=null
        ?Call(T("BomWorkspaceCore"),null,"ProjectsForSample",file,auth,name)!
        :Ordinary(file,auth); // Exact legacy Sample input path for old-product A/B; refusals must fail there.
    static void Project(IDisposable db,string id,string name,int order)=>
        Exec(db,"INSERT INTO projects(id,name,created) VALUES(?,?,?)",id,name,order.ToString("D5",CultureInfo.InvariantCulture));
    static void HiddenName(IDisposable db,string id,string name)=>
        Exec(db,"UPDATE projects SET name=?||char(0)||'fictional suffix' WHERE id=?",name,id);
    static void HiddenId(IDisposable db,string prefix,string name,int order)=>
        Exec(db,"INSERT INTO projects(id,name,created) VALUES(?||char(0)||'fictional id suffix',?,?)",prefix,name,order.ToString("D5",CultureInfo.InvariantCulture));
    static void Link(IDisposable db,string child,string family,string parent)=>
        Exec(db,"INSERT INTO bom_revision_links VALUES(?,?,?,?,?,?)",child,family,parent,2,"fictional revision","1");
    static string Make(string root,string fixture,string encoding,bool withoutRowId,Action<IDisposable> setup)
    {
        string file=Path.Combine(root,fixture+".sqlite");
        if(File.Exists(file)||Directory.Exists(file))throw new IOException("Generated Sample title fixture must be fresh.");
        if(encoding is not ("UTF-8" or "UTF-16le" or "UTF-16be"))throw new IOException("Unknown generated fixture encoding.");
        using(var db=Db(file,true))
        {
            Exec(db,"PRAGMA encoding='"+encoding+"'");
            if(withoutRowId)Exec(db,"CREATE TABLE projects(id TEXT PRIMARY KEY,name TEXT NOT NULL,created TEXT NOT NULL) WITHOUT ROWID");
            Call(T("LocalSchema"),null,"Init",db);
            Transaction(db,()=>setup(db));
        }
        return file;
    }
    static void Probe(string file,string label,string title,string policy,Entry[] expected,bool refuse,Action<bool,string> check)
    {
        Call(T("DatabaseSnapshot"),null,"Verify",file);
        string before=Sha(file);
        object auth=Auth(policy);
        int expectedStatus=policy=="none"?401:200;
        var ordinary=Ordinary(file,auth);
        var actual=Entries(ordinary);
        check(Status(ordinary)==expectedStatus&&actual.SequenceEqual(expected)&&
            (policy=="none"?Prop(ordinary,"Value")==null:Prop(ordinary,"Value")!=null),
            label+": exact ordinary eligible projects, current order and identity");
        var target=Target(file,auth,title);
        var targeted=Entries(target);
        check(refuse?Status(target)==400&&Text(target,"ErrorCode")=="BOM_SOURCE_RAW_MISMATCH"&&Prop(target,"Value")==null:
            Status(target)==expectedStatus&&Text(target,"ErrorCode")==""&&targeted.SequenceEqual(expected)&&
            (policy=="none"?Prop(target,"Value")==null:Prop(target,"Value")!=null),
            label+": exact targeted status/code and preserved eligible projection");
        check(Sha(file)==before,label+": both actual read paths preserve generated DB bytes");
    }
    static void RunCase(string root,string fixture,string encoding,bool without,string title,Action<IDisposable> setup,
        Entry[] expected,bool refuse,Action<bool,string> check,string policy="local")
    {
        string file=Make(root,fixture,encoding,without,setup);
        Probe(file,"sample raw identity "+fixture,title,policy,expected,refuse,check);
    }

    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        string? configured=Environment.GetEnvironmentVariable("BOMDESK_REVIEW_SETTINGS");
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(configured)||
            !string.Equals(Path.GetFullPath(configured),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated Sample identity QA root required.");
        string root=Path.Combine(freshSettingsRoot,"sample-raw-name-identity-fixtures");
        if(File.Exists(root)||Directory.Exists(root))throw new IOException("Generated Sample identity QA root must be fresh.");
        Directory.CreateDirectory(root);

        RunCase(root,"exact-ko-legacy","UTF-16le",true,Ko,
            d=>Project(d,"exact",Ko,1),[new("exact",Ko,1)],false,check);
        RunCase(root,"unrelated-bad-en","UTF-8",false,En,d=>{
            Project(d,"exact",En,1);Project(d,"other","Unrelated",2);HiddenName(d,"other","Unrelated");
        },[new("other","Unrelated",1),new("exact",En,1)],false,check);
        RunCase(root,"mixed-ko","UTF-16be",false,Ko,d=>{
            Project(d,"exact",Ko,1);Project(d,"bad",Ko,2);HiddenName(d,"bad",Ko);
        },[new("bad",Ko,1),new("exact",Ko,1)],true,check);
        RunCase(root,"r2-bad-root-ko-legacy","UTF-16be",true,Ko,d=>{
            Project(d,"family",Ko,1);Project(d,"head","R2 title",2);Link(d,"head","family","family");HiddenName(d,"family",Ko);
        },[new("head",Ko,2)],true,check);
        RunCase(root,"r2-good-root-en","UTF-8",false,En,d=>{
            Project(d,"family",En,1);Project(d,"head","R2 title",2);Link(d,"head","family","family");HiddenName(d,"head","R2 title");
        },[new("head",En,2)],false,check);
        RunCase(root,"zero-ko","UTF-16le",false,Ko,d=>{
            Project(d,"other","Unrelated",1);HiddenName(d,"other","Unrelated");
        },[new("other","Unrelated",1)],false,check);
        RunCase(root,"other-title-alias-en","UTF-8",false,En,d=>{
            Project(d,"alias","Other exact",1);HiddenId(d,"alias",En,2);
        },[new("alias",En,1),new("alias","Other exact",1)],true,check);
        RunCase(root,"duplicate-alias-ko-legacy","UTF-16be",true,Ko,d=>{
            Project(d,"alias",Ko,1);HiddenId(d,"alias",Ko,2);
        },[new("alias",Ko,1),new("alias",Ko,1)],true,check);
        RunCase(root,"archived-alias-en-legacy","UTF-8",true,En,d=>{
            Project(d,"alias",En,1);Project(d,"head","R2 title",2);Link(d,"head","alias","alias");HiddenId(d,"alias",En,3);
        },[new("alias",En,1),new("head",En,2)],true,check);
        RunCase(root,"auth-alias-ko","UTF-8",false,Ko,d=>{
            Project(d,"alias",Ko,1);HiddenId(d,"alias",Ko,2);
            Exec(d,"CREATE TABLE bd_grants(account TEXT NOT NULL,family TEXT NOT NULL,role TEXT NOT NULL,PRIMARY KEY(account,family))");
            Exec(d,"INSERT INTO bd_grants SELECT ?,id,'viewer' FROM projects WHERE id<>?","fictional-account","alias");
        },[new("alias",Ko,1)],true,check,"grant");

        string batch=Make(root,"batch-en-legacy","UTF-16le",true,d=>{
            for(int i=0;i<65;i++)Project(d,"head-"+i.ToString("D2",CultureInfo.InvariantCulture),En,i);
        });
        Entry[] batchExpected=Enumerable.Range(0,65).Reverse().Select(i=>new Entry("head-"+i.ToString("D2",CultureInfo.InvariantCulture),En,1)).ToArray();
        Probe(batch,"sample raw identity batch-valid-en-legacy",En,"local",batchExpected,false,check);
        // Only this explicit generated-fixture setup mutation occurs between two read probes.
        // head-00 is the final current projected entry after newest-first order.
        using(var db=Db(batch))Transaction(db,()=>HiddenName(db,"head-00",En));
        Probe(batch,"sample raw identity batch-bad-last-en-legacy",En,"local",batchExpected,true,check);

        RunCase(root,"unauthenticated-en","UTF-8",false,En,
            d=>Project(d,"exact",En,1),[],false,check,"none");
    }
}
