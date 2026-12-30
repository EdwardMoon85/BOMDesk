internal static class PartEvidenceCore{
 const string QueryPart="SELECT id,number,name,vendor,model,kind,revision,evidence,drawing,state,version FROM parts";
 static string Now()=>DateTime.UtcNow.ToString("O");
 static Part ReadPart(Db.Statement r)=>new(r.Text(0),r.Text(1),r.Text(2),r.Text(3),r.Text(4),r.Text(5),r.Text(6),r.Text(7),r.Text(8),r.Text(9),r.Integer(10));
 internal static StoreResult<Part> Read(string file,string project,string part)=>StorageAccess.Read(file,StorageAccess.Local,(db,u)=>{var row=db.Query(QueryPart+" WHERE project_id=? AND id=?",ReadPart,project,part).SingleOrDefault();return new StoreResult<Part>(row==null?404:200,row);});
 internal static StoreResult<Part> Save(string file,string projectId,string partId,Update input){
    var evidence=(input.Evidence??"").Trim();var drawing=(input.Drawing??"").Trim();var state=(input.State??"").Trim();
    if(input.Version<1||evidence.Length>1000||drawing.Length>1000||evidence.Contains('\0')||drawing.Contains('\0')||
       state is not ("미확인" or "검토 필요" or "근거 확인" or "공급사 요청")||
       (state=="근거 확인"&&evidence.Length==0))
        return new(400,null,"근거 확인을 선택하려면 출처를 기록하세요. 입력값도 확인해 주세요.");
    using var db=new Db(file,false,false);StorageAccess.Local(db);
    Part? result=null; int code=404;
    db.Transaction(()=>{
       if(db.Query("SELECT 1 FROM bom_revision_links WHERE parent_id=?",r=>r.Integer(0),projectId).Count!=0){code=409;return;}
       db.Exec("INSERT OR IGNORE INTO bom_source_drawing(part_id,drawing) SELECT id,drawing FROM parts WHERE project_id=? AND id=?",projectId,partId);
       if(db.Exec("UPDATE parts SET evidence=?, drawing=?, state=?, version=version+1 WHERE project_id=? AND id=? AND version=?",
           evidence,drawing,state,projectId,partId,input.Version)==1){
           result=db.Query(QueryPart+" WHERE project_id=? AND id=?",ReadPart,projectId,partId).Single();
           db.Exec("INSERT INTO history(project_id,part_id,version,event,at) VALUES(?,?,?,?,?)",projectId,partId,result.Version,"근거·도면 확인 변경",Now());
           code=200;
       } else if(db.Query("SELECT 1 FROM parts WHERE project_id=? AND id=?",r=>r.Integer(0),projectId,partId).Count>0)code=409;
    });
    return code==200?new(200,result):code==409?new(409,null,"다른 화면에서 먼저 변경했습니다. 다시 확인하세요."):new(404,null,"부품을 찾을 수 없습니다.");
 }
}
