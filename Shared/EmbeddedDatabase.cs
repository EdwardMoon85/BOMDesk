using System.IO;
internal sealed class EmbeddedDatabase{
 internal string FilePath{get;}
 internal static string DefaultPath()=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BOMDesk","data","bom.sqlite");
 internal static string CheckPath(string input){if(!Path.IsPathFullyQualified(input)||input.StartsWith(@"\\")||input.StartsWith("//"))throw new IOException("Use an absolute local SQLite file.");var full=Path.GetFullPath(input);var root=Path.GetPathRoot(full);if(string.IsNullOrEmpty(root)||new DriveInfo(root).DriveType!=DriveType.Fixed)throw new IOException("Use a fixed local drive, not a shared network folder.");
  if(Path.GetExtension(full) is not (".sqlite" or ".db")&&!Path.GetExtension(full).Equals(".SQLite",StringComparison.OrdinalIgnoreCase)&&!Path.GetExtension(full).Equals(".DB",StringComparison.OrdinalIgnoreCase))throw new IOException("Use a SQLite database file.");
  for(string? x=full;x!=null;x=Path.GetDirectoryName(x))if((File.Exists(x)||Directory.Exists(x))&&(File.GetAttributes(x)&FileAttributes.ReparsePoint)!=0)throw new IOException("Database paths must not use a reparse point.");
  return full;}
 static void VerifyLocal(string path){using(var db=new Db(path,true,false)){StorageAccess.Local(db);}DatabaseSnapshot.Verify(path);}
 internal EmbeddedDatabase(string path){FilePath=CheckPath(path);
  // Reject a company/foreign file read-only before creating even a local init-lock beside it.
  if(File.Exists(FilePath)){using var prior=new Db(FilePath,true,false);StorageAccess.Local(prior);DatabaseSnapshot.RequireCompatible(prior);}
  var parent=Path.GetDirectoryName(FilePath)!;Directory.CreateDirectory(parent);CheckPath(FilePath);
  // A short initialization lock allows later independent app processes to use the same SQLite transactions.
  string init=FilePath+".init.lock";FileStream? held=null;var until=DateTime.UtcNow.AddSeconds(8);while(held==null){try{if(File.Exists(init)&&(File.GetAttributes(init)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unsafe initialization marker.");held=new FileStream(init,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}catch(IOException)when(DateTime.UtcNow<until){Thread.Sleep(80);}}
  using(held){bool migration=true;if(File.Exists(FilePath)){using(var db=new Db(FilePath,true,false)){DatabaseSnapshot.RequireCompatible(db);StorageAccess.Local(db);migration=db.Query("SELECT name FROM sqlite_schema WHERE type='table' AND name COLLATE NOCASE IN('bom_revision_links','bom_source_drawing','bom_quantities','bd_local_drawing_v1')",r=>r.Text(0)).Count!=4;}
    if(migration){var before=Path.Combine(parent,"pre-embedded-migration-"+Guid.NewGuid().ToString("N")+".sqlite");DatabaseSnapshot.Write(FilePath,before,db=>{StorageAccess.Local(db);});VerifyLocal(before);}
   }
   if(migration)DatabaseSnapshot.InitializeLocal(FilePath,db=>{StorageAccess.Local(db);LocalSchema.Init(db);LocalDrawingStore.Init(db);});
   VerifyLocal(FilePath);
  }
 }
 internal void Backup(string destination){var dst=CheckPath(destination);CheckPath(FilePath);using(var db=new Db(FilePath,true,false)){StorageAccess.Local(db);}DatabaseSnapshot.Write(FilePath,dst,db=>{StorageAccess.Local(db);});VerifyLocal(dst);}
 internal static string RestoreCopy(string source,string destination){string a=CheckPath(source),b=CheckPath(destination);VerifyLocal(a);DatabaseSnapshot.Write(a,b,db=>{StorageAccess.Local(db);});VerifyLocal(b);return b;}
 internal static void Check(string path)=>VerifyLocal(CheckPath(path));
}
