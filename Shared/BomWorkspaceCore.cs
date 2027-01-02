using CertDesk;using System.Globalization;using System.Text.RegularExpressions;
// Pure SQLite domain. Both the in-process Windows client and the optional HTTP service compile this same source.
internal static class BomWorkspaceCore{
 internal sealed record Fields(string Number,string Name,string Vendor,string Model,string Kind,string Revision,string Drawing,string Quantity,string Unit);
 internal sealed record Row(string Id,string Number,string Name,string Vendor,string Model,string Kind,string Revision,string Drawing,string Quantity,string Unit,string QuantityIssue,long Version);
 internal sealed record Hist(string Id,string Name,int Revision,string Parent,string Reason,string At);
 internal sealed record Snapshot(string Id,string Name,string Family,int Revision,long Stamp,bool Archived,Hist[] History,Row[] Rows){public bool CanEdit{get;init;}=true;}
 internal sealed record DraftRow(string? Id,long ExpectedVersion,Fields? Fields);
 internal sealed record Commit(long ExpectedStamp,string? Reason,DraftRow[]? Rows);
 internal sealed record One(string? TargetId,long ExpectedVersion,long ExpectedStamp,Fields? Fields,string? Reason);
 internal sealed record Catalog(string Number,string Name,string Vendor,string Model,string Kind,string Revision,string Drawing);
 internal sealed record RevisionCreated(string Id,string Name,int Revision);
 internal sealed record ProjectEntry(string Id,string Name,int Revision,int RowCount);
 internal sealed record NavigationProject(ProjectEntry Project,bool Verified);
 internal sealed record NavigationSnapshot(Snapshot Snapshot,bool[] VerifiedHistory);
 internal abstract record NavigationOrigin(string Id);
 internal sealed record ExactNavigationOrigin(string ProjectId):NavigationOrigin(ProjectId);
 internal sealed record CurrentNavigationOrigin(ProjectEntry Entry):NavigationOrigin(Entry.Id);
 internal sealed record SampleNavigationOrigin(ProjectEntry Entry,string Name):NavigationOrigin(Entry.Id);
 internal sealed record HistoryNavigationOrigin(string Family,Hist Entry):NavigationOrigin(Entry.Id);
 internal sealed record KnownNavigationOrigin(string ProjectId,string Family,int Revision):NavigationOrigin(ProjectId);
 internal sealed record ImportNavigationOrigin(BomImportCore.ExistingName Entry,string Family,int Revision):NavigationOrigin(Entry.Id);
 internal sealed record AccessEntry(bool CanEdit,bool Archived);
 internal static void Init(Db db){db.Exec("CREATE TABLE IF NOT EXISTS bom_revision_links(project_id TEXT PRIMARY KEY REFERENCES projects(id),family_id TEXT NOT NULL REFERENCES projects(id),parent_id TEXT NOT NULL UNIQUE REFERENCES projects(id),rev INTEGER NOT NULL,reason TEXT NOT NULL,at TEXT NOT NULL, UNIQUE(family_id,rev))");db.Exec("CREATE TABLE IF NOT EXISTS bom_source_drawing(part_id TEXT PRIMARY KEY REFERENCES parts(id),drawing TEXT NOT NULL)");db.Exec("INSERT OR IGNORE INTO bom_source_drawing(part_id,drawing) SELECT id,drawing FROM parts");}
 static string Time()=>DateTime.UtcNow.ToString("O");
 // The same exact seven-field persisted projection is used for copied rows, saved output and catalog reuse.
 const string CatalogProjection="p.number,p.name,p.vendor,p.model,p.kind,p.revision,COALESCE(src.drawing,p.drawing)";
 const string CatalogRawEquals="CAST(p.number AS BLOB)=CAST(e.f0 AS BLOB) AND CAST(p.name AS BLOB)=CAST(e.f1 AS BLOB) AND "+
  "CAST(p.vendor AS BLOB)=CAST(e.f2 AS BLOB) AND CAST(p.model AS BLOB)=CAST(e.f3 AS BLOB) AND "+
  "CAST(p.kind AS BLOB)=CAST(e.f4 AS BLOB) AND CAST(p.revision AS BLOB)=CAST(e.f5 AS BLOB) AND "+
  "CAST(COALESCE(src.drawing,p.drawing) AS BLOB)=CAST(e.f6 AS BLOB)";
 const string Columns="p.id,"+CatalogProjection+",COALESCE(q.quantity,''),COALESCE(q.unit,''),COALESCE(q.issue,''),p.version";
 static Row Read(Db.Statement r)=>new(r.Text(0),r.Text(1),r.Text(2),r.Text(3),r.Text(4),r.Text(5),r.Text(6),r.Text(7),r.Text(8),r.Text(9),r.Text(10),r.Integer(11));
 static Fields AsFields(Row r)=>new(r.Number,r.Name,r.Vendor,r.Model,r.Kind,r.Revision,r.Drawing,r.Quantity,r.Unit);
 static Snapshot? Load(Db db,string id){
  var row=db.Query("SELECT p.name,COALESCE(b.family_id,p.id),COALESCE(b.rev,1),EXISTS(SELECT 1 FROM bom_revision_links successor WHERE successor.parent_id=p.id) FROM projects p LEFT JOIN bom_revision_links b ON b.project_id=p.id WHERE p.id=?",r=>(r.Text(0),r.Text(1),(int)r.Integer(2),r.Integer(3)!=0),id);if(row.Count==0)return null;
  var (name,family,rev,hasSuccessor)=row[0];var hist=db.Query("SELECT "+NavigationHistoryProjection+" FROM projects p LEFT JOIN bom_revision_links b ON b.project_id=p.id WHERE p.id=? OR b.family_id=? ORDER BY COALESCE(b.rev,1)",ReadNavigationHistory,family,family);
  long stamp=db.Query("SELECT COALESCE(MAX(id),0) FROM history WHERE project_id=?",r=>r.Integer(0),id).Single();
  var rows=db.Query("SELECT "+Columns+" FROM parts p LEFT JOIN bom_source_drawing src ON src.part_id=p.id LEFT JOIN bom_quantities q ON q.part_id=p.id WHERE p.project_id=? ORDER BY p.rowid",Read,id);
  // Keep the existing conservative count guard; an actual successor also archives a numbered-gap revision.
  return new(id,name,family,rev,stamp,hasSuccessor||hist.Count>rev,hist.ToArray(),rows.ToArray());
 }
 static bool ValidText(string? v,int len)=>v!=null&&v.Length<=len&&!v.Any(char.IsControl);
 static Fields Normalize(Fields f,Fields? retained,out bool retainedLineBreak){
  retainedLineBreak=false;
  var a=new[]{f.Number,f.Name,f.Vendor,f.Model,f.Kind,f.Revision,f.Drawing,f.Quantity,f.Unit};
  // A stored source field may retain an existing ordinary line break only after exact raw row verification.
  // New or changed text follows the original validation; source identity/version is checked by Save.
  var original=retained==null?null:new[]{retained.Number,retained.Name,retained.Vendor,retained.Model,retained.Kind,retained.Revision,retained.Drawing,retained.Quantity,retained.Unit};
  for(int i=0;i<a.Length;i++){
   var v=a[i];
   bool keep=original!=null&&(i is 0 or 1 or 2 or 3 or 5 or 6)&&v!=null&&String.Equals(v,original[i],StringComparison.Ordinal)&&v.Length<=BomImportLimits.MaxCellChars&&(v.Contains('\r')||v.Contains('\n'))&&!v.Any(c=>char.IsControl(c)&&c is not ('\r' or '\n'));
   if(keep){retainedLineBreak=true;continue;}
   if(!ValidText(v,BomImportLimits.MaxCellChars))throw new ArgumentException("각 값은 1,000자 이하의 텍스트여야 합니다.");
   a[i]=v!.Trim();
  }
  if(String.IsNullOrWhiteSpace(a[0])||String.IsNullOrWhiteSpace(a[1])||a[4] is not("구매품" or "제작품"))throw new ArgumentException("품번·품명 및 구분(구매품/제작품)을 확인하세요.");
  if(a[8].Length>32)throw new ArgumentException("단위는 32자 이하여야 합니다.");
  if(a[7]!=""){if(a[8]==""||!Regex.IsMatch(a[7],@"\A[0-9]{1,18}(?:\.[0-9]{1,6})?\z")||!decimal.TryParse(a[7],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var v))throw new ArgumentException("수량은 0 이상의 수(소수 6자리 이하)이며 단위도 필요합니다.");a[7]=v.ToString("0.######",CultureInfo.InvariantCulture);}
  return new(a[0],a[1],a[2],a[3],a[4],a[5],a[6],a[7],a[8]);
 }
 // Validate only rows that will actually be copied. Compare persisted SQLite BLOB
 // values directly inside the original transaction; don't materialize hex/large
 // malformed strings or change the global zero-terminated Db.Text decoder.
 static bool MatchesRawSourceRows(Db db,string project,Row[] rows,HashSet<string> multiline,bool includeQuantityIssue=true){
  // 13 parameters per row + 2 project parameters, at most 834 per statement.
  // Keep SQLite's exact version predicate for the previous multiline exception;
  // other rows retain the existing decoded source identity/version validation.
  foreach(var batch in rows.Chunk(64)){
   var values=string.Join(",",batch.Select(_=>"(?,?,?,?,?,?,?,?,?,?,?,?,?)"));
   var args=new List<object>(batch.Length*13+2);
   foreach(var row in batch)args.AddRange(new object[]{row.Id,row.Version,multiline.Contains(row.Id)?1:0,row.Number,row.Name,row.Vendor,row.Model,row.Kind,row.Revision,row.Drawing,row.Quantity,row.Unit,row.QuantityIssue});
   args.Add(project);args.Add(project);
   var count=db.Query(
    "WITH expected(row_id,row_version,check_version,f0,f1,f2,f3,f4,f5,f6,f7,f8,f9) AS (VALUES "+values+") "+
    "SELECT COUNT(*) FROM expected e WHERE (SELECT COUNT(*) FROM parts p LEFT JOIN bom_source_drawing src ON src.part_id=p.id LEFT JOIN bom_quantities q ON q.part_id=p.id "+
    "WHERE p.id=e.row_id AND p.project_id=? AND (e.check_version=0 OR p.version=e.row_version) AND CAST(p.id AS BLOB)=CAST(e.row_id AS BLOB) AND CAST(p.project_id AS BLOB)=CAST(? AS BLOB) AND "+
    CatalogRawEquals+" AND "+
    "CAST(COALESCE(q.quantity,'') AS BLOB)=CAST(e.f7 AS BLOB) AND CAST(COALESCE(q.unit,'') AS BLOB)=CAST(e.f8 AS BLOB)"+
    // Saved output uses only the nine Fields; revision copying also retains its exact stored diagnostic.
    (includeQuantityIssue?" AND CAST(COALESCE(q.issue,'') AS BLOB)=CAST(e.f9 AS BLOB)":"")+")=1",r=>r.Integer(0),args.ToArray()).Single();
   if(count!=batch.Length)return false;
  }
  return true;
 }
 static bool MatchesRawProjectName(Db db,string family,string name)=>db.Query(
  "SELECT COUNT(*) FROM projects WHERE id=? AND CAST(id AS BLOB)=CAST(? AS BLOB) AND CAST(name AS BLOB)=CAST(? AS BLOB)",
  r=>r.Integer(0),family,family,name).Single()==1;
 // A saved output uses project identity and the nine fields, not unrelated project title, notes or diagnostic text.
 static bool MatchesRawOutputIdentity(Db db,Snapshot s,Hist own)=>db.Query(
  "SELECT COUNT(*) FROM projects p LEFT JOIN bom_revision_links b ON b.project_id=p.id WHERE p.id=? AND CAST(p.id AS BLOB)=CAST(? AS BLOB) AND CAST(COALESCE(b.family_id,p.id) AS BLOB)=CAST(? AS BLOB) AND COALESCE(b.rev,1)=? AND CAST(COALESCE(b.parent_id,'') AS BLOB)=CAST(? AS BLOB)",
  r=>r.Integer(0),s.Id,s.Id,s.Family,s.Revision,own.Parent).Single()==1;
 static StoreResult<RevisionCreated> Fail(int code,string msg)=>new(code,null,msg);
 internal static StoreResult<RevisionCreated> Save(string file,Func<Db,StorageActor?> resolve,string id,Func<Snapshot,Commit?> make){
  using var db=new Db(file,false,false);StoreResult<RevisionCreated> result=new(404,null);try{db.Transaction(()=>{
   var u=resolve(db);if(u==null){result=new(401,null);return;}
   if(u.Account!=null){var family=StorageAccess.Family(db,id);if(family==null||StorageAccess.Role(db,u.Account,family)!="editor"){result=new(403,null);return;}}
   var s=Load(db,id);if(s==null)return;var q=make(s);if(q==null){result=Fail(409,"선택한 품목 개정이 달라졌습니다. 새로 읽어 주세요.");return;}
   if(s.Archived||s.Stamp!=q.ExpectedStamp){result=Fail(409,"다른 사용자가 먼저 저장했습니다. 현재 초안은 남겨 두었습니다. 최신 BOM을 확인하세요.");return;}
   if(!ValidText(q.Reason,160)||String.IsNullOrWhiteSpace(q.Reason)||q.Rows==null||q.Rows.Length<1||q.Rows.Length>BomImportLimits.MaxRows){result=Fail(400,"변경 사유(1~160자)와 1~10,000행 BOM을 확인하세요.");return;}
   var origin=s.Rows.ToDictionary(x=>x.Id,StringComparer.Ordinal);var used=new HashSet<string>(StringComparer.Ordinal);var multiline=new HashSet<string>(StringComparer.Ordinal);var all=new List<(Row? Source,Fields F)>(q.Rows.Length);long canonical=BomImportLimits.CanonicalHeaderBudget;
   foreach(var item in q.Rows){if(item?.Fields==null){result=Fail(400,"빈 행을 정리하세요.");return;}Row? src=null;
    if(!string.IsNullOrEmpty(item.Id)){if(!used.Add(item.Id)||!origin.TryGetValue(item.Id,out src)||src.Version!=item.ExpectedVersion){result=Fail(409,"행을 다시 확인하세요. 다른 BOM의 행이나 오래된 값은 저장하지 않습니다.");return;}}
    else if(item.ExpectedVersion!=0){result=Fail(400,"신규 행의 버전이 잘못됐습니다.");return;}
    // Preserve pre-existing unavailable/multiline inputs exactly when a row is untouched; edited cells are validated.
    var sourceFields=src==null?null:AsFields(src);bool retainedLineBreak=false;var f=sourceFields!=null&&sourceFields==item.Fields?item.Fields:Normalize(item.Fields,sourceFields,out retainedLineBreak);
    if(retainedLineBreak&&src!=null)multiline.Add(src.Id);
    canonical+=BomImportLimits.CanonicalRowChars(new[]{f.Number,f.Name,f.Vendor,f.Model,f.Kind,f.Revision,f.Drawing,f.Quantity,f.Unit});if(!BomImportLimits.Fits(canonical)){result=Fail(400,"BOM 텍스트 용량 한도를 초과하여 개정을 저장하지 않았습니다.");return;}all.Add((src,f));
   }
   if(all.Count==s.Rows.Length&&all.Select((x,i)=>x.Source?.Id==s.Rows[i].Id&&x.F==AsFields(s.Rows[i])).All(v=>v)){result=Fail(400,"저장할 변경이 없습니다.");return;}
   if(!MatchesRawSourceRows(db,id,all.Where(x=>x.Source!=null).Select(x=>x.Source!).ToArray(),multiline)){result=Fail(400,"기존 원본 행의 텍스트를 정확히 확인할 수 없습니다.") with{ErrorCode=StorageErrors.RawSourceMismatch};return;}
   if(!MatchesRawProjectName(db,s.Family,s.History[0].Name)){result=Fail(400,"기존 BOM 이름의 원본 텍스트를 정확히 확인할 수 없습니다.") with{ErrorCode=StorageErrors.RawSourceMismatch};return;}
   string newid=Guid.NewGuid().ToString("N"),now=Time();int next=s.Revision+1;
   string baseName=s.History[0].Name;string name=baseName+" · 개정 "+next;db.Exec("INSERT INTO projects(id,name,created) VALUES(?,?,?)",newid,name,now);
   db.Exec("INSERT INTO bom_revision_links VALUES(?,?,?,?,?,?)",newid,s.Family,id,next,q.Reason!.Trim(),now);
   int i=0;foreach(var (src,f) in all){i++;var rowid=Guid.NewGuid().ToString("N");
    // New revision never copies evidence, evidence decisions or attachment authority. Original source project survives.
    db.Exec("INSERT INTO parts(id,project_id,number,name,vendor,model,kind,revision,drawing) VALUES(?,?,?,?,?,?,?,?,?)",rowid,newid,f.Number,f.Name,f.Vendor,f.Model,f.Kind,f.Revision,f.Drawing);
    string issue=src!=null&&src.Quantity==f.Quantity&&src.Unit==f.Unit?src.QuantityIssue:f.Quantity==""?"quantity-cell-blank":"";
    db.Exec("INSERT INTO bom_quantities(part_id,record_number,quantity,unit,issue) VALUES(?,?,NULLIF(?,''),NULLIF(?,''),NULLIF(?,''))",rowid,i,f.Quantity,f.Unit,issue);}
   if(u.Account!=null)StorageAccess.Audit(db,u.Account,"revise:"+next,s.Family);db.Exec("INSERT INTO history(project_id,part_id,version,event,at) VALUES(?,?,?,?,?)",newid,"",1,"BOM 개정 저장",now);result=new(201,new RevisionCreated(newid,name,next));
  });}catch(ArgumentException e){return Fail(400,e.Message);}return result;
 }

