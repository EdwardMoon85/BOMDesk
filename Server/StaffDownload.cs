using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
namespace CertDesk.Integration.Server;
// Issuer implements from authenticated server context, current recipient+project grants,
// expiry, revisions, generation and a server-owned publication receipt. Never infer from HTTP headers/filename.
internal sealed record DeliveryPin(Guid Project,Guid Id,string AuthorityVersion,string ReceiptStamp,string Sha,long Bytes,DateTimeOffset ExpiresUtc);
internal sealed class RecipientAuthorityUnavailable:Exception {}
internal interface IStaffDeliveryBoundary {
 DeliveryPin Current(HttpContext request, Guid project, Guid delivery);
 // Same publication/grant and version as Current. Open a stable, seekable, immutable server-side handle.
 Stream OpenPinned(HttpContext request, DeliveryPin delivery);
}
internal sealed record ReceiveProof(string Version,string Stamp,string Sha,long Bytes);
internal static class StaffDownload {
 const int Block=65536; const long Max=2L*1024*1024*1024;
 static bool Hex(string? s)=>s is {Length:64}&&s.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
 static bool Version(string s)=>s is {Length:>0 and <=80}&&s.All(c=>char.IsAsciiLetterOrDigit(c)||c=='-'||c=='_');
 static DeliveryPin Current(IStaffDeliveryBoundary b,HttpContext c,Guid p,Guid id) {
  var q=b.Current(c,p,id);
  if(q.Project!=p||q.Id!=id||q.ExpiresUtc<=DateTimeOffset.UtcNow)throw new UnauthorizedAccessException();
  if(!Version(q.AuthorityVersion)||!Hex(q.Sha)||!Hex(q.ReceiptStamp)||q.Bytes is <=0 or >Max)throw new InvalidDataException();
  return q;
 }
 static void Check(IStaffDeliveryBoundary b,HttpContext c,DeliveryPin q){
  c.RequestAborted.ThrowIfCancellationRequested();
  if(Current(b,c,q.Project,q.Id)!=q)throw new InvalidDataException();
 }
 static int Status(Exception e)=>e switch{
  UnauthorizedAccessException or KeyNotFoundException=>404,InvalidDataException or FileNotFoundException or DirectoryNotFoundException=>409,
  OperationCanceledException=>499,IOException or InvalidOperationException or RecipientAuthorityUnavailable=>503,_=>0};
 static void Fail(HttpContext c,int status){if(c.Response.HasStarted){c.Abort();return;}
  c.Response.Clear();c.Response.Headers.CacheControl="private,no-store";c.Response.StatusCode=status;}
 internal static void Map(WebApplication app){
 var g=app.MapGroup("/api/projects/{project:guid}/staff-deliveries/{id:guid}");
 g.MapGet("/receipt",(HttpContext c,Guid project,Guid id)=>{c.Response.Headers.CacheControl="private,no-store";var b=c.RequestServices.GetService<IStaffDeliveryBoundary>();if(b==null)return Results.StatusCode(503);
 try{var q=Current(b,c,project,id);return Results.Ok(new ReceiveProof(q.AuthorityVersion,q.ReceiptStamp,q.Sha,q.Bytes));}catch(Exception e) when(Status(e)!=0){return Results.StatusCode(Status(e));}});
 g.MapGet("/content",async (HttpContext c,Guid project,Guid id)=>{
  var r=c.Response;r.Headers.CacheControl="private,no-store";
  var b=c.RequestServices.GetService<IStaffDeliveryBoundary>();if(b==null){Fail(c,503);return;}
  try{var q=Current(b,c,project,id);if(c.Request.Headers.ContainsKey("Range")){Fail(c,416);return;}
   using var stream=b.OpenPinned(c,q);if(!stream.CanRead||!stream.CanSeek||stream.Length!=q.Bytes)throw new InvalidDataException();
   stream.Position=0;using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
   var buffer=ArrayPool<byte>.Shared.Rent(Block);
   try{long seen=0;int n;while((n=await stream.ReadAsync(buffer.AsMemory(0,Block),c.RequestAborted))!=0){
     Check(b,c,q);seen=checked(seen+n);if(seen>q.Bytes)throw new InvalidDataException();hash.AppendData(buffer,0,n);}
    if(seen!=q.Bytes||Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()!=q.Sha)throw new InvalidDataException();
    stream.Position=0;Check(b,c,q);r.ContentType="application/zip";r.ContentLength=q.Bytes;
    r.Headers.ContentDisposition="attachment; filename=\"CertDesk-submission.zip\"";
    r.Headers["X-CertDesk-Receipt-Sha"]=q.Sha;r.Headers["X-CertDesk-Receipt-Stamp"]=q.ReceiptStamp;
    r.Headers["X-CertDesk-Delivery-Version"]=q.AuthorityVersion;r.Headers["X-Content-Type-Options"]="nosniff";
    long sent=0;while(sent<q.Bytes){n=await stream.ReadAsync(buffer.AsMemory(0,(int)Math.Min(Block,q.Bytes-sent)),c.RequestAborted);
     if(n==0)throw new InvalidDataException();Check(b,c,q);await r.Body.WriteAsync(buffer.AsMemory(0,n),c.RequestAborted);
     await r.Body.FlushAsync(c.RequestAborted);sent+=n;}
   }finally{ArrayPool<byte>.Shared.Return(buffer,true);}
  }catch(Exception ex) when(Status(ex)!=0){Fail(c,Status(ex));}
 });
 g.MapPost("/confirm",async (HttpContext c,Guid project,Guid id,ReceiveProof proof)=>{
  c.Response.Headers.CacheControl="private,no-store";var b=c.RequestServices.GetService<IStaffDeliveryBoundary>();if(b==null)return Results.StatusCode(503);
  try{var q=Current(b,c,project,id);if(q.AuthorityVersion!=proof.Version||q.ReceiptStamp!=proof.Stamp||q.Sha!=proof.Sha||q.Bytes!=proof.Bytes)return Results.Conflict();
   // Recheck the same immutable publication before client-side no-overwrite publication, including a missing/replaced origin.
   using var source=b.OpenPinned(c,q);if(!source.CanSeek||source.Length!=q.Bytes)return Results.Conflict();source.Position=0;
   var block=ArrayPool<byte>.Shared.Rent(Block);using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
   try{long count=0;int n;while((n=await source.ReadAsync(block.AsMemory(0,Block),c.RequestAborted))>0){Check(b,c,q);count+=n;if(count>q.Bytes)return Results.Conflict();hash.AppendData(block,0,n);}
    if(count!=q.Bytes||Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant()!=q.Sha)return Results.Conflict();Check(b,c,q);return Results.NoContent();}
   finally{ArrayPool<byte>.Shared.Return(block,true);}
  }
  catch(Exception ex) when(Status(ex)!=0){return Results.StatusCode(Status(ex));}
 });}
}
