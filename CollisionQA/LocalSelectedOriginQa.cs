using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using CertDesk.Client;

// Durable actual shared-storage selected-origin QA on isolated generated SQLite.
// No WPF window, native picker, live company, operational data, or user write.
// The pre-gateway baseline uses actual existing public shared methods; old
// displayed origins are modeled selectable, never fabricated as old typed results.
internal static class LocalSelectedOriginQa
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static readonly Assembly Product=typeof(BomDeskWindow).Assembly;
    const string Core="BomWorkspaceCore",ImportCore="BomImportCore";
    static readonly string A=new('a',32),B=new('b',32),CId=new('c',32);
    const string Csv="Part number,Part name,Manufacturer,Model,Type,Revision,Drawing,Quantity,Unit\r\nPX-NOT-IMPORTED,Fictional unsubmitted part,Example vendor,M1,Buy,A,Fictional.pdf,5,EA\r\n";
    sealed record Entry(string Id,string Name,int Revision,int RowCount);
    sealed record Hist(string Id,string Name,int Revision,string Parent,string Reason,string At);
    sealed record Existing(string Id,string Name,string Created);
    sealed record Mark(Existing Project,string Family,int Revision,bool Verified);
    sealed record View(int Status,string Code,object? Snapshot,bool[] Verified);
    sealed record Conflict(int Status,string Code,object? Value,object? Created,bool More,Mark[] Rows);
    sealed record PartRow(string Id,string Number,string Quantity);

    static Type T(string n)=>Product.GetType(n,true)!;
    static object New(string n,params object?[] a)=>Activator.CreateInstance(T(n),F,null,a,null)!;
    static object? P(object? o,string n)=>o?.GetType().GetProperty(n,F)?.GetValue(o);
    static string S(object? o,string n)=>P(o,n)?.ToString()??"";
    static int I(object? o,string n)=>Convert.ToInt32(P(o,n),CultureInfo.InvariantCulture);
    static object[] Items(object? o)=>o is IEnumerable seq?seq.Cast<object>().ToArray():[];
    static string Sha(string path){using var f=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(f));}
    static object? Call(Type t,object? o,string n,params object?[] a)
    {
        try{return t.GetMethod(n,F)!.Invoke(o,a);}
        catch(TargetInvocationException e)when(e.InnerException!=null)
        {System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();throw;}
    }
    static IDisposable Db(string path,bool create=false)=>(IDisposable)New("Db",path,false,create);
    static void Exec(IDisposable db,string sql,params object[] args)=>Call(T("Db"),db,"Exec",sql,args);
    static void Tx(IDisposable db,Action action)=>Call(T("Db"),db,"Transaction",action);
    static void Verify(string path)=>Call(T("DatabaseSnapshot"),null,"Verify",path);
    static object LocalAuth()
    {
        var db=T("Db");var actor=T("StorageActor");var fun=typeof(Func<,>).MakeGenericType(db,actor);
        return T("StorageAccess").GetMethod("Local",F)!.CreateDelegate(fun);
    }
    static object Ordinary(string path,object auth,string id)=>Call(T(Core),null,"SnapshotFor",path,auth,id)!;
    static object Projects(string path,object auth)=>Call(T(Core),null,"Projects",path,auth)!;
    static Entry ReadEntry(object v)=>new(S(v,"Id"),S(v,"Name"),I(v,"Revision"),I(v,"RowCount"));
    static Hist ReadHist(object v)=>new(S(v,"Id"),S(v,"Name"),I(v,"Revision"),S(v,"Parent"),S(v,"Reason"),S(v,"At"));
    static Existing ReadExisting(object v)=>new(S(v,"Id"),S(v,"Name"),S(v,"Created"));
    static Hist[] History(object? o)=>Items(P(o,"History")).Select(ReadHist).ToArray();
    static PartRow[] Rows(object? o)=>Items(P(o,"Rows")).Select(x=>new PartRow(S(x,"Id"),S(x,"Number"),S(x,"Quantity"))).ToArray();
    static object Actual(Entry v)=>New(Core+"+ProjectEntry",v.Id,v.Name,v.Revision,v.RowCount);
    static object Actual(Hist v)=>New(Core+"+Hist",v.Id,v.Name,v.Revision,v.Parent,v.Reason,v.At);
    static object Actual(Existing v)=>New(ImportCore+"+ExistingName",v.Id,v.Name,v.Created);

    static View Nav(string path,object auth,string type,string id,string? family=null,int revision=0,
        Entry? entry=null,Hist? history=null,Existing? existing=null,string? sampleName=null)
    {
        var api=T(Core).GetMethod("SnapshotForNavigation",F);
        if(api==null)
        {
            // Actual old PR90 ordinary route, except existing protected current API.
            object old=type=="Current"
                ?Call(T(Core),null,"SnapshotForCurrentSelection",path,auth,Actual(entry!))!
                :Ordinary(path,auth,id);
            var snapshot=P(old,"Value");
            return new(I(old,"Status"),S(old,"ErrorCode"),snapshot,History(snapshot).Select(_=>true).ToArray());
        }
        object origin=type switch
        {
            "Exact"=>New(Core+"+ExactNavigationOrigin",id),
            "Current"=>New(Core+"+CurrentNavigationOrigin",Actual(entry!)),
            "History"=>New(Core+"+HistoryNavigationOrigin",family!,Actual(history!)),
            "Known"=>New(Core+"+KnownNavigationOrigin",id,family!,revision),
            "Import"=>New(Core+"+ImportNavigationOrigin",Actual(existing!),family!,revision),
            "Sample"=>New(Core+"+SampleNavigationOrigin",Actual(entry!),sampleName!),
            _=>throw new ArgumentException("Unknown generated navigation origin.")
        };
        var result=api.Invoke(null,[path,auth,origin])!;
        int status=I(result,"Status");string code=S(result,"ErrorCode");var val=P(result,"Value");
        return new(status,code,P(val,"Snapshot"),(P(val,"VerifiedHistory") as bool[])??[]);
    }
    static bool Invalid(View v)=>v.Status==400&&v.Code=="BOM_SOURCE_RAW_MISMATCH"&&v.Snapshot==null;
    static bool ConservativeOriginRefusal(View v,string id)
    {
        if(T(Core).GetMethod("SnapshotForNavigation",F)!=null)return Invalid(v);
        // Old shared SnapshotFor can return a decoded view, while its actual UI
        // prepublication guard rejects ambiguous/missing own history identity.
        // Exercise that exact existing mapping and guard; do not fabricate a 400.
        if(v.Status!=200||v.Snapshot==null)return false;
        var mapped=Call(T("CertDesk.Client.EmbeddedDeskRepository"),null,"MapSnapshot",v.Snapshot);
        return Equals(Call(T("CertDesk.Client.BomDeskWindow"),null,"MatchesRequestedSnapshot",mapped,id),false);
    }
    static bool EmptyStatus(View v,int status)=>v.Status==status&&v.Code==""&&v.Snapshot==null;
    static bool Snap(View v,string id,string family,int revision,bool archived,bool canEdit=true,params PartRow[] rows)=>
        v.Status==200&&v.Code==""&&v.Snapshot is {} snap&&S(snap,"Id")==id&&S(snap,"Family")==family&&I(snap,"Revision")==revision&&
        Equals(P(snap,"Archived"),archived)&&Equals(P(snap,"CanEdit"),canEdit)&&Rows(snap).SequenceEqual(rows);
    static bool Parity(View v,object ordinary)
    {
        var old=P(ordinary,"Value");
        return v.Status==I(ordinary,"Status")&&v.Code==S(ordinary,"ErrorCode")&&v.Snapshot!=null&&old!=null&&
            JsonSerializer.Serialize(v.Snapshot,v.Snapshot.GetType())==JsonSerializer.Serialize(old,old.GetType());
    }
    static Conflict ImportCall(string path,object auth,string name,bool navigation)
    {
        var method=T(ImportCore).GetMethod("ImportTryForNavigation",F);
        bool newRoute=navigation&&method!=null;
        var request=New("Import",name,Csv);
        var result=Call(T(ImportCore),null,newRoute?"ImportTryForNavigation":"ImportTry",path,auth,request,true)!;
        var val=P(result,"Value");
        Mark[] marks=Items(P(val,"Conflicts")).Select(x=>newRoute
            ?new Mark(ReadExisting(P(x,"Project")!),S(x,"Family"),I(x,"Revision"),Equals(P(x,"Verified"),true))
            :new Mark(ReadExisting(x),"",0,true)).ToArray();
        return new(I(result,"Status"),S(result,"ErrorCode"),val,P(val,"Created"),Equals(P(val,"More"),true),marks);
    }
    static bool ConflictShape(Conflict v,Existing[] expected,bool more)=>
        v.Status==409&&v.Code==""&&v.Value!=null&&v.Created==null&&v.More==more&&v.Rows.Select(x=>x.Project).SequenceEqual(expected);
    static bool OriginMeta(Mark mark,string family,int rev)=>
        T(ImportCore).GetMethod("ImportTryForNavigation",F)==null||(mark.Family==family&&mark.Revision==rev);
    static string Expr(bool hidden)=>hidden?"?||char(0)||'fictional id suffix'":"?";
    static void Project(IDisposable d,string id,string name,string created,bool hidden=false)
        =>Exec(d,"INSERT INTO projects(id,name,created) VALUES("+Expr(hidden)+",?,?)",id,name,created);
    static void Project(IDisposable d,string id,string name,int order,bool hidden=false)
        =>Project(d,id,name,order.ToString("D5",CultureInfo.InvariantCulture),hidden);
    static void Link(IDisposable d,string child,string family,string parent,int rev,bool hiddenChild=false,bool hiddenFamily=false,bool hiddenParent=false)
        =>Exec(d,"INSERT INTO bom_revision_links VALUES("+Expr(hiddenChild)+","+Expr(hiddenFamily)+","+Expr(hiddenParent)+",?,'fictional reason',?)",
            child,family,parent,rev,rev.ToString(CultureInfo.InvariantCulture));
    static void Part(IDisposable d,string project,string id,string number,string qty,bool hidden=false)
    {
        Exec(d,"INSERT INTO parts(id,project_id,number,name,vendor,model,kind,revision,drawing) VALUES(?,"+Expr(hidden)+",?,'Fictional part','V','M','구매품','A','')",id,project,number);
        Exec(d,"INSERT INTO bom_quantities(part_id,record_number,quantity,unit,issue) VALUES(?,1,?,'EA',NULL)",id,qty);
        Exec(d,"INSERT INTO bom_source_drawing(part_id,drawing) VALUES(?,'')",id);
    }
    static string Make(string root,string fixture,string encoding,bool without,Action<IDisposable> setup,bool drawing=false)
    {
        string file=Path.Combine(root,fixture+".sqlite");
        if(File.Exists(file)||Directory.Exists(file))throw new IOException("Generated origin direct fixture must be fresh.");
        if(encoding is not ("UTF-8" or "UTF-16le" or "UTF-16be"))throw new IOException("Unknown generated fixture encoding.");
        using(var d=Db(file,true))
        {
            Exec(d,"PRAGMA encoding='"+encoding+"'");
            if(without)Exec(d,"CREATE TABLE projects(id TEXT PRIMARY KEY,name TEXT NOT NULL,created TEXT NOT NULL) WITHOUT ROWID");
            Call(T("LocalSchema"),null,"Init",d);
            if(drawing)Call(T("LocalDrawingStore"),null,"Init",d);
            Tx(d,()=>setup(d));
        }
        Verify(file);return file;
    }
    static void Change(string file,Action<IDisposable> setup)
    {
        using(var d=Db(file))Tx(d,()=>setup(d));Verify(file);
    }
    static void FamilyFixture(IDisposable d)
    {
        Project(d,"f-root","Fictional F root",1);Part(d,"f-root","f-r1","PX-F1","1");
        Project(d,"alias","Fictional F intended R2",2,true);Link(d,"alias","f-root","f-root",2,hiddenChild:true);Part(d,"alias","f-r2","PX-HIDDEN","9",true);
        Project(d,"f-head","Fictional F exact R3",3);Link(d,"f-head","f-root","alias",3,hiddenParent:true);Part(d,"f-head","f-r3","PX-F3","3");
        Project(d,"g-root","Fictional G root",4);Part(d,"g-root","g-r1","PX-G1","4");
        Project(d,"alias","Fictional G exact R2",5);Link(d,"alias","g-root","g-root",2);Part(d,"alias","g-r2","PX-GENUINE","7");
    }

    // Keep every actual requested route independent; a RED predicate must not skip the
    // genuine neighboring control. Aggregate related checks only after the calls run.
    static void HistoryMatrix(string root,object local,Action<bool,string> check)
    {
        foreach(var fixture in new[]{(Encoding:"UTF-8",Without:false),(Encoding:"UTF-16be",Without:true)})
        {
            string key=fixture.Encoding.ToLowerInvariant()+(fixture.Without?"-without":"-rowid"),label="local selected origin durable: history "+key;
            string file=Make(root,"family-"+key,fixture.Encoding,fixture.Without,FamilyFixture),before=Sha(file);
            var open=Nav(file,local,"Exact","f-head");var history=History(open.Snapshot);
            if(history.Length!=3)throw new InvalidDataException("Generated history fixture did not return its three items.");
            var ordinary=Ordinary(file,local,"f-head");
            var first=Nav(file,local,"History",history[0].Id,"f-root",history:history[0]);
            var denied=Nav(file,local,"History",history[1].Id,"f-root",history:history[1]);
            var head=Nav(file,local,"History",history[2].Id,"f-root",history:history[2]);
            var genuine=Nav(file,local,"Exact","alias");
            check(Snap(open,"f-head","f-root",3,false,true,new PartRow("f-r3","PX-F3","3"))&&Parity(open,ordinary)&&
                history.Select(x=>(x.Id,x.Revision)).SequenceEqual(new[]{("f-root",1),("alias",2),("f-head",3)})&&
                Snap(first,"f-root","f-root",1,true,true,new PartRow("f-r1","PX-F1","1"))&&Snap(head,"f-head","f-root",3,false,true,new PartRow("f-r3","PX-F3","3"))&&history[2].Parent=="alias",
                label+": exact F ordinary history and valid archived root/head preserve adjacent Parent");
            check(open.Verified.SequenceEqual(new[]{true,false,true})&&Invalid(denied),
                label+": other-family raw alias lacks originating proof and selected read refuses without value");
            check(Snap(genuine,"alias","g-root",2,false,true,new PartRow("g-r2","PX-GENUINE","7")),
                label+": independent genuine G exact source remains valid");
            check(Sha(file)==before,label+": all actual generated DB read bytes preserved");
        }
        {
            const string label="local selected origin durable: ambiguous own decoded history";
            string file=Make(root,"history-distinct-rev","UTF-16be",true,d=>{
                Project(d,"family","Fictional root",1);Project(d,"alias","Fictional exact R2",2);Link(d,"alias","family","family",2);
                Project(d,"alias","Fictional hidden R3",3,true);Link(d,"alias","family","alias",3,hiddenChild:true);
                Project(d,"head","Fictional head R4",4);Link(d,"head","family","alias",4,hiddenParent:true);Part(d,"head","head-row","PX-HEAD","4");
            });string before=Sha(file);var v=Nav(file,local,"Exact","head");var hs=History(v.Snapshot);
            if(hs.Length!=4)throw new InvalidDataException("Generated duplicate history fixture did not qualify.");
            var ordinary=Ordinary(file,local,"head");
            var a=Nav(file,local,"History",hs[1].Id,"family",history:hs[1]);var b=Nav(file,local,"History",hs[2].Id,"family",history:hs[2]);
            bool ar=ConservativeOriginRefusal(a,hs[1].Id),br=ConservativeOriginRefusal(b,hs[2].Id);
            check(Snap(v,"head","family",4,false,true,new PartRow("head-row","PX-HEAD","4"))&&Parity(v,ordinary)&&
                hs.Select(x=>(x.Id,x.Revision)).SequenceEqual(new[]{("family",1),("alias",2),("alias",3),("head",4)})&&v.Verified.SequenceEqual(new[]{true,true,false,true}),
                label+": valid exact head and complete history distinguish exact versus hidden proof");
            check(ar&&br,label+": both ambiguous-own selections conservatively refuse before publication");
            check(Sha(file)==before,label+": generated DB bytes preserved");
        }
        {
            const string label="local selected origin durable: raw family identity";
            string file=Make(root,"raw-family-alias","UTF-16le",true,d=>{
                Project(d,"family","Fictional other exact root",1);
                Project(d,"family","Fictional hidden root",2,true);
                Project(d,"head","Fictional exact head",3);Link(d,"head","family","family",2,hiddenFamily:true,hiddenParent:true);
                Part(d,"head","head-row","PX-HEAD","2");Part(d,"family","other-row","PX-OTHER","7");
            });string before=Sha(file);
            var refuse=Nav(file,local,"Exact","head");var genuine=Nav(file,local,"Exact","family");
            check(ConservativeOriginRefusal(refuse,"head"),label+": exact project ID cannot certify mismatched raw effective family");
            check(Snap(genuine,"family","family",1,false,true,new PartRow("other-row","PX-OTHER","7")),label+": independent unrelated raw exact family remains valid");
            check(Sha(file)==before,label+": generated DB bytes preserved");
        }
        {
            const int count=65;
            const string label="local selected origin durable: history 64-to-65 batch";
            string file=Make(root,"history-batch65-hidden","UTF-16be",true,d=>{
                Project(d,"family","Fictional root",1);string parent="family";
                for(int rev=2;rev<=count;rev++){
                    string id="rev-"+rev.ToString("D2",CultureInfo.InvariantCulture);bool hidden=rev==count;
                    Project(d,id,"Fictional revision "+rev.ToString(CultureInfo.InvariantCulture),rev,hidden);
                    Link(d,id,"family",parent,rev,hiddenChild:hidden);parent=id;
                }
            });string before=Sha(file);var v=Nav(file,local,"Exact","family");var hs=History(v.Snapshot);
            if(hs.Length!=count)throw new InvalidDataException("Generated batch history has unexpected size.");
            var ordinary=Ordinary(file,local,"family");
            var valid=Nav(file,local,"History",hs[count-2].Id,"family",history:hs[count-2]);
            var bad=Nav(file,local,"History",hs[^1].Id,"family",history:hs[^1]);
            check(Snap(v,"family","family",1,true)&&Parity(v,ordinary)&&hs.Select(x=>x.Revision).SequenceEqual(Enumerable.Range(1,count)),
                label+": complete ordered exact history projection has all 65 records");
            check(v.Verified.SequenceEqual(Enumerable.Range(1,count).Select(i=>i!=count)),label+": proof mask rejects only hidden final item across chunks");
            check(Snap(valid,hs[count-2].Id,"family",hs[count-2].Revision,true)&&Invalid(bad),label+": exact adjacent archive valid and hidden final item typed refusal");
            check(Sha(file)==before,label+": generated DB bytes preserved");
        }
    }

    static string[] QueryText(IDisposable db,string sql)
    {
        var st=T("Db+Statement");var p=Expression.Parameter(st,"r");
        var body=Expression.Call(p,st.GetMethod("Text",F)!,Expression.Constant(0));
        var reader=Expression.Lambda(typeof(Func<,>).MakeGenericType(st,typeof(string)),body,p).Compile();
        var q=T("Db").GetMethods(F).Single(m=>m.Name=="Query"&&m.IsGenericMethodDefinition).MakeGenericMethod(typeof(string));
        return ((IEnumerable)q.Invoke(db,new object[]{sql,reader,Array.Empty<object>()})!).Cast<string>().ToArray();
    }
    static void NumericMatrix(string root,object local,Action<bool,string> check)
    {
        foreach(var fixture in new[]{(Name:"exact-integer",Sql:"2",Raw:"integer|2",Good:true),(Name:"text-suffix",Sql:"'2x'",Raw:"text|'2x'",Good:false),(Name:"fractional",Sql:"2.5",Raw:"real|2.5",Good:false)})
        {
            string label="local selected origin durable: numeric "+fixture.Name;
            string file=Make(root,"numeric-"+fixture.Name,"UTF-8",false,d=>{
                Exec(d,"INSERT INTO projects(id,name,created) VALUES('root','Fictional root','1'),('middle','Fictional middle','2'),('head','Fictional head','3')");
                // This SQL fragment is ONLY the fixed, compile-time generated numeric fixture above.
                Exec(d,"INSERT INTO bom_revision_links VALUES('middle','root','root',"+fixture.Sql+",'Fictional revision','2')");
                Exec(d,"INSERT INTO bom_revision_links VALUES('head','root','middle',3,'Fictional revision','3')");
            },drawing:true);
            string before=Sha(file);bool raw;
            using(var d=(IDisposable)New("Db",file,true,false))
                raw=QueryText(d,"SELECT typeof(rev)||'|'||quote(rev) FROM bom_revision_links WHERE project_id='middle'").SequenceEqual(new[]{fixture.Raw});
            var v=Nav(file,local,"Exact","head");var hs=History(v.Snapshot);
            int middle=Array.FindIndex(hs,h=>h.Id=="middle"),first=Array.FindIndex(hs,h=>h.Id=="root"),head=Array.FindIndex(hs,h=>h.Id=="head");
            if(hs.Length!=3||v.Verified.Length!=3||middle<0||first<0||head<0)throw new InvalidDataException("Generated numeric history fixture did not qualify.");
            var selected=Nav(file,local,"History","middle","root",history:hs[middle]);
            check(raw&&Snap(v,"head","root",3,false)&&v.Verified[first]&&v.Verified[head]&&v.Verified[middle]==fixture.Good,
                label+": storage class/value and valid root/head proof with exact initial selected numeric marker");
            check(fixture.Good?(selected.Status==200&&S(selected.Snapshot,"Id")=="middle"):Invalid(selected),
                label+": actual fresh exact selected origin valid or typed refusal before value");
            check(Sha(file)==before,label+": generated DB bytes preserved");
        }
    }

    static void KnownMatrix(string root,object local,Action<bool,string> check)
    {
        foreach(string mode in new[]{"family-only","revision-only","legitimate-refresh-archive"})
        {
            string label="local selected origin durable: prior document "+mode;
            string file=Make(root,"known-"+mode,"UTF-8",false,d=>{
                Project(d,"family","Fictional F root",1);Project(d,"head","Fictional F head",2);Link(d,"head","family","family",2);Part(d,"head","head-row","PX-HEAD","2");
                Project(d,"other","Fictional G root",3);
            });string before=Sha(file);
            var prior=Nav(file,local,"Known","head","family",2);bool stable=Sha(file)==before;
            Change(file,d=>{
                if(mode=="family-only")Exec(d,"UPDATE bom_revision_links SET family_id=?,parent_id=? WHERE project_id=?","other","other","head");
                else if(mode=="revision-only")Exec(d,"UPDATE bom_revision_links SET rev=? WHERE project_id=?",3,"head");
                else{
                    Exec(d,"UPDATE projects SET name=? WHERE id=?","Fictional updated physical title","head");
                    Exec(d,"UPDATE bom_quantities SET quantity=? WHERE part_id=?","5","head-row");
                    Project(d,"next","Fictional successor",4);Link(d,"next","family","head",3);
                }
            });string after=Sha(file);
            var read=Nav(file,local,"Known","head","family",2);
            bool correct;
            if(mode=="legitimate-refresh-archive"){
                correct=Snap(read,"head","family",2,true,true,new PartRow("head-row","PX-HEAD","5"))&&S(read.Snapshot,"Name")=="Fictional updated physical title";
            }else{
                var fresh=Nav(file,local,"Exact","head");
                correct=Invalid(read)&&Snap(fresh,"head",mode=="family-only"?"other":"family",mode=="revision-only"?3:2,false,true,new PartRow("head-row","PX-HEAD","2"));
            }
            check(Snap(prior,"head","family",2,false,true,new PartRow("head-row","PX-HEAD","2"))&&stable&&before!=after,
                label+": initial exact document and distinct deliberate generated transition, prior read bytes preserved");
            check(correct&&Sha(file)==after,label+": known origin refuses changed identity or permits legitimate updated archival view, fresh valid control and read bytes");
        }
    }

    static void SampleMatrix(string root,object local,Action<bool,string> check)
    {
        const string label="local selected origin durable: Sample raw effective title";
        const string name="Sample BOM · Assembly station";
        string file=Make(root,"sample-fresh-raw-title","UTF-16le",true,d=>{
            Project(d,"family",name,1);Project(d,"head","Fictional physical R2",2);Link(d,"head","family","family",2);Part(d,"head","head-row","PX-HEAD","2");
        });string before=Sha(file);
        object actual=Call(T(Core),null,"ProjectsForSample",file,local,name)!;
        var original=Items(P(actual,"Value")).Select(ReadEntry).Single();
        var initial=Nav(file,local,"Sample",original.Id,entry:original,sampleName:name);bool stable=Sha(file)==before;
        Change(file,d=>Exec(d,"UPDATE projects SET name=?||char(0)||'fictional title suffix' WHERE id=?",name,"family"));
        string after=Sha(file);var projected=Items(P(Projects(file,local),"Value")).Select(ReadEntry).Single();
        var stale=Nav(file,local,"Sample",original.Id,entry:original,sampleName:name);
        var ordinary=Nav(file,local,"Current",projected.Id,entry:projected);
        check(I(actual,"Status")==200&&original==new Entry("head",name,2,1)&&
            Snap(initial,"head","family",2,false,true,new PartRow("head-row","PX-HEAD","2"))&&projected==original,
            label+": initial genuine match and raw-only title transition leave ordinary decoded projection same");
        check(Invalid(stale)&&Snap(ordinary,"head","family",2,false,true,new PartRow("head-row","PX-HEAD","2")),
            label+": fresh Sample raw mismatch refuses while ordinary exact ID remains valid");
        check(stable&&before!=after&&Sha(file)==after,label+": deliberate generated transition and read-stage bytes preserved");
    }

    const string Stamp="2000-01-02T00:00:00Z";
    const string Later="2000-01-03T00:00:00Z";
    const string CollisionName="Fictional collision BOM";
    static void AddConflict(IDisposable d,string id,string title,string at,string part,string number,string qty,bool hidden=false)
        {Project(d,id,title,at,hidden);Part(d,id,part,number,qty,hidden);}
    static void ImportProofMatrix(string root,object local,Action<bool,string> check)
    {
        foreach(bool malformedVisible in new[]{true,false})
        {
            string mode=malformedVisible?"more-hidden":"more-genuine",label="local selected origin durable: import "+mode;
            var expected=new List<Existing>();
            string file=Make(root,mode,"UTF-8",false,d=>{
                AddConflict(d,A,CollisionName,Stamp,malformedVisible?"real-row":"hidden-row",malformedVisible?"PX-GENUINE":"PX-HIDDEN",malformedVisible?"7":"9",!malformedVisible);
                var filler=new List<Existing>();
                for(int i=1;i<=29;i++){
                    string id=i.ToString("x32",CultureInfo.InvariantCulture),at="2000-02-"+i.ToString("D2",CultureInfo.InvariantCulture)+"T00:00:00Z";
                    AddConflict(d,id,CollisionName,at,"fill-"+i.ToString(CultureInfo.InvariantCulture),"PX-FILL","1");filler.Add(new(id,CollisionName,at));
                }
                AddConflict(d,A,CollisionName,Stamp,malformedVisible?"hidden-row":"real-row",malformedVisible?"PX-HIDDEN":"PX-GENUINE",malformedVisible?"9":"7",malformedVisible);
                expected.Add(new(A,CollisionName,Stamp));expected.AddRange(filler.AsEnumerable().Reverse());
            });string before=Sha(file);
            var old=ImportCall(file,local,CollisionName,false);var nav=ImportCall(file,local,CollisionName,true);
            if(nav.Rows.Length!=30)throw new InvalidDataException("Generated More conflict fixture did not return exactly 30 displayed rows.");
            bool valid;
            if(!malformedVisible){
                var selected=Nav(file,local,"Import",A,A,1,existing:nav.Rows[0].Project);
                valid=OriginMeta(nav.Rows[0],A,1)&&Snap(selected,A,A,1,false,true,new PartRow("real-row","PX-GENUINE","7"));
            }else{
                var row=nav.Rows[1].Project;var selected=Nav(file,local,"Import",row.Id,row.Id,1,existing:row);
                valid=OriginMeta(nav.Rows[1],row.Id,1)&&Snap(selected,row.Id,row.Id,1,false,true,new PartRow("fill-29","PX-FILL","1"));
            }
            check(ConflictShape(old,expected.ToArray(),true)&&ConflictShape(nav,expected.ToArray(),true)&&
                nav.Rows.Select(x=>x.Verified).SequenceEqual(new[]{!malformedVisible}.Concat(Enumerable.Repeat(true,29))),
                label+": ordinary ordered409 with More and exact proof only for actual returned rows");
            check(valid,label+": legitimate displayed choice opens only correct exact family and part");
            check(Sha(file)==before,label+": generated conflict/read DB bytes preserved");
        }
        foreach(bool identical in new[]{true,false})
        {
            string mode=identical?"identical-displayed":"distinct-created",label="local selected origin durable: import "+mode;
            string hiddenCreated=identical?Stamp:Later;
            string file=Make(root,mode,"UTF-16le",false,d=>{
                AddConflict(d,A,CollisionName,Stamp,"real-row","PX-GENUINE","7");
                AddConflict(d,A,CollisionName,hiddenCreated,"hidden-row","PX-HIDDEN","9",true);
            });string before=Sha(file);
            Existing[] expected=[new(A,CollisionName,hiddenCreated),new(A,CollisionName,Stamp)];
            var old=ImportCall(file,local,CollisionName,false);var nav=ImportCall(file,local,CollisionName,true);
            if(nav.Rows.Length!=2)throw new InvalidDataException("Generated visible conflict pair did not qualify.");
            bool chosen;
            if(identical){
                var direct=Nav(file,local,"Exact",A);
                // Both indistinguishable offered origins must be unverified; a separate exact route
                // remains a valid control, not a way to manufacture provenance for the chooser.
                chosen=Snap(direct,A,A,1,false,true,new PartRow("real-row","PX-GENUINE","7"));
            }else{
                var denied=Nav(file,local,"Import",A,A,1,existing:expected[0]);
                var genuine=Nav(file,local,"Import",A,A,1,existing:expected[1]);
                chosen=Invalid(denied)&&OriginMeta(nav.Rows[1],A,1)&&Snap(genuine,A,A,1,false,true,new PartRow("real-row","PX-GENUINE","7"));
            }
            check(ConflictShape(old,expected,false)&&ConflictShape(nav,expected,false)&&nav.Rows.Select(x=>x.Verified).SequenceEqual(new[]{false,!identical}),
                label+": complete ordered409 retains exact proof mask for identical or distinct Created");
            check(chosen,label+": legitimate exact control remains valid and distinct stale choice refuses");
            check(Sha(file)==before,label+": generated DB bytes preserved");
        }
    }
    static void ImportLateMatrix(string root,object local,Action<bool,string> check)
    {
        foreach(string mode in new[]{"title-only","created-only","family-only","revision-only"})
        {
            string label="local selected origin durable: existing choice late "+mode;
            bool linked=mode is "family-only" or "revision-only";
            string file=Make(root,"late-import-"+mode,"UTF-8",false,d=>{
                if(linked){Project(d,B,"Fictional prior family",1);Project(d,CId,"Fictional other family",2);}
                AddConflict(d,A,CollisionName,Stamp,"real-row","PX-GENUINE","7");if(linked)Link(d,A,B,B,2);
            });string before=Sha(file);
            string family=linked?B:A;int rev=linked?2:1;Existing e=new(A,CollisionName,Stamp);
            var offered=ImportCall(file,local,CollisionName,true);
            var first=Nav(file,local,"Import",A,family,rev,existing:e);
            bool initial=ConflictShape(offered,[e],false)&&offered.Rows.Single().Verified&&OriginMeta(offered.Rows.Single(),family,rev)&&
                Snap(first,A,family,rev,false,true,new PartRow("real-row","PX-GENUINE","7"));
            bool stable=Sha(file)==before;
            string name=mode=="title-only"?"Fictional renamed collision source":CollisionName;
            string created=mode=="created-only"?Later:Stamp;
            string newFamily=mode=="family-only"?CId:family;int newRev=mode=="revision-only"?3:rev;
            Change(file,d=>{
                if(mode=="title-only")Exec(d,"UPDATE projects SET name=? WHERE id=?",name,A);
                else if(mode=="created-only")Exec(d,"UPDATE projects SET created=? WHERE id=?",created,A);
                else if(mode=="family-only")Exec(d,"UPDATE bom_revision_links SET family_id=?,parent_id=? WHERE project_id=?",newFamily,newFamily,A);
                else Exec(d,"UPDATE bom_revision_links SET rev=? WHERE project_id=?",newRev,A);
            });string after=Sha(file);
            var denied=Nav(file,local,"Import",A,family,rev,existing:e);
            Existing fresh=new(A,name,created);var newOffer=ImportCall(file,local,name,true);
            var good=Nav(file,local,"Import",A,newFamily,newRev,existing:fresh);
            check(initial&&stable&&before!=after,label+": initial exact offered origin and distinct deliberate generated transition");
            check(Invalid(denied)&&ConflictShape(newOffer,[fresh],false)&&newOffer.Rows.Single().Verified&&OriginMeta(newOffer.Rows.Single(),newFamily,newRev)&&
                Snap(good,A,newFamily,newRev,false,true,new PartRow("real-row","PX-GENUINE","7"))&&Sha(file)==after,
                label+": changed prior offer refuses, actual fresh exact conflict/source opens and read bytes preserved");
        }
    }

    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        var configured=Environment.GetEnvironmentVariable("BOMDESK_REVIEW_SETTINGS");
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||string.IsNullOrWhiteSpace(configured)||
            !string.Equals(Path.GetFullPath(configured),Path.GetFullPath(freshSettingsRoot),StringComparison.OrdinalIgnoreCase))
            throw new IOException("Explicit generated selected-origin QA root required.");
        string root=Path.Combine(freshSettingsRoot,"local-selected-origin-durable-fixtures");
        if(File.Exists(root)||Directory.Exists(root))throw new IOException("Generated selected-origin QA root must be fresh.");
        Directory.CreateDirectory(root);
        object local=LocalAuth();
        HistoryMatrix(root,local,check);NumericMatrix(root,local,check);KnownMatrix(root,local,check);
        SampleMatrix(root,local,check);ImportProofMatrix(root,local,check);ImportLateMatrix(root,local,check);
    }
}
