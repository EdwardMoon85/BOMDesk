using Microsoft.AspNetCore.Builder;using Microsoft.AspNetCore.Http;using Microsoft.Extensions.DependencyInjection;
namespace CertDesk.Integration.Server;
internal static class ConfiguredCatalog{
 internal static void Map(WebApplication app,string? configured,Func<string,IResult> parts){
  var g=app.MapGroup("/api/connection/v1/{instance:guid}/projects");
  IResult Read(HttpContext c,Guid instance,string? partProject){
   c.Response.Headers.CacheControl="private,no-store";
   if(!Guid.TryParseExact(configured,"D",out var id)||id==Guid.Empty)return Results.StatusCode(503);
   if(id!=instance)return Results.Conflict();
   var cat=c.RequestServices.GetService<IProjectCatalog>();if(cat==null)return Results.StatusCode(503);
   try{var rows=cat.Authorized(c);if(rows==null)return Results.StatusCode(503);if(partProject!=null&&!rows.Any(x=>String.Equals(x.Id,partProject,StringComparison.Ordinal)))return Results.StatusCode(403);
   c.Response.Headers["X-CertDesk-Contract"]="scoped-bom-read-1";c.Response.Headers["X-CertDesk-Instance"]=id.ToString("D");return partProject==null?Results.Ok(rows):parts(partProject);}
   catch(UnauthorizedAccessException){return Results.StatusCode(403);}catch(InvalidOperationException){return Results.StatusCode(503);}
  }
  g.MapGet("",(HttpContext c,Guid instance)=>Read(c,instance,null));g.MapGet("/{project}/parts",(HttpContext c,Guid instance,string project)=>Read(c,instance,project));
 }}

