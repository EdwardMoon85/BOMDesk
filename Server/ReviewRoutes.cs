using CertDesk.Integration;
using Microsoft.AspNetCore.Builder;using Microsoft.AspNetCore.Http;using Microsoft.Extensions.DependencyInjection;
namespace CertDesk.Integration.Server;
// Only a trusted server integration implements this port. It must authorize every request, not trust the UI.
internal interface IReviewPort{
 ReviewList Get(HttpContext c,string project);void Update(HttpContext c,string project,string part,EditIdentity edit);void Select(HttpContext c,string project,string part,ChooseEvidence e);List<ArchivedLink> History(HttpContext c,string project,string part);IResult Open(HttpContext c,string project,string part,long v,string type);}
internal static class ReviewRoutes{
 static IResult Call(HttpContext c,Func<IReviewPort,IResult> op){c.Response.Headers.CacheControl="private, no-store";var p=c.RequestServices.GetService<IReviewPort>();if(p==null)return Results.Problem(statusCode:503,title:"Review provider not configured");try{return op(p);}catch(PolicySourceUnavailable){return Results.StatusCode(503);}catch(UnauthorizedAccessException){return Results.StatusCode(403);}catch(KeyNotFoundException){return Results.NotFound();}catch(ArgumentException){return Results.BadRequest();}catch(InvalidDataException){return Results.Conflict();}}
 internal static void MapReviewPort(this WebApplication app){var g=app.MapGroup("/api/projects/{project}/cert-review");
 g.MapGet("/rows",(HttpContext c,string project)=>Call(c,p=>Results.Ok(p.Get(c,project))));
 g.MapPut("/parts/{part}/identity",(HttpContext c,string project,string part,EditIdentity e)=>Call(c,p=>{p.Update(c,project,part,e);return Results.NoContent();}));
 g.MapPost("/parts/{part}/evidence",(HttpContext c,string project,string part,ChooseEvidence e)=>Call(c,p=>{p.Select(c,project,part,e);return Results.StatusCode(201);}));
 g.MapGet("/parts/{part}/history",(HttpContext c,string project,string part)=>Call(c,p=>Results.Ok(p.History(c,project,part))));
 g.MapGet("/parts/{part}/history/{v:long}/{type}/content",(HttpContext c,string project,string part,long v,string type)=>Call(c,p=>p.Open(c,project,part,v,type)));
 }}
