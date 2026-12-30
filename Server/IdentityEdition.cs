using System.IO;
// Storage adapter in the detached candidate only. The native server's row CAS version is not an approval identity.
internal static class IdentityEdition{
 internal static void Install(string path){using var d=new Db(path);d.Transaction(()=>{
 d.Exec("CREATE TABLE IF NOT EXISTS qa_identity_edition(project TEXT NOT NULL,part TEXT NOT NULL,edition INTEGER NOT NULL,PRIMARY KEY(project,part))");
 d.Exec("INSERT OR IGNORE INTO qa_identity_edition(project,part,edition) SELECT project_id,id,version FROM parts");
 d.Exec("CREATE TRIGGER IF NOT EXISTS qa_identity_add AFTER INSERT ON parts BEGIN INSERT INTO qa_identity_edition(project,part,edition) VALUES(NEW.project_id,NEW.id,NEW.version); END");
 d.Exec("CREATE TRIGGER IF NOT EXISTS qa_identity_bump BEFORE UPDATE OF vendor,model ON parts WHEN (NEW.vendor<>OLD.vendor OR NEW.model<>OLD.model) AND NEW.version<=OLD.version BEGIN SELECT RAISE(ABORT,'Identity change requires a new row revision'); END");
 d.Exec("CREATE TRIGGER IF NOT EXISTS qa_identity_record AFTER UPDATE OF vendor,model ON parts WHEN NEW.vendor<>OLD.vendor OR NEW.model<>OLD.model BEGIN UPDATE qa_identity_edition SET edition=NEW.version WHERE project=NEW.project_id AND part=NEW.id; END");
 });}
 internal static long Read(string path,string project,string partId,long rowVersion,string vendor,string model){using var d=new Db(path,true);return d.Query("SELECT e.edition FROM qa_identity_edition e JOIN parts p ON p.id=e.part AND p.project_id=e.project WHERE e.project=? AND e.part=? AND p.version=? AND p.vendor=? AND p.model=?",r=>r.Integer(0),project,partId,rowVersion,vendor,model).SingleOrDefault();}
}