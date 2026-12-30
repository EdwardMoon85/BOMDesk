using System.IO;using System.IO.Compression;using System.Net;using System.Net.Http;using System.Net.Http.Json;using System.Security.Cryptography;using System.Windows;using System.Windows.Controls;using Microsoft.Win32;using CertDesk.Receiving;
namespace CertDesk.Client;
internal sealed record Ack(string Version,string Stamp,string Sha,long Bytes);
internal sealed class StaffReceiveWindow:Window {
 readonly Uri server;readonly Guid project;readonly Func<bool,string?> picker;readonly HttpClient http=new(new SocketsHttpHandler{AllowAutoRedirect=false,UseProxy=false,UseCookies=false}){Timeout=TimeSpan.FromMinutes(8)};
 internal readonly TextBox IdBox=new(),ShaBox=new();internal readonly Button Download=new(){Content=global::CertDesk.Client.UiText.Get("Linked.142")},Reopen=new(){Content=global::CertDesk.Client.UiText.Get("Linked.117")},Cancel=new(){Content=global::CertDesk.Client.UiText.Get("Linked.267")};
 internal readonly TextBlock Status=new(){TextWrapping=TextWrapping.Wrap};internal readonly ListBox Entries=new(){Height=118};internal Task Last=Task.CompletedTask;
 CancellationTokenSource? active;readonly CancellationTokenSource life=new();readonly System.Windows.Threading.DispatcherTimer clock=new(){Interval=TimeSpan.FromSeconds(2)};Ack? watching;Guid watchedId;bool polling;int generation;bool closed;
 internal StaffReceiveWindow(Uri host,Guid p):this(host,p,null){}
 internal StaffReceiveWindow(Uri host,Guid p,Func<bool,string?>? choose){if(host.Scheme!="http"||host.Host!="127.0.0.1"||host.AbsolutePath!="/"||host.UserInfo!=""||host.Query!=""||host.Fragment!=""||p==Guid.Empty)throw new ArgumentException();server=host;project=p;picker=choose??Pick;
 Title=global::CertDesk.Client.UiText.Get("Linked.022");Width=670;Height=480;MinWidth=540;MinHeight=425;WindowStartupLocation=WindowStartupLocation.CenterOwner;
 var panel=new StackPanel{Margin=new Thickness(18)};Content=panel;panel.Children.Add(new TextBlock{Text=global::CertDesk.Client.UiText.Get("Linked.215"),TextWrapping=TextWrapping.Wrap});void Line(string s,UIElement e){panel.Children.Add(new TextBlock{Text=s,Margin=new Thickness(0,9,0,3)});panel.Children.Add(e);}
 Line(global::CertDesk.Client.UiText.Get("Linked.180"),IdBox);Line(global::CertDesk.Client.UiText.Get("Linked.118"),ShaBox);
 var bar=new WrapPanel{Margin=new Thickness(0,10,0,6)};foreach(var b in new[]{Download,Reopen,Cancel}){b.Margin=new Thickness(0,0,7,0);b.Padding=new Thickness(10,5,10,5);bar.Children.Add(b);}panel.Children.Add(bar);panel.Children.Add(Status);Line(global::CertDesk.Client.UiText.Get("Linked.093"),Entries);
 void Changed(){Stop(global::CertDesk.Client.UiText.Get("Linked.228"));}IdBox.TextChanged+=(_,_)=>Changed();ShaBox.TextChanged+=(_,_)=>Changed();
 Download.Click+=(_,_)=>Last=Go(false);Reopen.Click+=(_,_)=>Last=Go(true);Cancel.Click+=(_,_)=>Stop(global::CertDesk.Client.UiText.Get("Linked.232"));clock.Tick+=async(_,_)=>await PollGrant();clock.Start();Closed+=(_,_)=>{closed=true;clock.Stop();life.Cancel();Stop(null);http.Dispose();life.Dispose();};
 Reset(global::CertDesk.Client.UiText.Get("Linked.181"));}
 void Reset(string? m){if(closed)return;if(m!=null)Status.Text=m;bool ok=Guid.TryParse(IdBox.Text.Trim(),out var id)&&id!=Guid.Empty&&ShaBox.Text.Trim().Length==64&&ShaBox.Text.Trim().All(char.IsAsciiHexDigit);Download.IsEnabled=Reopen.IsEnabled=ok&&active==null;Cancel.IsEnabled=active!=null;}
 void Stop(string? m){generation++;watching=null;active?.Cancel();if(!closed)Entries.ItemsSource=null;Reset(m);}
 async Task PollGrant(){var pin=watching;var epoch=generation;if(closed||polling||pin==null||active!=null)return;polling=true;
 using var timeout=CancellationTokenSource.CreateLinkedTokenSource(life.Token);timeout.CancelAfter(TimeSpan.FromSeconds(3));bool valid=false;
 try{var url=new Uri(server,$"/api/projects/{project:D}/staff-deliveries/{watchedId:D}/receipt");using var r=await http.GetAsync(url,timeout.Token);
 if(r.IsSuccessStatusCode&&r.RequestMessage?.RequestUri==url){var q=await r.Content.ReadFromJsonAsync<Ack>(cancellationToken:timeout.Token);valid=q==pin;}}
 catch(Exception e)when(e is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException or IOException or InvalidOperationException){}
 finally{polling=false;if(!valid&&!closed&&generation==epoch&&watching==pin)Stop(global::CertDesk.Client.UiText.Get("Linked.182"));}}
 string? Pick(bool existing){if(existing){var d=new OpenFileDialog{Filter="ZIP (*.zip)|*.zip",CheckFileExists=true,Multiselect=false};return d.ShowDialog(this)==true?d.FileName:null;}
 var o=new SaveFileDialog{Filter="ZIP (*.zip)|*.zip",DefaultExt=".zip",AddExtension=true,OverwritePrompt=true,FileName="CertDesk-제출.zip"};return o.ShowDialog(this)==true?o.FileName:null;}
 string Failure(HttpStatusCode? status)=>status switch {HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized=>global::CertDesk.Client.UiText.Get("Linked.183"),HttpStatusCode.ServiceUnavailable=>global::CertDesk.Client.UiText.Get("Linked.305"),HttpStatusCode.Conflict=>global::CertDesk.Client.UiText.Get("Linked.119"),_=>global::CertDesk.Client.UiText.Get("Linked.154")};
 async Task Go(bool reopen){if(active!=null||closed||!Guid.TryParse(IdBox.Text.Trim(),out var id)||id==Guid.Empty)return;string sha=ShaBox.Text.Trim().ToLowerInvariant();if(sha.Length!=64||!sha.All(char.IsAsciiHexDigit))return;var target=picker(reopen);if(target==null)return;
 Stop(null);int epoch=generation;var local=new CancellationTokenSource();active=local;var ct=local.Token;bool Live()=>!closed&&generation==epoch&&!ct.IsCancellationRequested;Reset(reopen?global::CertDesk.Client.UiText.Get("Linked.156"):global::CertDesk.Client.UiText.Get("Linked.258"));
 try{if(!Path.IsPathFullyQualified(target)||target.StartsWith(@"\\",StringComparison.Ordinal)||!Path.GetExtension(target).Equals(".zip",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
 if(!reopen){if(File.Exists(target)){if(Live())Status.Text=global::CertDesk.Client.UiText.Get("Linked.043");return;}
 await Receiver.SaveAsync(http,server,project,id,sha,target,ct);if(Live())Status.Text=global::CertDesk.Client.UiText.Get("Linked.184")+Path.GetFileName(target)+global::CertDesk.Client.UiText.Get("Linked.002");}
 else{var prefix=new Uri(server,$"/api/projects/{project:D}/staff-deliveries/{id:D}/");using var meta=await http.GetAsync(new Uri(prefix,"receipt"),ct);meta.EnsureSuccessStatusCode();var q=await meta.Content.ReadFromJsonAsync<Ack>(cancellationToken:ct);
 if(q==null||q.Sha!=sha||q.Bytes<=0||q.Bytes>2147483648L)throw new InvalidDataException();
 using var f=new FileStream(target,FileMode.Open,FileAccess.Read,FileShare.Read,65536,true);if(f.Length!=q.Bytes||!Convert.ToHexString(await SHA256.HashDataAsync(f,ct)).Equals(sha,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
 using var ok=await http.PostAsJsonAsync(new Uri(prefix,"confirm"),q,ct);ok.EnsureSuccessStatusCode();if(ok.StatusCode!=HttpStatusCode.NoContent)throw new InvalidDataException();
 f.Position=0;using var z=new ZipArchive(f,ZipArchiveMode.Read,true);if(z.Entries.Count>5010||z.GetEntry("BOM.xlsx")==null||z.GetEntry("manifest.json")==null)throw new InvalidDataException();
 var names=z.Entries.Select(e=>e.FullName).Take(30).ToArray();if(Live()){Entries.ItemsSource=names;watching=q;watchedId=id;Status.Text=global::CertDesk.Client.UiText.Get("Linked.234")+Path.GetFileName(target)+" · "+z.Entries.Count+global::CertDesk.Client.UiText.Get("Linked.046");}}}
 catch(HttpRequestException e){if(Live())Status.Text=Failure(e.StatusCode);}
 catch(OperationCanceledException){if(!closed&&epoch==generation)Status.Text=global::CertDesk.Client.UiText.Get("Linked.269");}
 catch(Exception e)when(e is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException or InvalidOperationException){if(Live())Status.Text=e is InvalidDataException?global::CertDesk.Client.UiText.Get("Linked.191"):global::CertDesk.Client.UiText.Get("Linked.276");}
 finally{if(active==local)active=null;local.Dispose();Reset(null);}}
}
