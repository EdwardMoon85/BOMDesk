using Microsoft.AspNetCore.Builder;using Microsoft.AspNetCore.Http;using Microsoft.Extensions.DependencyInjection;
namespace CertDesk.Integration.Server;
internal interface IPackagePort{PackPlan Preview(HttpContext context,string project,PackAsk pick);Task<PackReceipt> Create(HttpContext context,string project,PackAsk pick);}
internal static class PackageRoutes{
 static async Task<IResult> Handle(HttpContext c,string project,PackAsk ask,bool create){
 c.Response.Headers.CacheControl="private,no-store";var p=c.RequestServices.GetService<IPackagePort>();if(p==null)return Results.StatusCode(503);
 try{if(create)return Results.Ok(await p.Create(c,project,ask));return Results.Ok(p.Preview(c,project,ask));}
 catch(PolicySourceUnavailable){return Results.StatusCode(503);}catch(UnauthorizedAccessException){return Results.StatusCode(403);}catch(KeyNotFoundException){return Results.NotFound();}catch(InvalidDataException){return Results.Conflict();}catch(OperationCanceledException){return Results.StatusCode(499);}}
 internal static void Map(WebApplication app){PartBundle.Map(app);var g=app.MapGroup("/api/projects/{p}/cert-review/submission-package");g.MapPost("/preview",(HttpContext h,string p,PackAsk ask)=>Handle(h,p,ask,false));g.MapPost("/create",(HttpContext h,string p,PackAsk ask)=>Handle(h,p,ask,true));}}