using System.IO;using System.Net.Http;using System.Net.Http.Json;using System.Windows;using System.Windows.Controls;using System.Windows.Data;using System.Security.Cryptography;using CertDesk.Integration;
namespace CertDesk.Integration.Client;
internal sealed class ReviewPanel:Window{
 string? archiveNotice;
 void SetArchiveNote(string value){archiveNotice=value;Note.Text=value;}
 void ClearArchiveNote(){if(archiveNotice!=null&&Note.Text==archiveNotice)Note.Text="";archiveNotice=null;}
 readonly CancellationTokenSource archiveLifetime=new();readonly string projectId;readonly ReviewSelectionSession selection;
 readonly MaterialNavigation materialWindows=new();
 readonly Button PartFiles=new(){Content=global::CertDesk.Client.UiText.Get("Linked.162"),ToolTip=global::CertDesk.Client.UiText.Get("Linked.214")};
 MaterialOwner? SelectedOwner()=>selection.Current?.Material();
 bool leaving;void EndChildren(){foreach(var child in OwnedWindows.Cast<Window>().ToArray())child.Close();}void LoseScope(){bool saved=leaving;leaving=true;try{EndChildren();focus=null;Clear();}finally{leaving=saved;}}internal void CloseForContext(){leaving=true;EndChildren();Close();} readonly HttpClient api;readonly string prefix;string? focus;int epoch;bool painting,write;public List<ReviewItem> Data=[];public List<ArchivedLink> Links=[];public readonly Button GoPack=new(){Content=global::CertDesk.Client.UiText.Get("Linked.173")};public SubmissionPanel? ActivePack;public readonly Button GoPolicy=new(){Content=global::CertDesk.Client.UiText.Get("Linked.290")};public PolicyPanel? ActivePolicy;public readonly Button Discard=new(){Content=global::CertDesk.Client.UiText.Get("Linked.227")};public readonly CheckBox Missing=new(){Content=global::CertDesk.Client.UiText.Get("Linked.286")};public readonly TextBox FindBox=new(){Width=110},Vendor=new(){Width=145},Model=new(){Width=140};public readonly DataGrid Table=new(){IsReadOnly=true,AutoGenerateColumns=false,CanUserAddRows=false,EnableRowVirtualization=true};public readonly Button Reload=new(){Content=global::CertDesk.Client.UiText.Get("Linked.091")},Save=new(){Content=global::CertDesk.Client.UiText.Get("Linked.253")},Past=new(){Content=global::CertDesk.Client.UiText.Get("Linked.216")},Open=new(){Content=global::CertDesk.Client.UiText.Get("Linked.208")};public readonly ComboBox HistoryList=new(){Width=230,DisplayMemberPath="ArchiveLabel"};public readonly TextBlock Note=new();public Task Last=Task.CompletedTask;public int LastCode;public string? LastSha;public ReviewItem? Selected=>Table.SelectedItem as ReviewItem;
 // A display-only filter; never normalize, infer, edit or authorize an evidence identity here.
 readonly CheckBox ExactMode=new(){Content=global::CertDesk.Client.UiText.Get("Linked.250"),ToolTip=global::CertDesk.Client.UiText.Get("Linked.102")};
 readonly TextBox ExactMaker=new(){Width=105},ExactModel=new(){Width=112};
 readonly TextBlock ExactState=new(){VerticalAlignment=VerticalAlignment.Center};
 void SetupExactFilter(){
     System.Windows.Automation.AutomationProperties.SetName(ExactMaker,global::CertDesk.Client.UiText.Get("Linked.053"));
     System.Windows.Automation.AutomationProperties.SetName(ExactModel,global::CertDesk.Client.UiText.Get("Linked.052"));
     void Mode(){FindBox.IsEnabled=ExactMode.IsChecked!=true;Filter();}
     ExactMode.Checked+=(_,_)=>Mode();ExactMode.Unchecked+=(_,_)=>Mode();
     ExactMaker.TextChanged+=(_,_)=>{if(ExactMode.IsChecked==true)Filter();};
     ExactModel.TextChanged+=(_,_)=>{if(ExactMode.IsChecked==true)Filter();};
 }
 public readonly TextBlock ProjectLabel=new(){TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold};public ReviewPanel(HttpClient h,string project,string? initial,string? projectName=null){api=h;projectId=project;selection=new(project);prefix="/api/projects/"+Uri.EscapeDataString(project)+"/cert-review";focus=initial;Width=940;Height=480;Title=global::CertDesk.Client.UiText.Get("Linked.023");var root=new DockPanel{Margin=new Thickness(12)};void Bar(Dock d,params FrameworkElement[] x){var sp=new WrapPanel();foreach(var e in x){e.Margin=new Thickness(3);sp.Children.Add(e);}DockPanel.SetDock(sp,d);root.Children.Add(sp);}
 ProjectLabel.Text=global::CertDesk.Client.UiText.Get("Linked.295")+(string.IsNullOrWhiteSpace(projectName)?project:projectName+" ("+project+")");Bar(Dock.Top,ProjectLabel);GoPack.Click+=(_,_)=>{ActivePack=new SubmissionPanel(api,project,this);ActivePack.Show();};Bar(Dock.Top,new TextBlock{Text=global::CertDesk.Client.UiText.Get("Linked.129")},FindBox,Missing,Reload,PartFiles,GoPack);
 Bar(Dock.Top,ExactMode,new Label{Content=global::CertDesk.Client.UiText.Get("Linked.249"),Target=ExactMaker},ExactMaker,new Label{Content=global::CertDesk.Client.UiText.Get("Linked.111"),Target=ExactModel},ExactModel,ExactState);
 SetupExactFilter();System.Windows.Automation.AutomationProperties.SetAutomationId(PartFiles,"ReviewPartMaterials");PartFiles.Click+=(_,_)=>{if(!leaving&&SelectedOwner() is {} target)materialWindows.Show(this,api,target);};Bar(Dock.Bottom,Note);var policyButton=GoPolicy;policyButton.Click+=(_,_)=>ShowSelectedPolicy();Bar(Dock.Bottom,Past,HistoryList,Open,policyButton);Bar(Dock.Bottom,new TextBlock{Text=global::CertDesk.Client.UiText.Get("Linked.249")},Vendor,new TextBlock{Text=global::CertDesk.Client.UiText.Get("Linked.248")},Model,Save,Discard);Discard.Click+=(_,_)=>Bind();foreach(var x in new[]{("부품번호","Number",100),("제조사","Vendor",150),("모델","Model",145),(global::CertDesk.Client.UiText.Get("Linked.132"),"Version",85),(global::CertDesk.Client.UiText.Get("Linked.213"),"Covered",85),("필수","Required",65),(global::CertDesk.Client.UiText.Get("Linked.082"),"Historical",80)})Table.Columns.Add(new DataGridTextColumn{Header=x.Item1,Width=x.Item3,Binding=new Binding(x.Item2)});root.Children.Add(Table);Content=root;FindBox.TextChanged+=(_,_)=>Filter();Missing.Checked+=(_,_)=>Filter();Missing.Unchecked+=(_,_)=>Filter();Table.SelectionChanged+=(_,_)=>{if(!painting)Bind();};HistoryList.SelectionChanged+=(_,_)=>{LastSha=null;Open.IsEnabled=Selected!=null&&HistoryList.SelectedItem is ArchivedLink;if(HistoryList.SelectedItem is ArchivedLink current)SetArchiveNote(global::CertDesk.Client.UiText.Get("Linked.170")+current.ArchiveLabel+global::CertDesk.Client.UiText.Get("Linked.003"));else ClearArchiveNote();};
 Clear();Loaded+=(_,_)=>Last=InitialNavigationRead();Reload.Click+=(_,_)=>Last=Fetch();Save.Click+=(_,_)=>Last=Edit();Past.Click+=(_,_)=>Last=GetHistory();Open.Click+=(_,_)=>Last=ShowFile();Closed+=(_,_)=>{++epoch;archiveLifetime.Cancel();Clear();archiveLifetime.Dispose();};}

