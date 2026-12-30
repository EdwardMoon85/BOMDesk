using System.IO;using System.Net.Http;
using System.Buffers;using System.Net;using System.Net.Http.Json;using System.Security.Cryptography;
namespace CertDesk.Receiving;
// Localhost candidate, no actual authority adapter or credentials. Never overwrite an existing file.
internal static class Receiver {
 internal static async Task SaveAsync(HttpClient client,Uri host,Guid project,Guid delivery,string expectedSha,string destination,CancellationToken ct) {
  if(!host.IsLoopback||host.Scheme!="http"||host.AbsolutePath!="/"||host.UserInfo!=""||host.Query!=""||host.Fragment!=""||
     expectedSha.Length!=64||!expectedSha.All(char.IsAsciiHexDigit)||!Path.IsPathFullyQualified(destination)||new Uri(destination).IsUnc)throw new ArgumentException();
  string? stage=null;var api=new Uri(host,$"/api/projects/{project:D}/staff-deliveries/{delivery:D}/");
  try{using var res=await client.GetAsync(new Uri(api,"content"),HttpCompletionOption.ResponseHeadersRead,ct);
   res.EnsureSuccessStatusCode();if(res.StatusCode!=HttpStatusCode.OK||res.RequestMessage?.RequestUri!=new Uri(api,"content"))throw new InvalidDataException();
   string Header(string x)=>res.Headers.TryGetValues(x,out var v)?v.Single():throw new InvalidDataException();
   string sha=Header("X-CertDesk-Receipt-Sha"),stamp=Header("X-CertDesk-Receipt-Stamp"),version=Header("X-CertDesk-Delivery-Version");
   long bytes=res.Content.Headers.ContentLength??-1;if(bytes is <=0 or >2147483648L||!sha.Equals(expectedSha,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
   string proposed=Path.Combine(Path.GetDirectoryName(destination)!,".certdesk-"+Guid.NewGuid().ToString("N")+".partial");
   using(var dst=new FileStream(proposed,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stage=proposed;
    using var src=await res.Content.ReadAsStreamAsync(ct);using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    byte[] buf=ArrayPool<byte>.Shared.Rent(65536);long seen=0;try{int n;while((n=await src.ReadAsync(buf.AsMemory(0,65536),ct))!=0){
     seen+=n;if(seen>bytes)throw new InvalidDataException();hash.AppendData(buf,0,n);await dst.WriteAsync(buf.AsMemory(0,n),ct);}
     if(seen!=bytes||!Convert.ToHexString(hash.GetHashAndReset()).Equals(expectedSha,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
     dst.Flush(true);}finally{ArrayPool<byte>.Shared.Return(buf,true);}}
   var confirm=new Uri(api,"confirm");using var ack=await client.PostAsJsonAsync(confirm,new {version,stamp,sha,bytes},ct);
   ack.EnsureSuccessStatusCode();if(ack.StatusCode!=HttpStatusCode.NoContent||ack.RequestMessage?.RequestUri!=confirm)throw new InvalidDataException("Final confirmation unavailable.");
   ct.ThrowIfCancellationRequested();File.Move(stage,destination,false);stage=null;
  }finally{if(stage!=null)File.Delete(stage);}
 }
}