 internal static StoreResult<RevisionCreated> SaveOne(string file,Func<Db,StorageActor?> auth,string id,One r)=>Save(file,auth,id,s=>{
  if(r.Fields==null||s.Rows.SingleOrDefault(x=>x.Id==r.TargetId) is not {} selected||selected.Version!=r.ExpectedVersion)return null;
  return new(r.ExpectedStamp,r.Reason,s.Rows.Select(row=>new DraftRow(row.Id,row.Version,row.Id==r.TargetId?r.Fields:AsFields(row))).ToArray());
 });
 static StoreResult<Snapshot> ReadSnapshot(Db db,StorageActor u,string id){
  bool edit=true;if(u.Account!=null){var family=StorageAccess.Family(db,id);var role=family==null?null:StorageAccess.Role(db,u.Account,family);if(role==null)return new StoreResult<Snapshot>(403,null);edit=role=="editor";}
  var s=Load(db,id);return s==null?new(404,null):new(200,s with{CanEdit=edit});
 }
 internal static StoreResult<Snapshot> SnapshotFor(string file,Func<Db,StorageActor?> auth,string id)=>StorageAccess.Read(file,auth,(db,u)=>ReadSnapshot(db,u,id));
 // One read transaction verifies exactly the saved revision or pair used by local output, without changing ordinary display/read.
 internal static StoreResult<Snapshot[]> OutputSnapshots(string file,Func<Db,StorageActor?> auth,string[] ids)=>StorageAccess.Read<Snapshot[]>(file,auth,(db,u)=>{
  if(ids==null||ids.Length is <1 or >2||ids.Any(String.IsNullOrWhiteSpace)||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length)return new(400,null,"Invalid selected output identity.");
  var output=new Snapshot[ids.Length];var noVersionExemption=new HashSet<string>(StringComparer.Ordinal);
  for(int i=0;i<ids.Length;i++){
   var r=ReadSnapshot(db,u,ids[i]);if(r.Status!=200||r.Value==null)return new(r.Status,null,r.Error);
   var s=r.Value;var own=s.History.Where(h=>h.Id==s.Id).ToArray();
   if(own.Length!=1||own[0].Revision!=s.Revision)return new(400,null,"Invalid selected output identity.");
   if(!MatchesRawOutputIdentity(db,s,own[0])||!MatchesRawSourceRows(db,s.Id,s.Rows,noVersionExemption,false))return new StoreResult<Snapshot[]>(400,null,"Original saved output data could not be verified exactly.") with{ErrorCode=StorageErrors.RawSourceMismatch};
   output[i]=s;
  }
  return new(200,output);
 });
 internal static StoreResult<AccessEntry> AccessFor(string file,Func<Db,StorageActor?> auth,string id)=>StorageAccess.Read(file,auth,(db,u)=>{
  var family=StorageAccess.Family(db,id);if(family==null)return new StoreResult<AccessEntry>(u.Account!=null?403:404,null);
  var role=u.Account==null?"editor":StorageAccess.Role(db,u.Account,family);if(role==null)return new(403,null);
  bool archived=db.Query("SELECT 1 FROM bom_revision_links WHERE parent_id=?",r=>r.Integer(0),id).Count!=0;return new(200,new AccessEntry(role=="editor",archived));
 });
 const string ProjectDisplayName="COALESCE((SELECT q.name FROM projects q WHERE q.id=b.family_id),p.name)";
 static (string Where,object[] Args) ProjectScope(StorageActor u){
  string where="NOT EXISTS(SELECT 1 FROM bom_revision_links z WHERE z.parent_id=p.id)";
  object[] args=[];if(u.Account!=null){where+=" AND EXISTS(SELECT 1 FROM bd_grants g WHERE g.account=? AND g.family=COALESCE(b.family_id,p.id))";args=[u.Account];}
  return (where,args);
 }
 const string ProjectProjection="p.id,"+ProjectDisplayName+",COALESCE(b.rev,1),(SELECT COUNT(*) FROM parts x WHERE x.project_id=p.id)";
 static ProjectEntry ReadProjectEntry(Db.Statement r)=>new(r.Text(0),r.Text(1),(int)r.Integer(2),(int)r.Integer(3));
 static ProjectEntry[] ReadProjectEntries(Db db,(string Where,object[] Args) scope){
  string sql="SELECT "+ProjectProjection+" FROM projects p LEFT JOIN bom_revision_links b ON b.project_id=p.id WHERE "+scope.Where;
  return db.Query(sql+" ORDER BY p.created DESC,p.id",ReadProjectEntry,scope.Args).ToArray();
 }
 internal static StoreResult<ProjectEntry[]> Projects(string file,Func<Db,StorageActor?> auth)=>StorageAccess.Read(file,auth,(db,u)=>
  new StoreResult<ProjectEntry[]>(200,ReadProjectEntries(db,ProjectScope(u))));
 // An ordinary displayed local record needs provenance from this same scoped read.
 // Common unique decoded IDs need only indexed raw-ID verification; full signatures
 // are re-projected solely for duplicate decoded-ID groups, never raw hex or rowid.
 static HashSet<string> ReadRawCurrentIds(Db db,(string Where,object[] Args) scope,string[] ids){
  var valid=new HashSet<string>(StringComparer.Ordinal);
  foreach(var batch in ids.Chunk(64)){
   var values=string.Join(",",batch.Select(_=>"(?)"));var args=batch.Cast<object>().Concat(scope.Args).ToArray();
   foreach(var id in db.Query("WITH expected(id) AS (VALUES "+values+") SELECT e.id FROM expected e JOIN projects p ON p.id=e.id LEFT JOIN bom_revision_links b ON b.project_id=p.id WHERE CAST(p.id AS BLOB)=CAST(e.id AS BLOB) AND "+scope.Where,r=>r.Text(0),args))valid.Add(id);
  }
  return valid;
 }
 static ProjectEntry[] ReadRawCurrentEntries(Db db,(string Where,object[] Args) scope,string[] ids){
  var exact=new List<ProjectEntry>();
  foreach(var batch in ids.Chunk(64)){
   var values=string.Join(",",batch.Select(_=>"(?)"));var args=batch.Cast<object>().Concat(scope.Args).ToArray();
   exact.AddRange(db.Query("WITH expected(id) AS (VALUES "+values+") SELECT "+ProjectProjection+" FROM expected e JOIN projects p ON p.id=e.id LEFT JOIN bom_revision_links b ON b.project_id=p.id WHERE CAST(p.id AS BLOB)=CAST(e.id AS BLOB) AND "+scope.Where,ReadProjectEntry,args));
  }
  return exact.ToArray();
 }
 internal static StoreResult<NavigationProject[]> ProjectsForNavigation(string file,Func<Db,StorageActor?> auth)=>StorageAccess.Read(file,auth,(db,u)=>{
  var scope=ProjectScope(u);var projects=ReadProjectEntries(db,scope);var groups=projects.GroupBy(x=>x.Id,StringComparer.Ordinal).ToArray();
  var validIds=ReadRawCurrentIds(db,scope,groups.Select(g=>g.Key).ToArray());
  var duplicates=ReadRawCurrentEntries(db,scope,groups.Where(g=>g.Count()>1&&validIds.Contains(g.Key)).Select(g=>g.Key).ToArray()).ToDictionary(p=>p.Id,StringComparer.Ordinal);
  var verified=new HashSet<ProjectEntry>();
  foreach(var group in groups){
   if(!validIds.Contains(group.Key))continue;
   if(group.Count()==1)verified.Add(group.Single());
   else if(duplicates.TryGetValue(group.Key,out var exact)&&group.Count(p=>p==exact)==1)verified.Add(exact);
  }
  return new StoreResult<NavigationProject[]>(200,projects.Select(p=>new NavigationProject(p,verified.Contains(p))).ToArray());
 });
 static bool MatchesCurrentSelection(Db db,StorageActor u,ProjectEntry expected){
  var exact=ReadRawCurrentEntries(db,ProjectScope(u),[expected.Id]);
  return exact.Length==1&&exact[0]==expected;
 }
 // The actual displayed object must be verified by the local repository first.
 // Recheck its exact current scoped signature and read that snapshot in one transaction.
 internal static StoreResult<Snapshot> SnapshotForCurrentSelection(string file,Func<Db,StorageActor?> auth,ProjectEntry expected)=>StorageAccess.Read(file,auth,(db,u)=>{
  if(!MatchesCurrentSelection(db,u,expected))return new StoreResult<Snapshot>(400,null,"The selected current BOM identity could not be verified exactly.") with{ErrorCode=StorageErrors.RawSourceMismatch};
  return ReadSnapshot(db,u,expected.Id);
 });
 // The local Sample action may automatically open a matching current head. Verify only its decoded
 // name matches, using the same transaction, effective family title and eligible current-head scope.
 // A decoded ID alias cannot refer to another eligible exact match: duplicate decoded IDs fail first.
 static bool MatchesRawSampleProjects(Db db,(string Where,object[] Args) scope,ProjectEntry[] matches,string name){
  if(matches.Select(p=>p.Id).Distinct(StringComparer.Ordinal).Count()!=matches.Length)return false;
  foreach(var batch in matches.Chunk(64)){
   var values=string.Join(",",batch.Select(_=>"(?)"));var args=new List<object>(batch.Length+1+scope.Args.Length);
   args.AddRange(batch.Select(p=>p.Id));args.Add(name);args.AddRange(scope.Args);
   var count=db.Query("WITH expected(id) AS (VALUES "+values+") "+
    "SELECT COUNT(*) FROM expected e WHERE (SELECT COUNT(*) FROM projects p LEFT JOIN bom_revision_links b ON b.project_id=p.id "+
    "WHERE p.id=e.id AND CAST(p.id AS BLOB)=CAST(e.id AS BLOB) AND CAST("+ProjectDisplayName+" AS BLOB)=CAST(? AS BLOB) AND "+scope.Where+")=1",
    r=>r.Integer(0),args.ToArray()).Single();
   if(count!=batch.Length)return false;
  }
  return true;
 }
 internal static StoreResult<ProjectEntry[]> ProjectsForSample(string file,Func<Db,StorageActor?> auth,string name)=>StorageAccess.Read(file,auth,(db,u)=>{
  var scope=ProjectScope(u);var projects=ReadProjectEntries(db,scope);
  if(!MatchesRawSampleProjects(db,scope,projects.Where(p=>p.Name==name).ToArray(),name))
   return new StoreResult<ProjectEntry[]>(400,null,"A matching saved BOM name could not be verified exactly.") with{ErrorCode=StorageErrors.RawSourceMismatch};
  return new StoreResult<ProjectEntry[]>(200,projects);
 });
 // Local selected-origin snapshots are separate from the existing general snapshot/output/wire APIs.
 // All raw identity checks, the snapshot itself and its returned history proof share this read transaction.
 sealed record RawNavigationIdentity(string Id,string Family,int Revision);
 static StoreResult<NavigationSnapshot> NavigationIdentityInvalid()=>new StoreResult<NavigationSnapshot>(400,null,"The selected local BOM identity could not be verified exactly.") with{ErrorCode=StorageErrors.RawSourceMismatch};
 static RawNavigationIdentity? ReadRawNavigationIdentity(Db db,string id){
  const string from=" FROM projects p LEFT JOIN bom_revision_links b ON b.project_id=p.id WHERE p.id=? AND CAST(p.id AS BLOB)=CAST(? AS BLOB)";
  var identity=db.Query("SELECT p.id,COALESCE(b.family_id,p.id),COALESCE(b.rev,1)"+from,r=>new RawNavigationIdentity(r.Text(0),r.Text(1),(int)r.Integer(2)),id,id).SingleOrDefault();
  if(identity==null)return null;
  // The family used by Load/ReadSnapshot must also be the exact persisted family, not a decoded alias.
  bool exact=db.Query("SELECT 1"+from+" AND CAST(COALESCE(b.family_id,p.id) AS BLOB)=CAST(? AS BLOB) AND COALESCE(b.rev,1)=?",r=>r.Integer(0),id,id,identity.Family,identity.Revision).Count==1;
  return exact?identity:null;
 }
 const string NavigationHistoryProjection="p.id,p.name,COALESCE(b.rev,1),COALESCE(b.parent_id,''),COALESCE(b.reason,''),COALESCE(b.at,p.created)";
 static Hist ReadNavigationHistory(Db.Statement r)=>new(r.Text(0),r.Text(1),(int)r.Integer(2),r.Text(3),r.Text(4),r.Text(5));
 static Hist[] ReadExactFamilyHistory(Db db,string family,IEnumerable<(string Id,int Revision)> identities){
  var exact=new List<Hist>();
  foreach(var batch in identities.Distinct().Chunk(64)){
   var values=string.Join(",",batch.Select(_=>"(?,?)"));
   var args=new List<object>(batch.Length*2+3);
   foreach(var item in batch)args.AddRange(new object[]{item.Id,item.Revision});
   args.AddRange(new object[]{family,family,family});
   // Origination and fresh selection use the same exact numeric revision predicate.
   // A legacy nonnumeric/fractional SQLite value must not inherit its decoded integer's proof.
   exact.AddRange(db.Query("WITH expected(id,rev) AS (VALUES "+values+") SELECT "+NavigationHistoryProjection+
    " FROM expected e JOIN projects p ON p.id=e.id LEFT JOIN bom_revision_links b ON b.project_id=p.id WHERE CAST(p.id AS BLOB)=CAST(e.id AS BLOB) AND COALESCE(b.rev,1)=e.rev AND (p.id=? OR b.family_id=?) AND CAST(COALESCE(b.family_id,p.id) AS BLOB)=CAST(? AS BLOB)",
    ReadNavigationHistory,args.ToArray()));
  }
  return exact.ToArray();
 }
 static bool[] VerifiedHistory(Db db,Snapshot snapshot){
  var groups=snapshot.History.GroupBy(h=>h.Id,StringComparer.Ordinal).ToArray();
  var exact=ReadExactFamilyHistory(db,snapshot.Family,snapshot.History.Select(h=>(h.Id,h.Revision))).ToDictionary(h=>h.Id,StringComparer.Ordinal);
  var verified=new HashSet<Hist>();
  foreach(var group in groups)if(exact.TryGetValue(group.Key,out var row)&&group.Count(h=>h==row)==1)verified.Add(row);
  return snapshot.History.Select(h=>verified.Contains(h)).ToArray();
 }
 static bool MatchesNavigationImport(Db db,BomImportCore.ExistingName entry){
  // The same stored-name equality as the original import conflict query; Created is a decoded
  // display signature, not a global raw-text or canonical-timestamp policy.
  var current=db.Query("SELECT p.id,p.name,p.created FROM projects p WHERE p.id=? AND CAST(p.id AS BLOB)=CAST(? AS BLOB) AND p.name=? COLLATE BINARY",
   r=>new BomImportCore.ExistingName(r.Text(0),r.Text(1),r.Text(2)),entry.Id,entry.Id,entry.Name);
  return current.Count==1&&current[0]==entry;
 }
 internal static StoreResult<NavigationSnapshot> SnapshotForNavigation(string file,Func<Db,StorageActor?> auth,NavigationOrigin origin)=>StorageAccess.Read(file,auth,(db,u)=>{
  // Keep existing denial/no-value semantics for an exact scoped target. The existing public routes
  // remain unchanged; unverified local selection origins are typed 400 rather than a fallback.
  if(u.Account!=null){var family=StorageAccess.Family(db,origin.Id);if(family==null||StorageAccess.Role(db,u.Account,family)==null)return new StoreResult<NavigationSnapshot>(403,null);}
  var identity=ReadRawNavigationIdentity(db,origin.Id);
  if(identity==null){
   if(origin is ExactNavigationOrigin){var prior=ReadSnapshot(db,u,origin.Id);if(prior.Status!=200)return new StoreResult<NavigationSnapshot>(prior.Status,null,prior.Error){ErrorCode=prior.ErrorCode};}
   return NavigationIdentityInvalid();
  }
  bool selected=origin switch{
   ExactNavigationOrigin=>true,
   CurrentNavigationOrigin current=>MatchesCurrentSelection(db,u,current.Entry),
   SampleNavigationOrigin sample=>sample.Entry.Name==sample.Name&&MatchesCurrentSelection(db,u,sample.Entry)&&MatchesRawSampleProjects(db,ProjectScope(u),[sample.Entry],sample.Name),
   HistoryNavigationOrigin history=>identity.Family==history.Family&&identity.Revision==history.Entry.Revision&&ReadExactFamilyHistory(db,history.Family,[(history.Entry.Id,history.Entry.Revision)]).SequenceEqual([history.Entry]),
   KnownNavigationOrigin known=>identity.Family==known.Family&&identity.Revision==known.Revision,
   ImportNavigationOrigin import=>identity.Family==import.Family&&identity.Revision==import.Revision&&MatchesNavigationImport(db,import.Entry),
   _=>false
  };
  if(!selected)return NavigationIdentityInvalid();
  var result=ReadSnapshot(db,u,identity.Id);
  if(result.Status!=200||result.Value==null)return new StoreResult<NavigationSnapshot>(result.Status,null,result.Error){ErrorCode=result.ErrorCode};
  var snapshot=result.Value;
  if(snapshot.Id!=identity.Id||snapshot.Family!=identity.Family||snapshot.Revision!=identity.Revision)return NavigationIdentityInvalid();
  // Preserve the existing conservative own-history uniqueness guard before any view is published.
  // We may mark a distinct historical source while viewing a safe head, but never widen a graph
  // whose own decoded ID is ambiguous. An adjacent raw Parent suffix alone is not target identity.
  var own=snapshot.History.Select((h,i)=>(h,i)).Where(x=>x.h.Id==snapshot.Id).ToArray();
  if(own.Length!=1||own[0].h.Revision!=snapshot.Revision)return NavigationIdentityInvalid();
  var marks=VerifiedHistory(db,snapshot);
  if(!marks[own[0].i])return NavigationIdentityInvalid();
  return new StoreResult<NavigationSnapshot>(200,new NavigationSnapshot(snapshot,marks));
 });
 // Catalog groups are an exact copy projection of the selected source snapshot.
 // Only verify the returned representatives; no raw hex/materialization or global decoder changes.
 static bool MatchesRawCatalogRows(Db db,(long RowId,Catalog Fields)[] rows){
  foreach(var batch in rows.Chunk(64)){
   var values=string.Join(",",batch.Select(_=>"(?,?,?,?,?,?,?,?)"));var args=new List<object>(batch.Length*8);
   foreach(var row in batch){var f=row.Fields;args.AddRange(new object[]{row.RowId,f.Number,f.Name,f.Vendor,f.Model,f.Kind,f.Revision,f.Drawing});}
   var count=db.Query("WITH expected(row_id,f0,f1,f2,f3,f4,f5,f6) AS (VALUES "+values+") "+
    "SELECT COUNT(*) FROM expected e WHERE (SELECT COUNT(*) FROM parts p LEFT JOIN bom_source_drawing src ON src.part_id=p.id "+
    "WHERE p.rowid=e.row_id AND "+CatalogRawEquals+")=1",r=>r.Integer(0),args.ToArray()).Single();
   if(count!=batch.Length)return false;
  }
  return true;
 }
 internal static StoreResult<Catalog[]> FindCatalog(string file,Func<Db,StorageActor?> auth,string? term)=>StorageAccess.Read(file,auth,(db,u)=>{
  var q=(term??"").Trim();if(q.Length is 0 or >120)return new StoreResult<Catalog[]>(400,null,"검색할 품목을 입력하세요.");
  // Visit current projects first, reuse ix_parts_project, deduplicate the seven displayed fields.
  // MIN(rowid) preserves the first-row order among equal existing sort keys at LIMIT 100.
  string sql="SELECT "+CatalogProjection+",MIN(p.rowid) FROM projects active CROSS JOIN parts p ON p.project_id=active.id LEFT JOIN bom_source_drawing src ON src.part_id=p.id WHERE NOT EXISTS(SELECT 1 FROM bom_revision_links archived WHERE archived.parent_id=active.id) AND instr(lower(p.number||' '||p.name||' '||p.vendor||' '||p.model),lower(?))>0";
  object[] args=[q];if(u.Account!=null){sql+=" AND EXISTS(SELECT 1 FROM bd_grants g WHERE g.account=? AND g.family=COALESCE((SELECT b.family_id FROM bom_revision_links b WHERE b.project_id=active.id),active.id))";args=[q,u.Account];}
  var rows=db.Query(sql+" GROUP BY "+CatalogProjection+" ORDER BY p.number COLLATE BINARY,p.vendor COLLATE BINARY,p.model COLLATE BINARY,p.revision COLLATE BINARY,p.name,MIN(p.rowid) LIMIT 100",
   r=>(RowId:r.Integer(7),Fields:new Catalog(r.Text(0),r.Text(1),r.Text(2),r.Text(3),r.Text(4),r.Text(5),r.Text(6))),args).ToArray();
  if(!MatchesRawCatalogRows(db,rows))return new StoreResult<Catalog[]>(400,null,"Original catalog text could not be verified exactly.") with{ErrorCode=StorageErrors.RawSourceMismatch};
  return new StoreResult<Catalog[]>(200,rows.Select(row=>row.Fields).ToArray());
 });
}