 internal bool InitialNavigationReadFinished{get;private set;}
 string? entryPart,blockedEntry;long entryVersion;
 internal bool IsBlockedEntry(string? id)=>id!=null&&blockedEntry==id;
 async Task InitialNavigationRead(){try{await Fetch();}finally{InitialNavigationReadFinished=true;}}
 // MainWindow may already have a later committed identity than the open review pane.
 internal void ExpectEntryVersion(string? id,long? lowerBound){
     if(id==null||lowerBound is not >0)return;
     entryVersion=entryPart==id?Math.Max(entryVersion,lowerBound.Value):lowerBound.Value;
     entryPart=id;
     if(IsBlockedEntry(id)){focus=id;Last=Fetch();return;}
     if(Selected is {} shown&&shown.Id==id&&shown.Version<entryVersion){
         bool dirty=shown.Vendor!=Vendor.Text||shown.Model!=Model.Text;
         string draft=dirty?$"{Vendor.Text} / {Model.Text}":"";
         focus=id;Last=ReadNewEntryVersion(id,draft);
     }
 }
 async Task ReadNewEntryVersion(string id,string draft){
     int next=epoch+1;await Fetch();
     if(draft.Length!=0&&epoch==next&&LastCode==200&&Selected?.Id==id)
         Note.Text=global::CertDesk.Client.UiText.Get("Linked.090")+draft;
 }
 // One requirement window belongs to exactly one selected BOM revision.
 // Closing it because its owner changed must not recursively refresh the new selection.
 ReviewTicket policyTicket;ReviewSubject? policyOwner;
 ReviewSubject? CurrentPolicyOwner()=>selection.Current;
 void KeepPolicyFor(ReviewSubject? subject){
     if(ActivePolicy is not {} old||(policyOwner==subject&&selection.IsCurrent(policyTicket)))return;
     ActivePolicy=null;policyOwner=null;
     old.Close();
 }
 void ShowSelectedPolicy(){
     if(leaving||CurrentPolicyOwner() is not {} target)return;
     KeepPolicyFor(target);
     if(ActivePolicy is {} current){current.Activate();current.RefreshOnReopen();return;}
     var win=new PolicyPanel(api,projectId,target.Part){Owner=this};
     ActivePolicy=win;policyOwner=target;policyTicket=selection.Ticket;
     win.CheckOwner=(state,isCurrent)=>ReconcilePolicy(win,target,state,isCurrent);
     win.Closed+=(_,_)=>{
         if(!ReferenceEquals(ActivePolicy,win))return;
         ActivePolicy=null;policyOwner=null;
         if(IsLoaded&&!leaving)Last=RefreshAfterPolicyClosed(target,policyTicket);
     };
     win.Show();
 }

