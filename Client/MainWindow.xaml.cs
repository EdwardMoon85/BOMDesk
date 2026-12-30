using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace CertDesk.Client;

public sealed record Part(string Id,string Number,string Name,string Vendor,string Model,string Kind,string Revision,string Evidence,string Drawing,string State,int Version){
 public bool Gap => string.IsNullOrWhiteSpace(Evidence)||string.IsNullOrWhiteSpace(Drawing);
 public string Gaps => (string.IsNullOrWhiteSpace(Evidence),string.IsNullOrWhiteSpace(Drawing)) switch {(true,true)=> global::CertDesk.Client.UiText.Get("Linked.074"),(true,false)=>"근거",(false,true)=>"도면",_=>"없음"};
 public string GapColor => Gap?"#EDC78E":"#91ABAC";
 public string BadgeFg => State switch{"근거 확인"=>"#9EE5D1","검토 필요"=>"#FFD499","공급사 요청"=>"#CAB8FF",_=>"#CCD5E1"};
 public string BadgeBg => State switch{"근거 확인"=>"#21463D","검토 필요"=>"#4D3924","공급사 요청"=>"#3A3253",_=>"#303842"};
}
public partial class MainWindow:Window {
 readonly CertDesk.Integration.Client.MaterialNavigation materials=new(); readonly CertDesk.Integration.Client.ReviewNavigation reviews=new(); readonly CertDesk.Integration.Client.IBackupOperator? backup;CertDesk.Integration.Client.BackupPanel? backupWin;readonly HttpClient Api; ConfiguredEndpoint? centralEndpoint;CentralReviewPane? centralPane;bool endpointReadOnly;string endpointNote="";
 static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
 static readonly string[] States=["미확인","검토 필요","근거 확인","공급사 요청"];
 const string ExampleName="조립 스테이션 · 예시";
 const string CsvHeader="부품번호,품명,제조사,모델명,구분,리비전,도면";
 static readonly (string N,string Label,string Vendor,string Model,string Kind,string Rev,string Doc)[] Seed=[
 ("EL-001","DC 전원 공급기","예시전기","PS-24V-10A","구매품","B","EL-001.SLDDRW"),
 ("ME-014","리니어 가이드","예시모션","LM-20C","구매품","C","ME-014.SLDPRT"),
 ("EL-021","안전 릴레이","예시제어","SR-2CH","구매품","A",""),
 ("ME-029","센서 마운트","예시정밀","BRK-08L","제작품","D","ME-029.SLDDRW"),
 ("VI-032","비전 카메라","예시비전","VC-12M","구매품","B",""),
 ("ME-036","정렬 플레이트","예시정밀","PLT-06","제작품","A","ME-036.SLDPRT")];
 internal static string ExampleCsv=>SampleBom;
 string? bomProject,bomPart;internal void BomFocus(string project,string part){bomProject=project;bomPart=part;}
 static string SampleBom=>CsvHeader+"\n"+string.Join("\n",Seed.Select(p=>string.Join(",",p.N,p.Label,p.Vendor,p.Model,p.Kind,p.Rev,p.Doc)));
 IReadOnlyList<Part> data=Array.Empty<Part>(); bool starting=true,onlyGap,preview,busy,sync; int projectEpoch,listEpoch;
 static string Q(string s)=>Uri.EscapeDataString(s);
 Project? Current=>Projects.SelectedItem as Project;
 Part? Selected=>Parts.SelectedItem as Part;
 public MainWindow():this(EndpointBinding.Start(EndpointStore.Default())){} private MainWindow(EndpointStart entry):this(entry.Api,true){endpointReadOnly=entry.Restricted;centralEndpoint=entry.ReviewEndpoint;endpointNote=entry.Note;if(endpointReadOnly){OpenStaffReceive.IsEnabled=false;Title+=" · 별도 서버";ImportRemoteGuard.IsEnabled=SampleRemoteGuard.IsEnabled=BackupRemoteGuard.IsEnabled=OpenCertReview.IsEnabled=OpenPartMaterials.IsEnabled=Editor.IsEnabled=false;if(centralEndpoint!=null)OpenCertReview.Content=global::CertDesk.Client.UiText.Get("Linked.163");Status(entry.Note);}} void EndpointSettingsClicked(object sender,RoutedEventArgs e){new EndpointPanel(EndpointStore.Default()){Owner=this}.ShowDialog();} internal MainWindow(SyntheticEntryProfile explicitProfile):this(explicitProfile.Create(),true){} internal MainWindow(SyntheticEntryProfile profile,CertDesk.Integration.Client.IBackupOperator service):this(profile.Create(),true,service){} private MainWindow(HttpClient api,bool own,CertDesk.Integration.Client.IBackupOperator? service=null){backup=service;Api=api;if(own)Closed+=(_,_)=>Api.Dispose();InitializeComponent();starting=false;ProjectTitle.Text=global::CertDesk.Client.UiText.Get("Linked.133");OnlineTag.Text=global::CertDesk.Client.UiText.Get("Linked.189");ShowPart(null);Render();Loaded+=async (_,_)=>{if(!preview)await RefreshProjects(bomProject);};}
 static string LocalTime()=>DateTime.Now.ToString("HH:mm:ss");
 void Status(string s){Notice.Text=endpointReadOnly?endpointNote+" | "+s:s;ClockTag.Text=global::CertDesk.Client.UiText.Get("Linked.299")+LocalTime();}
 void Connection(bool connected){OnlineTag.Text=connected?"●  서버 연결됨":"○  서버 연결 안 됨";OnlineTag.Foreground=(System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(connected?"#99DEC9":"#F4C58A")!;}
 async Task<T> Fetch<T>(string path){using var res=await Api.GetAsync(path);res.EnsureSuccessStatusCode();return (await res.Content.ReadFromJsonAsync<T>(Json))!;}
 void Fail(Exception e){if(endpointReadOnly){Connection(false);Status("선택한 서버의 자료를 열지 못했습니다. 서버 설정에서 ID·권한·연결 상태를 확인하세요.");return;}if(e is HttpRequestException or TaskCanceledException){Connection(false);Status("로컬 서버 연결 실패 · 창을 닫고 이 PC의 CertDesk.Local.exe로 다시 시작하세요. 계속되면 첫 실행 안내의 진단 결과를 담당자에게 보내세요.");}else Status("처리하지 못했습니다 · "+e.Message);}
 void Busy(bool value){busy=value;OpenStaffReceive.IsEnabled=!endpointReadOnly&&!preview&&!value&&Current!=null;OpenPartMaterials.IsEnabled=!endpointReadOnly&&!value&&MaterialOf(Selected)!=null;Editor.IsEnabled=!endpointReadOnly&&!value&&Selected is not null&&!preview;SaveBtn.IsEnabled=Editor.IsEnabled;Projects.IsEnabled=!value;SearchBox.IsEnabled=!value;GapFilter.IsEnabled=!value;Parts.IsEnabled=!value;}
 async Task RefreshProjects(string? preferred=null){
  if(busy)return;var ticket=++listEpoch;int oldProjectEpoch=projectEpoch;var keep=preferred??Current?.Id;Status("프로젝트를 불러오는 중입니다.");
  try{var list=await EntryClient.Projects(Api);if(ticket!=listEpoch||oldProjectEpoch!=projectEpoch||busy)return;
   var selected=list.FirstOrDefault(p=>p.Id==keep)??list.FirstOrDefault();
   sync=true;Projects.ItemsSource=list;Projects.SelectedItem=selected;sync=false;Connection(true);
   reviews.Select(selected?.Id);if(selected!=null){await LoadParts(selected,selected.Id==bomProject?bomPart:Selected?.Id);}else{++projectEpoch;data=[];Render();ProjectTitle.Text=global::CertDesk.Client.UiText.Get("Linked.133");Status("등록된 장비가 없습니다. BOM을 가져오거나 샘플 프로젝트를 만들어 보세요.");}
  }catch(Exception ex){if(ticket==listEpoch&&oldProjectEpoch==projectEpoch&&!busy){ reviews.Select(null);++projectEpoch;sync=true;Projects.ItemsSource=null;Projects.SelectedItem=null;sync=false;data=[];Render();ProjectTitle.Text=global::CertDesk.Client.UiText.Get("Linked.136");Fail(ex);}}finally{sync=false;}
 }
 async Task LoadParts(Project p,string? selectedId=null){
  reviews.Select(p.Id);var ticket=++projectEpoch;ProjectTitle.Text=p.Name;data=[];Render();Status("부품 목록을 불러오는 중입니다.");
  try{var rows=await Fetch<List<Part>>("/api/projects/"+Q(p.Id)+"/parts");if(ticket!=projectEpoch||Current?.Id!=p.Id)return;data=rows;Connection(true);Render(selectedId);Status("서버에서 부품 "+rows.Count+"개를 읽었습니다.");}catch(Exception ex){if(ticket==projectEpoch){reviews.Select(null);Fail(ex);}}
 }
 async void ProjectChanged(object sender,SelectionChangedEventArgs e){if(!starting&&!sync&&!busy&&Current is Project p&&!preview)await LoadParts(p);}
 void PartChanged(object sender,SelectionChangedEventArgs e){if(!starting)ShowPart(Selected);}
 CertDesk.Integration.MaterialOwner? MaterialOf(Part? row)=>Current is Project project&&row!=null&&!preview?new(project.Id,row.Id,row.Number,row.Vendor,row.Model):null; void OpenMaterialsClicked(object sender,RoutedEventArgs e){if(!endpointReadOnly&&!busy&&MaterialOf(Selected) is{} owner)materials.Show(this,Api,owner);} void ShowPart(Part? p){OpenStaffReceive.IsEnabled=!endpointReadOnly&&!preview&&!busy&&Current!=null;if(endpointReadOnly){if(centralPane is {} old&&(p?.Id!=old.PartId||Current?.Id!=old.ProjectId)){centralPane=null;old.Close();}OpenCertReview.IsEnabled=centralEndpoint!=null&&Current!=null&&p!=null&&!busy&&!preview;}var exact=MaterialOf(p);materials.Select(exact,p?.Version);OpenPartMaterials.IsEnabled=!endpointReadOnly&&exact!=null&&!busy;PartName.Text=p?.Name??"부품을 선택하세요";PartMeta.Text=p==null?"목록에서 선택하면 자료를 검토할 수 있습니다.":p.Number+"  /  "+p.Kind+"  /  Rev. "+p.Revision+"\n"+p.Vendor+"  ·  "+p.Model;Evidence.Text=p?.Evidence??"";Drawing.Text=p?.Drawing??"";RadioButton[] radios=[S0,S1,S2,S3];for(int i=0;i<radios.Length;i++)radios[i].IsChecked=p?.State==States[i];Editor.IsEnabled=!endpointReadOnly&&p!=null&&!busy&&!preview;}
 void OpenStaffReceiveClicked(object sender,RoutedEventArgs e){if(endpointReadOnly||preview||busy||Current==null||!Guid.TryParse(Current.Id,out var p)||p==Guid.Empty||Api.BaseAddress==null)return;
 new StaffReceiveWindow(Api.BaseAddress,p){Owner=this}.ShowDialog();}
 void Render(string? focus=null){if(starting)return;
  focus??=Selected?.Id;var term=SearchBox.Text.Trim();var rows=data.Where(p=>(!onlyGap||p.Gap)&&(term.Length==0||new[]{p.Number,p.Name,p.Vendor,p.Model}.Any(v=>v?.Contains(term,StringComparison.OrdinalIgnoreCase)==true))).ToList();
  Parts.ItemsSource=rows;Parts.SelectedItem=rows.FirstOrDefault(p=>p.Id==focus)??rows.FirstOrDefault();ShowPart(Selected);AllCount.Text=data.Count.ToString();GapCount.Text=data.Count(p=>p.Gap).ToString();DoneCount.Text=data.Count(p=>p.State=="근거 확인").ToString();ListFoot.Text=global::CertDesk.Client.UiText.Get("Linked.278")+rows.Count+" / 전체 "+data.Count+"개";GapFilter.Content=onlyGap?"✓  입력 누락만 표시 중":global::CertDesk.Client.UiText.Get("Linked.077");EmptyList.Text=rows.Count==0?(data.Count==0?"표시할 부품이 없습니다.":"조건에 맞는 부품이 없습니다.\n검색어나 누락 필터를 바꿔보세요."):"";
 }
 void FilterChanged(object s,TextChangedEventArgs e){if(!starting&&!busy)Render();}
 void ToggleGap(object s,RoutedEventArgs e){if(busy)return;onlyGap=!onlyGap;Render();}
 async void ReloadClicked(object s,RoutedEventArgs e){if(!preview)await RefreshProjects(bomProject);}
 async void ImportClicked(object s,RoutedEventArgs e)
 {
  if(endpointReadOnly||busy||preview)return;
  var dlg=new OpenFileDialog{Title=global::CertDesk.Client.UiText.Get("Linked.033"),Filter="BOM (*.csv, *.xlsx)|*.csv;*.xlsx|UTF-8 CSV (*.csv)|*.csv|Excel 통합 문서 (*.xlsx)|*.xlsx",CheckFileExists=true,Multiselect=false};
  if(dlg.ShowDialog(this)!=true)return;
  try
  {
   var f=new FileInfo(dlg.FileName);
   var name=Path.GetFileNameWithoutExtension(f.Name);
   string csv;
   Busy(true);Status("BOM 파일을 읽고 있습니다.");
   try{csv=await BomFileIntake.ReadAsync(f);}
   finally{Busy(false);}
   Busy(true);ImportOutcome response;
   try{response=await GuardedBomImport.Run(Api,name.Trim(),csv,(n,collision)=>ReimportChoice.Ask(this,n,collision));}
   finally{Busy(false);}
   if(response.Id!=null){await RefreshProjects(response.Id);if(Current?.Id!=response.Id){Status("프로젝트 목록을 새로 고친 후 대상을 확인하세요.");return;}}
   Status(response.Message);
  }
  catch(InvalidDataException ex){Status("BOM 가져오기 실패 · "+ex.Message);}
  catch(DecoderFallbackException){Status("UTF-8 인코딩으로 다시 내보낸 CSV를 선택하세요.");}
  catch(Exception ex){Fail(ex);}
 }
 internal async Task<string> RunXlsxImportSmoke()
 {
  if(Environment.GetEnvironmentVariable("CERTDESK_UI_SMOKE")!="isolated-empty-database")throw new InvalidOperationException("Isolated database test authorization required.");
  if((await Fetch<List<Project>>("/api/projects")).Count!=0)throw new InvalidOperationException("Requires empty isolated DB.");
  using var fixture=XlsxBomTests.Sample();
  await Import("XLSX 합성 BOM",XlsxBom.Read(fixture));
  if(Current?.Name!="XLSX 합성 BOM"||data.Count!=2||
    !data.All(p=>p.Number=="0007"&&p.Vendor=="예시전기")||
    !data.Any(p=>p.Model=="SR-2CH-A"&&p.Name=="릴레이, \"이중\""&&p.Drawing=="EL-07.SLDDRW")||
    !data.Any(p=>p.Model=="SR-2CH-B"&&p.Drawing==""))
    throw new InvalidOperationException("XLSX API import metadata mismatch: "+Notice.Text);
  return "XLSX -> existing CSV endpoint -> SQLite -> exact BOM rows (Korean, suffixes, leading zeros, drawing)"; 
 }
 async void SampleClicked(object s,RoutedEventArgs e){if(!endpointReadOnly&&!preview&&!busy)await Import(ExampleName,SampleBom);}
 async Task Import(string name,string bom){
  if(endpointReadOnly||busy)return;Busy(true);string? id=null;var accepted=false;
  try{using var res=await Api.PostAsJsonAsync("/api/projects",new{name,bom},Json);if(!res.IsSuccessStatusCode){Status("가져오기 실패 ("+(int)res.StatusCode+") · "+await ErrorDetail(res));return;}
   accepted=true;id=TryId(await res.Content.ReadAsStringAsync());Connection(true);
  }catch(Exception ex){Fail(ex);}finally{Busy(false);}
  if(accepted){await RefreshProjects(id);if(Current?.Id==id)Status("BOM을 가져왔습니다 · "+Current?.Name);}
 }
 static string? TryId(string content){try{using var doc=JsonDocument.Parse(content);return doc.RootElement.TryGetProperty("id",out var node)?node.ToString():null;}catch(JsonException){return null;}}
 static async Task<string> ErrorDetail(HttpResponseMessage res){var message=await res.Content.ReadAsStringAsync();try{using var doc=JsonDocument.Parse(message);if(doc.RootElement.ValueKind==JsonValueKind.Object)foreach(var key in new[]{"error","detail","title","message"})if(doc.RootElement.TryGetProperty(key,out var value)){message=value.ToString();break;}}catch(JsonException){}if(message.Length>140)message=message[..140]+"…";return string.IsNullOrWhiteSpace(message)?"입력 형식을 확인하세요.":message;}
 async void SaveClicked(object s,RoutedEventArgs e){await SaveSelected();}
 async Task SaveSelected(){
  if(endpointReadOnly||preview||busy||Current is not Project p||Selected is not Part part)return;var state=S1.IsChecked==true?States[1]:S2.IsChecked==true?States[2]:S3.IsChecked==true?States[3]:States[0];var evidence=Evidence.Text.Trim();var drawing=Drawing.Text.Trim();
  if(state==States[2]&&evidence.Length==0){Status("근거 확인으로 저장하려면 공식 문서 URL 또는 증서 번호를 입력하세요.");Evidence.Focus();return;}
  Busy(true);bool saved=false;
  try{using var res=await Api.PutAsJsonAsync("/api/projects/"+Q(p.Id)+"/parts/"+Q(part.Id),new{version=part.Version,evidence,drawing,state},Json);
   if(res.StatusCode==HttpStatusCode.Conflict){Status("다른 사용자가 먼저 저장했습니다. 입력 내용을 복사한 뒤 새로고침하여 다시 검토하세요.");return;}if(!res.IsSuccessStatusCode){Status("저장 실패 ("+(int)res.StatusCode+") · "+await ErrorDetail(res));return;}saved=true;Connection(true);
  }catch(Exception ex){Fail(ex);}finally{Busy(false);}
  if(saved){await LoadParts(p,part.Id);if(data.Any(x=>x.Id==part.Id&&x.Version>part.Version))Status("검토 내용을 저장했습니다 · "+part.Name);}
 }
 void OpenCertReviewClicked(object sender,RoutedEventArgs e){if(preview||busy||Current is not Project p)return;var row=Selected;if(endpointReadOnly){if(centralEndpoint==null||row==null)return;if(centralPane is {} old&&old.ProjectId==p.Id&&old.PartId==row.Id){old.Activate();return;}centralPane?.Close();var next=new CentralReviewPane(centralEndpoint,p.Id,row.Id,p.Name+" / "+row.Number){Owner=this};centralPane=next;next.Closed+=(_,_)=>{if(ReferenceEquals(next,centralPane))centralPane=null;};next.Show();return;}_=reviews.Show(this,Api,p.Id,row?.Id,p.Name,row?.Version);}
 void OpenBackupClicked(object sender,RoutedEventArgs e){if(endpointReadOnly||preview||busy)return;if(backupWin!=null){backupWin.Activate();return;}backupWin=new CertDesk.Integration.Client.BackupPanel(backup){Owner=this};backupWin.Closed+=(_,_)=>backupWin=null;backupWin.Show();} public async Task<string> RunSmoke(){
  if(Environment.GetEnvironmentVariable("CERTDESK_UI_SMOKE")!="isolated-empty-database")throw new InvalidOperationException("Isolated database test authorization required.");
  var initial=await Fetch<List<Project>>("/api/projects");if(initial.Count!=0)throw new InvalidOperationException("Requires empty isolated DB.");
  var checks=new List<string>();void Check(bool condition,string name){if(!condition)throw new InvalidOperationException(name+": "+Notice.Text);checks.Add(name);}
  await RefreshProjects();Check(Projects.Items.Count==0,"empty project list");
  await Import(ExampleName,SampleBom);Check(Current!=null&&data.Count==6,"sample BOM POST, project GET, six parts");
  SearchBox.Text="LM-20C";Check(Parts.Items.Count==1&&Selected?.Number=="ME-014","model search");
  SearchBox.Text="";var edit=Selected!;Evidence.Text="SYNTHETIC-REF-01";S2.IsChecked=true;await SaveSelected();
  Check(Selected?.Version==edit.Version+1&&Selected.State=="근거 확인","write receipt and versioned re-read");
  ToggleGap(this,new RoutedEventArgs());Check(Parts.Items.Count==5,"missing-only excludes reviewed complete row");ToggleGap(this,new RoutedEventArgs());Parts.SelectedItem=data.First(x=>x.Id==edit.Id);
  var now=Selected!;using var res=await Api.PutAsJsonAsync("/api/projects/"+Q(Current!.Id)+"/parts/"+Q(now.Id),new{version=now.Version,evidence="SYNTHETIC-REF-02",drawing=now.Drawing,state=now.State},Json);res.EnsureSuccessStatusCode();
  Evidence.Text="LOCAL UNSAVED";await SaveSelected();Check(Notice.Text.Contains("먼저 저장")&&Evidence.Text=="LOCAL UNSAVED","stale write rejected, edit retained");
  await RefreshProjects(Current.Id);Check(Selected?.Evidence=="SYNTHETIC-REF-02","refresh reads authorized existing write");
  return string.Join("\n",checks);
 }
 public void SeedPreview(){
  preview=true;var p=new Project("preview",ExampleName);sync=true;Projects.ItemsSource=new[]{p};Projects.SelectedItem=p;sync=false;ProjectTitle.Text=p.Name;
  data=Seed.Select((r,i)=>new Part(""+i,r.N,r.Label,r.Vendor,r.Model,r.Kind,r.Rev,i==1||i==3?"예시 기술문서 / "+r.Model+" (샘플)":"",r.Doc,new[]{"검토 필요","근거 확인","공급사 요청","근거 확인","미확인","미확인"}[i],1)).ToList();
  Render();OnlineTag.Text=global::CertDesk.Client.UiText.Get("Linked.042");Status("예시 데이터 · 실제 장비·인증 결과가 아닙니다.");ClockTag.Text=global::CertDesk.Client.UiText.Get("Linked.114");
 }
}