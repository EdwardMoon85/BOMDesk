using CertDesk;using Microsoft.VisualBasic.FileIO;
internal static class BomImportCore{
 internal sealed record ExistingName(string Id,string Name,string Created);
 internal sealed record ImportResult(Project? Created,ExistingName[] Conflicts,bool More);
 internal sealed record NavigationExisting(ExistingName Project,string Family,int Revision,bool Verified);
 internal sealed record NavigationImportResult(Project? Created,NavigationExisting[] Conflicts,bool More);
 sealed record OfferedRow(long RowId,ExistingName Project,string Family,int Revision);
 // Bind the proof to the actual returned row, not a global decoded-ID search. The original
 // conflict query already requires rowid for ordering; this adds no new history/current schema assumption.
 // Proof stays internal to the local originating 409, and does not drop or create any conflict row.
 static NavigationExisting[] VerifyOfferedRows(Db db,OfferedRow[] rows){
    var values=string.Join(",",rows.Select(_=>"(?,?,?,?)"));
    var args=new List<object>(rows.Length*4);
    foreach(var row in rows)args.AddRange(new object[]{row.RowId,row.Project.Id,row.Family,row.Revision});
    var valid=db.Query("WITH expected(row_id,id,family,rev) AS (VALUES "+values+") SELECT e.row_id FROM expected e JOIN projects p ON p.rowid=e.row_id LEFT JOIN bom_revision_links b ON b.project_id=p.id "+
        "WHERE CAST(p.id AS BLOB)=CAST(e.id AS BLOB) AND CAST(COALESCE(b.family_id,p.id) AS BLOB)=CAST(e.family AS BLOB) AND COALESCE(b.rev,1)=e.rev",r=>r.Integer(0),args.ToArray()).ToHashSet();
    var unique=rows.GroupBy(x=>x.Project).Where(g=>g.Count()==1).Select(g=>g.Key).ToHashSet();
    return rows.Select(x=>new NavigationExisting(x.Project,x.Family,x.Revision,valid.Contains(x.RowId)&&unique.Contains(x.Project))).ToArray();
 }
 static string Now()=>DateTime.UtcNow.ToString("O");
 internal static StoreResult<ImportResult> ImportTry(string file,Func<Db,StorageActor?> resolve,Import input,bool requireNewName)=>ImportTryCore(file,resolve,input,requireNewName,null);
 internal static StoreResult<NavigationImportResult> ImportTryForNavigation(string file,Func<Db,StorageActor?> resolve,Import input,bool requireNewName){
    NavigationExisting[] verified=[];
    var r=ImportTryCore(file,resolve,input,requireNewName,rows=>verified=rows);
    return new StoreResult<NavigationImportResult>(r.Status,r.Value==null?null:new NavigationImportResult(r.Value.Created,verified,r.Value.More),r.Error){ErrorCode=r.ErrorCode};
 }
 static StoreResult<ImportResult> ImportTryCore(string file,Func<Db,StorageActor?> resolve,Import input,bool requireNewName,Action<NavigationExisting[]>? proof){
    var name=(input.Name??"").Trim();
    if(name.Length is <1 or >BomImportLimits.MaxProjectNameChars || name.Contains('\0') || string.IsNullOrEmpty(input.Bom) || input.Bom.Contains('\0'))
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
          var sql="SELECT p.id,p.name,p.created"+(proof==null?"":",p.rowid,COALESCE((SELECT b.family_id FROM bom_revision_links b WHERE b.project_id=p.id),p.id),COALESCE((SELECT b.rev FROM bom_revision_links b WHERE b.project_id=p.id),1)")+" FROM projects p WHERE p.name=? COLLATE BINARY";object[] sqlArgs=[name];
          if(user.Account!=null){sql+=" AND EXISTS(SELECT 1 FROM bd_grants g WHERE g.account=? AND g.family=COALESCE((SELECT b.family_id FROM bom_revision_links b WHERE b.project_id=p.id),p.id))";sqlArgs=[name,user.Account];}
          if(proof==null){
            var found=db.Query(sql+" ORDER BY p.rowid DESC LIMIT 31",r=>new ExistingName(r.Text(0),r.Text(1),r.Text(2)),sqlArgs);
            if(found.Count>0){conflicts=found;return;}
          }else{
            var found=db.Query(sql+" ORDER BY p.rowid DESC LIMIT 31",r=>new OfferedRow(r.Integer(3),new ExistingName(r.Text(0),r.Text(1),r.Text(2)),r.Text(4),(int)r.Integer(5)),sqlArgs);
            if(found.Count>0){conflicts=found.Select(x=>x.Project).ToList();proof(VerifyOfferedRows(db,found.Take(30).ToArray()));return;}
          }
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
