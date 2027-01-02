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

// Actual shared storage API; generated local SQLite only, not UI/object provenance.
// Old-product A/B uses actual legacy Projects/SnapshotFor without the new methods.
internal static class OrdinaryNavigationIdentityQa
{
    const BindingFlags All = BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static readonly Assembly Product = typeof(BomDeskWindow).Assembly;
    sealed record Entry(string Id,string Name,int Revision=1,int RowCount=0);
    sealed record Mark(Entry Project,bool Verified);
    sealed record PartRow(string Id,string Number,string Quantity);
    static Type T(string name)=>Product.GetType(name,true)!;
    static object New(string name,params object?[] args)=>Activator.CreateInstance(T(name),All,null,args,null)!;
    static object? Prop(object? value,string name)=>value?.GetType().GetProperty(name,All)?.GetValue(value);
    static string Text(object? value,string name)=>Prop(value,name)?.ToString()??"";
    static int Int(object? value,string name)=>Convert.ToInt32(Prop(value,name),CultureInfo.InvariantCulture);
    static int Status(object result)=>Int(result,"Status");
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
        var value=policy=="none"?null:New("StorageActor","fictional-account",true);
        return Expression.Lambda(func,Expression.Constant(value,actor),Expression.Parameter(db,"db")).Compile();
    }
    static Entry ReadEntry(object value)=>new(Text(value,"Id"),Text(value,"Name"),Int(value,"Revision"),Int(value,"RowCount"));
    static object[] ArrayValue(object result)=>Prop(result,"Value") is IEnumerable rows?rows.Cast<object>().ToArray():[];
    static object Ordinary(string file,object auth)=>Call(T("BomWorkspaceCore"),null,"Projects",file,auth)!;
    static bool Ordered(object result,Entry[] expected)=>
        Status(result)==200&&Text(result,"ErrorCode")==""&&Prop(result,"Value")!=null&&ArrayValue(result).Select(ReadEntry).SequenceEqual(expected);

    static object Navigation(string file,object auth)=>
        T("BomWorkspaceCore").GetMethod("ProjectsForNavigation",All)!=null
        ?Call(T("BomWorkspaceCore"),null,"ProjectsForNavigation",file,auth)!
        :Ordinary(file,auth);
    static bool VerifiedProjection(object result,Entry[] expected,bool[] flags)
    {
        if(Status(result)!=200||Text(result,"ErrorCode")!=""||Prop(result,"Value")==null||expected.Length!=flags.Length)return false;
        bool legacy=T("BomWorkspaceCore").GetMethod("ProjectsForNavigation",All)==null;
        var actual=ArrayValue(result).Select(x=>legacy?new Mark(ReadEntry(x),true):
            new Mark(ReadEntry(Prop(x,"Project")!),Prop(x,"Verified") is true));
        return actual.SequenceEqual(expected.Select((x,i)=>new Mark(x,flags[i])));
    }
    static object ExactSnapshot(string file,object auth,string id)=>Call(T("BomWorkspaceCore"),null,"SnapshotFor",file,auth,id)!;
    static object SelectedSnapshot(string file,object auth,Entry expected)=>
        T("BomWorkspaceCore").GetMethod("SnapshotForCurrentSelection",All)!=null
        ?Call(T("BomWorkspaceCore"),null,"SnapshotForCurrentSelection",file,auth,
            New("BomWorkspaceCore+ProjectEntry",expected.Id,expected.Name,expected.Revision,expected.RowCount))!
        :ExactSnapshot(file,auth,expected.Id);
    static bool Refused(object result)=>Status(result)==400&&Text(result,"ErrorCode")=="BOM_SOURCE_RAW_MISMATCH"&&Prop(result,"Value")==null;
    static bool Unauthorized(object result)=>Status(result)==401&&Text(result,"ErrorCode")==""&&Prop(result,"Value")==null;
    static bool Snapshot(object result,string id,string physicalName,string family,int revision,bool archived,params PartRow[] expected)
    {
        if(Status(result)!=200||Text(result,"ErrorCode")!=""||Prop(result,"Value") is not {} value)return false;
        return Text(value,"Id")==id&&Text(value,"Name")==physicalName&&Text(value,"Family")==family&&Int(value,"Revision")==revision&&
            Prop(value,"Archived") is bool a&&a==archived&&Prop(value,"CanEdit") is true&&
            Prop(value,"Rows") is IEnumerable rows&&rows.Cast<object>().Select(x=>new PartRow(Text(x,"Id"),Text(x,"Number"),Text(x,"Quantity"))).SequenceEqual(expected);
    }
    static void Project(IDisposable db,string id,string name,int order,bool hidden=false)
    {
        Exec(db,hidden?"INSERT INTO projects(id,name,created) VALUES(?||char(0)||'fictional id suffix',?,?)":
            "INSERT INTO projects(id,name,created) VALUES(?,?,?)",id,name,order.ToString("D5",CultureInfo.InvariantCulture));
    }
    static void Part(IDisposable db,string project,string id,string number,string quantity,int order=1,bool hiddenProject=false)
    {
        string p=hiddenProject?"?||char(0)||'fictional id suffix'":"?";
        Exec(db,"INSERT INTO parts(id,project_id,number,name,vendor,model,kind,revision,drawing) VALUES(?,"+p+",?,'Fictional part','V','M','구매품','A','')",id,project,number);
        Exec(db,"INSERT INTO bom_quantities(part_id,record_number,quantity,unit,issue) VALUES(?,?,?,'EA',NULL)",id,order,quantity);
    }
    static void Link(IDisposable db,string child,string family,string parent)=>
        Exec(db,"INSERT INTO bom_revision_links VALUES(?,?,?,?,?,?)",child,family,parent,2,"fictional revision","1");
    static void GrantHidden(IDisposable db,string exactId)
    {
        Exec(db,"CREATE TABLE bd_grants(account TEXT NOT NULL,family TEXT NOT NULL,role TEXT NOT NULL,PRIMARY KEY(account,family))");
        Exec(db,"INSERT INTO bd_grants SELECT ?,id,'viewer' FROM projects WHERE id<>?","fictional-account",exactId);
    }
    static string Make(string root,string fixture,string encoding,bool withoutRowId,Action<IDisposable> setup)
    {
        string file=Path.Combine(root,fixture+".sqlite");
        if(File.Exists(file)||Directory.Exists(file))throw new IOException("Generated navigation identity fixture must be fresh.");
        if(encoding is not ("UTF-8" or "UTF-16le" or "UTF-16be"))throw new IOException("Unknown generated fixture encoding.");
        using(var db=Db(file,true))
        {
            Exec(db,"PRAGMA encoding='"+encoding+"'");
            if(withoutRowId)Exec(db,"CREATE TABLE projects(id TEXT PRIMARY KEY,name TEXT NOT NULL,created TEXT NOT NULL) WITHOUT ROWID");
            Call(T("LocalSchema"),null,"Init",db);
            Transaction(db,()=>setup(db));
        }
        Call(T("DatabaseSnapshot"),null,"Verify",file);
        return file;
    }
    static void Change(string file,Action<IDisposable> setup)
    {
        using(var db=Db(file))Transaction(db,()=>setup(db));
        Call(T("DatabaseSnapshot"),null,"Verify",file);
    }
    static void Projections(string file,object auth,Entry[] expected,bool[] flags,string label,Action<bool,string> check)
    {
        check(Ordered(Ordinary(file,auth),expected),label+": exact ordinary current scope and ordered projection");
        check(VerifiedProjection(Navigation(file,auth),expected,flags),label+": same ordered projection with exact verified mask");
    }

    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        string? configured=Environment.GetEnvironmentVariable("BOMDESK_REVIEW_SETTINGS");
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(configured)||
            !string.Equals(Path.GetFullPath(configured),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated navigation identity QA root required.");
        string root=Path.Combine(freshSettingsRoot,"ordinary-navigation-identity-storage-fixtures");
        if(File.Exists(root)||Directory.Exists(root))throw new IOException("Generated navigation identity QA root must be fresh.");
        Directory.CreateDirectory(root);
        object local=Auth("local"),viewer=Auth("grant"),none=Auth("none");
        string file,before,after,label;
        Entry[] entries;

        label="ordinary navigation direct distinct-current-en";
        file=Make(root,"distinct-current-en","UTF-8",false,d=>{
            Project(d,"alias","Genuine project",1);Part(d,"alias","real-row","PX-GENUINE","1");
            Project(d,"alias","Advertised project",2,true);Part(d,"alias","hidden-row","PX-HIDDEN","9",hiddenProject:true);
        });
        before=Sha(file);entries=[new("alias","Advertised project",1,1),new("alias","Genuine project",1,1)];
        Projections(file,local,entries,[false,true],label,check);
        check(Refused(SelectedSnapshot(file,local,entries[0])),label+": malformed advertised signature cannot open different exact raw ID");
        check(Snapshot(SelectedSnapshot(file,local,entries[1]),"alias","Genuine project","alias",1,false,new PartRow("real-row","PX-GENUINE","1")),
            label+": distinct genuine exact current snapshot and row");
        check(Sha(file)==before,label+": generated DB bytes preserved");

        label="ordinary navigation direct identical-ko-legacy";
        file=Make(root,"identical-ko-legacy","UTF-16be",true,d=>{
            Project(d,"same","동일한 BOM",1);Project(d,"same","동일한 BOM",2,true);
            Part(d,"same","real-row","PX-SAME","1");Part(d,"same","hidden-row","PX-HIDDEN","9",hiddenProject:true);
        });
        before=Sha(file);entries=[new("same","동일한 BOM",1,1),new("same","동일한 BOM",1,1)];
        Projections(file,local,entries,[false,false],label,check);
        // Both indistinguishable displayed records are deliberately unverified. A raw
        // selected-signature check alone is not a substitute for the repository object proof.
        check(Sha(file)==before,label+": generated DB bytes preserved");

        label="ordinary navigation direct archived-alias-en-legacy";
        file=Make(root,"archived-alias-en-legacy","UTF-8",true,d=>{
            Project(d,"alias","Family root",1);Part(d,"alias","r1-row","PX-ROOT","1");
            Project(d,"head","Physical second revision",2);Link(d,"head","alias","alias");Part(d,"head","r2-row","PX-HEAD","2");
            Project(d,"alias","Advertised other current",3,true);Part(d,"alias","hidden-row","PX-HIDDEN","9",hiddenProject:true);
        });
        before=Sha(file);entries=[new("alias","Advertised other current",1,1),new("head","Family root",2,1)];
        Projections(file,local,entries,[false,true],label,check);
        check(Refused(SelectedSnapshot(file,local,entries[0])),label+": current malformed alias cannot navigate to exact archived R1");
        check(Snapshot(SelectedSnapshot(file,local,entries[1]),"head","Physical second revision","alias",2,false,new PartRow("r2-row","PX-HEAD","2")),
            label+": genuine R2 verifies using effective root display title and returns physical R2");
        check(Snapshot(ExactSnapshot(file,local,"alias"),"alias","Family root","alias",1,true,new PartRow("r1-row","PX-ROOT","1")),
            label+": explicit exact historical R1 still returns archived snapshot and original row");
        check(Sha(file)==before,label+": generated DB bytes preserved");

        label="ordinary navigation direct scoped-alias-ko";
        file=Make(root,"scoped-alias-ko","UTF-16le",false,d=>{
            Project(d,"alias","실제 다른 BOM",1);Project(d,"alias","가상 허용 BOM",2,true);GrantHidden(d,"alias");
        });
        before=Sha(file);entries=[new("alias","가상 허용 BOM")];
        Projections(file,viewer,entries,[false],label,check);
        check(Refused(SelectedSnapshot(file,viewer,entries[0])),label+": scope and raw ID must both verify; no unauthorized snapshot");
        check(Sha(file)==before,label+": generated DB bytes preserved");

        label="ordinary navigation direct exact-id-damaged-title-ko-legacy";
        file=Make(root,"exact-id-damaged-title-ko-legacy","UTF-16le",true,d=>{
            Project(d,"family","루트 BOM",1);Project(d,"head","실제 두 번째 개정",2);Link(d,"head","family","family");
            Part(d,"head","r2-row","PX-HEAD","2");
            Exec(d,"UPDATE projects SET name=?||char(0)||'fictional title suffix' WHERE id=?","루트 BOM","family");
        });
        before=Sha(file);entries=[new("head","루트 BOM",2,1)];
        Projections(file,local,entries,[true],label,check);
        check(Snapshot(SelectedSnapshot(file,local,entries[0]),"head","실제 두 번째 개정","family",2,false,new PartRow("r2-row","PX-HEAD","2")),
            label+": unrelated damaged title bytes do not invalidate genuine exact current ID");
        check(Sha(file)==before,label+": generated DB bytes preserved");

        label="ordinary navigation direct unauthenticated-en";
        file=Make(root,"unauthenticated-en","UTF-8",false,d=>Project(d,"head","Fictional head",1));
        before=Sha(file);
        check(Unauthorized(Ordinary(file,none)),label+": ordinary unauthorized read returns 401 without value");
        check(Unauthorized(Navigation(file,none)),label+": targeted list unauthorized returns 401 without value");
        check(Unauthorized(SelectedSnapshot(file,none,new Entry("head","Fictional head"))),label+": selected read unauthorized returns 401 without value");
        check(Sha(file)==before,label+": generated DB bytes preserved");

        label="ordinary navigation direct stale-name-en";
        file=Make(root,"stale-name-en","UTF-8",false,d=>{
            Project(d,"head","Original display title",1);Part(d,"head","row-one","PX-ONE","1");
        });
        before=Sha(file);entries=[new("head","Original display title",1,1)];
        check(Ordered(Ordinary(file,local),entries)&&VerifiedProjection(Navigation(file,local),entries,[true]),label+": initial exact ordered verified projection");
        check(Snapshot(SelectedSnapshot(file,local,entries[0]),"head","Original display title","head",1,false,new PartRow("row-one","PX-ONE","1")),
            label+": initial exact current snapshot");
        bool stableFirst=Sha(file)==before;
        Change(file,d=>Exec(d,"UPDATE projects SET name=? WHERE id=?","Renamed display title","head")); // fictional setup only
        after=Sha(file);
        check(Refused(SelectedSnapshot(file,local,entries[0])),label+": old verified signature is refused after title-only transition");
        Entry[] updated=[new("head","Renamed display title",1,1)];
        check(Ordered(Ordinary(file,local),updated)&&VerifiedProjection(Navigation(file,local),updated,[true]),label+": fresh exact verified renamed projection");
        check(Snapshot(SelectedSnapshot(file,local,updated[0]),"head","Renamed display title","head",1,false,new PartRow("row-one","PX-ONE","1")),
            label+": fresh exact renamed current snapshot");
        check(stableFirst&&before!=after&&Sha(file)==after,label+": each generated read stage preserves its own DB bytes");

        label="ordinary navigation direct batch65-ko-legacy";
        file=Make(root,"batch65-ko-legacy","UTF-16be",true,d=>{
            Project(d,"hidden-last","숨겨진 마지막 BOM",0,true);
            for(int i=1;i<=64;i++)Project(d,"head-"+i.ToString("D2",CultureInfo.InvariantCulture),"가상 BOM",i);
        });
        before=Sha(file);entries=Enumerable.Range(1,64).Reverse().Select(i=>new Entry("head-"+i.ToString("D2",CultureInfo.InvariantCulture),"가상 BOM")).Append(new Entry("hidden-last","숨겨진 마지막 BOM")).ToArray();
        Projections(file,local,entries,Enumerable.Repeat(true,64).Append(false).ToArray(),label,check);
        check(Refused(SelectedSnapshot(file,local,entries[^1])),label+": hidden-only final raw ID is refused past the 64-item boundary");
        check(Snapshot(SelectedSnapshot(file,local,entries[^2]),"head-01","가상 BOM","head-01",1,false),label+": last exact neighbor remains valid");
        check(Sha(file)==before,label+": generated DB bytes preserved");

        label="ordinary navigation direct stale-rowcount-en";
        file=Make(root,"stale-rowcount-en","UTF-8",false,d=>{
            Project(d,"head","Stable display title",1);Part(d,"head","row-one","PX-ONE","1");
        });
        before=Sha(file);entries=[new("head","Stable display title",1,1)];
        check(Ordered(Ordinary(file,local),entries)&&VerifiedProjection(Navigation(file,local),entries,[true]),label+": initial exact ordered verified projection");
        check(Snapshot(SelectedSnapshot(file,local,entries[0]),"head","Stable display title","head",1,false,new PartRow("row-one","PX-ONE","1")),
            label+": initial exact current snapshot");
        stableFirst=Sha(file)==before;
        Change(file,d=>Part(d,"head","row-two","PX-TWO","2",2)); // fictional setup only
        after=Sha(file);
        check(Refused(SelectedSnapshot(file,local,entries[0])),label+": old verified signature is refused after row-count-only transition");
        updated=[new("head","Stable display title",1,2)];
        check(Ordered(Ordinary(file,local),updated)&&VerifiedProjection(Navigation(file,local),updated,[true]),label+": fresh exact verified row count");
        check(Snapshot(SelectedSnapshot(file,local,updated[0]),"head","Stable display title","head",1,false,
            new PartRow("row-one","PX-ONE","1"),new PartRow("row-two","PX-TWO","2")),label+": fresh exact two-row snapshot");
        check(stableFirst&&before!=after&&Sha(file)==after,label+": each generated read stage preserves its own DB bytes");
    }
}
