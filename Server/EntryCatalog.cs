using Microsoft.AspNetCore.Builder;using Microsoft.AspNetCore.Http;using Microsoft.Extensions.DependencyInjection;
namespace CertDesk.Integration.Server;
internal record ProjectListItem(string Id,string Name);
internal interface IProjectCatalog{List<ProjectListItem> Authorized(HttpContext c);}
internal static class EntryCatalog{
 internal static void AddExplicit(IServiceCollection svc,IProjectCatalog? projects,IReviewPort? review,IPolicyPort? policy,IPackagePort? package){if(projects!=null)svc.AddSingleton<IProjectCatalog>(projects);if(review!=null)svc.AddSingleton<IReviewPort>(review);if(policy!=null)svc.AddSingleton<IPolicyPort>(policy);if(package!=null)svc.AddSingleton<IPackagePort>(package);}
 internal static void Map(WebApplication app,Func<IResult>? legacyDefault){app.MapGet("/api/projects",(HttpContext c)=>{var source=c.RequestServices.GetService<IProjectCatalog>();if(source==null&&legacyDefault!=null)return legacyDefault();c.Response.Headers.CacheControl="private,no-store";
 if(source==null)return Results.StatusCode(503);try{return Results.Ok(source.Authorized(c));}catch(UnauthorizedAccessException){return Results.StatusCode(403);}});}}