using CertDesk;using Microsoft.VisualBasic.FileIO;
internal static class BomImportCore{
 internal sealed record ExistingName(string Id,string Name,string Created);
 internal sealed record ImportResult(Project? Created,ExistingName[] Conflicts,bool More);
 static string Now()=>DateTime.UtcNow.ToString("O");
 internal static StoreResult<ImportResult> ImportTry(string file,Func<Db,StorageActor?> resolve,Import input,bool requireNewName){
    var name=(input.Name??"").Trim();
    if(name.Length is <1 or >BomImportLimits.MaxProjectNameChars || string.IsNullOrEmpty(input.Bom) || input.Bom.Contains('\0'))
        return new(400,null,"장비 이름과 BOM을 확인하세요.");
    if(input.Bom.Length > BomImportLimits.MaxTextChars)
        return new(400,null,$"BOM 텍스트는 최대 {BomImportLimits.Format(BomImportLimits.MaxTextChars)}자입니다.");
    List<BomRow> rows;
    try{rows=BomQuantities.Read(input.Bom);}
    catch(Exception ex) when(ex is FormatException or MalformedLineException){return new(400,null,ex is FormatException?ex.Message:"CSV 줄의 따옴표 또는 열 구분을 확인하세요.");}
    List<ExistingName>? conflicts=null;int denied=0;
    var id=Guid.NewGuid().ToString("N");
    using var db=new Db(file,false,false);
    db.Transaction(()=>{
        var user=resolve(db);if(user==null){denied=401;return;}if(!user.CanCreate){denied=403;return;}
        if(requireNewName){
          var sql="SELECT p.id,p.name,p.created FROM projects p WHERE p.name=? COLLATE BINARY";object[] sqlArgs=[name];
          if(user.Account!=null){sql+=" AND EXISTS(SELECT 1 FROM bd_grants g WHERE g.account=? AND g.family=COALESCE((SELECT b.family_id FROM bom_revision_links b WHERE b.project_id=p.id),p.id))";sqlArgs=[name,user.Account];}
          var found=db.Query(sql+" ORDER BY p.rowid DESC LIMIT 31",r=>new ExistingName(r.Text(0),r.Text(1),r.Text(2)),sqlArgs);
          if(found.Count>0){conflicts=found;return;}
        }
        db.Exec("INSERT INTO projects VALUES (?, ?, ?)",id,name,Now());
        if(user.Account!=null){db.Exec("INSERT INTO bd_grants VALUES(?,?,?)",user.Account,id,"editor");StorageAccess.Audit(db,user.Account,"import",id);}
        foreach(var row in rows)
        {
           var p=row.Part;
           var partId=Guid.NewGuid().ToString("N");
           db.Exec("INSERT INTO parts(id,project_id,number,name,vendor,model,kind,revision,drawing) VALUES(?,?,?,?,?,?,?,?,?)",
                partId,id,p.Number,p.Name,p.Vendor,p.Model,p.Kind,p.Revision,p.Drawing);
           if(row.Quantity is { } quantity) BomQuantities.Store(db,partId,quantity);
        }
        db.Exec("INSERT INTO history(project_id,part_id,version,event,at) VALUES(?,?,?,?,?)",id,"",1,"BOM 가져오기",Now());
    });
    if(denied!=0)return new(denied,null);
    if(conflicts is {Count:>0})return new(409,new ImportResult(null,conflicts.Take(30).ToArray(),conflicts.Count>30));
    return new(201,new ImportResult(new Project(id,name),[],false));
 }
}
