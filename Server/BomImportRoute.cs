using CertDesk;using Microsoft.AspNetCore.Builder;using Microsoft.AspNetCore.Http;using Microsoft.AspNetCore.Http.Features;
internal static class BomImportRoute{
 internal static void ApplyLimit(HttpContext ctx){if(ctx.GetEndpoint()?.Metadata.GetMetadata<BomImportBodyLimit>()!=null&&ctx.Features.Get<IHttpMaxRequestBodySizeFeature>() is {IsReadOnly:false} limit)limit.MaxRequestBodySize=BomImportLimits.MaxRequestBytes;}
 internal static void Map(WebApplication app,string file,bool secured=false){
 IResult Handle(HttpContext c,Import input,bool require){var r=BomImportCore.ImportTry(file,BomWorkspace.Actor(c,secured),input,require);
  return r.Status switch{201=>Results.Json(r.Value!.Created,statusCode:201),409=>Results.Conflict(new{code="PROJECT_NAME_EXISTS",projects=r.Value!.Conflicts,more=r.Value.More}),_=>BomWorkspace.Http(r)};
 }
 if(!secured)app.MapPost("/api/projects",(HttpContext c,Import q)=>Handle(c,q,false)).WithMetadata(new BomImportBodyLimit());
 app.MapPost("/api/projects/import-new",(HttpContext c,Import q)=>Handle(c,q,true)).WithMetadata(new BomImportBodyLimit());
 }
 sealed class BomImportBodyLimit{}
}
