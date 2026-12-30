using Microsoft.AspNetCore.Builder;using Microsoft.AspNetCore.Http;using Microsoft.Extensions.DependencyInjection;using CertDesk.Integration;
namespace CertDesk.Integration.Server;
internal interface IPartMaterialSource{MaterialList List(HttpContext c,string project,string part);IResult Open(HttpContext c,string project,string part,string key);}
internal static class PartMaterialRoutes{
 internal static void Map(WebApplication app){var g=app.MapGroup("/api/projects/{pr}/parts/{id}/materials");
 static IResult Guard(HttpContext c,string pr,string id,Func<IPartMaterialSource,IResult> read){c.Response.Headers.CacheControl="private,no-store";if(!Guid.TryParseExact(pr,"N",out _)||!Guid.TryParseExact(id,"N",out _))return Results.BadRequest();var port=c.RequestServices.GetService<IPartMaterialSource>();if(port==null)return Results.StatusCode(503);try{return read(port);}catch(UnauthorizedAccessException){return Results.StatusCode(403);}catch(KeyNotFoundException){return Results.NotFound();}catch(FileNotFoundException){return Results.NotFound();}catch(InvalidDataException){return Results.Conflict();}catch(IOException){return Results.Conflict();}}
 g.MapGet("",(HttpContext c,string pr,string id)=>Guard(c,pr,id,p=>Results.Ok(p.List(c,pr,id))));
 g.MapGet("/{key}/original",(HttpContext c,string pr,string id,string key)=>Guard(c,pr,id,p=>key.Length==64&&key.All(v=>v is >= '0' and <= '9' or >= 'a' and <= 'f')?p.Open(c,pr,id,key):Results.BadRequest()));}}
