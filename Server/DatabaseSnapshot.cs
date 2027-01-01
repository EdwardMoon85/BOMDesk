using System.IO;
internal static class DatabaseSnapshot{

 internal static void RequireCompatible(Db db){
  // Compare only the columns and relationships used by shipped features; future additive columns/tables are allowed.
  void Table(string name,string primary,string primaryType,params string[] columns){
   var kind=db.Query("SELECT type FROM sqlite_schema WHERE name=? COLLATE NOCASE",r=>r.Text(0),name);
   if(kind.Count!=1||kind[0]!="table")throw Wrong();
   var rows=db.Query("SELECT name,type,pk FROM pragma_table_info(?)",r=>(name:r.Text(0),type:r.Text(1),pk:r.Integer(2)),name);
   bool TypesEqual(string l,string r)=>string.Equals(l.Trim(),r,StringComparison.OrdinalIgnoreCase);
   if(rows.Count(r=>r.pk!=0)!=1||!rows.Any(r=>r.pk==1&&TypesEqual(r.name,primary)&&TypesEqual(r.type,primaryType)))throw Wrong();
   foreach(var required in columns)if(!rows.Any(r=>TypesEqual(r.name,required)))throw Wrong();
  }
  static InvalidOperationException Wrong()=>new("CERTDESK_DB_SCHEMA_MISMATCH: CertDesk 부품·이력 DB 형식이 아닙니다. 기존 파일을 그대로 두고 올바른 백업이나 새 파일 이름을 선택하세요.");
  // The pre-BOMDesk review DB may have neither additive table. If present, validate both before accepting a restore.
  var bd=db.Query("SELECT name FROM sqlite_schema WHERE type='table' AND name IN ('bom_revision_links','bom_source_drawing')",r=>r.Text(0));if(bd.Count!=0){if(bd.Count!=2)throw Wrong();Table("bom_revision_links","project_id","TEXT","family_id","parent_id","rev","reason","at");Table("bom_source_drawing","part_id","TEXT","drawing");Ref("bom_source_drawing","part_id","parts","id");Ref("bom_revision_links","project_id","projects","id");Ref("bom_revision_links","parent_id","projects","id");}
  Table("projects","id","TEXT","name","created");
  Table("parts","id","TEXT","project_id","number","name","vendor","model","kind","revision","evidence","drawing","state","version");
  Table("history","id","INTEGER","project_id","part_id","version","event","at");
  void Ref(string table,string from,string target,string to){
   if(!db.Query("SELECT [table],[from],[to] FROM pragma_foreign_key_list(?)",r=>(r.Text(0),r.Text(1),r.Text(2)),table).Any(x=>string.Equals(x.Item1,target,StringComparison.OrdinalIgnoreCase)&&string.Equals(x.Item2,from,StringComparison.OrdinalIgnoreCase)&&string.Equals(x.Item3,to,StringComparison.OrdinalIgnoreCase)))throw Wrong();
  }
  Ref("parts","project_id","projects","id");
  if(db.Query("SELECT 1 FROM sqlite_schema WHERE name='bom_quantities' COLLATE NOCASE",r=>r.Integer(0)).Count!=0){
   Table("bom_quantities","part_id","TEXT","record_number","quantity","unit","issue");Ref("bom_quantities","part_id","parts","id");
  }
  // A genuine pre-drawing database has no such table and may be upgraded. If present, it must be compatible.
  if(db.Query("SELECT 1 FROM sqlite_schema WHERE name='bd_local_drawing_v1' COLLATE NOCASE",r=>r.Integer(0)).Count!=0){
   Table("bd_local_drawing_v1","part_id","TEXT","link_token","row_version","path","kind","sha256","bytes","linked_at");Ref("bd_local_drawing_v1","part_id","parts","id");
  }
 }
 internal static void InitializeLocal(string path,Action<Db> ensure){
  if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\")||path.StartsWith("//"))throw new ArgumentException("Use an absolute local database file.");
  var dir=Path.GetDirectoryName(path)??throw new ArgumentException("Choose an absolute local database filename.");
  if(Directory.Exists(path))throw new IOException("CERTDESK_DB_PATH_IS_DIRECTORY: DB 파일 경로를 선택하세요.");
  if(File.Exists(path)){
   // No CREATE and no migrations before the existing DB has been identified.
   using(var prior=new Db(path,true))RequireCompatible(prior);
   using var db=new Db(path,false,false);db.Transaction(()=>{RequireCompatible(db);ensure(db);});return;
  }
  Directory.CreateDirectory(dir);var tmp=Path.Combine(dir,".certdesk-init-"+Guid.NewGuid().ToString("N")+".tmp");bool ours=false;
  try{
   using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){ours=true;}
   using(var db=new Db(tmp)){db.Transaction(()=>{ensure(db);RequireCompatible(db);});}
   // Never replace a DB created by a different first-run process after the initial presence check.
   File.Move(tmp,path,false);ours=false;
  }finally{if(ours)File.Delete(tmp);}
 }

 internal static void Verify(string path){
 if(!File.Exists(path))throw new IOException("Database file not found.");using var db=new Db(path,true);
 RequireCompatible(db);
 if(!db.Query("PRAGMA quick_check",r=>r.Text(0)).SequenceEqual(["ok"])||db.Query("PRAGMA foreign_key_check",r=>r.Integer(0)).Count!=0||db.Query("SELECT name FROM sqlite_schema WHERE type='table' AND name IN ('projects','parts','history')",r=>r.Text(0)).Count!=3)throw new InvalidOperationException("Database integrity or schema check failed.");}
 internal static void Write(string database,string target,Action<Db>? guard=null){if(!File.Exists(database))throw new IOException("The source database does not exist.");if(File.Exists(target)||Directory.Exists(target))throw new IOException("The backup destination already exists.");var dir=Path.GetDirectoryName(target)!;if(!Directory.Exists(dir))throw new DirectoryNotFoundException("Create the local backup folder first.");var temp=Path.Combine(dir,".certdesk-"+Guid.NewGuid().ToString("N")+".tmp");try{using(var db=new Db(database,true)){RequireCompatible(db);guard?.Invoke(db);db.Exec("VACUUM INTO ?",temp);}Verify(temp);File.Move(temp,target);}finally{if(File.Exists(temp))File.Delete(temp);}}}