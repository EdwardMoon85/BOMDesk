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
    static Fixture Make(string root,string name,string[] row)=>MakeRows(root,name,[row,Ordinary("P002","2")]);
    static Fixture MakeRows(string root,string name,string[][] rows)
    {
        string dir=Path.Combine(root,name);
        if(File.Exists(dir)||Directory.Exists(dir))throw new IOException("Generated multiline fixture directory is not fresh.");
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,"fictional.sqlite");
        if(File.Exists(file)||Directory.Exists(file))throw new IOException("Generated multiline fixture DB is not fresh.");
        _=New("EmbeddedDatabase",file);
        var auth=Local();
        var result=Call(T("BomImportCore"),null,"ImportTry",file,auth,New("Import","Fictional "+name,Csv(rows)),true);
        var created=Prop(Value(result),"Created");
        Require(Status(result)==201&&created!=null,"actual CSV import must create a new BOM");
        string id=Text(created,"Id");
        var snapshot=Snapshot(file,auth,id);
        Require(Rows(snapshot).Length==rows.Length,"expected generated imported rows");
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
        RunRawCopy(freshSettingsRoot,check);
        RunSuccessorHistory(freshSettingsRoot,check);
        RunSourceNoticeContract(freshSettingsRoot,check);
    }

    // Keep the existing twelve multiline assertions unchanged. The separate
    // raw-copy cases use ordinary as well as multiline imported rows, because
    // corruption can otherwise be inherited when only a different row changes.
    static bool RejectRawCopy(Fixture f,Func<object?> save)
    {
        string before=Sha(f.File);
        var result=save();
        return Status(result)==400&&Value(result)==null&&Sha(f.File)==before
            &&Equals(Prop(Snapshot(f.File,f.Auth,f.Id),"Archived"),false);
    }
    static object[] EditAt(Fixture f,int rowIndex,int fieldIndex,string replacement)=>
        Rows(f.Snapshot).Select((row,i)=>Draft(row,i==rowIndex?Changed(Fields(row),fieldIndex,replacement):null)).ToArray();

    static bool InvalidSource(Fixture f,Action<string> mutate,string rawSql,string field,int editRow=1,int editField=7,string editValue="3")
    {
        string id=FirstId(f);
        mutate(id);f=Reload(f);
        string raw=Hex(f,rawSql,id);
        Require(raw!=RawHex(Text(Rows(f.Snapshot)[0],field)),"actual persisted raw bytes differ from decoded "+field);
        return RejectRawCopy(f,()=>Save(f,EditAt(f,editRow,editField,editValue)))&&Hex(f,rawSql,id)==raw;
    }

    static bool CopiedExact(Fixture f,object? result,object[] retained,int editRow=-1,string? qty=null)
    {
        if(Status(result)!=201||Value(result)==null)return false;
        string id=Text(Value(result),"Id");if(id==""||id==f.Id)return false;
        var next=Snapshot(f.File,f.Auth,id);
        var previous=Snapshot(f.File,f.Auth,f.Id);
        var old=Rows(previous);var original=Rows(f.Snapshot);var rows=Rows(next);
        if(old.Length!=original.Length||rows.Length!=retained.Length)return false;
        return old.Zip(original).All(pair=>Text(pair.First,"Id")==Text(pair.Second,"Id")
            &&Version(pair.First)==Version(pair.Second)&&Fields(pair.First).SequenceEqual(Fields(pair.Second))
            &&Text(pair.First,"QuantityIssue")==Text(pair.Second,"QuantityIssue"))
            &&rows.Select((row,i)=>Fields(row).SequenceEqual(i==editRow?Changed(Fields(retained[i]),7,qty!):Fields(retained[i]))
                &&Text(row,"QuantityIssue")==Text(retained[i],"QuantityIssue")).All(x=>x)
            &&Text(next,"Family")==Text(f.Snapshot,"Family")&&Text(next,"Revision")=="2"
            &&Text(previous,"Revision")=="1"&&Equals(Prop(previous,"Archived"),true);
    }

    // RED on the preceding product: ordinary copied text, hidden malformed
    // root titles, SaveOne and a late batch of retained rows were not checked.
    // Explicit deletion and valid exact copied values must stay supported.
    static void RunRawCopy(string freshSettingsRoot,Action<bool,string> check)
    {
        string root=Path.Combine(freshSettingsRoot,"raw-copy-fixtures");
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||File.Exists(root)||Directory.Exists(root))
            throw new IOException("Generated raw-copy fixture root is not fresh.");
        Directory.CreateDirectory(root);
        const string nameRaw="SELECT hex(name) FROM parts WHERE id=?";
        const string vendorRaw="SELECT hex(vendor) FROM parts WHERE id=?";
        const string issueRaw="SELECT hex(COALESCE(issue,'')) FROM bom_quantities WHERE part_id=?";
        const string drawingRaw="SELECT hex(COALESCE(src.drawing,p.drawing)) FROM parts p LEFT JOIN bom_source_drawing src ON src.part_id=p.id WHERE p.id=?";
        {
            var f=Make(root,"copy-name",Ordinary());
            check(InvalidSource(f,id=>Sql(f,"UPDATE parts SET name=name || char(0) || 'suffix' WHERE id=?",id),nameRaw,"Name"),
                "raw copy: untouched ordinary hidden-NUL Name rejects unrelated quantity edit, database bytes unchanged");
        }
        {
            var f=Make(root,"copy-utf8",Ordinary());
            check(InvalidSource(f,id=>Sql(f,"UPDATE parts SET vendor=CAST(X'56697369626C65FF74657874' AS TEXT) WHERE id=?",id),vendorRaw,"Vendor"),
                "raw copy: untouched invalid UTF-8 Vendor rejects unrelated quantity edit, database bytes unchanged");
        }
        {
            var f=Make(root,"copy-crlf",WithName("Fictional A\r\nFictional B"));
            check(InvalidSource(f,id=>Sql(f,"UPDATE parts SET vendor=vendor || char(0) || 'suffix' WHERE id=?",id),vendorRaw,"Vendor"),
                "raw copy: untouched multiline row's hidden adjacent Vendor cannot enter a new revision");
        }
        {
            var f=Make(root,"copy-issue",Ordinary(quantity:"invalid"));
            Require(Text(Rows(f.Snapshot)[0],"QuantityIssue")=="quantity-invalid","actual unavailable imported quantity issue");
            check(InvalidSource(f,id=>Sql(f,"UPDATE bom_quantities SET issue=issue || char(0) || 'suffix' WHERE part_id=?",id),issueRaw,"QuantityIssue"),
                "raw copy: hidden unavailable quantity issue cannot enter a new revision");
        }
        {
            var f=Make(root,"copy-overlay",Ordinary());
            check(InvalidSource(f,id=>Sql(f,"INSERT OR REPLACE INTO bom_source_drawing(part_id,drawing) VALUES(?,? || char(0) || 'suffix')",id,"Visible drawing"),drawingRaw,"Drawing"),
                "raw copy: malformed effective drawing overlay cannot enter a new revision");
        }
        {
            var f=Make(root,"copy-replace",Ordinary());
            check(InvalidSource(f,id=>Sql(f,"UPDATE parts SET vendor=vendor || char(0) || 'suffix' WHERE id=?",id),vendorRaw,"Vendor",0,2,"Fictional replacement"),
                "raw copy: malformed retained source identity is rejected even with explicit field replacement");
        }
        {
            var f=Make(root,"copy-title",Ordinary());
            const string projectRaw="SELECT hex(name) FROM projects WHERE id=?";
            Sql(f,"UPDATE projects SET name=name || char(0) || 'suffix' WHERE id=?",f.Id);f=Reload(f);
            string raw=Hex(f,projectRaw,f.Id);
            var hist=((Array)Prop(f.Snapshot,"History")!).Cast<object>().First();
            Require(raw!=RawHex(Text(hist,"Name")),"actual root history title hides persisted suffix");
            check(RejectRawCopy(f,()=>Save(f,EditAt(f,1,7,"3")))&&Hex(f,projectRaw,f.Id)==raw,
                "raw copy: malformed root title is rejected before deriving a new revision name");
        }
        {
            var f=Make(root,"copy-one",Ordinary());
            string id=FirstId(f);
            Sql(f,"UPDATE parts SET name=name || char(0) || 'suffix' WHERE id=?",id);f=Reload(f);
            string raw=Hex(f,nameRaw,id);var all=Rows(f.Snapshot);
            Require(raw!=RawHex(Text(all[0],"Name")),"actual malformed other source before SaveOne");
            var row=all[1];
            var one=New("BomWorkspaceCore+One",Text(row,"Id"),Version(row),Stamp(f.Snapshot),
                New("BomWorkspaceCore+Fields",Changed(Fields(row),7,"3").Cast<object?>().ToArray()),"Generated raw-copy regression");
            check(RejectRawCopy(f,()=>Call(T("BomWorkspaceCore"),null,"SaveOne",f.File,f.Auth,f.Id,one))&&Hex(f,nameRaw,id)==raw,
                "raw copy: SaveOne rejects malformed other retained row without database modification");
        }
        string[][] batch=Enumerable.Range(1,130).Select(i=>Ordinary("P"+i.ToString("D3",System.Globalization.CultureInfo.InvariantCulture))).ToArray();
        {
            var f=MakeRows(root,"copy-batch",batch);
            string id=Text(Rows(f.Snapshot)[129],"Id");
            Sql(f,"UPDATE parts SET name=name || char(0) || 'suffix' WHERE id=?",id);f=Reload(f);
            string raw=Hex(f,nameRaw,id);
            Require(raw!=RawHex(Text(Rows(f.Snapshot)[129],"Name")),"actual malformed retained final row beyond the first 128");
            check(RejectRawCopy(f,()=>Save(f,EditAt(f,0,7,"3")))&&Hex(f,nameRaw,id)==raw,
                "raw copy: malformed last of 130 retained rows rejects complete revision, database bytes unchanged");
        }
        {
            var f=MakeRows(root,"copy-valid",batch);
            var retained=Rows(f.Snapshot);
            check(CopiedExact(f,Save(f,EditAt(f,129,7,"3")),retained,129,"3"),
                "raw copy: all 130 valid retained rows and last-row quantity change create exact R2");
        }
        {
            var f=Make(root,"copy-omit",Ordinary());string id=FirstId(f);
            Sql(f,"UPDATE parts SET name=name || char(0) || ? WHERE id=?",new string('x',65536),id);f=Reload(f);
            string raw=Hex(f,nameRaw,id);var rows=Rows(f.Snapshot);
            Require(raw.Length==RawHex(Text(rows[0],"Name")).Length+2+131072,"bounded malformed omitted row has real 64KiB suffix");
            var retained=rows.Skip(1).ToArray();
            check(CopiedExact(f,Save(f,retained.Select(row=>Draft(row))),retained)&&Hex(f,nameRaw,id)==raw,
                "raw copy: explicitly omitted malformed row with bounded hidden suffix is not copied; R1 raw bytes retained");
        }
        {
            var f=Make(root,"copy-new",Ordinary());string id=FirstId(f);
            Sql(f,"UPDATE parts SET name=name || char(0) || 'suffix' WHERE id=?",id);f=Reload(f);
            string raw=Hex(f,nameRaw,id);var expected=Changed(Fields(Rows(f.Snapshot)[1]),0,"NEW");
            var result=Save(f,[NewDraft(expected)]);
            object? next=Status(result)==201&&Value(result)!=null?Snapshot(f.File,f.Auth,Text(Value(result),"Id")):null;
            var previous=Snapshot(f.File,f.Auth,f.Id);
            check(next!=null&&Rows(next).Length==1&&Fields(Rows(next)[0]).SequenceEqual(expected)
                &&Text(next,"Family")==Text(f.Snapshot,"Family")&&Text(next,"Revision")=="2"
                &&Rows(previous).Length==2&&Equals(Prop(previous,"Archived"),true)&&Hex(f,nameRaw,id)==raw,
                "raw copy: explicit new row with all former rows omitted never inherits malformed bytes");
        }
        {
            var f=Make(root,"copy-unicode",WithName("Fictional\tname\uAC00\uC0C1\U0001F4A1"));
            string id=FirstId(f);var old=Rows(f.Snapshot);string raw=Hex(f,nameRaw,id);
            Require(Text(old[0],"Name").Contains('\t')&&raw==RawHex(Text(old[0],"Name")),"valid stored Unicode and visible tab");
            var result=Save(f,EditAt(f,1,7,"3"));
            bool exact=CopiedExact(f,result,old,1,"3");
            if(exact){
                var next=Snapshot(f.File,f.Auth,Text(Value(result),"Id"));
                exact=Hex(f,nameRaw,Text(Rows(next)[0],"Id"))==raw&&Hex(f,nameRaw,id)==raw;
            }
            check(exact,"raw copy: exact valid Unicode and unchanged tab bytes remain supported");
        }
    }

    // A revision with an actual successor is historical even if a compatible
    // externally numbered synthetic database has a gap in its revision numbers.
    static Fixture Advance(Fixture f,string qty,int revision)
    {
        var result=Save(f,EditAt(f,0,7,qty));
        Require(Status(result)==201&&Value(result)!=null&&Text(Value(result),"Revision")==revision.ToString(System.Globalization.CultureInfo.InvariantCulture),"actual generated history revision");
        string id=Text(Value(result),"Id");Require(id!=""&&id!=f.Id,"actual distinct revision ID");
        var next=Snapshot(f.File,f.Auth,id);
        Require(Text(next,"Revision")==revision.ToString(System.Globalization.CultureInfo.InvariantCulture),"actual exact new revision readback");
        return f with{Id=id,Snapshot=next};
    }
    static Fixture[] HistoryChain(string root,string name)
    {
        var first=Make(root,name,Ordinary());
        var second=Advance(first,"4",2);var third=Advance(second,"5",3);var fourth=Advance(third,"6",4);
        return [first,second,third,fourth];
    }
    static bool AccessArchived(Fixture f)
    {
        var result=Call(T("BomWorkspaceCore"),null,"AccessFor",f.File,f.Auth,f.Id);
        Require(Status(result)==200&&Value(result)!=null,"actual saved revision access");
        return Equals(Prop(Value(result),"Archived"),true);
    }
    static bool ExactHead(Fixture f)
    {
        var result=Call(T("BomWorkspaceCore"),null,"Projects",f.File,f.Auth);
        Require(Status(result)==200&&Value(result) is Array,"actual latest project list");
        var entries=((Array)Value(result)!).Cast<object>().ToArray();
        return entries.Length==1&&Text(entries[0],"Id")==f.Id&&Text(entries[0],"Revision")==Text(f.Snapshot,"Revision");
    }
    static bool ArchivedSaveRejected(Fixture f)
    {
        string before=Sha(f.File);
        bool conflict=false;
        try{
            var result=Save(f,EditAt(f,0,7,"9"));
            conflict=Status(result)==409&&Value(result)==null;
        }
        catch(InvalidOperationException ex) when(ex.Message.StartsWith("SQLite 19:",StringComparison.Ordinal)
            &&ex.Message.Contains("bom_revision_links.",StringComparison.Ordinal)){
            // The previous gap bug reached a uniqueness violation rather than
            // returning the archived-version 409. Keep this a targeted failed
            // assertion; do not suppress unrelated fixture exceptions.
        }
        string after=Sha(f.File);var read=Snapshot(f.File,f.Auth,f.Id);
        return conflict&&before==after&&Fields(Rows(read)[0]).SequenceEqual(Fields(Rows(f.Snapshot)[0]));
    }
    static void RunSuccessorHistory(string freshSettingsRoot,Action<bool,string> check)
    {
        string root=Path.Combine(freshSettingsRoot,"history-successor-fixtures");
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||File.Exists(root)||Directory.Exists(root))
            throw new IOException("Generated successor fixture root is not fresh.");
        Directory.CreateDirectory(root);
        {
            var chain=HistoryChain(root,"normal-chain");
            var read=chain.Select(Reload).ToArray();
            check(read.Select((fixture,i)=>Equals(Prop(fixture.Snapshot,"Archived"),i<3)
                &&AccessArchived(fixture)==(i<3)).All(x=>x)&&ExactHead(read[3])&&ArchivedSaveRejected(read[2]),
                "history successor: normal chain archives only former revisions and rejects archived save");
        }
        {
            var chain=HistoryChain(root,"numbered-gap");
            // Change only the isolated synthetic revision numbers, not IDs,
            // parent/family links, part rows, original import or schema.
            Sql(chain[3],"UPDATE bom_revision_links SET rev=? WHERE project_id=?",5,chain[3].Id);
            Sql(chain[2],"UPDATE bom_revision_links SET rev=? WHERE project_id=?",4,chain[2].Id);
            var middle=Reload(chain[2]);var head=Reload(chain[3]);
            var history=((Array)Prop(middle.Snapshot,"History")!).Cast<object>().Select(x=>Text(x,"Revision")).ToArray();
            Require(history.SequenceEqual(["1","2","4","5"])&&Text(middle.Snapshot,"Revision")=="4"
                &&Text(head.Snapshot,"Revision")=="5"&&AccessArchived(middle)&&ExactHead(head),"actual external numbered-gap shape and successor");
            check(Equals(Prop(middle.Snapshot,"Archived"),true)&&AccessArchived(middle)&&ExactHead(head),
                "history successor: numbered-gap middle snapshot is archived, exact latest head unchanged");
            check(ArchivedSaveRejected(middle)&&ExactHead(head),
                "history successor: numbered-gap archived save returns conflict and preserves database bytes");
            var next=Advance(head,"7",6);
            check(ExactHead(next)&&Text(next.Snapshot,"Family")==Text(head.Snapshot,"Family")
                &&Text(Rows(next.Snapshot)[0],"Quantity")=="7"&&Text(Rows(Reload(head).Snapshot)[0],"Quantity")=="6",
                "history successor: legitimate numbered-gap head can save exact R6 without changing original quantity");
        }
        {
            var chain=HistoryChain(root,"lower-head");
            Sql(chain[1],"UPDATE bom_revision_links SET rev=? WHERE project_id=?",7,chain[1].Id);
            Sql(chain[2],"UPDATE bom_revision_links SET rev=? WHERE project_id=?",8,chain[2].Id);
            Sql(chain[3],"UPDATE bom_revision_links SET rev=? WHERE project_id=?",3,chain[3].Id);
            var head=Reload(chain[3]);
            Require(Text(head.Snapshot,"Revision")=="3"&&((Array)Prop(head.Snapshot,"History")!).Length==4
                &&!AccessArchived(head)&&ExactHead(head),"actual malformed lowered current head");
            check(Equals(Prop(head.Snapshot,"Archived"),true)&&ArchivedSaveRejected(head),
                "history successor: previous conservative lowered malformed head remains rejected without widening writes");
        }
    }

    // Only the two verified pre-write raw-copy branches may attach the stable
    // source-mismatch token. These are actual storage results, not simulated
    // HTTP responses or localized window captions.
    static bool SourceNoticeRejected(Fixture f,Func<object?> action,int expectedStatus,string code)
    {
        string before=Sha(f.File);var result=action();
        return Status(result)==expectedStatus&&Value(result)==null&&Text(result,"ErrorCode")==code
            &&Sha(f.File)==before&&!Equals(Prop(Snapshot(f.File,f.Auth,f.Id),"Archived"),true);
    }
    static void RunSourceNoticeContract(string freshSettingsRoot,Action<bool,string> check)
    {
        string root=Path.Combine(freshSettingsRoot,"source-notice-fixtures");
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||File.Exists(root)||Directory.Exists(root))
            throw new IOException("Generated source-notice fixture root is not fresh.");
        Directory.CreateDirectory(root);
        const string code="BOM_SOURCE_RAW_MISMATCH";
        const string nameRaw="SELECT hex(name) FROM parts WHERE id=?";
        {
            var f=Make(root,"notice-row",Ordinary());string id=FirstId(f);
            Sql(f,"UPDATE parts SET name=name || char(0) || 'suffix' WHERE id=?",id);f=Reload(f);
            string raw=Hex(f,nameRaw,id);Require(raw!=RawHex(Text(Rows(f.Snapshot)[0],"Name")),"actual raw source-notice row mismatch");
            check(SourceNoticeRejected(f,()=>Save(f,EditAt(f,1,7,"3")),400,code)&&Hex(f,nameRaw,id)==raw,
                "source notice: retained malformed row has exact structured mismatch code, database bytes unchanged");
        }
        {
            var f=Make(root,"notice-title",Ordinary());const string titleRaw="SELECT hex(name) FROM projects WHERE id=?";
            Sql(f,"UPDATE projects SET name=name || char(0) || 'suffix' WHERE id=?",f.Id);f=Reload(f);
            var hist=((Array)Prop(f.Snapshot,"History")!).Cast<object>().First();
            string raw=Hex(f,titleRaw,f.Id);Require(raw!=RawHex(Text(hist,"Name")),"actual raw source-notice root title mismatch");
            check(SourceNoticeRejected(f,()=>Save(f,EditAt(f,1,7,"3")),400,code)&&Hex(f,titleRaw,f.Id)==raw,
                "source notice: malformed root title has exact structured mismatch code, database bytes unchanged");
        }
        {
            var f=Make(root,"notice-one",Ordinary());string id=FirstId(f);
            Sql(f,"UPDATE parts SET name=name || char(0) || 'suffix' WHERE id=?",id);f=Reload(f);
            var rows=Rows(f.Snapshot);var row=rows[1];string raw=Hex(f,nameRaw,id);
            Require(raw!=RawHex(Text(rows[0],"Name")),"actual malformed other retained source for SaveOne");
            var one=New("BomWorkspaceCore+One",Text(row,"Id"),Version(row),Stamp(f.Snapshot),
                New("BomWorkspaceCore+Fields",Changed(Fields(row),7,"3").Cast<object?>().ToArray()),"Generated source notice regression");
            check(SourceNoticeRejected(f,()=>Call(T("BomWorkspaceCore"),null,"SaveOne",f.File,f.Auth,f.Id,one),400,code)
                &&Hex(f,nameRaw,id)==raw,
                "source notice: SaveOne shares exact structured mismatch code and non-mutating rejection");
        }
        {
            var f=Make(root,"notice-invalid",Ordinary());
            check(SourceNoticeRejected(f,()=>Save(f,EditAt(f,1,7,"-2")),400,""),
                "source notice: generic invalid quantity remains ordinary 400 with no source mismatch code");
        }
        {
            var f=Make(root,"notice-conflict",Ordinary());var row=Rows(f.Snapshot)[0];
            check(SourceNoticeRejected(f,()=>Save(f,Drafts(f,7,"3",Version(row)+1)),409,""),
                "source notice: stale row version remains conflict409 with no source mismatch code");
        }
        {
            var f=Make(root,"notice-valid",Ordinary());var retained=Rows(f.Snapshot);
            var result=Save(f,EditAt(f,1,7,"3"));
            check(Text(result,"ErrorCode")==""&&CopiedExact(f,result,retained,1,"3"),
                "source notice: normal revision201 has no source mismatch code and preserves exact R1/R2");
        }
    }
    // Actual selected catalog projection contract, generated SQLite sources only.
    // A selected raw mismatch rejects the whole result, not unrelated/archived rows.
    static object? CatalogRead(Fixture fixture,string term)=>
        Call(T("BomWorkspaceCore"),null,"FindCatalog",fixture.File,fixture.Auth,term);
    static string[][] CatalogFields(object? result)=>
        Value(result) is Array rows?rows.Cast<object>().Select(row=>Names.Take(7).Select(name=>Text(row,name)).ToArray()).ToArray():[];
    static bool CatalogTypedRejected(Fixture fixture,string term)
    {
        string before=Sha(fixture.File);var result=CatalogRead(fixture,term);
        return Status(result)==400&&Value(result)==null&&Text(result,"ErrorCode")=="BOM_SOURCE_RAW_MISMATCH"&&Sha(fixture.File)==before;
    }
    static bool CatalogExact(Fixture fixture,string term,IEnumerable<string[]> wanted)
    {
        string before=Sha(fixture.File);var result=CatalogRead(fixture,term);
        var actual=CatalogFields(result).Select(row=>string.Join("\0",row));
        return Status(result)==200&&Value(result)!=null&&Text(result,"ErrorCode")==""&&
            actual.SequenceEqual(wanted.Select(row=>string.Join("\0",row)))&&Sha(fixture.File)==before;
    }
    static string[][] CatalogWanted(Fixture fixture)=>Rows(fixture.Snapshot)
        .OrderBy(row=>Text(row,"Number"),StringComparer.Ordinal).Select(row=>Fields(row).Take(7).ToArray()).ToArray();

    internal static void RunCatalogProjection(string freshSettingsRoot,Action<bool,string> check)
    {
        string root=Path.Combine(freshSettingsRoot,"catalog-projection-fixtures");
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||File.Exists(root)||Directory.Exists(root))
            throw new IOException("Generated catalog projection fixture root is not fresh.");
        Directory.CreateDirectory(root);
        const string nameRaw="SELECT hex(name) FROM parts WHERE id=?";
        const string vendorRaw="SELECT hex(vendor) FROM parts WHERE id=?";
        const string drawingRaw="SELECT hex(COALESCE(src.drawing,p.drawing)) FROM parts p LEFT JOIN bom_source_drawing src ON src.part_id=p.id WHERE p.id=?";
        {
            var one=Changed(Changed(Ordinary("P001"),1,"Fictional Unicode 한글 \uFFFD"),3,"");
            var f=MakeRows(root,"valid",[Ordinary("P002"),one]);
            string id=Text(Rows(f.Snapshot).Single(row=>Text(row,"Number")=="P001"),"Id");
            Sql(f,"INSERT OR REPLACE INTO bom_source_drawing(part_id,drawing) VALUES(?,?)",id,"Fictional effective 도면");
            f=Reload(f);var wanted=CatalogWanted(f);
            Require(wanted.Length==2&&wanted[0][0]=="P001"&&wanted[0][1].Contains("\uFFFD")&&wanted[0][3]==""&&wanted[0][6]=="Fictional effective 도면","actual valid Unicode, optional field and effective drawing");
            check(CatalogExact(f,"P00",wanted),"catalog projection: valid ordered seven fields, Unicode and effective drawing unchanged");
        }
        {
            var f=Make(root,"hidden-name",Ordinary());string id=FirstId(f);
            Sql(f,"UPDATE parts SET name=name || char(0) || 'suffix' WHERE id=?",id);
            var decoded=Reload(f);string raw=Hex(f,nameRaw,id);
            Require(raw!=RawHex(Text(Rows(decoded.Snapshot)[0],"Name")),"actual selected Name raw mismatch");
            check(CatalogTypedRejected(f,"P00")&&Hex(f,nameRaw,id)==raw,"catalog projection: selected hidden Name rejects entire mixed result with exact code, source unchanged");
        }
        {
            var f=Make(root,"invalid-utf8-vendor",Ordinary());string id=FirstId(f);
            Sql(f,"UPDATE parts SET vendor=CAST(X'56697369626C65FF74657874' AS TEXT) WHERE id=?",id);
            var decoded=Reload(f);string raw=Hex(f,vendorRaw,id);
            Require(raw!=RawHex(Text(Rows(decoded.Snapshot)[0],"Vendor")),"actual selected invalid UTF-8 Vendor mismatch");
            check(CatalogTypedRejected(f,"P001")&&Hex(f,vendorRaw,id)==raw,"catalog projection: selected invalid UTF-8 Vendor rejects exact source code, bytes unchanged");
        }
        {
            var f=Make(root,"hidden-effective-drawing",Ordinary());string id=FirstId(f);
            Sql(f,"INSERT OR REPLACE INTO bom_source_drawing(part_id,drawing) VALUES(?,? || char(0) || 'suffix')",id,"Visible drawing");
            var decoded=Reload(f);string raw=Hex(f,drawingRaw,id);
            Require(raw!=RawHex(Text(Rows(decoded.Snapshot)[0],"Drawing")),"actual selected effective drawing mismatch");
            check(CatalogTypedRejected(f,"P001")&&Hex(f,drawingRaw,id)==raw,"catalog projection: selected effective drawing overlay rejected without changing original bytes");
        }
        string[][] many=Enumerable.Range(1,101).Select(i=>Ordinary("P"+i.ToString("D3",System.Globalization.CultureInfo.InvariantCulture))).ToArray();
        {
            var f=MakeRows(root,"second-batch",many);var selected=Rows(f.Snapshot).Single(row=>Text(row,"Number")=="P065");string id=Text(selected,"Id");
            Sql(f,"UPDATE parts SET name=name || char(0) || 'suffix' WHERE id=?",id);var decoded=Reload(f);string raw=Hex(f,nameRaw,id);
            Require(raw!=RawHex(Text(Rows(decoded.Snapshot).Single(row=>Text(row,"Number")=="P065"),"Name")),"actual selected 65th raw mismatch");
            check(CatalogTypedRejected(f,"P")&&Hex(f,nameRaw,id)==raw,"catalog projection: malformed selected row65 rejects complete result across second batch");
        }
        {
            var f=MakeRows(root,"outside-limit",many);string id=Text(Rows(f.Snapshot).Single(row=>Text(row,"Number")=="P101"),"Id");
            Sql(f,"UPDATE parts SET name=name || char(0) || 'suffix' WHERE id=?",id);f=Reload(f);string raw=Hex(f,nameRaw,id);
            Require(raw!=RawHex(Text(Rows(f.Snapshot).Single(row=>Text(row,"Number")=="P101"),"Name")),"actual malformed 101st source");
            var wanted=CatalogWanted(f).Take(100).ToArray();Require(wanted.Last()[0]=="P100","exact expected catalog limit ordering");
            check(CatalogExact(f,"P",wanted)&&Hex(f,nameRaw,id)==raw,"catalog projection: unselected malformed row101 does not change valid exact first100");
            check(CatalogTypedRejected(f,"P101")&&Hex(f,nameRaw,id)==raw,"catalog projection: explicitly selecting malformed row101 rejects exact source code");
        }
        {
            var old=Make(root,"archived-source",Ordinary());var current=Advance(old,"3",2);
            string id=FirstId(old);Sql(old,"UPDATE parts SET name=name || char(0) || 'suffix' WHERE id=?",id);var decoded=Reload(old);string raw=Hex(old,nameRaw,id);
            Require(Equals(Prop(decoded.Snapshot,"Archived"),true)&&raw!=RawHex(Text(Rows(decoded.Snapshot)[0],"Name")),"actual archived malformed raw source");
            var wanted=CatalogWanted(current).Where(row=>row[0]=="P001");
            check(CatalogExact(current,"P001",wanted)&&Hex(old,nameRaw,id)==raw,"catalog projection: malformed archived source remains excluded, exact current revision usable");
        }
        {
            var f=Make(root,"ordinary-controls",Ordinary());string before=Sha(f.File);var invalid=CatalogRead(f," ");
            check(Status(invalid)==400&&Value(invalid)==null&&Text(invalid,"ErrorCode")==""&&Sha(f.File)==before,
                "catalog projection: ordinary invalid search remains generic400 without source token");
            check(CatalogExact(f,"NO-FICTIONAL-MATCH",Array.Empty<string[]>()),"catalog projection: no matches remains exact empty result without unrelated refusal");
        }
    }

    // Same-name project results can legitimately identify distinct, current BOMs.
    // Test storage identity only; the visual collision chooser has separate actual UI QA.
    internal static void RunCollisionChoiceIdentity(string freshSettingsRoot,Action<bool,string> check)
    {
        string root=Path.Combine(freshSettingsRoot,"collision-choice-identity-fixtures");
        if(!Path.IsPathFullyQualified(freshSettingsRoot)||File.Exists(root)||Directory.Exists(root))
            throw new IOException("Generated collision choice fixture root is not fresh.");
        Directory.CreateDirectory(root);
        {
            var first=MakeRows(root,"same-name",[Ordinary("P-ROOT","1")]);
            string same=Text(first.Snapshot,"Name")+" · 개정 2";
            var independent=Call(T("BomImportCore"),null,"ImportTry",first.File,first.Auth,New("Import",same,Csv(Ordinary("P-INDEPENDENT","7"))),true);
            var created=Prop(Value(independent),"Created");
            Require(Status(independent)==201&&created!=null,"ordinary distinct independent project");
            string independentId=Text(created,"Id");
            check(independentId!=""&&independentId!=first.Id&&Text(created,"Name")==same,
                "collision choice identity: ordinary independent project creates exact future revision name");
            var revision=Advance(first,"3",2);
            check(Text(revision.Snapshot,"Name")==same&&revision.Id!=independentId,
                "collision choice identity: normal revision creates same exact name with distinct identity");
            string before=Sha(first.File);
            var result=Call(T("BomImportCore"),null,"ImportTry",first.File,first.Auth,New("Import",same,Csv(Ordinary("P-REJECT","9"))),true);
            var value=Value(result);
            var choices=Prop(value,"Conflicts") is Array items?items.Cast<object>().ToArray():[];
            check(Status(result)==409&&Prop(value,"Created")==null&&Equals(Prop(value,"More"),false)&&choices.Length==2,
                "collision choice identity: ordinary import returns exactly two conflicts and does not create");
            check(choices.Select(item=>Text(item,"Id")).SequenceEqual(new[]{revision.Id,independentId}),
                "collision choice identity: both exact eligible IDs preserve current newest-first order");
            check(choices.Length==2&&choices.All(item=>Text(item,"Name")==same&&Text(item,"Created").Length>0)&&Text(choices[0],"Id")!=Text(choices[1],"Id"),
                "collision choice identity: same name retains separate exact ID and creation metadata");
            var r=Snapshot(first.File,first.Auth,revision.Id);var i=Snapshot(first.File,first.Auth,independentId);
            bool exact(object rr,object ii)=>Text(rr,"Family")==first.Id&&Text(rr,"Revision")=="2"&&
                Text(ii,"Family")==independentId&&Text(ii,"Revision")=="1"&&
                Rows(rr).Length==1&&Rows(ii).Length==1&&Text(Rows(rr)[0],"Number")=="P-ROOT"&&Text(Rows(rr)[0],"Quantity")=="3"&&
                Text(Rows(ii)[0],"Number")=="P-INDEPENDENT"&&Text(Rows(ii)[0],"Quantity")=="7";
            check(exact(r,i),"collision choice identity: exact IDs resolve different legitimate families, revisions and row values");
            check(Sha(first.File)==before,"collision choice identity: rejected import and exact readbacks leave source DB byte-identical");
            var alias=Call(T("BomImportCore"),null,"ImportTry",first.File,first.Auth,New("Import",same+" alias",Csv(Ordinary("P-ALIAS","5"))),true);
            var aliasCreated=Prop(Value(alias),"Created");
            check(Status(alias)==201&&aliasCreated!=null&&Text(aliasCreated,"Id")!=revision.Id&&Text(aliasCreated,"Id")!=independentId&&
                exact(Snapshot(first.File,first.Auth,revision.Id),Snapshot(first.File,first.Auth,independentId)),
                "collision choice identity: valid separate alias does not overwrite either original result");
        }
        {
            var first=MakeRows(root,"legacy-many",[Ordinary("P-OLD")]);
            string name=Text(first.Snapshot,"Name");
            var ids=new List<string>{first.Id};
            // Historical import mode permits the bounded generated same-name fixture.
            for(int j=1;j<=30;j++)
            {
                var added=Call(T("BomImportCore"),null,"ImportTry",first.File,first.Auth,New("Import",name,Csv(Ordinary("P-OLD-"+j.ToString(System.Globalization.CultureInfo.InvariantCulture)))),false);
                var created=Prop(Value(added),"Created");
                Require(Status(added)==201&&created!=null&&Text(created,"Id")!=""&&!ids.Contains(Text(created,"Id"),StringComparer.Ordinal),"generated legacy same-name entries");
                ids.Add(Text(created,"Id"));
            }
            string before=Sha(first.File);
            var result=Call(T("BomImportCore"),null,"ImportTry",first.File,first.Auth,New("Import",name,Csv(Ordinary("P-NO-CREATE"))),true);
            var value=Value(result);var choices=Prop(value,"Conflicts") is Array items?items.Cast<object>().ToArray():[];
            check(Status(result)==409&&Prop(value,"Created")==null&&Equals(Prop(value,"More"),true)&&choices.Length==30,
                "collision choice identity: bounded ordinary conflict exposes More for 31 legacy exact-name entries");
            check(choices.Select(item=>Text(item,"Id")).SequenceEqual(ids.Skip(1).Reverse())&&choices.All(item=>Text(item,"Name")==name)&&Sha(first.File)==before,
                "collision choice identity: newest 30 exact IDs only; oldest omitted and source unchanged");
        }
    }
}
