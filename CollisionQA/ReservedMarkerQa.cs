using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

// Actual loaded-product classifier only, against fresh generated marker-only files.
// No company endpoint, role/account, application operation, or existing database.
internal static class ReservedMarkerQa {
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static object? Call(Type type,object? target,string name,params object?[] args){
        try{return type.GetMethod(name,All)!.Invoke(target,args);}
        catch(TargetInvocationException e)when(e.InnerException!=null){System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();throw;}
    }
    static string Sha(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
    internal static void Run(Assembly product,string isolatedRoot,Action<bool,string> check){
        if(!Path.IsPathFullyQualified(isolatedRoot)||!Directory.Exists(isolatedRoot)||File.Exists(isolatedRoot))throw new IOException("A fresh, isolated existing QA root is required.");
        string root=Path.Combine(isolatedRoot,"reserved-marker-generated");
        if(Directory.Exists(root)||File.Exists(root))throw new IOException("Reserved marker fixture must be fresh.");
        Directory.CreateDirectory(root);
        var dbType=product.GetType("Db",true)!;var access=product.GetType("StorageAccess",true)!;
        IDisposable Open(string path,bool readOnly,bool create)=> (IDisposable)Activator.CreateInstance(dbType,All,null,[path,readOnly,create],null)!;
        foreach(var (name,sql,protect) in new (string,string[],bool)[]{
            ("ordinary unrelated table",["CREATE TABLE qa_unrelated(id INTEGER)"],false),
            ("canonical marker",["CREATE TABLE bd_company_v1(id INTEGER PRIMARY KEY,version INTEGER)","INSERT INTO bd_company_v1 VALUES(1,1)"],true),
            ("uppercase marker",["CREATE TABLE BD_COMPANY_V1(id INTEGER PRIMARY KEY,version INTEGER)","INSERT INTO BD_COMPANY_V1 VALUES(1,1)"],true),
            ("mixed-case marker",["CREATE TABLE Bd_CoMpAnY_V1(id INTEGER PRIMARY KEY,version INTEGER)","INSERT INTO Bd_CoMpAnY_V1 VALUES(1,1)"],true),
            ("empty reserved marker",["CREATE TABLE BD_company_V1(id INTEGER PRIMARY KEY,version INTEGER)"],true),
            ("reserved marker with unrelated columns",["CREATE TABLE BD_company_v1(qa_fictional INTEGER)"],true),
            ("ordinary similar table",["CREATE TABLE bd_company_v10(id INTEGER)"],false),
            ("ordinary same-name view",["CREATE TABLE qa_unrelated(id INTEGER)","CREATE VIEW bd_company_v1 AS SELECT id FROM qa_unrelated"],false)
        }){
            string path=Path.Combine(root,name.Replace(' ','-')+".sqlite");
            if(File.Exists(path)||Directory.Exists(path))throw new IOException("Reserved marker fixture must be fresh.");
            using(var db=Open(path,false,true))foreach(string statement in sql)Call(dbType,db,"Exec",statement,Array.Empty<object>());
            string before=Sha(path);bool found,denied=false,contract=true;
            using(var db=Open(path,true,false)){
                found=(bool)Call(access,null,"IsCompany",db)!;
                try{
                    var actor=Call(access,null,"Local",db);
                    contract=actor!=null&&actor.GetType().GetProperty("Account",All)!.GetValue(actor)==null&&Equals(actor.GetType().GetProperty("CanCreate",All)!.GetValue(actor),true);
                }catch(InvalidOperationException e){denied=true;contract=e.Message=="Company database cannot be opened by local desktop mode.";}
            }
            check(found==protect&&denied==protect&&contract&&Sha(path)==before,"reserved marker: "+name+" (exact classifier and unchanged fixture bytes)");
        }
    }
}
