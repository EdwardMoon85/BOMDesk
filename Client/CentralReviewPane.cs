using System.Globalization;using System.IO;using System.Net.Http;using System.Net.Http.Json;using System.Text.Json;using System.Windows;using System.Windows.Controls;using System.Windows.Threading;
namespace CertDesk.Client;
internal sealed record CentralRequirement(string Type,string Reason,string? Document,string? Revision,string? SourcePin){
 public string Label=>Type+" · "+(Reason=="Valid"?global::CertDesk.Client.UiText.Get("Linked.185"):Reason=="Missing"?"누락":Reason)+(Document==null?"":" · "+Document+" / "+Revision);}
internal sealed record CentralView(string Project,string Part,long RowVersion,long Grant,bool MayEdit,string Maker,string Model,int Required,int Covered,List<CentralRequirement> Requirements);
internal sealed record OriginalReceipt(bool Verified,long Bytes,string Sha,string Issuer,string Document,string Revision);
// A selected BOM row is the sole scope of this window; neither a host name nor a visible button grants authority.
internal sealed class CentralReviewPane:Window{
 internal readonly string ProjectId,PartId;readonly string route,instance;
 readonly HttpClient http; readonly CancellationTokenSource life=new();readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
 int generation,seq;bool stopped,working,polling,needsReview,updating,baselineDirty;
 internal CentralView? State{get;private set;}internal int Code{get;private set;}
 internal readonly TextBlock Current=new(),Access=new(),Proof=new(),Status=new(){TextWrapping=TextWrapping.Wrap};
 internal readonly TextBox Maker=new(){MinWidth=170},Model=new(){MinWidth=170};
 internal readonly ComboBox Required=new(){MinWidth=320,DisplayMemberPath="Label"};
 internal readonly Button Save=new(){Content=global::CertDesk.Client.UiText.Get("Linked.253")},Confirm=new(){Content=global::CertDesk.Client.UiText.Get("Linked.266")},Verify=new(){Content=global::CertDesk.Client.UiText.Get("Linked.177")},Reload=new(){Content=global::CertDesk.Client.UiText.Get("Linked.092")};
 internal Task Last=Task.CompletedTask;
 internal CentralReviewPane(ConfiguredEndpoint endpoint,string project,string part,string title){
 var e=ConfiguredEndpoint.Parse(endpoint.Url,endpoint.Instance);if(!Guid.TryParseExact(project,"N",out _)||!Guid.TryParseExact(part,"N",out _))throw new ArgumentException(global::CertDesk.Client.UiText.Get("Linked.192"));
 ProjectId=project;PartId=part;instance=e.Instance;route="api/connection/v2/"+instance+"/projects/"+project+"/parts/"+part+"/";
 http=new(new HttpClientHandler{UseProxy=false,UseCookies=false,AllowAutoRedirect=false}){BaseAddress=new(e.Url),Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=256*1024};
 Title=global::CertDesk.Client.UiText.Get("Linked.021");Width=680;Height=460;var root=new StackPanel{Margin=new Thickness(16)};Content=root;
 void Line(params FrameworkElement[] fields){var b=new WrapPanel();foreach(var f in fields){f.Margin=new Thickness(3);b.Children.Add(f);}root.Children.Add(b);}
 Line(new TextBlock{Text=title,FontWeight=FontWeights.SemiBold});Line(Current);Line(Access);Line(new TextBlock{Text=global::CertDesk.Client.UiText.Get("Linked.249")},Maker,new TextBlock{Text=global::CertDesk.Client.UiText.Get("Linked.247")},Model);Line(Save,Confirm);Line(Required,Verify);Line(Proof);Line(Reload);Line(Status);
 void Draft(){if(!updating&&State is {} v){baselineDirty=Maker.Text!=v.Maker||Model.Text!=v.Model;Buttons();}}
 Maker.TextChanged+=(_,_)=>Draft();Model.TextChanged+=(_,_)=>Draft();Required.SelectionChanged+=(_,_)=>{Proof.Text="";Buttons();};Confirm.Click+=(_,_)=>{if(State?.MayEdit!=true||working)return;needsReview=false;Buttons();Status.Text=global::CertDesk.Client.UiText.Get("Linked.292");};
 Save.Click+=(_,_)=>Last=Act(false);Verify.Click+=(_,_)=>Last=Act(true);Reload.Click+=(_,_)=>Last=Refresh();
 timer.Tick+=async(_,_)=>{if(polling||stopped)return;polling=true;try{await Refresh(true);}finally{polling=false;}};
 Loaded+=(_,_)=>{Last=Refresh();timer.Start();};Closed+=(_,_)=>{stopped=true;generation++;seq++;timer.Stop();life.Cancel();http.Dispose();life.Dispose();};Buttons();
 }
 void Buttons(){bool edit=!working&&!stopped&&State?.MayEdit==true;Maker.IsEnabled=Model.IsEnabled=edit;Save.IsEnabled=edit&&baselineDirty&&!needsReview;Confirm.IsEnabled=edit&&needsReview;Verify.IsEnabled=!working&&State!=null&&Required.SelectedItem is CentralRequirement{Reason:"Valid",SourcePin:{Length:64}};}
 void PutDraft(string maker,string model){updating=true;try{Maker.Text=maker;Model.Text=model;}finally{updating=false;}}
 void Clear(int code){++generation;Code=code;State=null;baselineDirty=needsReview=false;PutDraft("","");Required.ItemsSource=null;Current.Text=Access.Text=Proof.Text="";Status.Text=code switch{403=>"권한이 없어 현재 값과 초안을 지웠습니다.",503=>"회사 권한 또는 자료 제공원이 준비되지 않았습니다.",409=>"서버 또는 증거 정보가 달라 확인을 보류합니다.",_=>"연결 또는 응답 형식을 확인할 수 없어 작업을 차단했습니다."};Buttons();}
 async Task<HttpResponseMessage> Send(HttpMethod method,string resource,object? body=null,long? grant=null){using var req=new HttpRequestMessage(method,route+resource);if(body!=null)req.Content=JsonContent.Create(body);if(grant!=null)req.Headers.Add("X-CertDesk-Observed-Grant",grant.Value.ToString(CultureInfo.InvariantCulture));var r=await http.SendAsync(req,life.Token);
 if(r.IsSuccessStatusCode&&(!r.Headers.TryGetValues("X-CertDesk-Instance",out var ids)||!ids.SequenceEqual([instance])||!r.Headers.TryGetValues("X-CertDesk-Contract",out var ctr)||!ctr.SequenceEqual(["scoped-work-2"]))){r.Dispose();throw new InvalidDataException(global::CertDesk.Client.UiText.Get("Linked.302"));}return r;}
 static bool Expected(Exception e)=>e is IOException or HttpRequestException or OperationCanceledException or JsonException or InvalidDataException;
 internal async Task Refresh(bool quiet=false){if(stopped)return;int n=++seq;try{using var res=await Send(HttpMethod.Get,"review");if(stopped||n!=seq)return;if(!res.IsSuccessStatusCode){Clear((int)res.StatusCode);return;}var v=await res.Content.ReadFromJsonAsync<CentralView>();if(stopped||n!=seq)return;
 if(v==null||v.Project!=ProjectId||v.Part!=PartId||v.RowVersion<1||string.IsNullOrWhiteSpace(v.Maker)||string.IsNullOrWhiteSpace(v.Model)||v.Requirements==null||v.Required!=v.Requirements.Count||v.Covered!=v.Requirements.Count(x=>x.Reason=="Valid"))throw new InvalidDataException();
 var old=State;bool changed=old==null||old.RowVersion!=v.RowVersion||old.Maker!=v.Maker||old.Model!=v.Model||old.Grant!=v.Grant||old.MayEdit!=v.MayEdit||!old.Requirements.SequenceEqual(v.Requirements);
 if(changed){if(old!=null&&v.Grant!=old.Grant){generation++;baselineDirty=needsReview=false;}bool keep=old!=null&&old.MayEdit&&v.MayEdit&&baselineDirty&&v.Grant==old.Grant;State=v;if(!keep){PutDraft(v.Maker,v.Model);baselineDirty=needsReview=false;}else if(old!.RowVersion!=v.RowVersion){needsReview=true;Status.Text=global::CertDesk.Client.UiText.Get("Linked.088");}
 Current.Text=global::CertDesk.Client.UiText.F("Linked.153",v.Maker,v.Model,v.RowVersion);Access.Text=(v.MayEdit?global::CertDesk.Client.UiText.Get("Linked.277"):global::CertDesk.Client.UiText.Get("Linked.225"))+global::CertDesk.Client.UiText.Get("Linked.006")+v.Covered+"/"+v.Required;string? type=(Required.SelectedItem as CentralRequirement)?.Type;Required.ItemsSource=v.Requirements;Required.SelectedItem=v.Requirements.FirstOrDefault(x=>x.Type==type)??v.Requirements.FirstOrDefault();Proof.Text="";}Code=200;if(!quiet&&!needsReview)Status.Text=global::CertDesk.Client.UiText.Get("Linked.164");Buttons();}
 catch(Exception e)when(Expected(e)){if(!stopped&&n==seq)Clear(0);}}
 async Task Act(bool verify){if(working||stopped||State is not {} v||(!verify&&(!v.MayEdit||needsReview||!baselineDirty)))return;var q=Required.SelectedItem as CentralRequirement;if(verify&&(q?.Reason!="Valid"||q.SourcePin?.Length!=64))return;int gen=generation;long ver=v.RowVersion;string vendor=Maker.Text,model=Model.Text;working=true;Buttons();
 try{using var res=verify?await Send(HttpMethod.Post,"verify-approved-original",new{rowVersion=ver,type=q!.Type,sourcePin=q.SourcePin},v.Grant):await Send(HttpMethod.Put,"identity",new{version=ver,vendor,model},v.Grant);if(stopped||generation!=gen)return;int code=(int)res.StatusCode;Code=code;
 if(code is 401 or 403 or 503){seq++;Clear(code);return;}
 if(code==409){if(!verify){needsReview=true;baselineDirty=true;}Proof.Text="";await Refresh(true);if(State!=null&&generation==gen){Code=409;Status.Text=verify?"증거가 바뀌었거나 확인되지 않습니다. 원본 검증 결과를 폐기했습니다.":"저장 충돌: 서버 최신 값과 미저장 초안을 비교한 뒤 다시 선택하세요.";}return;}
 if(!res.IsSuccessStatusCode){Clear(code);return;}
 if(verify){var answer=await res.Content.ReadFromJsonAsync<OriginalReceipt>();if(stopped||generation!=gen)return;
 if(answer==null||!answer.Verified||answer.Bytes<=0||answer.Document!=q!.Document||answer.Revision!=q.Revision||answer.Sha?.Length!=64||string.IsNullOrWhiteSpace(answer.Issuer))throw new InvalidDataException();await Refresh(true);if(generation==gen&&State is {} now&&now.RowVersion==ver&&now.Grant==v.Grant&&Required.SelectedItem is CentralRequirement nowQ&&nowQ==q){Proof.Text=global::CertDesk.Client.UiText.F("Linked.200",answer.Document,answer.Revision,answer.Issuer,answer.Bytes);Status.Text=global::CertDesk.Client.UiText.Get("Linked.109");}}
 else{baselineDirty=needsReview=false;await Refresh(true);if(generation==gen&&State!=null){PutDraft(State.Maker,State.Model);Status.Text=global::CertDesk.Client.UiText.Get("Linked.236");}}}
 catch(Exception e)when(Expected(e)){if(generation==gen&&!stopped)Clear(0);}finally{working=false;if(!stopped)Buttons();}}
}
