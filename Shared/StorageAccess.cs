internal sealed record StorageActor(string? Account,bool CanCreate);
internal sealed record StoreResult<T>(int Status,T? Value,string? Error=null){internal string? ErrorCode{get;init;}}
internal static class StorageErrors{internal const string RawSourceMismatch="BOM_SOURCE_RAW_MISMATCH";}
internal static class StorageAccess{
 internal static bool IsCompany(Db db)=>db.Query("SELECT 1 FROM sqlite_schema WHERE type='table' AND name COLLATE NOCASE='bd_company_v1'",r=>r.Integer(0)).Count!=0;
 internal static StorageActor? Local(Db db){if(IsCompany(db))throw new InvalidOperationException("Company database cannot be opened by local desktop mode.");return new(null,true);}
 internal static string? Family(Db db,string id)=>db.Query("SELECT COALESCE(b.family_id,p.id) FROM projects p LEFT JOIN bom_revision_links b ON p.id=b.project_id WHERE p.id=?",r=>r.Text(0),id).SingleOrDefault();
 internal static string? Role(Db db,string account,string family)=>db.Query("SELECT role FROM bd_grants WHERE account=? AND family=?",r=>r.Text(0),account,family).SingleOrDefault();
 internal static void Audit(Db db,string actor,string action,string family)=>db.Exec("INSERT INTO bd_audit(at,actor,action,family) VALUES(?,?,?,?)",DateTime.UtcNow.ToString("O"),actor,action,family);
 internal static StoreResult<T> Read<T>(string file,Func<Db,StorageActor?> auth,Func<Db,StorageActor,StoreResult<T>> body){
  using var db=new Db(file,false,false);db.Exec("BEGIN");try{var user=auth(db);var result=user==null?new StoreResult<T>(401,default):body(db,user);db.Exec("COMMIT");return result;}catch{try{db.Exec("ROLLBACK");}catch(InvalidOperationException){}throw;}
 }
}
