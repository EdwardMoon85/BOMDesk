using System.IO;using System.Runtime.CompilerServices;
namespace CertDesk.Client;
internal sealed class CurrentProjectIdentityException():IOException("The selected local project identity could not be verified."){}
internal sealed class EmbeddedDeskRepository(EmbeddedDatabase db):IDeskRepository{
 internal EmbeddedDatabase Database=>db;
 // Proof belongs to the actual projected object, not record equality or a decoded ID.
 readonly ConditionalWeakTable<DeskProject,object> currentProofs=new();
 static readonly object CurrentProof=new();
 sealed record DocumentProof(string Id,string Family,int Revision);
 sealed record SampleProof(string Name);
 readonly ConditionalWeakTable<DeskSnapshot,DocumentProof> documentProofs=new();
 readonly ConditionalWeakTable<DeskHistory,DocumentProof> historyProofs=new();
 readonly ConditionalWeakTable<DeskProject,SampleProof> sampleProofs=new();
 readonly ConditionalWeakTable<ExistingBom,BomImportCore.NavigationExisting> offeredProofs=new();
 readonly ConditionalWeakTable<ImportOutcome,BomImportCore.NavigationExisting> importProofs=new();
 internal bool CanNavigateCurrent(DeskProject target)=>currentProofs.TryGetValue(target,out _);
 static T Need<T>(StoreResult<T> r){if(r.Status is 200 or 201&&r.Value!=null)return r.Value;if(r.Status==400&&r.ErrorCode==StorageErrors.RawSourceMismatch)throw new SourceIntegrityException();throw new IOException(r.Status==409?"CONFLICT":r.Status==400?"INVALID":"Local database operation "+r.Status);}
 public Task<DeskSession> Session()=>Task.FromException<DeskSession>(new InvalidOperationException("Local desktop storage has no remote identity."));
 public Task<DeskAccess> Access(string id)=>Task.Run(()=>{var r=Need(BomWorkspaceCore.AccessFor(db.FilePath,StorageAccess.Local,id));return new DeskAccess(r.CanEdit,r.Archived);});
 public Task<DeskProject[]> Projects()=>Task.Run(()=>Need(BomWorkspaceCore.ProjectsForNavigation(db.FilePath,StorageAccess.Local)).Select(x=>{var p=x.Project;var mapped=new DeskProject(p.Id,p.Name,p.Revision,p.RowCount);if(x.Verified)currentProofs.Add(mapped,CurrentProof);return mapped;}).ToArray());
 internal Task<DeskProject[]> SampleProjects(string name)=>Task.Run(()=>Need(BomWorkspaceCore.ProjectsForSample(db.FilePath,StorageAccess.Local,name)).Select(x=>{var mapped=new DeskProject(x.Id,x.Name,x.Revision,x.RowCount);if(x.Name==name)sampleProofs.Add(mapped,new SampleProof(name));return mapped;}).ToArray());
 static DeskSnapshot MapSnapshot(BomWorkspaceCore.Snapshot r)=>new DeskSnapshot(r.Id,r.Name,r.Family,r.Revision,r.Stamp,r.Archived,r.History.Select(x=>new DeskHistory(x.Id,x.Name,x.Revision,x.Parent,x.Reason,x.At)).ToArray(),r.Rows.Select(x=>new DeskRow(x.Id,x.Number,x.Name,x.Vendor,x.Model,x.Kind,x.Revision,x.Drawing,x.Quantity,x.Unit,x.QuantityIssue,x.Version)).ToArray()){CanEdit=r.CanEdit};
 public Task<DeskSnapshot> Snapshot(string id)=>Task.Run(()=>MapSnapshot(Need(BomWorkspaceCore.SnapshotFor(db.FilePath,StorageAccess.Local,id))));
 DeskSnapshot MapNavigation(BomWorkspaceCore.NavigationSnapshot r){
  var mapped=MapSnapshot(r.Snapshot);
  if(mapped.History.Length!=r.VerifiedHistory.Length)throw new CurrentProjectIdentityException();
  var proof=new DocumentProof(mapped.Id,mapped.Family,mapped.Revision);documentProofs.Add(mapped,proof);
  for(int i=0;i<mapped.History.Length;i++)if(r.VerifiedHistory[i])historyProofs.Add(mapped.History[i],proof);
  return mapped;
 }
 bool HasDocumentProof(DeskSnapshot owner,out DocumentProof proof)=>documentProofs.TryGetValue(owner,out proof!);
 internal bool CanNavigateHistory(DeskSnapshot owner,DeskHistory target)=>HasDocumentProof(owner,out var docProof)&&historyProofs.TryGetValue(target,out var historyProof)&&ReferenceEquals(docProof,historyProof);
 static BomWorkspaceCore.ProjectEntry Entry(DeskProject p)=>new(p.Id,p.Name,p.Revision,p.RowCount);
 static BomWorkspaceCore.Hist HistoryEntry(DeskHistory h)=>new(h.Id,h.Name,h.Revision,h.Parent,h.Reason,h.At);
 Task<DeskSnapshot> ReadNavigation(BomWorkspaceCore.NavigationOrigin origin)=>Task.Run(()=>{
  try{return MapNavigation(Need(BomWorkspaceCore.SnapshotForNavigation(db.FilePath,StorageAccess.Local,origin)));}
  catch(SourceIntegrityException){throw new CurrentProjectIdentityException();}
 });
 internal Task<DeskSnapshot> ExactNavigationSnapshotFor(string id)=>ReadNavigation(new BomWorkspaceCore.ExactNavigationOrigin(id));
 internal Task<DeskSnapshot> CurrentSnapshotFor(DeskProject target)=>CanNavigateCurrent(target)?ReadNavigation(new BomWorkspaceCore.CurrentNavigationOrigin(Entry(target))):Task.FromException<DeskSnapshot>(new CurrentProjectIdentityException());
 internal Task<DeskSnapshot> SampleSnapshotFor(DeskProject target,string name)=>sampleProofs.TryGetValue(target,out var proof)&&proof.Name==name?ReadNavigation(new BomWorkspaceCore.SampleNavigationOrigin(Entry(target),name)):Task.FromException<DeskSnapshot>(new CurrentProjectIdentityException());
 internal Task<DeskSnapshot> HistorySnapshotFor(DeskSnapshot owner,DeskHistory target)=>CanNavigateHistory(owner,target)?ReadNavigation(new BomWorkspaceCore.HistoryNavigationOrigin(owner.Family,HistoryEntry(target))):Task.FromException<DeskSnapshot>(new CurrentProjectIdentityException());
 internal Task<DeskSnapshot> ReloadSnapshotFor(DeskSnapshot target)=>HasDocumentProof(target,out var proof)?ReadNavigation(new BomWorkspaceCore.KnownNavigationOrigin(proof.Id,proof.Family,proof.Revision)):Task.FromException<DeskSnapshot>(new CurrentProjectIdentityException());
 internal Task<DeskSnapshot> ReceiptSnapshotFor(string id,string family,int revision)=>ReadNavigation(new BomWorkspaceCore.KnownNavigationOrigin(id,family,revision));
 internal Task<DeskSnapshot> SelectedImportSnapshotFor(ImportOutcome outcome)=>!outcome.Created&&importProofs.TryGetValue(outcome,out var proof)&&outcome.Id==proof.Project.Id?
  ReadNavigation(new BomWorkspaceCore.ImportNavigationOrigin(proof.Project,proof.Family,proof.Revision)):Task.FromException<DeskSnapshot>(new CurrentProjectIdentityException());
 internal Task<DeskSnapshot[]> OutputSnapshots(string[] ids)=>Task.Run(()=>{
  var r=BomWorkspaceCore.OutputSnapshots(db.FilePath,StorageAccess.Local,ids);
  if(r.Status==400&&r.ErrorCode!=StorageErrors.RawSourceMismatch)throw new InvalidDataException("Selected saved output identity is invalid.");
  return Need(r).Select(MapSnapshot).ToArray();
 });
 public Task<CatalogRow[]> Catalog(string q)=>Task.Run(()=>Need(BomWorkspaceCore.FindCatalog(db.FilePath,StorageAccess.Local,q)).Select(x=>new CatalogRow(x.Number,x.Name,x.Vendor,x.Model,x.Kind,x.Revision,x.Drawing)).ToArray());
 public Task<ImportOutcome> Import(string name,string csv,Func<string,ImportCollision,ImportDecision?> choose)=>GuardedBomImport.WorkflowWithOrigin(async(n,b)=>{
  var r=await Task.Run(()=>BomImportCore.ImportTryForNavigation(db.FilePath,StorageAccess.Local,new Import(n,b),true));
  if(r.Status==201&&r.Value?.Created is {} p)return new ImportAttempt(201,new ExistingBom(p.Id,p.Name,""),null,null);
  if(r.Status==409&&r.Value is {} conflict){
   var choices=conflict.Conflicts.Select(x=>{var entry=x.Project;var mapped=new ExistingBom(entry.Id,entry.Name,entry.Created);if(x.Verified)offeredProofs.Add(mapped,x);return mapped;}).ToArray();
   return new ImportAttempt(409,null,new ImportCollision("PROJECT_NAME_EXISTS",choices,conflict.More),null);
  }
  return new ImportAttempt(r.Status,null,null,r.Error);
 },name,csv,choose,(collision,decision,outcome)=>{
  var selected=GuardedBomImport.SelectedExisting(collision,decision);
  if(selected==null||!offeredProofs.TryGetValue(selected,out var proof))throw new CurrentProjectIdentityException();
  importProofs.Add(outcome,proof);
 });
 public Task<string> Commit(DeskSnapshot src,IReadOnlyList<DraftPart> rows,string note){
  var draft=new BomWorkspaceCore.Commit(src.Stamp,note,rows.Select(x=>{var f=x.Fields();return new BomWorkspaceCore.DraftRow(x.Id,x.Version,new BomWorkspaceCore.Fields(f.Number,f.Name,f.Vendor,f.Model,f.Kind,f.Revision,f.Drawing,f.Quantity,f.Unit));}).ToArray());
  return Task.Run(()=>Need(BomWorkspaceCore.Save(db.FilePath,StorageAccess.Local,src.Id,_=>draft)).Id);
 }
 internal Task<StoreResult<global::Part>> Part(string project,string part)=>Task.Run(()=>PartEvidenceCore.Read(db.FilePath,project,part));
 internal Task<StoreResult<global::Part>> SavePart(string project,string part,Update update)=>Task.Run(()=>PartEvidenceCore.Save(db.FilePath,project,part,update));
 public void Dispose(){}
}
