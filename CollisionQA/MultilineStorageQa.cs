using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using CertDesk.Client;

// Actual shared storage API only. Each case creates its own generated local
// SQLite database beneath CollisionQA's already isolated settings root.
// No realized UI, external server, picker, or operational data is used.
internal static class MultilineStorageQa
{
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static readonly Assembly Product=typeof(BomDeskWindow).Assembly;
    static readonly string[] Names=["Number","Name","Vendor","Model","Kind","Revision","Drawing","Quantity","Unit"];
    static readonly int[] TextFields=[0,1,2,3,5,6];

    static Type T(string name)=>Product.GetType(name,true)!;
    static object New(string name,params object?[] args)=>Activator.CreateInstance(T(name),All,null,args,null)!;
    static object? Prop(object? value,string name)=>value?.GetType().GetProperty(name,All)?.GetValue(value);
    static string Text(object? value,string name)=>Prop(value,name)?.ToString()??"";
    static int Status(object? result)=>Convert.ToInt32(Prop(result,"Status"));
    static object? Value(object? result)=>Prop(result,"Value");
    static object[] Rows(object snapshot)=>((Array)Prop(snapshot,"Rows")!).Cast<object>().ToArray();
    static long Stamp(object snapshot)=>Convert.ToInt64(Prop(snapshot,"Stamp"));
    static long Version(object row)=>Convert.ToInt64(Prop(row,"Version"));
    static string[] Fields(object row)=>Names.Select(name=>Text(row,name)).ToArray();
    static string Sha(string file){using var stream=File.OpenRead(file);return Convert.ToHexString(SHA256.HashData(stream));}
    static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("Generated multiline fixture: "+message);}
    static object? Call(Type type,object? target,string name,params object?[] args)
    {
        try{return type.GetMethod(name,All)!.Invoke(target,args);}
        catch(TargetInvocationException ex)when(ex.InnerException!=null)
        {System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();throw;}
    }

    static MethodInfo SaveMethod=>T("BomWorkspaceCore").GetMethod("Save",All)!;
    static Delegate Local()=>Delegate.CreateDelegate(SaveMethod.GetParameters()[1].ParameterType,T("StorageAccess").GetMethod("Local",All)!);
    static object Snapshot(string file,Delegate auth,string id)
    {
        var result=Call(T("BomWorkspaceCore"),null,"SnapshotFor",file,auth,id);
        Require(Status(result)==200&&Value(result)!=null,"readback requires an actual local snapshot");
        return Value(result)!;
    }
    static string[] Changed(string[] values,int index,string text)
    {
        var copy=(string[])values.Clone();copy[index]=text;return copy;
    }
    static object Draft(object row,string[]? values=null,long? expectedVersion=null)=>
        New("BomWorkspaceCore+DraftRow",Text(row,"Id"),expectedVersion??Version(row),
            New("BomWorkspaceCore+Fields",(values??Fields(row)).Cast<object?>().ToArray()));
    static object NewDraft(string[] values)=>
        New("BomWorkspaceCore+DraftRow",null,0L,New("BomWorkspaceCore+Fields",values.Cast<object?>().ToArray()));
    static Array DraftArray(IEnumerable<object> items)
    {
        var array=items.ToArray();var typed=Array.CreateInstance(T("BomWorkspaceCore+DraftRow"),array.Length);
        for(int i=0;i<array.Length;i++)typed.SetValue(array[i],i);return typed;
    }
    static object? Save(Fixture fixture,IEnumerable<object> rows)
    {
        var commit=New("BomWorkspaceCore+Commit",Stamp(fixture.Snapshot),"Generated multiline regression",DraftArray(rows));
        var type=SaveMethod.GetParameters()[3].ParameterType;var generics=type.GetGenericArguments();
        var factory=Expression.Lambda(type,Expression.Constant(commit,generics[1]),Expression.Parameter(generics[0],"snapshot")).Compile();
        return Call(T("BomWorkspaceCore"),null,"Save",fixture.File,fixture.Auth,fixture.Id,factory);
    }
    static object[] Drafts(Fixture f,int index=-1,string? replacement=null,long? expectedVersion=null)=>
        Rows(f.Snapshot).Select((row,i)=>i==0
            ?Draft(row,index<0?null:Changed(Fields(row),index,replacement!),expectedVersion)
            :Draft(row)).ToArray();

    static string[] Ordinary(string number="P001",string quantity="1")=>
        [number,"Fictional name","Fictional vendor","M1","Buy","A","D1",quantity,"EA"];
    static string[] WithName(string name,string quantity="1")=>Changed(Ordinary(quantity:quantity),1,name);
    static string Csv(params string[][] rows)
    {
        string Escape(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
        string[] header=["Part number","Part name","Manufacturer","Model","Type","Revision","Drawing","Quantity","Unit"];
        return string.Join("\r\n",new[]{header}.Concat(rows).Select(row=>string.Join(",",row.Select(Escape))))+"\r\n";
    }
    sealed record Fixture(string File,string Id,object Snapshot,Delegate Auth);
    static Fixture Make(string root,string name,string[] row)
    {
        string dir=Path.Combine(root,name);
        if(File.Exists(dir)||Directory.Exists(dir))throw new IOException("Generated multiline fixture directory is not fresh.");
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,"fictional.sqlite");
        if(File.Exists(file)||Directory.Exists(file))throw new IOException("Generated multiline fixture DB is not fresh.");
        _=New("EmbeddedDatabase",file);
        var auth=Local();
        var result=Call(T("BomImportCore"),null,"ImportTry",file,auth,New("Import","Fictional "+name,Csv(row,Ordinary("P002","2"))),true);
        var created=Prop(Value(result),"Created");
        Require(Status(result)==201&&created!=null,"actual CSV import must create a new BOM");
        string id=Text(created,"Id");
        var snapshot=Snapshot(file,auth,id);
        Require(Rows(snapshot).Length==2,"expected two imported rows");
        return new(file,id,snapshot,auth);
    }
    static Fixture Reload(Fixture f)=>f with{Snapshot=Snapshot(f.File,f.Auth,f.Id)};
    static void Sql(Fixture f,string statement,params object[] args)
    {
        using var db=(IDisposable)New("Db",f.File,false,false);
        Call(T("Db"),db,"Exec",statement,args);
    }
    static string Hex(Fixture f,string statement,params object[] args)
    {
        using var db=(IDisposable)New("Db",f.File,false,false);
        var query=T("Db").GetMethods(All).Single(x=>x.Name=="Query"&&x.IsGenericMethodDefinition).MakeGenericMethod(typeof(string));
        var type=query.GetParameters()[1].ParameterType;
        var p=Expression.Parameter(type.GetGenericArguments()[0],"row");
        var read=Expression.Lambda(type,Expression.Call(p,p.Type.GetMethod("Text",All)!,Expression.Constant(0)),p).Compile();
        return ((IEnumerable)query.Invoke(db,[statement,read,args])!).Cast<string>().Single();
    }
    static string FirstId(Fixture f)=>Text(Rows(f.Snapshot)[0],"Id");
    static string RawHex(string value)=>Convert.ToHexString(Encoding.UTF8.GetBytes(value));
    static bool CreatedExact(Fixture f,object? result,string[] expected,string expectedIssue)
    {
        if(Status(result)!=201||Value(result)==null)return false;
        string id=Text(Value(result),"Id");if(id==""||id==f.Id)return false;
        var current=Snapshot(f.File,f.Auth,id);var previous=Snapshot(f.File,f.Auth,f.Id);
        var original=Rows(f.Snapshot);var old=Rows(previous);var next=Rows(current);
        if(original.Length!=2||old.Length!=2||next.Length!=2)return false;
        bool unchanged=old.Zip(original).All(pair=>Text(pair.First,"Id")==Text(pair.Second,"Id")
            &&Version(pair.First)==Version(pair.Second)&&Fields(pair.First).SequenceEqual(Fields(pair.Second))
            &&Text(pair.First,"QuantityIssue")==Text(pair.Second,"QuantityIssue"));
        return unchanged&&Fields(next[0]).SequenceEqual(expected)&&Text(next[0],"QuantityIssue")==expectedIssue
            &&Fields(next[1]).SequenceEqual(Fields(original[1]))&&Text(next[1],"QuantityIssue")==Text(original[1],"QuantityIssue")
            &&Text(current,"Family")==Text(f.Snapshot,"Family")&&Text(current,"Revision")=="2"
            &&Text(previous,"Revision")=="1"&&Equals(Prop(previous,"Archived"),true);
    }
    static bool RejectedUnchanged(Fixture f,int expectedCode,IEnumerable<object> rows)
    {
        string before=Sha(f.File);var result=Save(f,rows);
        return Status(result)==expectedCode&&Sha(f.File)==before;
    }

    // RED on the pre-PR42 product: four valid retained-linebreak cases fail.
    // RED on the rejected intermediate R1: four lossy source-byte cases fail.
    // GREEN on the final PR42 product: all twelve are required.
    internal static void Run(string freshSettingsRoot,Action<bool,string> check)
    {
        string root=Path.Combine(freshSettingsRoot,"multiline-storage-fixtures");
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||File.Exists(root)||Directory.Exists(root))
            throw new IOException("Generated multiline fixture root is not fresh.");
        Directory.CreateDirectory(root);

        foreach(string sep in new[]{"\n","\r\n"})
        {
            string label=sep.Length==1?"LF":"CRLF";
            var f=Make(root,"retained-"+label,WithName("Fictional line A"+sep+"Fictional line B"));
            var row=Rows(f.Snapshot)[0];var fields=Fields(row);
            Require(fields[1].Contains('\n')&&fields[1].Contains("Fictional line A",StringComparison.Ordinal)&&fields[1].Contains("Fictional line B",StringComparison.Ordinal),"import must retain a multiline value from "+label+" source");
            var wanted=Changed(fields,7,"3");
            check(CreatedExact(f,Save(f,Drafts(f,7,"3")),wanted,""),
                "multiline storage: retained "+label+" Name and quantity edit create exact R2, immutable R1");
        }
        {
            var f=Make(root,"six-effective-drawing",WithName("A\r\nB"));
            string id=FirstId(f);var values=Fields(Rows(f.Snapshot)[0]);
            foreach(int i in TextFields)values[i]="Fictional "+Names[i]+" A\r\nFictional "+Names[i]+" B";
            // Establish the actual effective source overlay in a generated DB,
            // independently of the physical linked-drawing note.
            Sql(f,"UPDATE parts SET number=?,name=?,vendor=?,model=?,revision=?,drawing=? WHERE id=?",
                values[0],values[1],values[2],values[3],values[5],"Fictional inactive physical drawing",id);
            Sql(f,"INSERT OR REPLACE INTO bom_source_drawing(part_id,drawing) VALUES(?,?)",id,values[6]);
            f=Reload(f);var fields=Fields(Rows(f.Snapshot)[0]);
            Require(fields.SequenceEqual(values),"actual six stored multiline fields including effective overlay");
            check(CreatedExact(f,Save(f,Drafts(f,7,"3")),Changed(fields,7,"3"),""),
                "multiline storage: six exact retained fields and effective drawing survive quantity revision");
        }
        {
            var f=Make(root,"unavailable-issue",WithName("A\r\nB","invalid"));
            var row=Rows(f.Snapshot)[0];var issue=Text(row,"QuantityIssue");
            Require(issue=="quantity-invalid"&&Text(row,"Quantity")=="","invalid imported quantity remains unavailable");
            check(CreatedExact(f,Save(f,Drafts(f,2,"Fictional edited vendor")),Changed(Fields(row),2,"Fictional edited vendor"),issue),
                "multiline storage: unavailable quantity issue retained on unrelated vendor edit");
        }
        {
            var f=Make(root,"changed-linebreak",WithName("A\r\nB"));
            check(RejectedUnchanged(f,400,Drafts(f,1,Text(Rows(f.Snapshot)[0],"Name")+" changed")),
                "multiline storage: changed multiline field rejected, database bytes unchanged");
        }
        {
            var f=Make(root,"new-rows-linebreak",WithName("A\r\nB"));
            check(RejectedUnchanged(f,400,Drafts(f).Append(NewDraft(Fields(Rows(f.Snapshot)[0])))),
                "multiline storage: new row cannot copy multiline source, database bytes unchanged");
        }
        {
            var f=Make(root,"retained-tab",WithName("A\r\nB\tC"));
            Require(Text(Rows(f.Snapshot)[0],"Name").Contains('\t'),"actual imported mixed control");
            check(RejectedUnchanged(f,400,Drafts(f,7,"3")),
                "multiline storage: retained non-linebreak control rejected, database bytes unchanged");
        }
        {
            var f=Make(root,"hidden-name",WithName("A\r\nB"));string id=FirstId(f),prefix="Fictional\r\nName";
            Sql(f,"UPDATE parts SET name=? || char(0) || ? WHERE id=?",prefix,"hidden suffix",id);
            f=Reload(f);
            Require(Text(Rows(f.Snapshot)[0],"Name")==prefix&&Hex(f,"SELECT hex(name) FROM parts WHERE id=?",id)==RawHex(prefix+"\0hidden suffix"),"actual hidden name bytes");
            check(RejectedUnchanged(f,400,Drafts(f,7,"3")),
                "multiline storage: hidden NUL source Name rejected, database bytes unchanged");
        }
        {
            var f=Make(root,"hidden-vendor",WithName("A\r\nB"));string id=FirstId(f),prefix="Fictional vendor";
            Sql(f,"UPDATE parts SET vendor=? || char(0) || ? WHERE id=?",prefix,"hidden suffix",id);
            f=Reload(f);
            Require(Text(Rows(f.Snapshot)[0],"Vendor")==prefix&&Hex(f,"SELECT hex(vendor) FROM parts WHERE id=?",id)==RawHex(prefix+"\0hidden suffix"),"actual hidden ordinary vendor bytes");
            check(RejectedUnchanged(f,400,Drafts(f,7,"3")),
                "multiline storage: hidden NUL adjacent Vendor rejected, database bytes unchanged");
        }
        {
            var f=Make(root,"hidden-issue",WithName("A\r\nB","invalid"));string id=FirstId(f);
            string prefix=Text(Rows(f.Snapshot)[0],"QuantityIssue");Require(prefix=="quantity-invalid","invalid imported quantity issue");
            Sql(f,"UPDATE bom_quantities SET issue=? || char(0) || ? WHERE part_id=?",prefix,"hidden suffix",id);
            f=Reload(f);
            Require(Text(Rows(f.Snapshot)[0],"QuantityIssue")==prefix&&Hex(f,"SELECT hex(issue) FROM bom_quantities WHERE part_id=?",id)==RawHex(prefix+"\0hidden suffix"),"actual hidden quantity issue bytes");
            check(RejectedUnchanged(f,400,Drafts(f,2,"Fictional edited vendor")),
                "multiline storage: hidden NUL quantity issue rejected, database bytes unchanged");
        }
        {
            var f=Make(root,"invalid-utf8",WithName("A\r\nB"));string id=FirstId(f);
            Sql(f,"UPDATE parts SET vendor=CAST(X'56697369626C65FF74657874' AS TEXT) WHERE id=?",id);
            f=Reload(f);string hex=Hex(f,"SELECT hex(vendor) FROM parts WHERE id=?",id);
            Require(hex=="56697369626C65FF74657874"&&RawHex(Text(Rows(f.Snapshot)[0],"Vendor"))!=hex,"actual invalid UTF-8 bytes differ from displayed value");
            check(RejectedUnchanged(f,400,Drafts(f,7,"3")),
                "multiline storage: invalid UTF-8 adjacent Vendor rejected, database bytes unchanged");
        }
        {
            var f=Make(root,"stale-source",WithName("A\r\nB"));var row=Rows(f.Snapshot)[0];
            check(RejectedUnchanged(f,409,Drafts(f,7,"3",Version(row)+1)),
                "multiline storage: stale source row version rejected, database bytes unchanged");
        }
    }
}
