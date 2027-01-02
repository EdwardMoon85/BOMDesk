using System.IO;using System.Runtime.CompilerServices;
namespace CertDesk.Client;
internal sealed class CurrentProjectIdentityException():IOException("The ordinary current project identity could not be verified."){}
internal sealed class EmbeddedDeskRepository(EmbeddedDatabase db):IDeskRepository{
 internal EmbeddedDatabase Database=>db;
 // Proof belongs to the actual projected object, not record equality or a decoded ID.
 readonly ConditionalWeakTable<DeskProject,object> currentProofs=new();
 static readonly object CurrentProof=new();
 internal bool CanNavigateCurrent(DeskProject target)=>currentProofs.TryGetValue(target,out _);
 static T Need<T>(StoreResult<T> r){if(r.Status is 200 or 201&&r.Value!=null)return r.Value;if(r.Status==400&&r.ErrorCode==StorageErrors.RawSourceMismatch)throw new SourceIntegrityException();throw new IOException(r.Status==409?"CONFLICT":r.Status==400?"INVALID":"Local database operation "+r.Status);}
 public Task<DeskSession> Session()=>Task.FromException<DeskSession>(new InvalidOperationException("Local desktop storage has no remote identity."));
 public Task<DeskAccess> Access(string id)=>Task.Run(()=>{var r=Need(BomWorkspaceCore.AccessFor(db.FilePath,StorageAccess.Local,id));return new DeskAccess(r.CanEdit,r.Archived);});
 public Task<DeskProject[]> Projects()=>Task.Run(()=>Need(BomWorkspaceCore.ProjectsForNavigation(db.FilePath,StorageAccess.Local)).Select(x=>{var p=x.Project;var mapped=new DeskProject(p.Id,p.Name,p.Revision,p.RowCount);if(x.Verified)currentProofs.Add(mapped,CurrentProof);return mapped;}).ToArray());
 internal Task<DeskProject[]> SampleProjects(string name)=>Task.Run(()=>Need(BomWorkspaceCore.ProjectsForSample(db.FilePath,StorageAccess.Local,name)).Select(x=>new DeskProject(x.Id,x.Name,x.Revision,x.RowCount)).ToArray());
 static DeskSnapshot MapSnapshot(BomWorkspaceCore.Snapshot r)=>new DeskSnapshot(r.Id,r.Name,r.Family,r.Revision,r.Stamp,r.Archived,r.History.Select(x=>new DeskHistory(x.Id,x.Name,x.Revision,x.Parent,x.Reason,x.At)).ToArray(),r.Rows.Select(x=>new DeskRow(x.Id,x.Number,x.Name,x.Vendor,x.Model,x.Kind,x.Revision,x.Drawing,x.Quantity,x.Unit,x.QuantityIssue,x.Version)).ToArray()){CanEdit=r.CanEdit};
 public Task<DeskSnapshot> Snapshot(string id)=>Task.Run(()=>MapSnapshot(Need(BomWorkspaceCore.SnapshotFor(db.FilePath,StorageAccess.Local,id))));
 internal Task<DeskSnapshot> CurrentSnapshotFor(DeskProject target){
  if(!CanNavigateCurrent(target))return Task.FromException<DeskSnapshot>(new CurrentProjectIdentityException());
  return Task.Run(()=>{try{return MapSnapshot(Need(BomWorkspaceCore.SnapshotForCurrentSelection(db.FilePath,StorageAccess.Local,new(target.Id,target.Name,target.Revision,target.RowCount))));}catch(SourceIntegrityException){throw new CurrentProjectIdentityException();}});
 }
 internal Task<DeskSnapshot[]> OutputSnapshots(string[] ids)=>Task.Run(()=>{
  var r=BomWorkspaceCore.OutputSnapshots(db.FilePath,StorageAccess.Local,ids);
  if(r.Status==400&&r.ErrorCode!=StorageErrors.RawSourceMismatch)throw new InvalidDataException("Selected saved output identity is invalid.");
  return Need(r).Select(MapSnapshot).ToArray();
 });
 public Task<CatalogRow[]> Catalog(string q)=>Task.Run(()=>Need(BomWorkspaceCore.FindCatalog(db.FilePath,StorageAccess.Local,q)).Select(x=>new CatalogRow(x.Number,x.Name,x.Vendor,x.Model,x.Kind,x.Revision,x.Drawing)).ToArray());
 public Task<ImportOutcome> Import(string name,string csv,Func<string,ImportCollision,ImportDecision?> choose)=>GuardedBomImport.Workflow(async(n,b)=>{
  var r=await Task.Run(()=>BomImportCore.ImportTry(db.FilePath,StorageAccess.Local,new Import(n,b),true));
  if(r.Status==201&&r.Value?.Created is {} p)return new ImportAttempt(201,new ExistingBom(p.Id,p.Name,""),null,null);
  if(r.Status==409&&r.Value is {} conflict)return new ImportAttempt(409,null,new ImportCollision("PROJECT_NAME_EXISTS",conflict.Conflicts.Select(x=>new ExistingBom(x.Id,x.Name,x.Created)).ToArray(),conflict.More),null);
  return new ImportAttempt(r.Status,null,null,r.Error);
 },name,csv,choose);
 public Task<string> Commit(DeskSnapshot src,IReadOnlyList<DraftPart> rows,string note){
  var draft=new BomWorkspaceCore.Commit(src.Stamp,note,rows.Select(x=>{var f=x.Fields();return new BomWorkspaceCore.DraftRow(x.Id,x.Version,new BomWorkspaceCore.Fields(f.Number,f.Name,f.Vendor,f.Model,f.Kind,f.Revision,f.Drawing,f.Quantity,f.Unit));}).ToArray());
  return Task.Run(()=>Need(BomWorkspaceCore.Save(db.FilePath,StorageAccess.Local,src.Id,_=>draft)).Id);
 }
 internal Task<StoreResult<global::Part>> Part(string project,string part)=>Task.Run(()=>PartEvidenceCore.Read(db.FilePath,project,part));
 internal Task<StoreResult<global::Part>> SavePart(string project,string part,Update update)=>Task.Run(()=>PartEvidenceCore.Save(db.FilePath,project,part,update));
 public void Dispose(){}
}
