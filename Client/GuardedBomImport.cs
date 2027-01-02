using System.IO;
using System.Runtime.CompilerServices;
using System.Net;using System.Net.Http;using System.Net.Http.Json;using System.Text.Json;using System.Windows;using System.Windows.Controls;using CertDesk;
namespace CertDesk.Client;
internal sealed record ExistingBom(string Id,string Name,string Created){public override string ToString()=>Name+" · "+Created+" · "+Id;}
internal sealed record ImportCollision(string Code,ExistingBom[] Projects,bool More);
internal sealed record ImportDecision(string? OpenId,string? NewName);
internal sealed record ImportOutcome(string? Id,bool Created,string Message){internal bool Cancelled {get;init;}}
internal sealed class ReimportChoice:Window {
 internal readonly ListBox Existing=new(){MinHeight=65,MaxHeight=130};internal readonly TextBox NewName=new();internal readonly Button Open=new(){Content=global::CertDesk.Client.UiText.Get("Linked.171"),IsEnabled=false},Independent=new(){Content=global::CertDesk.Client.UiText.Get("Linked.089"),IsEnabled=false},CancelChoice=new(){Content=global::CertDesk.Client.UiText.Get("Linked.268"),IsCancel=true,IsDefault=true};
 internal ImportDecision? Decision;internal ReimportChoice(string project,ImportCollision collision){
 Title=global::CertDesk.Client.UiText.Get("Linked.015");Width=670;Height=460;WindowStartupLocation=WindowStartupLocation.CenterOwner;
 var ui=new StackPanel{Margin=new Thickness(18)};Content=ui;void Add(FrameworkElement e){e.Margin=new Thickness(0,3,0,5);ui.Children.Add(e);}
 Add(new TextBlock{FontSize=18,Text=global::CertDesk.Client.UiText.Get("Linked.217"),FontWeight=FontWeights.Bold});
 Add(new TextBlock{Text=global::CertDesk.Client.UiText.Get("Linked.044"),TextWrapping=TextWrapping.Wrap});Add(Existing);Existing.ItemsSource=collision.Projects;Existing.SelectedIndex=-1;Existing.SelectionChanged+=(_,_)=>Open.IsEnabled=Existing.SelectedItem is ExistingBom;Add(Open);
 Add(new TextBlock{Text=collision.More?"동명 항목이 더 있습니다. 목록에 없으면 취소하고 기존 프로젝트 목록에서 확인하세요.":"별도 프로젝트가 필요하면 다른 새 이름을 입력하세요."});Add(NewName);Add(Independent);Add(CancelChoice);
 NewName.MaxLength=BomImportLimits.MaxProjectNameChars;NewName.TextChanged+=(_,_)=>{var n=NewName.Text.Trim();Independent.IsEnabled=n.Length!=0&&!string.Equals(n,project,StringComparison.Ordinal);};
 Open.Click+=(_,_)=>{if(Existing.SelectedItem is ExistingBom item){Decision=new(item.Id,null);DialogResult=true;}};
 Independent.Click+=(_,_)=>{if(Independent.IsEnabled){Decision=new(null,NewName.Text.Trim());DialogResult=true;}};
 }
 internal static ImportDecision? Ask(Window owner,string name,ImportCollision c){var w=new ReimportChoice(name,c){Owner=owner};return w.ShowDialog()==true?w.Decision:null;}
}
internal sealed record ImportAttempt(int Status,ExistingBom? Created,ImportCollision? Collision,string? Message);
internal static class GuardedBomImport{
 // Preserve the actual displayed object through the internal decision without changing
 // positional records or the remote import contract. Only local verification consumes this proof.
 static readonly ConditionalWeakTable<ImportDecision,ExistingBom> existingChoices=new();
 internal static ImportDecision ExistingDecision(ExistingBom selected){var decision=new ImportDecision(selected.Id,null);existingChoices.Add(decision,selected);return decision;}
 internal static ExistingBom? SelectedExisting(ImportCollision collision,ImportDecision decision){
  if(existingChoices.TryGetValue(decision,out var chosen))return chosen.Id==decision.OpenId&&collision.Projects.Any(x=>ReferenceEquals(x,chosen))?chosen:null;
  // Legacy callbacks can identify only a unique actually displayed row. Never guess between
  // duplicate decoded IDs or let a non-origin object substitute for the selected evidence.
  var matches=collision.Projects.Where(x=>x.Id==decision.OpenId).Take(2).ToArray();return matches.Length==1?matches[0]:null;
 }
 static readonly JsonSerializerOptions J=new(JsonSerializerDefaults.Web);
 internal static Task<ImportOutcome> Run(HttpClient api,string name,string bom,Func<string,ImportCollision,ImportDecision?> decide)=>Workflow(async(n,b)=>{
  using var r=await api.PostAsJsonAsync("/api/projects/import-new",new{name=n,bom=b},J);
  if(api.DefaultRequestHeaders.Authorization?.Scheme=="Bearer"&&(int)r.StatusCode is 401 or 403)throw new DeskAccessException((int)r.StatusCode);
  if(r.StatusCode==HttpStatusCode.Created)return new ImportAttempt(201,await r.Content.ReadFromJsonAsync<ExistingBom>(J),null,null);
  if(r.StatusCode==HttpStatusCode.Conflict)return new ImportAttempt(409,null,await r.Content.ReadFromJsonAsync<ImportCollision>(J),null);
  string? msg=null;try{using var doc=JsonDocument.Parse(await r.Content.ReadAsStringAsync());if(doc.RootElement.TryGetProperty("message",out var v))msg=v.GetString();}catch(JsonException){}
  return new ImportAttempt((int)r.StatusCode,null,null,msg);
 },name,bom,decide);
 internal static Task<ImportOutcome> Workflow(Func<string,string,Task<ImportAttempt>> transport,string name,string bom,Func<string,ImportCollision,ImportDecision?> decide)=>WorkflowCore(transport,name,bom,decide,null);
 internal static Task<ImportOutcome> WorkflowWithOrigin(Func<string,string,Task<ImportAttempt>> transport,string name,string bom,Func<string,ImportCollision,ImportDecision?> decide,Action<ImportCollision,ImportDecision,ImportOutcome> verifyExisting)=>WorkflowCore(transport,name,bom,decide,verifyExisting);
 static async Task<ImportOutcome> WorkflowCore(Func<string,string,Task<ImportAttempt>> transport,string name,string bom,Func<string,ImportCollision,ImportDecision?> decide,Action<ImportCollision,ImportDecision,ImportOutcome>? verifyExisting){
 while(true){
  var r=await transport(name,bom);
  if(r.Status==201){var o=r.Created;if(o==null||!Guid.TryParseExact(o.Id,"N",out _))throw new InvalidDataException("New project identity invalid.");return new(o.Id,true,"새 프로젝트에 BOM을 등록했습니다.");}
  if(r.Status==404)return new(null,false,"프로젝트 등록 기능을 찾지 못했습니다. 자동으로 다른 저장소에 등록하지 않았습니다.");
  if(r.Status!=409)return new(null,false,"BOM 등록 실패 ("+r.Status+") "+(r.Message==null?"입력 자료를 확인하세요.":r.Message[..Math.Min(r.Message.Length,160)]));
  var collision=r.Collision;if(collision?.Code!="PROJECT_NAME_EXISTS"||collision.Projects==null||collision.Projects.Length is <1 or >30||collision.Projects.Any(x=>x==null||x.Name!=name||!Guid.TryParseExact(x.Id,"N",out _)))return new(null,false,"기존 프로젝트를 확인하지 못해 등록하지 않았습니다.");
  var decision=decide(name,collision);if(decision==null)return new ImportOutcome(null,false,"BOM 등록을 취소했습니다."){Cancelled=true};
  if(decision.OpenId!=null&&decision.NewName==null&&collision.Projects.Any(x=>x.Id==decision.OpenId)){var opened=new ImportOutcome(decision.OpenId,false,"기존 프로젝트를 열었습니다. 새 데이터로 덮어쓰지 않았습니다.");verifyExisting?.Invoke(collision,decision,opened);return opened;}
  var alias=decision.NewName?.Trim();if(decision.OpenId!=null||string.IsNullOrEmpty(alias)||alias.Length>BomImportLimits.MaxProjectNameChars||alias==name)return new(null,false,"다른 새 프로젝트 이름이 필요합니다.");name=alias;
 }
 }
}
