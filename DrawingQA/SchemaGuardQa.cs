using CertDesk.Client;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

internal static class SchemaGuardQa
{
    private const BindingFlags All=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    private static readonly Assembly Product=typeof(BomDeskWindow).Assembly;
    private static object? Call(Type t, object? target,string n,params object?[] args)
    {
        try{return t.GetMethod(n,All)!.Invoke(target,args);}
        catch(TargetInvocationException e)when(e.InnerException!=null){System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();throw;}
    }
    private static object? New(Type t,params object?[] args)
    {
        try{return Activator.CreateInstance(t,All,null,args,CultureInfo.InvariantCulture);}
        catch(TargetInvocationException e)when(e.InnerException!=null){System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();throw;}
    }
    private static bool Refused(Action action)
    {
        try{action();return false;}
        catch(InvalidOperationException ex)when(ex.Message.Contains("CERTDESK_DB_SCHEMA_MISMATCH",StringComparison.Ordinal)){return true;}
    }
    private static string Hash(string path){using var f=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(f));}
    internal static void Run(string freshFixtureRoot,Action<bool,string> check)
    {
        string root=Path.Combine(freshFixtureRoot,"schema-guard-fixtures");
        if(Directory.Exists(root)||File.Exists(root))throw new IOException("Schema fixture must be fresh.");
        Directory.CreateDirectory(root);
        var database=Product.GetType("EmbeddedDatabase",true)!;
        var dbType=Product.GetType("Db",true)!;
        var snapshot=Product.GetType("DatabaseSnapshot",true)!;
        string ddl=(string)Product.GetType("LocalDrawingStore",true)!.GetField("SchemaSql",All)!.GetRawConstantValue()!;
        string Fresh(string name,string? replacement,bool keep=false){
            string dir=Path.Combine(root,name);Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,"generated.sqlite");_ = New(database,path);
            if(!keep){
                using var db=(IDisposable)New(dbType,path,false,false)!;
                Call(dbType,db,"Exec","DROP TABLE bd_local_drawing_v1",Array.Empty<object>());
                if(replacement!=null)Call(dbType,db,"Exec",replacement,Array.Empty<object>());
            }
            return path;
        }
        void Verify(string path)=>Call(snapshot,null,"Verify",path);
        string current=Fresh("valid-current",null,true);
        check(!Refused(()=>Verify(current)),"schema guard: current drawing schema is accepted");
        string old=Fresh("valid-pre-drawing",null);
        check(!Refused(()=>Verify(old)),"schema guard: old database without optional drawing table remains acceptable");

        var variants=new (string Name,string Ddl)[]{
            ("partial-columns","CREATE TABLE bd_local_drawing_v1(foo TEXT PRIMARY KEY)"),
            ("missing-part-reference",ddl.Replace(" REFERENCES parts(id)","",StringComparison.Ordinal)),
            ("unexpected-view","CREATE VIEW bd_local_drawing_v1 AS SELECT 'synthetic' AS part_id"),
            ("wrong-primary-type",ddl.Replace("part_id TEXT PRIMARY KEY","part_id INTEGER PRIMARY KEY",StringComparison.Ordinal))
        };
        foreach(var (name,create) in variants){
            string path=Fresh(name,create),digest=Hash(path);
            check(Refused(()=>Verify(path)),"schema guard: "+name+" fails read-only compatibility verification");
            bool rejected=Refused(()=>{_ = New(database,path);});
            check(rejected&&Hash(path)==digest&&Directory.GetFiles(Path.GetDirectoryName(path)!,"pre-embedded-migration-*.sqlite").Length==0,
                "schema guard: "+name+" startup is rejected before mutation or backup");
        }
    }
}
