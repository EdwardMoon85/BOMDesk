using System.IO;using System.Net;using System.Net.Http;using System.Net.Http.Headers;using System.Net.Security;using System.Security.Cryptography;using System.Security.Cryptography.X509Certificates;using System.Windows;using System.Windows.Controls;using Microsoft.Win32;
namespace CertDesk.Client;
internal sealed class DeskAccessException(int status):IOException("Company access rejected"){internal int Status{get;}=status;}
internal sealed record DeskSession(string Scope,string Account,bool CanCreate);
internal sealed record DeskAccess(bool CanEdit,bool Archived);
internal static class CompanyHttp{
 internal static HttpClient Connect(string endpoint,string accessKey,string? pinFile){
  if(endpoint.Length>512||endpoint!=endpoint.Trim()||endpoint.IndexOfAny(['\\','?','#','@','\r','\n','\t'])>=0||!Uri.TryCreate(endpoint,UriKind.Absolute,out var u)||u.Scheme!="https"||u.AbsolutePath!="/"||u.UserInfo!=""||u.Port<1||u.Port>65535||!System.Text.RegularExpressions.Regex.IsMatch(accessKey,@"\A[0-9A-Fa-f]{64}\z"))throw new ArgumentException("Company mode requires a valid HTTPS server URL and personal access key.");
  var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseProxy=false,CheckCertificateRevocationList=true};
  if(!String.IsNullOrEmpty(pinFile)){
   string f=Path.GetFullPath(pinFile);if(!File.Exists(f)||new FileInfo(f).Length>131072)throw new IOException("Choose the authorized public server certificate.");
   using var pin=Path.GetExtension(f).Equals(".pem",StringComparison.OrdinalIgnoreCase)||Path.GetExtension(f).Equals(".crt",StringComparison.OrdinalIgnoreCase)?X509Certificate2.CreateFromPem(File.ReadAllText(f)):X509CertificateLoader.LoadCertificateFromFile(f);
   byte[] expected=SHA256.HashData(pin.RawData);if(!ValidServerLeaf(pin))throw new IOException("The authorized leaf certificate is invalid or expired.");
   // This explicit out-of-band pin is a separate trust method: the peer must be the exact approved leaf AND match the URL host. No trust store changes.
   handler.ServerCertificateCustomValidationCallback=(_,cert,chain,errors)=>cert!=null&&(errors&(SslPolicyErrors.RemoteCertificateNameMismatch|SslPolicyErrors.RemoteCertificateNotAvailable))==0&&ValidServerLeaf(cert)&&CryptographicOperations.FixedTimeEquals(expected,SHA256.HashData(cert.RawData));
  }
  var http=new HttpClient(handler){BaseAddress=new Uri(u.GetLeftPart(UriPartial.Authority)+"/"),Timeout=TimeSpan.FromSeconds(15)};http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",accessKey);return http;
 }
 static bool ValidServerLeaf(X509Certificate2 c)=>c.NotBefore.ToUniversalTime()<=DateTime.UtcNow&&c.NotAfter.ToUniversalTime()>DateTime.UtcNow&&!c.Extensions.OfType<X509BasicConstraintsExtension>().Any(x=>x.CertificateAuthority)&&c.Extensions.OfType<X509EnhancedKeyUsageExtension>().Any(x=>x.EnhancedKeyUsages.Cast<Oid>().Any(y=>y.Value=="1.3.6.1.5.5.7.3.1"));
 internal static async Task<DeskSession> Verify(HttpClient api){using var r=await api.GetAsync("/api/bom-workspace/session");if((int)r.StatusCode is 401 or 403)throw new DeskAccessException((int)r.StatusCode);r.EnsureSuccessStatusCode();var s=await System.Net.Http.Json.HttpContentJsonExtensions.ReadFromJsonAsync<DeskSession>(r.Content);if(s==null||s.Scope!="bom-company-v1"||string.IsNullOrEmpty(s.Account))throw new IOException("Remote service identity mismatch.");return s;}
}
internal static class CompanyLogin{
 internal static (HttpClient Api,DeskSession Session)? Open(){var w=new CompanyLoginWindow();return w.ShowDialog()==true?w.Connection:null;}
}