 // The policy API and the BOM list have separate reads. Never use a new model under an old parent,
 // and never invent a BOM readiness value from a child response: re-read the authoritative rows.
 // An owned child can raise Closed while native windows are being destroyed. Refresh only after the close stack unwinds.
 async Task RefreshAfterPolicyClosed(ReviewSubject subject,ReviewTicket ticket){
     await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
     if(leaving||!IsVisible||!IsLoaded||ActivePolicy!=null||!selection.IsCurrent(ticket)||CurrentPolicyOwner()!=subject)return;
     await Fetch();
 }
 async Task<bool> ReconcilePolicy(PolicyPanel win,ReviewSubject owner,PolicyDetails snapshot,Func<bool> isCurrent){
     bool live()=>isCurrent()&&selection.IsCurrent(policyTicket)&&!leaving&&ReferenceEquals(ActivePolicy,win)&&CurrentPolicyOwner()==owner;
     if(!live()||Selected is not {} previous)return false;
     bool same=snapshot.RowVersion==owner.Version&&snapshot.Maker==owner.Maker&&snapshot.Model==owner.Model;
     if(!same){
         // Closing the stale selection before a write can be offered is intent, not an automatic retry.
         await Fetch();
         if(!leaving&&LastCode==200)Note.Text=global::CertDesk.Client.UiText.Get("Linked.137");
         return false;
     }
     if(previous.Covered==snapshot.Covered&&previous.Required==snapshot.Required&&previous.Historical==snapshot.Historical)return true;
     int frame=epoch;bool keep=false;
     await Guard(async()=>{
         using var reply=await api.GetAsync(prefix+"/rows");
         if(frame!=epoch||!live()||!await Got(reply,frame))return;
         var list=await reply.Content.ReadFromJsonAsync<ReviewList>();
         if(frame!=epoch||!live()||list==null)return;
         // Read user edits after the network await so text typed during the request is retained.
         string draftVendor=Vendor.Text,draftModel=Model.Text;
         Data=list.Rows;write=list.MayEdit;focus=owner.Part;Filter();
         if(!live())return;
         if(write){Vendor.Text=draftVendor;Model.Text=draftModel;}
         // Two calls can observe different committed snapshots. Do not offer actions from
         // the earlier snapshot under counters that came from the later BOM response.
         if(Selected is not {} canonical||canonical.Covered!=snapshot.Covered||canonical.Required!=snapshot.Required||canonical.Historical!=snapshot.Historical){
             Note.Text=win.Message.Text=global::CertDesk.Client.UiText.Get("Linked.256");return;
         }
         keep=true;
     });
     return keep;
 }
 void Clear(){ExactState.Text=ExactMode.IsChecked==true?global::CertDesk.Client.UiText.Get("Linked.244"):global::CertDesk.Client.UiText.Get("Linked.127");write=false;Data=[];painting=true;Table.ItemsSource=null;painting=false;Bind();if(Table.SelectedItem!=null)Table.ScrollIntoView(Table.SelectedItem);}
 void Bind(){var prior=selection.Ticket;var r=Selected;selection.Observe(r,write);KeepPolicyFor(CurrentPolicyOwner());var owner=SelectedOwner();materialWindows.Select(owner,selection.Ticket);PartFiles.IsEnabled=owner!=null&&!leaving;Vendor.Text=r?.Vendor??"";Model.Text=r?.Model??"";Save.IsEnabled=r!=null&&write;Past.IsEnabled=GoPolicy.IsEnabled=r!=null;if(!selection.IsCurrent(prior)){ClearArchiveNote();HistoryList.ItemsSource=null;Links=[];LastSha=null;Open.IsEnabled=false;}}
 void Filter(){var prior=selection.Ticket;string priorVendor=Vendor.Text,priorModel=Model.Text;var id=Selected?.Id??focus;var t=FindBox.Text.Trim();bool exact=ExactMode.IsChecked==true;
 string maker=ExactMaker.Text,model=ExactModel.Text;bool ready=!string.IsNullOrWhiteSpace(maker)&&!string.IsNullOrWhiteSpace(model);
 var list=Data.Where(x=>(Missing.IsChecked!=true||x.Missing)&&(exact
     ?ready&&string.Equals(x.Vendor,maker,StringComparison.Ordinal)&&string.Equals(x.Model,model,StringComparison.Ordinal)
     :t.Length==0||new[]{x.Number,x.Vendor,x.Model}.Any(p=>p.Contains(t,StringComparison.OrdinalIgnoreCase)))).ToList();
 ExactState.Text=!exact?global::CertDesk.Client.UiText.Get("Linked.127"):!ready?global::CertDesk.Client.UiText.Get("Linked.255"):global::CertDesk.Client.UiText.F("Linked.243",list.Count);
 painting=true;Table.ItemsSource=list;Table.SelectedItem=list.FirstOrDefault(x=>x.Id==id);painting=false;Bind();if(write&&selection.IsCurrent(prior)){Vendor.Text=priorVendor;Model.Text=priorModel;}if(Table.SelectedItem!=null)Table.ScrollIntoView(Table.SelectedItem);}
 async Task<bool> Got(HttpResponseMessage r,int e){await Task.CompletedTask;if(e!=epoch)return false;LastCode=(int)r.StatusCode;if(r.IsSuccessStatusCode)return true;if(LastCode is 403 or 503)LoseScope();Note.Text=LastCode switch{403=>global::CertDesk.Client.UiText.Get("Linked.073"),503=>global::CertDesk.Client.UiText.Get("Linked.054"),409=>global::CertDesk.Client.UiText.Get("Linked.121"),_=>global::CertDesk.Client.UiText.Get("Linked.265")+LastCode};return false;}
 async Task Guard(Func<Task> op,Func<bool>? live=null){try{await op();}catch(Exception e)when(e is HttpRequestException or TaskCanceledException or IOException){if(live!=null&&!live())return;++epoch;LoseScope();Note.Text=global::CertDesk.Client.UiText.Get("Linked.190");}}
 string Item(ReviewItem r)=>prefix+"/parts/"+Uri.EscapeDataString(r.Id);
 public Task Fetch()=>Guard(async()=>{var id=Selected?.Id??focus;var e=++epoch;blockedEntry=null;Clear();using var res=await api.GetAsync(prefix+"/rows");if(!await Got(res,e))return;var b=await res.Content.ReadFromJsonAsync<ReviewList>();if(e!=epoch||b==null)return;
 if(id==entryPart&&id!=null&&b.Rows.Any(x=>x.Id==id&&x.Version<entryVersion)){
     blockedEntry=focus=id;Note.Text=global::CertDesk.Client.UiText.Get("Linked.176");
     return;
 }
 Data=b.Rows;write=b.MayEdit;focus=id;Filter();Note.Text=global::CertDesk.Client.UiText.Get("Linked.241")+Data.Count+global::CertDesk.Client.UiText.Get("Linked.045");});
 // A row operation keeps both request order and selection lifetime. A-B-A is not the same lifetime.
 Task RowAction(bool needsEdit,Func<ReviewItem,ReviewTicket,int,Task> operation){
     if(Selected is not {} r||!selection.CanStart(needsEdit))return Task.CompletedTask;
     var ticket=selection.Ticket;int request=++epoch;
     return Guard(()=>operation(r,ticket,request),()=>Live(ticket,request));
 }
 bool Live(ReviewTicket ticket,int request)=>request==epoch&&selection.IsCurrent(ticket);
 Task Edit()=>RowAction(true,async(r,ticket,e)=>{string proposedVendor=Vendor.Text,proposedModel=Model.Text;
 using var res=await api.PutAsJsonAsync(Item(r)+"/identity",new EditIdentity(r.Version,proposedVendor,proposedModel));
 if(!Live(ticket,e))return;
 if(await Got(res,e)){await Fetch();return;}
 if(e!=epoch||LastCode!=409||CurrentPolicyOwner() is not {} target||target.Part!=r.Id||target.Version!=r.Version)return;
 await Fetch();
 if(!leaving&&epoch==e+1&&LastCode==200&&(Selected==null||Selected.Id==r.Id))
     Note.Text=global::CertDesk.Client.UiText.F("Linked.087",proposedVendor,proposedModel);});

