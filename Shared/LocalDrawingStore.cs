internal static class LocalDrawingStore {
 // Optional local metadata only; never included in the company initialization or transport routes.
 internal const string SchemaSql="CREATE TABLE IF NOT EXISTS bd_local_drawing_v1 (part_id TEXT PRIMARY KEY REFERENCES parts(id),link_token TEXT NOT NULL CHECK(length(link_token)=32),row_version INTEGER NOT NULL CHECK(row_version>=1),path TEXT NOT NULL CHECK(length(path) BETWEEN 4 AND 1024),kind TEXT NOT NULL CHECK(kind IN ('pdf','png','jpeg','cad','step','drawing2d')),sha256 TEXT NOT NULL CHECK(length(sha256)=64),bytes INTEGER NOT NULL CHECK(bytes BETWEEN 1 AND 268435456),linked_at TEXT NOT NULL)";
 internal const string ReadSql="SELECT p.version,EXISTS(SELECT 1 FROM bom_revision_links b WHERE b.parent_id=p.project_id),l.link_token,l.row_version,l.path,l.kind,l.sha256,l.bytes,l.linked_at FROM parts p LEFT JOIN bd_local_drawing_v1 l ON l.part_id=p.id WHERE p.project_id=? AND p.id=?";
 internal const string SetSql="INSERT INTO bd_local_drawing_v1(part_id,link_token,row_version,path,kind,sha256,bytes,linked_at) SELECT p.id,?,p.version,?,?,?,?,? FROM parts p WHERE p.project_id=? AND p.id=? AND p.version=? AND NOT EXISTS(SELECT 1 FROM bom_revision_links b WHERE b.parent_id=p.project_id) AND COALESCE((SELECT l.link_token FROM bd_local_drawing_v1 l WHERE l.part_id=p.id),'')=? ON CONFLICT(part_id) DO UPDATE SET link_token=excluded.link_token,row_version=excluded.row_version,path=excluded.path,kind=excluded.kind,sha256=excluded.sha256,bytes=excluded.bytes,linked_at=excluded.linked_at";
 internal const string DeleteSql="DELETE FROM bd_local_drawing_v1 WHERE part_id=? AND link_token=? AND EXISTS(SELECT 1 FROM parts p WHERE p.id=bd_local_drawing_v1.part_id AND p.project_id=? AND p.version=? AND NOT EXISTS(SELECT 1 FROM bom_revision_links b WHERE b.parent_id=p.project_id))";
 internal static void Init(Db db){StorageAccess.Local(db);db.Exec(SchemaSql);}
 internal static LocalDrawingState? Read(string file,string project,string part){
  EmbeddedDatabase.CheckPath(file);using var db=new Db(file,true,false);StorageAccess.Local(db);
  return db.Query(ReadSql,r=>new LocalDrawingState(r.Integer(0),r.Integer(1)!=0,r.Text(2)==""?null:new LocalDrawingLink(r.Text(2),r.Integer(3),new LocalDrawingFile(r.Text(4),r.Text(5),r.Text(6),r.Integer(7)),r.Text(8))),project,part).SingleOrDefault();
 }
 internal static bool Attach(string file,string project,string part,long expectedRowVersion,string expectedToken,LocalDrawingFile meta){
  if(expectedRowVersion<1||!LocalDrawingPolicy.ValidExpectedToken(expectedToken)||!LocalDrawingPolicy.ValidMeta(meta))return false;
  EmbeddedDatabase.CheckPath(file);using var db=new Db(file,false,false);StorageAccess.Local(db);
  bool ok=false;db.Transaction(()=>{ok=db.Exec(SetSql,Guid.NewGuid().ToString("N"),meta.Path,meta.Kind,meta.Sha256,meta.Bytes,DateTime.UtcNow.ToString("O"),project,part,expectedRowVersion,expectedToken)==1;});return ok;
 }
 internal static bool Unlink(string file,string project,string part,long expectedRowVersion,string expectedToken){
  if(expectedRowVersion<1||!LocalDrawingPolicy.ValidToken(expectedToken))return false;
  EmbeddedDatabase.CheckPath(file);using var db=new Db(file,false,false);StorageAccess.Local(db);
  bool ok=false;db.Transaction(()=>{ok=db.Exec(DeleteSql,part,expectedToken,project,expectedRowVersion)==1;});return ok;
 }
}
