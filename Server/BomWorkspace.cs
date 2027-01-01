using Microsoft.AspNetCore.Builder;using Microsoft.AspNetCore.Http;using Microsoft.AspNetCore.Http.Features;using CertDesk;
internal static class BomWorkspace{
 internal sealed class DraftLimit{}
 internal static void Limit(HttpContext c){if(c.GetEndpoint()?.Metadata.GetMetadata<DraftLimit>()!=null&&c.Features.Get<IHttpMaxRequestBodySizeFeature>() is {IsReadOnly:false} l)l.MaxRequestBodySize=BomImportLimits.MaxDraftRequestBytes;}
 internal static Func<Db,StorageActor?> Actor(HttpContext c,bool secured)=>db=>{
  if(!secured)return StorageAccess.Local(db);var u=CompanyAccess.User(db,c);return u==null?null:new StorageActor(u.Id,u.CanCreate);
 };
 internal static IResult Http<T>(StoreResult<T> r)=>r.Status switch{401 or 403=>CompanyAccess.Denied(r.Status),404=>Results.NotFound(),200 or 201=>Results.Json(r.Value,statusCode:r.Status),_ when r.Status==400&&r.ErrorCode==StorageErrors.RawSourceMismatch=>Results.Json(new{message=r.Error,errorCode=r.ErrorCode},statusCode:r.Status),_=>Results.Json(new{message=r.Error},statusCode:r.Status)};
 internal static void Map(WebApplication app,string file,bool secured=false){
 var g=app.MapGroup("/api/projects/{id}/bom-workspace");
 g.MapGet("/snapshot",(HttpContext c,string id)=>Http(BomWorkspaceCore.SnapshotFor(file,Actor(c,secured),id)));
 if(secured)g.MapGet("/access",(HttpContext c,string id)=>Http(BomWorkspaceCore.AccessFor(file,Actor(c,true),id)));
 g.MapPost("/revise",(HttpContext c,string id,BomWorkspaceCore.Commit q)=>Http(BomWorkspaceCore.Save(file,Actor(c,secured),id,_=>q))).WithMetadata(new DraftLimit());
 g.MapPost("/revise-row",(HttpContext c,string id,BomWorkspaceCore.One q)=>Http(BomWorkspaceCore.SaveOne(file,Actor(c,secured),id,q))).WithMetadata(new DraftLimit());
 app.MapGet("/api/bom-workspace/projects",(HttpContext c)=>Http(BomWorkspaceCore.Projects(file,Actor(c,secured))));
 app.MapGet("/api/bom-workspace/catalog",(HttpContext c,string? term)=>Http(BomWorkspaceCore.FindCatalog(file,Actor(c,secured),term)));
 }
}