 // Only outstanding read-only archive requests belong to the lifetime of this window. Writes are unchanged.
 Task ArchiveAction(Func<ReviewItem,ReviewTicket,int,CancellationToken,Task> op)=>RowAction(false,async(r,ticket,e)=>{
   var token=archiveLifetime.Token;
   try{await op(r,ticket,e,token);}catch(OperationCanceledException)when(token.IsCancellationRequested){/* the window closed */}
 });
 Task GetHistory()=>ArchiveAction(async(r,ticket,e,token)=>{using var res=await api.GetAsync(Item(r)+"/history",token);if(!Live(ticket,e)||!await Got(res,e))return;var links=await res.Content.ReadFromJsonAsync<List<ArchivedLink>>(token);if(!Live(ticket,e))return;HistoryList.ItemsSource=Links=links??[];HistoryList.SelectedItem=Links.FirstOrDefault();SetArchiveNote(global::CertDesk.Client.UiText.Get("Linked.067")+Links.Count+"건");});
 Task ShowFile()=>ArchiveAction(async(r,ticket,e,token)=>{var x=HistoryList.SelectedItem as ArchivedLink;if(x==null)return;using var res=await api.GetAsync(Item(r)+"/history/"+x.Version+"/"+Uri.EscapeDataString(x.TypeId)+"/content",HttpCompletionOption.ResponseHeadersRead,token);if(!Live(ticket,e)||!ReferenceEquals(HistoryList.SelectedItem,x)||!await Got(res,e))return;using var data=await res.Content.ReadAsStreamAsync(token);using var hh=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);var chunk=new byte[65536];long total=0;int n;while((n=await data.ReadAsync(chunk.AsMemory(),token))>0){total+=n;if(total>2L*1024*1024*1024)throw new IOException();hh.AppendData(chunk,0,n);}if(!Live(ticket,e)||!ReferenceEquals(HistoryList.SelectedItem,x))return;string got=Convert.ToHexString(hh.GetHashAndReset()).ToLowerInvariant();LastSha=got==x.Sha?got:null;SetArchiveNote(LastSha!=null?global::CertDesk.Client.UiText.Get("Linked.068")+x.ArchiveLabel+" / "+total+global::CertDesk.Client.UiText.Get("Linked.007"):global::CertDesk.Client.UiText.Get("Linked.212"));});
}