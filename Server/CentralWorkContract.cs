using System.Security.Cryptography;using CertDesk.Integration;using Microsoft.AspNetCore.Builder;using Microsoft.AspNetCore.Http;using Microsoft.Extensions.DependencyInjection;
namespace CertDesk.Integration.Server;
internal enum CentralAction{EditIdentity,VerifyApprovedOriginal}
internal interface ICompanyWorkBoundary{
 // Implementer authenticates the current HTTP context and binds current project/action.
 // The callback covers the write's commit, not just a previously-observed UI flag.
 T Current<T>(HttpContext context,string project,CentralAction action,Func<long,T> guarded);
}
internal sealed record ApprovedFile(string Project,string Part,long RowVersion,string PolicyGeneration,string Maker,string Model,string Type,string Issuer,string Document,string Revision,string SourcePin,string Sha);
internal interface ICompanyOriginals{Stream OpenPinned(HttpContext c,ApprovedFile approved);}
internal sealed record VerifyOriginal(long RowVersion,string Type,string SourcePin);
internal static class CentralWorkContract{
 const long MaxBytes=128L*1024*1024;
 internal static void Map(WebApplication app,string? configured){
 var g=app.MapGroup("/api/connection/v2/{instance:guid}/projects/{pr}/parts/{part}");
 async Task<IResult> Run(HttpContext c,Guid instance,string pr,string part,Func<ICompanyWorkBoundary,Task<IResult>> handle){
  c.Response.Headers.CacheControl="private,no-store";
  if(!Guid.TryParseExact(configured,"D",out var expected)||expected==Guid.Empty)return Results.StatusCode(503);
  if(instance!=expected)return Results.Conflict();c.Response.Headers["X-CertDesk-Instance"]=expected.ToString("D");c.Response.Headers["X-CertDesk-Contract"]="scoped-work-2";if(!Guid.TryParseExact(pr,"N",out _)||!Guid.TryParseExact(part,"N",out _))return Results.BadRequest();
  var scope=c.RequestServices.GetService<ICompanyWorkBoundary>();if(scope==null)return Results.StatusCode(503);
  try{return await handle(scope);}catch(UnauthorizedAccessException){return Results.StatusCode(403);}catch(PolicySourceUnavailable){return Results.StatusCode(503);}catch(KeyNotFoundException){return Results.NotFound();}catch(InvalidDataException){return Results.Conflict();}catch(OperationCanceledException){return Results.StatusCode(499);}catch(IOException){return Results.StatusCode(503);}}
 g.MapGet("/review",(HttpContext c,Guid instance,string pr,string part)=>Run(c,instance,pr,part,async access=>{
   await Task.CompletedTask;var policy=c.RequestServices.GetService<IPolicyPort>();if(policy==null)return Results.StatusCode(503);
   long? editGrant=null;if(c.RequestServices.GetService<IReviewPort>()!=null)try{editGrant=access.Current(c,pr,CentralAction.EditIdentity,v=>v);}catch(UnauthorizedAccessException){}
   return access.Current(c,pr,CentralAction.VerifyApprovedOriginal,v=>{var d=policy.Details(c,pr,part);
    if(d.Hold!=null||d.Requirements==null||d.RowVersion<1||string.IsNullOrWhiteSpace(d.Token)||string.IsNullOrWhiteSpace(d.Maker)||string.IsNullOrWhiteSpace(d.Model)||d.Requirements.Count!=d.Required||d.Requirements.Count(x=>x.Reason=="Valid")!=d.Covered||d.Requirements.GroupBy(x=>x.Type).Any(g=>string.IsNullOrWhiteSpace(g.Key)||g.Count()!=1))return Results.StatusCode(503);
    return Results.Ok(new{project=pr,part,rowVersion=d.RowVersion,grant=v,mayEdit=editGrant==v,maker=d.Maker,model=d.Model,required=d.Required,covered=d.Covered,requirements=d.Requirements.Select(q=>new{type=q.Type,reason=q.Reason,document=q.Document,revision=q.Revision,sourcePin=q.Reason=="Valid"?q.SourcePin:null})});});
 }));
 g.MapPut("/identity",(HttpContext c,Guid instance,string pr,string part,EditIdentity change)=>Run(c,instance,pr,part,async access=>{
   await Task.CompletedTask;var review=c.RequestServices.GetService<IReviewPort>();if(review==null)return Results.StatusCode(503);
   if(change.Version<1||string.IsNullOrWhiteSpace(change.Vendor)||change.Vendor.Length>160||string.IsNullOrWhiteSpace(change.Model)||change.Model.Length>160)return Results.BadRequest();
   return access.Current(c,pr,CentralAction.EditIdentity,g=>{if(!MatchesGrant(c,g))return Results.Conflict();c.RequestAborted.ThrowIfCancellationRequested();review.Update(c,pr,part,change);return Results.NoContent();});}));
 g.MapPost("/verify-approved-original",(HttpContext c,Guid instance,string pr,string part,VerifyOriginal request)=>Run(c,instance,pr,part,async access=>{
   var policy=c.RequestServices.GetService<IPolicyPort>();var originals=c.RequestServices.GetService<ICompanyOriginals>();if(policy==null||originals==null)return Results.StatusCode(503);
   if(request.RowVersion<1||string.IsNullOrWhiteSpace(request.Type)||request.Type.Length>64||!LowerHex(request.SourcePin))return Results.BadRequest();
   ApprovedFile Find(){var d=policy.Details(c,pr,part);if(d.Hold!=null||d.RowVersion!=request.RowVersion||d.Requirements==null||d.Requirements.Count(x=>x.Type==request.Type&&x.Reason=="Valid"&&x.SourcePin==request.SourcePin)!=1)throw new InvalidDataException();
    var matched=d.Options.Where(x=>x.Type==request.Type&&x.Pin==request.SourcePin&&LowerHex(x.Sha)).Take(2).ToArray();if(matched.Length!=1)throw new InvalidDataException();var p=matched[0];
    var q=d.Requirements.Single(x=>x.Type==request.Type&&x.Reason=="Valid"&&x.SourcePin==request.SourcePin);
    if(q.Document!=p.Original||q.Revision!=p.Revision||string.IsNullOrWhiteSpace(p.Issuer)||string.IsNullOrWhiteSpace(d.Maker)||string.IsNullOrWhiteSpace(d.Model))throw new InvalidDataException();
    return new(pr,part,d.RowVersion,d.Token,d.Maker,d.Model,request.Type,p.Issuer,p.Original,p.Revision,p.Pin,p.Sha);}
   var owned=access.Current(c,pr,CentralAction.VerifyApprovedOriginal,epoch=>{if(!MatchesGrant(c,epoch))throw new InvalidDataException();var bound=Find();return(epoch,bound,stream:originals.OpenPinned(c,bound));});
   long bytes=0;string digest;using(var s=owned.stream)using(var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256)){var block=new byte[65536];while(true){c.RequestAborted.ThrowIfCancellationRequested();int n=await s.ReadAsync(block.AsMemory(),c.RequestAborted);if(n==0)break;bytes+=n;if(bytes>MaxBytes)return Results.StatusCode(413);hash.AppendData(block,0,n);}digest=Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();}
   return access.Current(c,pr,CentralAction.VerifyApprovedOriginal,epoch=>{c.RequestAborted.ThrowIfCancellationRequested();if(epoch!=owned.epoch||Find()!=owned.bound||bytes==0||digest!=owned.bound.Sha)return Results.Conflict();
    return Results.Ok(new{verified=true,bytes,sha=digest,issuer=owned.bound.Issuer,document=owned.bound.Document,revision=owned.bound.Revision});});
 }));}
 static bool MatchesGrant(HttpContext c,long epoch)=>!c.Request.Headers.TryGetValue("X-CertDesk-Observed-Grant",out var observed)||(observed.Count==1&&observed[0]==epoch.ToString(System.Globalization.CultureInfo.InvariantCulture));
 static bool LowerHex(string? s)=>s is {Length:64}&&s.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
}
