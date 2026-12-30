using System.IO;using System.Net;using System.Net.Http;using System.Net.Http.Json;using System.Text.Json;using System.Windows;using System.Windows.Controls;
namespace CertDesk.Client;
// The instance ID is a public deployment label, not a password or permission.
internal sealed record ConfiguredEndpoint(string Url,string Instance){
 internal static ConfiguredEndpoint Parse(string? url,string? id){
  if(url==null||url.Length>512||url!=url.Trim()||url.IndexOfAny(['\\','?','#','@','\r','\n','\t'])>=0||!Uri.TryCreate(url,UriKind.Absolute,out var u)||u.AbsolutePath!="/"||u.UserInfo.Length!=0||u.Port<1||u.Port>65535)throw new InvalidDataException(global::CertDesk.Client.UiText.Get("Linked.064"));
  if(u.Scheme=="https")throw new InvalidDataException(global::CertDesk.Client.UiText.Get("Linked.304"));
  if(u.Scheme!="http"||u.Host!="127.0.0.1"||u.Port<1024||!(url==$"http://127.0.0.1:{u.Port}"||url==$"http://127.0.0.1:{u.Port}/"))throw new InvalidDataException(global::CertDesk.Client.UiText.Get("Linked.122"));
  if(!Guid.TryParseExact(id,"D",out var g)||g==Guid.Empty)throw new InvalidDataException(global::CertDesk.Client.UiText.Get("Linked.097"));return new(u.GetLeftPart(UriPartial.Authority)+"/",g.ToString("D"));
 }
}
internal sealed class EndpointStore(string file){
 internal static string UserFile=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BOMDesk","legacy-endpoint-v1.json");
 internal static EndpointStore Default()=>new(UserFile);
 internal ConfiguredEndpoint? Read(){
  try{using var f=File.OpenRead(file);if(f.Length is 0 or >4096)throw new InvalidDataException(global::CertDesk.Client.UiText.Get("Linked.151"));
   using var j=JsonDocument.Parse(f);var v=j.RootElement;if(v.ValueKind!=JsonValueKind.Object||v.EnumerateObject().Count()!=3||v.GetProperty("v").GetInt32()!=1)throw new InvalidDataException(global::CertDesk.Client.UiText.Get("Linked.152"));
   return ConfiguredEndpoint.Parse(v.GetProperty("url").GetString(),v.GetProperty("id").GetString());}
  catch(FileNotFoundException){return null;}catch(DirectoryNotFoundException){return null;}
 }
 internal void Save(ConfiguredEndpoint a){a=ConfiguredEndpoint.Parse(a.Url,a.Instance);string dir=Path.GetDirectoryName(file)!;Directory.CreateDirectory(dir);string tmp=Path.Combine(dir,"endpoint-"+Guid.NewGuid().ToString("N")+".tmp");
  try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(f,new {v=1,url=a.Url,id=a.Instance});f.Flush(true);}File.Move(tmp,file,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
 internal void Reset(){try{File.Delete(file);}catch(DirectoryNotFoundException){}}
}
internal sealed class ScopedReadHandler(ConfiguredEndpoint endpoint):HttpMessageHandler {
 readonly HttpClient net=new(new HttpClientHandler{UseProxy=false,UseCookies=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(5),MaxResponseContentBufferSize=8*1024*1024};
 protected override void Dispose(bool disposing){if(disposing)net.Dispose();base.Dispose(disposing);}
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
  Uri? u=req.RequestUri;var expected=new Uri(endpoint.Url);if(req.Method!=HttpMethod.Get||u==null||u.Scheme!=expected.Scheme||u.Authority!=expected.Authority||u.Query.Length!=0)return new(HttpStatusCode.Forbidden);
  var path=u.AbsolutePath;var parts=path.Split('/');
  if(path!="/api/projects"&&!(parts.Length==5&&parts[1]=="api"&&parts[2]=="projects"&&parts[4]=="parts"&&parts[3].Length is >0 and <=128&&parts[3].All(c=>char.IsAsciiLetterOrDigit(c)||c=='-'||c=='_')))return new(HttpStatusCode.Forbidden);
  using var scoped=new HttpRequestMessage(HttpMethod.Get,new Uri(expected,"api/connection/v1/"+endpoint.Instance+path[4..]));var res=await net.SendAsync(scoped,ct);
  if(!res.IsSuccessStatusCode)return res;
  if(!res.Headers.TryGetValues("X-CertDesk-Instance",out var ids)||!ids.SequenceEqual([endpoint.Instance])||!res.Headers.TryGetValues("X-CertDesk-Contract",out var cs)||!cs.SequenceEqual(["scoped-bom-read-1"])){res.Dispose();throw new InvalidDataException(global::CertDesk.Client.UiText.Get("Linked.025"));}
  return res;
 }
}
internal sealed record EndpointStart(HttpClient Api,bool Restricted,string Note,ConfiguredEndpoint? ReviewEndpoint=null);
internal static class EndpointBinding{
 sealed class Blocked:HttpMessageHandler{protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));}
 internal static HttpClient Client(ConfiguredEndpoint a){a=ConfiguredEndpoint.Parse(a.Url,a.Instance);return new(new ScopedReadHandler(a)){BaseAddress=new Uri(a.Url),Timeout=TimeSpan.FromSeconds(6)};}
 internal static EndpointStart Start(EndpointStore st){try{var a=st.Read();return a==null?new(new HttpClient{BaseAddress=new Uri("http://127.0.0.1:51873"),Timeout=TimeSpan.FromSeconds(6)},false,global::CertDesk.Client.UiText.Get("Linked.078")):new(Client(a),true,global::CertDesk.Client.UiText.Get("Linked.123")+a.Url+global::CertDesk.Client.UiText.Get("Linked.005"),a);}
 catch(Exception ex)when(ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException){return new(new HttpClient(new Blocked()){BaseAddress=new Uri("http://127.0.0.1:51873")},true,global::CertDesk.Client.UiText.Get("Linked.237"));}}
 internal static async Task<int> Probe(ConfiguredEndpoint a,CancellationToken token){using var api=Client(a);using var res=await api.GetAsync("/api/projects",token);if(!res.IsSuccessStatusCode)throw new InvalidDataException((int)res.StatusCode switch{401 or 403=>global::CertDesk.Client.UiText.Get("Linked.284"),409=>global::CertDesk.Client.UiText.Get("Linked.260"),503=>global::CertDesk.Client.UiText.Get("Linked.155"),_=>global::CertDesk.Client.UiText.Get("Linked.026")+(int)res.StatusCode});var result=await res.Content.ReadFromJsonAsync<List<Project>>(cancellationToken:token);if(result==null||result.Any(x=>string.IsNullOrWhiteSpace(x?.Id)||string.IsNullOrWhiteSpace(x.Name))||result.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()!=result.Count)throw new InvalidDataException(global::CertDesk.Client.UiText.Get("Linked.283"));return result.Count;}
}
internal sealed class EndpointPanel:Window{
 internal readonly TextBox UrlBox=new(),IdBox=new();internal readonly Button Test=new(){Content=global::CertDesk.Client.UiText.Get("Linked.188")},Save=new(){Content=global::CertDesk.Client.UiText.Get("Linked.301")},Reset=new(){Content=global::CertDesk.Client.UiText.Get("Linked.079")};internal readonly TextBlock Result=new(){TextWrapping=TextWrapping.Wrap};internal Task Last=Task.CompletedTask;
 readonly EndpointStore store;readonly CancellationTokenSource life=new();int epoch;
 internal EndpointPanel(EndpointStore s){store=s;Title=global::CertDesk.Client.UiText.Get("Linked.024");Width=620;Height=390;var v=new StackPanel{Margin=new Thickness(18)};Content=v;
 void Add(FrameworkElement el){el.Margin=new Thickness(0,3,0,3);v.Children.Add(el);}Add(new TextBlock{Text=global::CertDesk.Client.UiText.Get("Linked.081"),TextWrapping=TextWrapping.Wrap});Add(new TextBlock{Text=global::CertDesk.Client.UiText.Get("Linked.124")});Add(UrlBox);Add(new TextBlock{Text=global::CertDesk.Client.UiText.Get("Linked.069")});Add(IdBox);Add(Test);Add(Save);Add(Reset);Add(Result);
 try{var p=s.Read();UrlBox.Text=p?.Url??"";IdBox.Text=p?.Instance??"";}catch(Exception){Result.Text=global::CertDesk.Client.UiText.Get("Linked.235");}
 void Edit(){epoch++;Save.IsEnabled=false;}UrlBox.TextChanged+=(_,_)=>Edit();IdBox.TextChanged+=(_,_)=>Edit();Save.IsEnabled=false;
 Test.Click+=(_,_)=>Last=Check(false);Save.Click+=(_,_)=>Last=Check(true);Reset.Click+=(_,_)=>{epoch++;try{s.Reset();UrlBox.Clear();IdBox.Clear();Save.IsEnabled=false;Result.Text=global::CertDesk.Client.UiText.Get("Linked.096");}catch(Exception){Result.Text=global::CertDesk.Client.UiText.Get("Linked.179");}};
 Closed+=(_,_)=>{epoch++;life.Cancel();};}
 async Task Check(bool persist){int generation=++epoch;Save.IsEnabled=false;
 try{var a=ConfiguredEndpoint.Parse(UrlBox.Text,IdBox.Text);int n=await EndpointBinding.Probe(a,life.Token);if(generation!=epoch||life.IsCancellationRequested)return;
 if(persist){store.Save(a);Result.Text=global::CertDesk.Client.UiText.Get("Linked.239");}else{Result.Text=global::CertDesk.Client.UiText.Get("Linked.146")+n+global::CertDesk.Client.UiText.Get("Linked.048");Save.IsEnabled=true;}
 }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException or JsonException or FormatException or InvalidOperationException or InvalidDataException){if(generation==epoch&&!life.IsCancellationRequested)Result.Text=global::CertDesk.Client.UiText.Get("Linked.187")+ex.Message;}}
}
