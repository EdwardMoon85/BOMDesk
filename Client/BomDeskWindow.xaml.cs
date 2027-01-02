using System.Collections.ObjectModel;using System.ComponentModel;using System.IO;using System.Net.Http;using System.Windows;using System.Windows.Controls;using System.Windows.Data;using Microsoft.Win32;
namespace CertDesk.Client;
public partial class BomDeskWindow:Window{
 // A successful write can precede list visibility. Retries are reads against this identity only.
 sealed record SavedReceipt(string Id,string Family,int Revision,string? Account,string? Scope,string Notice="SavedRev");
 SavedReceipt? savedReceipt,displayedReceipt;bool confirmedNoProjects;
 readonly IDeskRepository api;EmbeddedDeskRepository? embedded=>api as EmbeddedDeskRepository;DeskSession? company;bool blocked,offline;readonly System.Windows.Threading.DispatcherTimer? monitor;readonly DraftRows rows=[];DeskProject[] list=[];DeskProject? selected;DeskSnapshot? doc;bool loading=true,editing,changed,working,isNew,mayWriteInFlight;string newName="",notice="Ready";object[] args=[];ICollectionView? view;DataGridTemplateColumn? kindCol;bool preferencesReady,syncingPreferences,presentedWelcomeOffline;string presentedLanguage="",presentedTheme="";
 internal Task Last{get;private set;}=Task.CompletedTask;internal bool HasChanges=>changed;internal DeskSnapshot? CurrentDoc=>doc;
 internal Func<string,string,string?>? QaPrompt {get;set;} internal Func<bool,string?>? QaFile {get;set;}
 public BomDeskWindow():this(new EmbeddedDatabase(EmbeddedPaths.Preferred())){}
 internal BomDeskWindow(EmbeddedDatabase database):this(new EmbeddedDeskRepository(database),null){}
 internal BomDeskWindow(HttpClient client):this(new DeskApi(client),null){}
 internal BomDeskWindow(HttpClient client,DeskSession? session):this(new DeskApi(client),session){}
 internal BomDeskWindow(IDeskRepository repository,DeskSession? session){company=session;UiText.EnsureInitializedForSession();BomTheme.EnsureInitializedForSession();api=repository;InitializeComponent();DefineColumns();Lang.SelectedIndex=UiText.Code=="en"?1:0;ThemePick.SelectedIndex=BomTheme.Current=="dark"?1:0;KindFilter.SelectedIndex=0;Sheet.ItemsSource=rows;view=CollectionViewSource.GetDefaultView(rows);view.Filter=Match;loading=false;presentedTheme=BomTheme.Current;preferencesReady=true;Update();Loaded+=(_,_)=>Last=Gate(()=>LoadProjects());PreviewKeyDown+=(_,e)=>{if(System.Windows.Input.Keyboard.Modifiers!=System.Windows.Input.ModifierKeys.Control)return;if(e.Key==System.Windows.Input.Key.F){if(review!=null)review.Focus();else{Find.Focus();Find.SelectAll();}e.Handled=true;}else if(e.Key==System.Windows.Input.Key.S&&editing){SaveClick(this,new RoutedEventArgs());e.Handled=true;}};Closed+=(_,_)=>{ClearQuantityIssuePresentation();CloseProjectTitleSurfaces();preferencesReady=false;monitor?.Stop();api.Dispose();};Closing+=(_,e)=>{if(mayWriteInFlight){e.Cancel=true;if(savedReceipt==null&&!blocked&&!offline)Notice.Text=UiText.Get("OperationCloseWait");return;}if(working&&editing){e.Cancel=true;return;}if(editing&&changed&&MessageBox.Show(this,UiText.Get("Leave"),"BOMDesk",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)e.Cancel=true;};if(embedded!=null){CompanyModeBtn.Visibility=Visibility.Visible;LinkedBtn.Content=UiText.Get("LocalNotes");LinkedHint.Text=UiText.Get("LocalNotesNoAuthority");}if(company!=null){LocalModeBtn.Visibility=Visibility.Visible;SampleBtn.Visibility=BackupBtn.Visibility=LinkedBtn.Visibility=LinkedHint.Visibility=Visibility.Collapsed;monitor=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};monitor.Tick+=(_,_)=>{if(!working&&!blocked&&!offline)Dispatch(async()=>await VerifyRemote());};monitor.Start();}}
  string? comparedDocId;int comparedChangeCount;int comparedBeforeRevision,comparedAfterRevision;
 sealed record ReviewState(DeskSnapshot Before,DeskSnapshot After,Change[] Changes);
 ReviewState? reviewState; RevisionComparisonWindow.EmbeddedReview? review;
 void CloseReview(){reviewState=null;review=null;if(RevisionReviewHost!=null){RevisionReviewHost.Content=null;RevisionReviewHost.Visibility=Visibility.Collapsed;}if(BomFilterBar!=null)BomFilterBar.Visibility=Visibility.Visible;if(BomSheetSurface!=null)BomSheetSurface.Visibility=Visibility.Visible;if(BackToBomBtn!=null)BackToBomBtn.Visibility=Visibility.Collapsed;}
 void RenderReview()=>RenderReviewWithPresentation(null);
 void RenderReviewWithPresentation(RevisionComparisonWindow.ReviewPresentation? presentation){if(reviewState==null)return;SetQuantityIssueScope(null);review=RevisionComparisonWindow.CreateEmbeddedWithPresentation(this,reviewState.Changes,reviewState.Before,reviewState.After,presentation);RevisionReviewHost.Content=review.View;RevisionReviewHost.Visibility=Visibility.Visible;BomFilterBar.Visibility=BomSheetSurface.Visibility=Visibility.Collapsed;BackToBomBtn.Visibility=Visibility.Visible;UpdateSide();}
 void BackToBomClick(object s,RoutedEventArgs e){CloseReview();Update();}
 // Both comparison actions use the stored immediate parent, never a guessed lower revision.
 static DeskHistory? PreviousRevision(DeskSnapshot? current){
  if(current==null||current.Revision<=1||current.History==null)return null;
  DeskHistory? selected=null,previous=null;
  foreach(var item in current.History){
   if(item==null)return null;
   if(item.Id==current.Id){if(selected!=null||item.Revision!=current.Revision)return null;selected=item;}
   if(item.Revision==current.Revision-1){if(previous!=null)return null;previous=item;}
  }
  if(selected==null||previous==null||string.IsNullOrWhiteSpace(selected.Parent)||!String.Equals(previous.Id,selected.Parent,StringComparison.Ordinal)||current.History.Count(h=>h.Id==previous.Id)!=1)return null;
  return previous;
 }
 // Local outputs must represent the exact visible saved data; do not silently substitute newer rows after a read.
 sealed class OutputSelectionChangedException():IOException("The selected saved output data changed."){}
 static bool MatchesVisibleOutput(DeskSnapshot shown,DeskSnapshot fresh){
  if(!MatchesRequestedSnapshot(fresh,shown.Id)||fresh.Family!=shown.Family||fresh.Revision!=shown.Revision||fresh.Rows.Length!=shown.Rows.Length)return false;
  for(int i=0;i<shown.Rows.Length;i++)if(shown.Rows[i].Id!=fresh.Rows[i].Id||shown.Rows[i].Fields()!=fresh.Rows[i].Fields())return false;
  return true;
 }
 async Task<DeskSnapshot[]> ReadVerifiedLocalOutput(DeskSnapshot shown,DeskHistory? previous=null){
  if(embedded==null)throw new InvalidOperationException("Local saved output requires local storage.");
  string[] ids=previous==null?[shown.Id]:[shown.Id,previous.Id];
  var exact=await embedded.OutputSnapshots(ids);
  if(exact.Length!=ids.Length||!MatchesVisibleOutput(shown,exact[0]))throw new OutputSelectionChangedException();
  if(previous!=null){
   var parent=PreviousRevision(exact[0]);
   if(parent==null||parent.Id!=previous.Id||parent.Revision!=previous.Revision||parent.Parent!=previous.Parent)throw new OutputSelectionChangedException();
   if(!MatchesRequestedSnapshot(exact[1],previous.Id))throw new InvalidDataException("Selected comparison base identity is invalid.");
  }
  return exact;
 }
 async Task<DeskSnapshot?> ReadComparisonBase(DeskSnapshot current,DeskHistory previous){
  bool verified=false;
  try{var old=embedded==null?await ReadExactSnapshot(previous.Id):(await ReadVerifiedLocalOutput(current,previous))[1];var identity=old.History.Single(h=>h.Id==old.Id);
   if(old.Revision!=previous.Revision||!String.Equals(old.Family,current.Family,StringComparison.Ordinal)||!String.Equals(identity.Parent,previous.Parent,StringComparison.Ordinal))throw new InvalidDataException("BOM comparison base does not match the selected revision's parent.");
   verified=true;return old;
  }catch(SourceIntegrityException){Msg("ComparisonSourceIntegrityInvalid");return null;}
  catch(OutputSelectionChangedException){Msg("OutputSourceChanged");return null;}
  catch(InvalidDataException){Msg("ComparisonBaseInvalid");return null;}
  finally{
   // A failed revalidation must not leave an earlier comparison available for export.
   if(!verified&&doc?.Id==current.Id){
    if(reviewState?.After.Id==current.Id)CloseReview();
    if(comparedDocId==current.Id){comparedDocId=null;comparedChangeCount=comparedBeforeRevision=comparedAfterRevision=0;}
   }
  }
 }
 void PublishComparisonCompletion(int differences,(int Before,int After)? savedPair=null){if(savedPair is {} pair)Msg("ComparisonVerified",pair.Before,pair.After,differences);else Msg("LocalComparisonVerified",differences);}
 void ReviewClick(object s,RoutedEventArgs e){if(doc==null||working||editing||blocked||offline)return;var current=doc;var before=PreviousRevision(current);if(before==null){Msg("PickCompare");return;}Dispatch(async()=>{var old=await ReadComparisonBase(current,before);if(old==null||doc?.Id!=current.Id||blocked||offline||editing)return;var changes=DeskFiles.Compare(old,current);comparedDocId=current.Id;comparedChangeCount=changes.Count(v=>v.Kind!=Difference.Unchanged);comparedBeforeRevision=old.Revision;comparedAfterRevision=current.Revision;reviewState=new ReviewState(old,current,changes);UpdateMetrics();RenderReview();PublishComparisonCompletion(comparedChangeCount,(old.Revision,current.Revision));});}
 void UpdateMetrics(){
   bool has=!blocked&&(doc!=null||isNew);
   PartCountMetric.Text=has?rows.Count.ToString(System.Globalization.CultureInfo.InvariantCulture):"—";
   RevisionCountMetric.Text=has?(doc?.History.Length??0).ToString(System.Globalization.CultureInfo.InvariantCulture):"—";
   bool compared=has&&!editing&&!offline&&doc?.Id==comparedDocId&&comparedDocId!=null;
   ChangeCountMetric.Text=compared?comparedChangeCount.ToString(System.Globalization.CultureInfo.InvariantCulture):"—";
   ChangeMetricContext.Text=compared?UiText.F("MetricPair",comparedBeforeRevision,comparedAfterRevision):UiText.Get("MetricComparePending");
 }
 public sealed record Option(string Value,string Label);
 sealed class KindLanguageToken:INotifyPropertyChanged{
  public string Code{get;private set;}="";
  internal void Apply(string code){if(Code==code)return;Code=code;PropertyChanged?.Invoke(this,new(nameof(Code)));}
  public event PropertyChangedEventHandler? PropertyChanged;
 }
 sealed class KindOption(string value,string key):INotifyPropertyChanged{
  public string Value{get;}=value;
  public string Label{get;private set;}="";
  internal void Relocalize(){var next=UiText.Get(key);if(Label==next)return;Label=next;PropertyChanged?.Invoke(this,new(nameof(Label)));}
  public event PropertyChangedEventHandler? PropertyChanged;
 }
 readonly KindLanguageToken kindLanguage=new();
 readonly KindOption[] kindOptions=[new("\uAD6C\uB9E4\uD488","Bought"),new("\uC81C\uC791\uD488","Made")];
 sealed class KindLabel:IMultiValueConverter{
  public object Convert(object[] v,Type t,object param,System.Globalization.CultureInfo culture)=>v.Length==0||v[0]==DependencyProperty.UnsetValue?"":v[0]?.ToString() switch{"\uAD6C\uB9E4\uD488"=>UiText.Get("Bought"),"\uC81C\uC791\uD488"=>UiText.Get("Made"),_=>v[0]?.ToString()??""};
  public object[] ConvertBack(object v,Type[] t,object param,System.Globalization.CultureInfo culture)=>throw new NotSupportedException();
 }
 MultiBinding KindBinding(){var b=new MultiBinding{Converter=new KindLabel(),Mode=BindingMode.OneWay};b.Bindings.Add(new Binding("Kind"));b.Bindings.Add(new Binding(nameof(KindLanguageToken.Code)){Source=kindLanguage});return b;}
 // Retain live source updates, but let WPF own the exact cell undo token and its lifetime.
 sealed record DraftCellToken(DraftPart Row,string Property,string Previous,object? FrameworkValue);
 static object RememberCell(FrameworkElement editor,string property,Func<object> prepare){var row=editor.DataContext as DraftPart;var previous=row?.CaptureCell(property);var original=prepare();return row==null?original:new DraftCellToken(row,property,previous!,original);}
 static object RestoreCell(FrameworkElement editor,object original){if(original is not DraftCellToken token)return original;if(ReferenceEquals(editor.DataContext,token.Row))token.Row.RestoreCell(token.Property,token.Previous);return token.FrameworkValue!;}
 sealed class DraftTextColumn(string property):DataGridTextColumn{
  protected override object PrepareCellForEdit(FrameworkElement editingElement,RoutedEventArgs editingEventArgs)=>RememberCell(editingElement,property,()=>base.PrepareCellForEdit(editingElement,editingEventArgs));
  protected override void CancelCellEdit(FrameworkElement editingElement,object uneditedValue)=>base.CancelCellEdit(editingElement,RestoreCell(editingElement,uneditedValue));
 }
 sealed class DraftKindColumn:DataGridTemplateColumn{
  protected override object PrepareCellForEdit(FrameworkElement editingElement,RoutedEventArgs editingEventArgs)=>RememberCell(editingElement,nameof(DraftPart.Kind),()=>base.PrepareCellForEdit(editingElement,editingEventArgs));
  protected override void CancelCellEdit(FrameworkElement editingElement,object uneditedValue)=>base.CancelCellEdit(editingElement,RestoreCell(editingElement,uneditedValue));
 }
 static readonly (string Key,string Prop,double Size)[] cols=[("RowNo","Number",112),("Name","Name",196),("Qty","Quantity",68),("Unit","Unit",54),("Maker","Vendor",160),("Model","Model",125),("Kind","Kind",108),("Rev","Revision",76),("Drawing","Drawing",135)];
 void DefineColumns(){foreach(var (key,prop,size) in cols){var bind=new Binding(prop){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged};DataGridColumn col;if(prop=="Kind"){kindCol=new DraftKindColumn{SortMemberPath="Kind"};col=kindCol;}else col=new DraftTextColumn(prop){Binding=bind,ElementStyle=DeskStyles.CellText(prop)};if(prop=="Quantity"&&col is DraftTextColumn qtyColumn)ConfigureQtyPresentation(qtyColumn);col.Header=UiText.Get(key);col.Width=new DataGridLength(size);col.MinWidth=50;Sheet.Columns.Add(col);}LocalizeColumns();}
 void LocalizeColumns(){
  for(int i=0;i<Sheet.Columns.Count;i++)Sheet.Columns[i].Header=UiText.Get(cols[i].Key);
  foreach(var option in kindOptions)option.Relocalize();kindLanguage.Apply(UiText.Code);presentedLanguage=UiText.Code;
  // Keep the editing template and its canonical option instances stable across passive relocalization.
  if(kindCol==null||kindCol.CellTemplate!=null)return;
  var label=new FrameworkElementFactory(typeof(TextBlock));label.SetValue(FrameworkElement.MarginProperty,new Thickness(8,0,8,0));label.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);label.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);label.SetBinding(FrameworkElement.ToolTipProperty,KindBinding());label.SetBinding(TextBlock.TextProperty,KindBinding());kindCol.CellTemplate=new DataTemplate{VisualTree=label};
  var edit=new FrameworkElementFactory(typeof(ComboBox));edit.SetValue(ItemsControl.ItemsSourceProperty,kindOptions);edit.SetValue(ItemsControl.DisplayMemberPathProperty,"Label");edit.SetValue(System.Windows.Controls.Primitives.Selector.SelectedValuePathProperty,"Value");edit.SetBinding(System.Windows.Controls.Primitives.Selector.SelectedValueProperty,new Binding("Kind"){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged});kindCol.CellEditingTemplate=new DataTemplate{VisualTree=edit};
 }
 void Msg(string key,params object[] a){if(savedReceipt!=null&&!blocked&&key is not ("ImportCancelled" or "ImportFail" or "ImportNotOpened" or "ImportUtf8Required" or "ImportFormulaHeader" or "ImportWorksheetCoordinates")){key=offline?"SavedWaitingOffline":"SavedWaiting";a=[];}notice=key;args=a;PresentNotice();}
 void PresentNotice()=>Notice.Text=company!=null&&blocked?UiText.Get("CompanyRevoked"):company!=null&&offline?UiText.Get(savedReceipt!=null?"SavedWaitingOffline":editing?"CompanyOfflineDraft":"CompanyOffline"):UiText.F(notice,args);
 async Task Gate(Func<Task> action){if(working)return;working=true;Update();try{await action();}catch(DeskAccessException){LockRemote();}catch(HttpRequestException){if(company!=null)offline=true;Msg(company!=null?"CompanyOffline":"ServerFail");}catch(TaskCanceledException){if(company!=null)offline=true;Msg(company!=null?"CompanyOffline":"ServerFail");}catch(UnauthorizedAccessException){Msg("Allowed");}catch(InvalidDataException){Msg("Invalid");}catch(CurrentProjectIdentityException){Msg("ProjectIdentityInvalid");}catch(SourceIntegrityException){Msg("RawSourceIntegrityInvalid");}catch(IOException e){Msg(e.Message=="CONFLICT"?"Conflict":e.Message=="INVALID"?"InvalidSave":"Unknown");}catch(InvalidOperationException){Msg("Unknown");}finally{working=false;Update();}}
 void LockRemote(){if(company==null){Msg("Allowed");return;}blocked=true;offline=false;ClearQuantityIssuePresentation();CloseProjectTitleSurfaces();UpdateTitlePresentation();CloseReview();loading=true;try{Sheet.ItemsSource=null;Projects.ItemsSource=null;Projects.Tag=null;projectIdentity=ProjectIdentityHints.Empty;ProjectSearch.Text="";History.ItemsSource=null;Side.Visibility=Visibility.Collapsed;}finally{loading=false;}Msg("CompanyRevoked");}
 async Task VerifyRemote(){if(company==null)return;var s=await api.Session();if(!String.Equals(s.Account,company.Account,StringComparison.Ordinal))throw new DeskAccessException(401);company=s;
   if(doc!=null){var right=await api.Access(doc.Id);doc=doc with{CanEdit=right.CanEdit,Archived=right.Archived};if(editing&&!right.CanEdit){Msg("CompanyReadOnly");}else if(editing&&right.Archived)Msg("Conflict");}
   offline=false;
 }
 void Dispatch(Func<Task> f){if(!blocked)Last=Gate(f);}async Task KeepOpenForWrite(Func<Task> action){mayWriteInFlight=true;try{await Gate(action);}finally{mayWriteInFlight=false;}}void DispatchMayWrite(Func<Task> f){if(!blocked&&!working&&!mayWriteInFlight)Last=KeepOpenForWrite(f);}bool Match(object value){if(value is not DraftPart r)return false;var f=(KindFilter?.SelectedItem as ComboBoxItem)?.Tag as string??"";if(f!=""&&r.Kind!=f)return false;var term=(Find?.Text??"").Trim();return term==""||new[]{r.Number,r.Name,r.Vendor,r.Model,r.Drawing}.Any(t=>t.Contains(term,StringComparison.OrdinalIgnoreCase));}
 void EndCell(){if(Sheet!=null){Sheet.CommitEdit(DataGridEditingUnit.Cell,true);Sheet.CommitEdit(DataGridEditingUnit.Row,true);}}
 // Saved rows are the authoritative draft baseline, independent of grid sorting/filtering.
 void RefreshDraftChanged(){if(!editing)return;if(isNew||doc==null||rows.Count!=doc.Rows.Length){changed=true;return;}changed=false;for(int i=0;i<rows.Count;i++){var r=rows[i];var s=doc.Rows[i];if(r.Id!=s.Id||r.Version!=s.Version||r.Number!=s.Number||r.Name!=s.Name||r.Vendor!=s.Vendor||r.Model!=s.Model||r.Kind!=s.Kind||r.Revision!=s.Revision||r.Drawing!=s.Drawing||r.Quantity!=s.Quantity||r.Unit!=s.Unit){changed=true;return;}}}
 void Track(DraftPart r){r.Modified+=()=>{if(editing){RefreshDraftChanged();Update();}};}
 void AddPart(DraftPart r){Track(r);rows.Add(r);}
 void ToggleDraft(bool yes){CloseQuantityIssueTips();editing=yes;changed=false;Update();}
 string? titleTooltipSource;
 void UpdateTitlePresentation(){
  bool denied=company!=null&&blocked;
  string? raw=denied?null:isNew?newName:doc?.History.First().Name;
  string caption=denied?UiText.Get("CompanyDenied"):raw??UiText.Get("Choose");
  TitleText.Text=CompactTextPreview.Fold(caption);
  System.Windows.Automation.AutomationProperties.SetName(TitleText,caption);
  if(raw==null||!String.Equals(titleTooltipSource,raw,StringComparison.Ordinal)||TitleText.ToolTip==null){
   if(TitleText.ToolTip is ToolTip oldTip)oldTip.IsOpen=false;
   TitleText.ToolTip=null;titleTooltipSource=raw;
   if(raw!=null){
    var detail=new TextBlock{Text=raw,TextWrapping=TextWrapping.Wrap};
    detail.SetResourceReference(TextBlock.ForegroundProperty,"tone.Ink");
    var scroll=new ScrollViewer{Content=detail,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxWidth=520,MaxHeight=250};
    var tip=new ToolTip{Content=scroll,MaxWidth=560,MaxHeight=300,Padding=new Thickness(8),FontFamily=new System.Windows.Media.FontFamily("Segoe UI, Malgun Gothic"),FontSize=13};
    tip.SetResourceReference(Control.BackgroundProperty,"tone.Surface");tip.SetResourceReference(Control.ForegroundProperty,"tone.Ink");tip.SetResourceReference(Control.BorderBrushProperty,"tone.Line");
    TitleText.ToolTip=tip;
   }
  }
 }
 void Update(){if(loading||!IsInitialized)return;if(reviewState!=null&&(blocked||offline||editing||doc?.Id!=reviewState.After.Id))CloseReview();Sheet.IsReadOnly=!editing||working||blocked||offline||(company!=null&&!isNew&&doc?.CanEdit!=true);Welcome.Visibility=doc==null&&!isNew&&savedReceipt==null&&(embedded==null||list.Length==0)?Visibility.Visible:Visibility.Collapsed;var offlineWelcome=Welcome.Visibility==Visibility.Visible&&company!=null&&offline&&!blocked;if(offlineWelcome!=presentedWelcomeOffline){WelcomeTitle.SetResourceReference(TextBlock.TextProperty,offlineWelcome?"ui.WelcomeOfflineTitle":"ui.FirstWelcome");WelcomeGuide.SetResourceReference(TextBlock.TextProperty,offlineWelcome?"ui.WelcomeOfflineGuide":"ui.EmptyGuide");presentedWelcomeOffline=offlineWelcome;}WelcomeSampleBtn.Visibility=company==null&&confirmedNoProjects&&SampleBtn.Visibility==Visibility.Visible?Visibility.Visible:Visibility.Collapsed;
 EditBtn.Visibility=editing?Visibility.Collapsed:Visibility.Visible;EditBtn.IsEnabled=doc!=null&&!doc.Archived&&doc.CanEdit&&!working&&!offline&&!blocked;SaveBtn.Visibility=CancelBtn.Visibility=EditBar.Visibility=editing?Visibility.Visible:Visibility.Collapsed;SaveBtn.IsEnabled=editing&&changed&&!working&&!blocked&&!offline&&(company==null||(isNew?company.CanCreate:doc?.CanEdit==true&&!doc.Archived));CancelBtn.IsEnabled=!working&&!blocked;EditBar.IsEnabled=SaveBtn.IsEnabled||editing&&!working&&!blocked&&!offline&&(company==null||(isNew?company.CanCreate:doc?.CanEdit==true&&!doc.Archived));
 CompareBtn.IsEnabled=ReviewBtn.IsEnabled=PreviousRevision(doc)!=null&&!editing&&!working&&!blocked&&!offline;BackToBomBtn.IsEnabled=!working;RevisionReviewHost.IsEnabled=!working&&!blocked&&!offline;ExportBtn.IsEnabled=doc!=null&&!editing&&!working&&!blocked&&!offline;NewBtn.IsEnabled=ImportBtn.IsEnabled=!editing&&!working&&!blocked&&!offline&&(company==null||company.CanCreate);History.IsEnabled=!editing&&!working&&!blocked&&!offline;FileDiff.IsEnabled=!working&&!blocked;BrowseBtn.IsEnabled=GlobalFind.IsEnabled=!working&&!blocked&&!offline;RefreshBtn.IsEnabled=!blocked&&!working;SampleBtn.IsEnabled=company==null&&!editing&&!working&&!blocked&&!offline&&savedReceipt==null;Projects.IsEnabled=!blocked&&!offline;ProjectSearch.IsEnabled=!blocked;UpdateTitlePresentation();ModeText.Text=isNew?UiText.Get("NewData"):doc==null?UiText.Get("QuickText"):$"R{doc.Revision}  ·  "+UiText.Get(editing?(changed?"Draft":"DraftClean"):doc.Archived?"Archived":"Saved");Count.Text=reviewState!=null?UiText.F("InlinePairFooter",reviewState.Before.Revision,reviewState.After.Revision):UiText.F("Rows",Sheet.Items.Count,rows.Count);UpdateMetrics();if(company!=null){ScopeStatus.Text=UiText.F("CompanyStatus",company.Account);if(blocked){ModeText.Text="";Count.Text="";}}else {if(embedded!=null){ScopeStatus.Text=UiText.F("EmbeddedStatus",System.IO.Path.GetFileName(embedded.Database.FilePath));ScopeStatus.ToolTip=embedded.Database.FilePath;LinkedBtn.Content=UiText.Get("LocalNotes");LinkedHint.Text=UiText.Get("LocalNotesNoAuthority");}}PresentNotice();CompanyModeBtn.IsEnabled=LocalModeBtn.IsEnabled=!working&&!editing;Title="BOMDesk · "+UiText.Get(company!=null?"CompanyWindow":embedded!=null?"LocalWindow":"AppTitle");UpdateSide();}
 DraftPart? displayedSideItem;
 void UpdateSide(){if(Side==null)return;UpdateQuantityIssueScope();bool has=reviewState==null&&!blocked&&Sheet.SelectedItems.Count==1&&Sheet.SelectedItem is DraftPart;Side.Visibility=has?Visibility.Visible:Visibility.Collapsed;if(!has){SetQuantitySideIssue(null);displayedSideItem=null;return;}var item=(DraftPart)Sheet.SelectedItem;bool newItem=!ReferenceEquals(displayedSideItem,item);displayedSideItem=item;SideName.Text=item.Name;RefText.Text=item.Drawing==""?"—":item.Drawing;SelNumber.Text=item.Number;SelVendor.Text=item.Vendor;SelModel.Text=item.Model;SelQty.Text=(item.Quantity+" "+item.Unit).Trim();SetQuantitySideIssue(item);SelRevision.Text=item.Revision;if(newItem){SideNameScroll.ScrollToTop();SideDetailsScroll.ScrollToTop();SideDrawingScroll.ScrollToTop();}LinkedBtn.IsEnabled=company==null&&!editing&&!working&&doc!=null&&item.Id!=""&&rows.Contains(item);RefreshDrawingAction(item);}
 void ReplaceRows(IEnumerable<DeskRow> listRows){ClearQuantityIssuePresentation();EndCell();var next=listRows.Select(DraftPart.From).ToArray();PublishQuantityIssueRows(listRows,next);foreach(var r in next)Track(r);Sheet.SelectedItems.Clear();rows.Replace(next);view?.Refresh();}
 // Read and validate a requested snapshot before publishing any new project selection.
 async Task<DeskSnapshot> ReadExactSnapshot(string id){
  var snapshot=embedded==null?await api.Snapshot(id):await embedded.ExactNavigationSnapshotFor(id);
  if(!MatchesRequestedSnapshot(snapshot,id)){if(embedded!=null)throw new CurrentProjectIdentityException();throw new InvalidDataException("BOM snapshot identity does not match the selected revision.");}
  return snapshot;
 }
 // View-only sidebar title surfaces must never outlive the actual visible row or blocked list.
 readonly HashSet<ToolTip> projectTitleTips=new();
 Window? projectTitleDetails;FrameworkElement? projectTitleDetailsAnchor;
 bool CurrentProjectTitleAnchor(FrameworkElement anchor)=>!blocked&&!loading&&anchor.IsLoaded&&anchor.IsVisible&&anchor.DataContext is DeskProject p&&p.Name!=null&&Projects.Items.Cast<object>().Any(x=>ReferenceEquals(x,p));
 void DetachProjectTitleTip(ToolTip tip){projectTitleTips.Remove(tip);if(tip.IsOpen)tip.IsOpen=false;tip.PlacementTarget=null;}
 void ProjectTitleTipOpened(object sender,RoutedEventArgs e){if(sender is ToolTip tip){if(tip.PlacementTarget is FrameworkElement anchor&&CurrentProjectTitleAnchor(anchor))projectTitleTips.Add(tip);else DetachProjectTitleTip(tip);}}
 void ProjectTitleTipClosed(object sender,RoutedEventArgs e){if(sender is ToolTip tip){projectTitleTips.Remove(tip);tip.PlacementTarget=null;}}
 void CloseProjectTitleDetails(){var w=projectTitleDetails;projectTitleDetails=null;projectTitleDetailsAnchor=null;if(w!=null){w.Content=null;if(w.IsVisible)w.Close();}}
 void CloseProjectTitleAnchor(FrameworkElement anchor){if(anchor.ToolTip is ToolTip tip)DetachProjectTitleTip(tip);if(ReferenceEquals(anchor,projectTitleDetailsAnchor))CloseProjectTitleDetails();}
 void ProjectTitleAnchorUnloaded(object sender,RoutedEventArgs e){if(sender is FrameworkElement anchor)CloseProjectTitleAnchor(anchor);}
 void ProjectTitleAnchorChanged(object sender,DependencyPropertyChangedEventArgs e){if(sender is FrameworkElement anchor&&(e.Property==FrameworkElement.DataContextProperty||!anchor.IsVisible))CloseProjectTitleAnchor(anchor);}
 void CloseProjectTitleSurfaces(){foreach(var tip in projectTitleTips.ToArray())DetachProjectTitleTip(tip);CloseProjectTitleDetails();}
 void ProjectFullTitleClick(object sender,RoutedEventArgs e){
  e.Handled=true;
  if(sender is not Button anchor||!anchor.IsEnabled||!CurrentProjectTitleAnchor(anchor)||offline||working||projectTitleDetails!=null||anchor.DataContext is not DeskProject target||target.Name==null)return;
  var w=new Window{Owner=this,Title="BOMDesk \u00b7 "+UiText.Get("ProjectFullTitle"),Width=560,Height=420,MinWidth=430,MinHeight=260,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,FontFamily=new System.Windows.Media.FontFamily("Segoe UI, Malgun Gothic"),FontSize=13};
  BomTheme.Surface(w);
  var body=new DockPanel{Margin=new Thickness(14)};
  var close=new Button{Content=UiText.Get("Close"),IsCancel=true,MinHeight=31,Padding=new Thickness(13,5,13,5),HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,0,0)};
  DockPanel.SetDock(close,Dock.Bottom);body.Children.Add(close);
  var full=new TextBlock{Text=target.Name,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(5)};
  full.SetResourceReference(TextBlock.ForegroundProperty,"tone.Ink");System.Windows.Automation.AutomationProperties.SetName(full,target.Name);
  var scroll=new ScrollViewer{Content=full,Focusable=true,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  System.Windows.Automation.AutomationProperties.SetName(scroll,UiText.Get("ProjectFullTitle"));body.Children.Add(scroll);w.Content=body;
  close.Click+=(_,_)=>w.Close();w.Loaded+=(_,_)=>scroll.Focus();
  projectTitleDetails=w;projectTitleDetailsAnchor=anchor;
  try{w.ShowDialog();}finally{if(ReferenceEquals(projectTitleDetails,w)){projectTitleDetails=null;projectTitleDetailsAnchor=null;w.Content=null;}}
 }
 ProjectIdentityHints projectIdentity=ProjectIdentityHints.Empty;
 void SetProjectItems(DeskProject[] visible){CloseProjectTitleSurfaces();list=visible;projectIdentity=ProjectIdentityHints.From(visible);Projects.Tag=projectIdentity;Projects.ItemsSource=list;}
 void ApplyProjectList(DeskProject[] visible,DeskProject? project){
  loading=true;try{SetProjectItems(visible);ProjectSearch.Text="";selected=project!=null&&CanHighlightCurrent(project)?project:null;Projects.SelectedItem=selected;}finally{loading=false;}
 }
 bool CanHighlightCurrent(DeskProject p)=>embedded==null||embedded.CanNavigateCurrent(p);
 // Publish only local documents whose own actual history item has already been certified
 // by the same-transaction repository gateway. Preserve the previous conservative unique-ID rule.
 void RequireLocalPublication(string id,DeskSnapshot snapshot){
  if(embedded is {} local&&(!MatchesRequestedSnapshot(snapshot,id)||!local.CanNavigateHistory(snapshot,snapshot.History.Single(h=>h.Id==id))))throw new CurrentProjectIdentityException();
 }
 HashSet<string> VerifiedFamilyIds(DeskSnapshot snapshot)=>snapshot.History.Where(h=>embedded==null||embedded.CanNavigateHistory(snapshot,h)).Select(h=>h.Id).ToHashSet(StringComparer.Ordinal);
 void ApplyOpenedDocument(DeskProject[] visible,string id,DeskSnapshot snapshot){
  RequireLocalPublication(id,snapshot);confirmedNoProjects=false;
  var family=VerifiedFamilyIds(snapshot);
  var heads=visible.Where(p=>family.Contains(p.Id)&&CanHighlightCurrent(p)).Take(2).ToArray();
  ApplyProjectList(visible,heads.Length==1?heads[0]:null);ShowSnapshot(id,snapshot);
 }
 async Task ReloadLocalDocument(DeskSnapshot source){
  confirmedNoProjects=false;var visible=await api.Projects();var snapshot=await embedded!.ReloadSnapshotFor(source);ApplyOpenedDocument(visible,source.Id,snapshot);
 }
 async Task LoadSampleCurrent(DeskProject target,string name){
  confirmedNoProjects=false;var visible=await api.Projects();var snapshot=await embedded!.SampleSnapshotFor(target,name);ApplyOpenedDocument(visible,target.Id,snapshot);
 }
 async Task OpenVerifiedLocalImport(ImportOutcome outcome,bool announceFile){
  try{
   var snapshot=await embedded!.SelectedImportSnapshotFor(outcome);var visible=await api.Projects();
   ApplyOpenedDocument(visible,snapshot.Id,snapshot);if(announceFile)Msg("ImportOpenedExisting");
  }catch(CurrentProjectIdentityException){Msg("ImportNotOpened");}
 }
 async Task<DeskSnapshot> ReadCurrentProject(DeskProject target){
  if(embedded==null){
   var remote=await ReadExactSnapshot(target.Id);
   if(remote.Revision!=target.Revision)throw new InvalidDataException("BOM revision does not match the selected project.");
   return remote;
  }
  var local=await embedded.CurrentSnapshotFor(target);
  if(!MatchesRequestedSnapshot(local,target.Id)||local.Revision!=target.Revision)throw new CurrentProjectIdentityException();
  return local;
 }
 void ClearForProjectList(DeskProject[] visible){ClearQuantityIssuePresentation();
  ApplyProjectList(visible,null);CloseReview();isNew=false;doc=null;savedReceipt=displayedReceipt=null;
  loading=true;try{rows.Clear();History.ItemsSource=null;}finally{loading=false;}
  ToggleDraft(false);
 }
 async Task LoadProjects(string? id=null){confirmedNoProjects=false;
  if(company!=null)await VerifyRemoteSessionOnly();
  var visible=await api.Projects();
  var first=visible.FirstOrDefault();var requested=id??first?.Id;
  if(requested==null){confirmedNoProjects=true;ClearForProjectList(visible);Msg("Available",0);return;}
  // An explicit ID can be historical or temporarily absent from the latest-only list.
  DeskSnapshot snapshot;
  if(id==null&&embedded!=null&&first!=null){
   try{snapshot=await ReadCurrentProject(first);}
   catch(CurrentProjectIdentityException){
    // A nonempty list with an unsafe first row is not a confirmed empty workspace.
    // Keep a previous verified view; with no prior document expose the list unselected.
    if(doc==null&&savedReceipt==null)ClearForProjectList(visible);
    throw;
   }
  }else snapshot=await ReadExactSnapshot(requested);
  ApplyOpenedDocument(visible,requested,snapshot);
 }
 async Task VerifyRemoteSessionOnly(){if(company==null)return;var x=await api.Session();if(x.Account!=company.Account)throw new DeskAccessException(401);company=x;offline=false;}
 async Task Open(string id){var snapshot=await ReadExactSnapshot(id);ShowSnapshot(id,snapshot);}
 void ShowSnapshot(string id,DeskSnapshot snapshot){RequireLocalPublication(id,snapshot);ClearQuantityIssuePresentation();CloseReview();doc=snapshot;isNew=false;loading=true;try{editing=false;changed=false;History.ItemsSource=doc.History;History.SelectedItem=doc.History.Single(x=>x.Id==id);Find.Text="";KindFilter.SelectedIndex=0;ReplaceRows(doc.Rows);}finally{loading=false;}savedReceipt=displayedReceipt=null;Msg("Available",list.Length);Update();}
 void ProjectFilter(object sender,TextChangedEventArgs e){if(loading||blocked)return;CloseProjectTitleSurfaces();var q=ProjectSearch.Text.Trim();loading=true;try{var exactId=q!=""&&list.Any(x=>x.Id==q);var filtered=list.Where(x=>q==""||x.Id==q||x.Name?.Contains(q,StringComparison.OrdinalIgnoreCase)==true).ToArray();Projects.Tag=projectIdentity with{ExactIdSearch=exactId};Projects.ItemsSource=filtered;Projects.SelectedItem=selected;}finally{loading=false;}}
 void ProjectChanged(object sender,SelectionChangedEventArgs e){
  if(loading||Projects.SelectedItem is not DeskProject target||target==selected)return;
  // Keep the last confirmed selection highlighted until the requested read succeeds.
  loading=true;try{Projects.SelectedItem=selected;}finally{loading=false;}
  if(editing||working){if(editing)Msg("DraftPending");return;}
  Dispatch(async()=>{
   var snapshot=await ReadCurrentProject(target);RequireLocalPublication(target.Id,snapshot);
   loading=true;try{selected=target;Projects.SelectedItem=selected;}finally{loading=false;}
   ShowSnapshot(target.Id,snapshot);
  });
 }
 void HistoryChanged(object sender,SelectionChangedEventArgs e){
  if(loading||History.SelectedItem is not DeskHistory h||h.Id==doc?.Id)return;
  loading=true;try{var current=doc;History.SelectedItem=current==null?null:current.History.FirstOrDefault(x=>x.Id==current.Id);}finally{loading=false;}
  if(working||editing||doc==null)return;var owner=doc;
  Dispatch(async()=>{
   var snapshot=embedded==null?await ReadExactSnapshot(h.Id):await embedded.HistorySnapshotFor(owner,h);
   if(snapshot.Revision!=h.Revision)throw new InvalidDataException("BOM revision does not match the selected history item.");
   ShowSnapshot(h.Id,snapshot);
  });
 }
 void RowsSelected(object sender,SelectionChangedEventArgs e){CloseQuantityIssueTips();drawingSelectionEpoch++;if(!loading)UpdateSide();}
 void FilterChanged(object sender,RoutedEventArgs e){if(loading||view==null)return;CloseQuantityIssueTips();EndCell();view.Refresh();Update();if(Find.Text.Length>0||KindFilter.SelectedIndex>0)Msg("Filtered");else if(editing)Msg("EditHint");else Msg("Ready");}
 // A shared preference has one persisted value and application-wide resources. Refresh each
 // live, initialized window's presentation without treating its programmatic picker as user input.
 internal static void NotifyPreferenceWindows(bool language,string priorWait){
  var app=Application.Current;if(app==null||!app.Dispatcher.CheckAccess())return;
  foreach(var window in app.Windows.OfType<BomDeskWindow>().ToArray())window.SynchronizePreferences(language,priorWait);
 }
 void SynchronizePreferences(bool language,string priorWait){
  if(!preferencesReady||syncingPreferences)return;
  int languageIndex=UiText.Code=="en"?1:0,themeIndex=BomTheme.Current=="dark"?1:0;
  if(language?(presentedLanguage==UiText.Code&&Lang.SelectedIndex==languageIndex):(presentedTheme==BomTheme.Current&&ThemePick.SelectedIndex==themeIndex))return;
  bool retainWait=mayWriteInFlight&&savedReceipt==null&&!blocked&&!offline&&Notice.Text==priorWait;
  syncingPreferences=true;try{
   if(language){
    Lang.SelectedIndex=languageIndex;LocalizeColumns();
    if(doc!=null){bool wasLoading=loading;loading=true;try{History.Items.Refresh();}finally{loading=wasLoading;}}
    if(reviewState!=null)RenderReviewWithPresentation(review?.CaptureState?.Invoke());
   }else{ThemePick.SelectedIndex=themeIndex;presentedTheme=BomTheme.Current;}
   Update();
   if(retainWait&&mayWriteInFlight&&savedReceipt==null&&!blocked&&!offline)Notice.Text=UiText.Get("OperationCloseWait");
  }finally{syncingPreferences=false;}
 }
 // Only this window's matching failed preference can acquire a settled successful retry notice.
 void PreferenceSaveNotice(bool saved,string failedKey,string savedKey){if(!saved){Msg(failedKey);Update();return;}if(notice==failedKey&&!working&&!mayWriteInFlight&&!blocked&&!offline&&savedReceipt==null)Msg(savedKey);}
 void ThemeChanged(object sender,SelectionChangedEventArgs e){if(loading||syncingPreferences||ThemePick.SelectedItem is not ComboBoxItem i||i.Tag is not string v)return;EndCell();string wait=UiText.Get("OperationCloseWait");bool saved=BomTheme.Apply(v,true);SynchronizePreferences(false,wait);PreferenceSaveNotice(saved,"ErrTheme","ThemePreferenceSaved");}
 void LangChanged(object sender,SelectionChangedEventArgs e){if(loading||syncingPreferences||Lang.SelectedItem is not ComboBoxItem item||item.Tag is not string code)return;EndCell();string wait=UiText.Get("OperationCloseWait");bool saved=UiText.Apply(code,true);SynchronizePreferences(true,wait);PreferenceSaveNotice(saved,"ErrLang","LanguagePreferenceSaved");}
 string? Prompt(string label,string hint)=>QaPrompt==null?DeskDialogs.Prompt(this,label,hint):QaPrompt(label,hint);
 void NewClick(object s,RoutedEventArgs e){if(editing||working)return;var n=Prompt("NamePrompt","");if(string.IsNullOrWhiteSpace(n))return;BeginNew(n.Trim());}
 internal void BeginNew(string n){if(editing||n.Length is <1 or >120)return;ClearQuantityIssuePresentation();savedReceipt=displayedReceipt=null;doc=null;isNew=true;newName=n;selected=null;loading=true;try{Projects.SelectedItem=null;History.ItemsSource=null;Find.Clear();KindFilter.SelectedIndex=0;ReplaceRows([]);}finally{loading=false;}ToggleDraft(true);AddPart(DraftPart.Blank());changed=true;Msg("EditHint");Update();}
 void EditClick(object s,RoutedEventArgs e){if(blocked||offline||doc==null||doc.Archived||!doc.CanEdit||working)return;ToggleDraft(true);Msg("EditHint");}
 void AddClick(object s,RoutedEventArgs e){if(!editing||working)return;if(rows.Count>=BomImportLimits.MaxRows){Msg("Full");return;}EndCell();Find.Clear();KindFilter.SelectedIndex=0;var row=DraftPart.Blank();AddPart(row);RefreshDraftChanged();Sheet.SelectedItem=row;Sheet.ScrollIntoView(row);Msg("AddHint");Update();}
 void DeleteClick(object s,RoutedEventArgs e){if(!editing||working)return;EndCell();var items=Sheet.SelectedItems.Cast<DraftPart>().ToArray();if(items.Length==0){Msg("PickRows");return;}foreach(var i in items)rows.Remove(i);RefreshDraftChanged();Msg("RowsDeleted",items.Length);Update();}
 void GlobalSearchKey(object sender,System.Windows.Input.KeyEventArgs e){if(e.Key!=System.Windows.Input.Key.Enter||working||GlobalFind.Text.Trim().Length==0)return;e.Handled=true;DeskDialogs.Catalog(this,api,false,GlobalFind.Text.Trim());}
 void BrowseCatalogClick(object s,RoutedEventArgs e){if(working)return;if(editing){CatalogClick(s,e);return;}DeskDialogs.Catalog(this,api,false);}
 void CatalogClick(object s,RoutedEventArgs e){if(!editing||working)return;if(rows.Count>=BomImportLimits.MaxRows){Msg("Full");return;}var picked=DeskDialogs.Catalog(this,api);if(picked==null)return;EndCell();Find.Clear();KindFilter.SelectedIndex=0;var r=DraftPart.Reuse(picked);AddPart(r);Sheet.SelectedItem=r;Sheet.ScrollIntoView(r);RefreshDraftChanged();Msg("Applied");Update();}
 void CancelClick(object s,RoutedEventArgs e){if(!editing||working)return;if(isNew){Dispatch(async()=>{await LoadProjects();Msg("Discarded");});return;}if(doc!=null){editing=false;ReplaceRows(doc.Rows);ToggleDraft(false);Msg("Discarded");}}
 static bool Valid(DraftPart r)=>!string.IsNullOrWhiteSpace(r.Number)&&!string.IsNullOrWhiteSpace(r.Name)&&r.Kind is "구매품" or "제작품"&&(r.Quantity==""||r.Unit.Trim().Length>0&&System.Text.RegularExpressions.Regex.IsMatch(r.Quantity,@"\A[0-9]{1,18}(?:\.[0-9]{1,6})?\z"));
 // New manual drafts must not silently lose an entered unit through the intentionally permissive external CSV import parser.
 static bool RepresentableNewDraftUnit(string value){var unit=value.Trim();return unit.Length<=32&&!unit.Any(char.IsControl);}
 void SaveClick(object s,RoutedEventArgs e){if(!SaveBtn.IsEnabled||!editing||!changed||working)return;EndCell();RefreshDraftChanged();Update();if(!SaveBtn.IsEnabled)return;if(rows.Count<1||rows.Count>BomImportLimits.MaxRows){Msg("Full");return;}if(rows.Any(r=>!Valid(r))){Msg("Invalid");return;}if(isNew&&rows.Any(r=>!RepresentableNewDraftUnit(r.Unit))){Msg("InvalidDraftUnit");return;}var reason=isNew?"":Prompt("Reason","ReasonHint");if(!isNew&&string.IsNullOrWhiteSpace(reason)){Msg("NoReason");return;}DispatchMayWrite(()=>Save(reason??""));}
 async Task Save(string reason){if(savedReceipt!=null)return;string id,family;int revision;if(isNew){var result=await api.Import(newName,DeskFiles.Csv(rows.Select(x=>x.Fields()),false),(n,c)=>DeskDialogs.Collision(this,n,c,keepDraft:true));if(!result.Created||result.Id==null){Msg("DraftNotSaved");return;}id=result.Id;family=id;revision=1;
  }else if(doc!=null){family=doc.Family;revision=doc.Revision+1;id=await api.Commit(doc,rows,reason);}else return;
  await BeginReceiptRead(new(id,family,revision,company?.Account,company?.Scope));
 }
 async Task BeginReceiptRead(SavedReceipt ticket){ClearQuantityIssuePresentation();
  savedReceipt=ticket;displayedReceipt=null;
  // These rows have been persisted. Do not offer another Save while acknowledgement is refreshed.
  loading=true;try{CloseReview();isNew=editing=changed=false;doc=null;selected=null;SetProjectItems([]);Projects.SelectedItem=null;History.ItemsSource=null;rows.Clear();}finally{loading=false;}
  Msg("SavedWaiting");Update();await ReadSavedReceipt();
 }
 async Task ReadSavedReceipt(){
  if(savedReceipt is not {} ticket)return;
  if(company!=null){await VerifyRemoteSessionOnly();if(company.Account!=ticket.Account||company.Scope!=ticket.Scope)throw new DeskAccessException(401);}
  var visible=await api.Projects();
  // Repopulate for an explicit operator choice; never select a fallback on a readback.
  loading=true;try{SetProjectItems(visible);ProjectSearch.Text="";selected=null;Projects.SelectedItem=null;}finally{loading=false;}
  var targets=visible.Where(p=>p.Id==ticket.Id).Take(2).ToArray();
  if(targets.Length>1||(targets.Length==1&&targets[0].Revision!=ticket.Revision)){Msg("SavedWaiting");return;}
  // Projects lists family heads only; the written revision may already be archived.
  DeskSnapshot snapshot;try{snapshot=embedded==null?await api.Snapshot(ticket.Id):await embedded.ReceiptSnapshotFor(ticket.Id,ticket.Family,ticket.Revision);}catch(CurrentProjectIdentityException){Msg("SavedWaiting");return;}
  if(!MatchesRequestedSnapshot(snapshot,ticket.Id)||snapshot.Family!=ticket.Family||snapshot.Revision!=ticket.Revision){Msg("SavedWaiting");return;}
  loading=true;try{var current=targets.SingleOrDefault();selected=current!=null&&CanHighlightCurrent(current)?current:null;Projects.SelectedItem=selected;}finally{loading=false;}
  ShowSnapshot(ticket.Id,snapshot);displayedReceipt=ticket;Msg(ticket.Notice,ticket.Revision);
 }
 void RefreshClick(object s,RoutedEventArgs e){if(blocked)return;if(savedReceipt!=null){Dispatch(ReadSavedReceipt);return;}if(!editing&&displayedReceipt is {} shown&&doc?.Id==shown.Id){Dispatch(()=>BeginReceiptRead(shown));return;}if(editing){if(company!=null)Dispatch(async()=>{await VerifyRemote();if(doc?.Archived!=true)Msg("DraftPending");});else Msg("DraftPending");return;}if(embedded!=null&&doc is {} priorLocal)Dispatch(()=>ReloadLocalDocument(priorLocal));else Dispatch(()=>LoadProjects(doc?.Id??selected?.Id));}
 void SampleClick(object s,RoutedEventArgs e){if(company!=null||editing||working||blocked||offline)return;if(savedReceipt!=null){Msg("SavedWaiting");return;}bool english=UiText.Code=="en";DispatchMayWrite(async()=>{string n=DemoBomLibrary.NameFor(english);bool hadCachedMatch=list.Any(x=>x.Name==n);DeskProject[] visible;if(embedded is {} local){try{visible=await local.SampleProjects(n);}catch(SourceIntegrityException){Msg("SampleNameIntegrityInvalid");return;}}else visible=await api.Projects();if(visible==null||visible.Any(x=>x==null||x.Name==null||string.IsNullOrWhiteSpace(x.Id))){Msg("SampleListInvalid");return;}var matches=visible.Where(x=>x.Name==n).ToArray();if(matches.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()!=matches.Length){Msg("SampleListInvalid");return;}if(matches.Length>0){string? id=matches.Length==1?matches[0].Id:DeskDialogs.ChooseSample(this,matches);if(id!=null){if(embedded!=null){var target=matches.SingleOrDefault(x=>x.Id==id);if(target==null){Msg("SampleListInvalid");return;}try{await LoadSampleCurrent(target,n);}catch(CurrentProjectIdentityException){Msg("SampleListChanged");}}else await LoadProjects(id);}return;}if(hadCachedMatch){Msg("SampleListChanged");return;}ImportOutcome r;try{r=await api.Import(n,DemoBomLibrary.CsvFor(english),(name,c)=>DeskDialogs.Collision(this,name,c));}catch(CurrentProjectIdentityException)when(embedded!=null){Msg("ImportNotOpened");return;}if(r.Id==null)return;if(r.Created){await BeginReceiptRead(new(r.Id,r.Id,1,null,null,"NewCreated"));return;}if(embedded!=null)await OpenVerifiedLocalImport(r,false);else await LoadProjects(r.Id);});}
 void ImportClick(object s,RoutedEventArgs e){if(editing||working)return;string? path;if(QaFile!=null)path=QaFile(false);else{var pick=new OpenFileDialog{Title=UiText.Get("PickFile"),Filter=UiText.Get("FileFilter"),Multiselect=false};path=pick.ShowDialog(this)==true?pick.FileName:null;}if(path==null)return;
 string? n=Prompt("NamePrompt",Path.GetFileNameWithoutExtension(path));if(string.IsNullOrWhiteSpace(n))return;DispatchMayWrite(async()=>{string text;try{text=await BomFileIntake.ReadAsync(new FileInfo(path));}catch(InvalidDataException ex)when(BomFileIntake.TryNotice(ex,out var key)){Msg(key);return;}catch(Exception ex)when(ex is IOException or FormatException or UnauthorizedAccessException){Msg("ImportFail");return;}ImportOutcome r;try{r=await api.Import(n.Trim(),text,(name,c)=>DeskDialogs.Collision(this,name,c));}catch(CurrentProjectIdentityException)when(embedded!=null){Msg("ImportNotOpened");return;}if(r.Id==null){Msg(r.Cancelled?"ImportCancelled":"ImportFail");return;}
  if(r.Created){await BeginReceiptRead(new(r.Id,r.Id,1,company?.Account,company?.Scope,"NewCreated"));return;}
  if(embedded!=null)await OpenVerifiedLocalImport(r,true);else await OpenChosenImport(r.Id);});}
 static bool MatchesRequestedSnapshot(DeskSnapshot? value,string id)=>value!=null&&value.Id==id&&value.Rows!=null&&value.History!=null&&
  !value.Rows.Any(r=>r==null)&&!value.History.Any(h=>h==null)&&value.History.Count(h=>h.Id==id)==1&&
  value.History.Any(h=>h.Id==id&&h.Revision==value.Revision);
 // A collision may refer to an older revision absent from the latest-only Projects list.
 async Task OpenChosenImport(string id){
  if(company!=null)await VerifyRemoteSessionOnly();
  var snapshot=embedded==null?await api.Snapshot(id):await embedded.ExactNavigationSnapshotFor(id);
  if(!MatchesRequestedSnapshot(snapshot,id)){
   Msg("ImportNotOpened");return;
  }
  var visible=await api.Projects();
  RequireLocalPublication(id,snapshot);var familyIds=VerifiedFamilyIds(snapshot);
  var familyHeads=visible.Where(p=>familyIds.Contains(p.Id)&&CanHighlightCurrent(p)).Take(2).ToArray();
  loading=true;try{SetProjectItems(visible);ProjectSearch.Text="";selected=familyHeads.Length==1?familyHeads[0]:null;Projects.SelectedItem=selected;}finally{loading=false;}
  ShowSnapshot(id,snapshot);Msg("ImportOpenedExisting");
 }
 void ExportClick(object s,RoutedEventArgs e){if(doc==null||working||editing){Msg("CopyRaw");return;}var shown=doc;string? path;if(QaFile!=null)path=QaFile(true);else{var p=new SaveFileDialog{Title=UiText.Get("SaveFile"),Filter=UiText.Get("ExcelKind"),FileName="BOM-R"+doc.Revision+".xlsx",AddExtension=true,OverwritePrompt=true};path=p.ShowDialog(this)==true?p.FileName:null;}if(path==null)return;bool english=UiText.Code=="en";Dispatch(async()=>{if(company!=null)await VerifyRemote();if(embedded!=null){try{await ReadVerifiedLocalOutput(shown);if(doc==null||!MatchesVisibleOutput(shown,doc)||editing||blocked||offline)throw new OutputSelectionChangedException();}catch(SourceIntegrityException){Msg("ExportSourceIntegrityInvalid");return;}catch(OutputSelectionChangedException){Msg("OutputSourceChanged");return;}}var values=(embedded!=null?shown:doc!).Rows.Select(x=>x.Fields()).ToArray();try{await Task.Run(()=>DeskFiles.ExportLocalized(path,Path.GetExtension(path).Equals(".xlsx",StringComparison.OrdinalIgnoreCase),values,english));Msg("Exported",values.Length);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidDataException){Msg("ExportFail");}});}
 void CompareClick(object s,RoutedEventArgs e){if(doc==null||working||editing||blocked||offline)return;var selectedDoc=doc;var before=PreviousRevision(selectedDoc);if(before==null){Msg("PickCompare");return;}Dispatch(async()=>{var old=await ReadComparisonBase(selectedDoc,before);if(old==null||doc?.Id!=selectedDoc.Id||blocked||offline||editing)return;var changes=DeskFiles.Compare(old,selectedDoc);comparedDocId=selectedDoc.Id;comparedChangeCount=changes.Count(v=>v.Kind!=Difference.Unchanged);comparedBeforeRevision=old.Revision;comparedAfterRevision=selectedDoc.Revision;UpdateMetrics();PublishComparisonCompletion(comparedChangeCount,(old.Revision,selectedDoc.Revision));DeskDialogs.Compare(this,changes,$"R{old.Revision} → R{selectedDoc.Revision}",old,selectedDoc);});}
 async Task<Row[]?> ReadLocalComparisonFile(string path){try{return await BomDifference.FromFile(path,default);}catch(InvalidDataException ex){Msg(BomFileIntake.ComparisonNotice(ex),Path.GetFileName(path));return null;}}
 void FileCompareClick(object s,RoutedEventArgs e){if(working)return;string? Select(string k){var p=new OpenFileDialog{Title=UiText.Get(k),Filter=UiText.Get("FileFilter")};return p.ShowDialog(this)==true?p.FileName:null;}var l=Select("Before");if(l==null)return;var r=Select("After");if(r==null)return;Dispatch(async()=>{var a=await ReadLocalComparisonFile(l);if(a==null)return;var b=await ReadLocalComparisonFile(r);if(b==null)return;var changes=BomDifference.Compare(a,b);PublishComparisonCompletion(changes.Count(v=>v.Kind!=Difference.Unchanged));DeskDialogs.Compare(this,changes,Path.GetFileName(l)+" → "+Path.GetFileName(r));});}
 void LinkedClick(object s,RoutedEventArgs e){if(company!=null||editing||working||doc==null||Sheet.SelectedItems.Count!=1||Sheet.SelectedItem is not DraftPart r||r.Id=="")return;if(embedded!=null){var current=doc;Dispatch(async()=>{if(await EmbeddedPanels.Notes(this,embedded,current,r.Id)){var reloaded=await embedded.ReloadSnapshotFor(current);ShowSnapshot(current.Id,reloaded);}});return;}var w=new MainWindow{Owner=this};w.BomFocus(doc.Id,r.Id);w.Show();}
 void BackupClick(object s,RoutedEventArgs e){if(embedded!=null){if(!working)EmbeddedPanels.Backup(this,embedded.Database);return;}MessageBox.Show(this,UiText.Get("BackupText"),"BOMDesk",MessageBoxButton.OK,MessageBoxImage.Information);}
 void OpenCompanyMode(object s,RoutedEventArgs e){if(embedded==null||working||editing)return;var login=CompanyLogin.Open();if(login!=null)new BomDeskWindow(login.Value.Api,login.Value.Session).Show();}
 void OpenLocalMode(object s,RoutedEventArgs e){if(company==null||working||editing)return;if(MessageBox.Show(this,UiText.Get("ChooseLocalSeparate"),"BOMDesk",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;Dispatch(async()=>{try{var db=await Task.Run(()=>new EmbeddedDatabase(EmbeddedPaths.Preferred()));new BomDeskWindow(db).Show();}catch(Exception ex)when(ex is IOException or InvalidOperationException or UnauthorizedAccessException or ArgumentException){Msg("LocalStorageError");}});}

}




 // Presentation only: never replace the repository's DeskProject objects or their equality.
 internal sealed record ProjectIdentityHints(HashSet<string> DuplicateNames,HashSet<string> AmbiguousIds,bool ExactIdSearch=false){
  internal static ProjectIdentityHints Empty=>new(new(StringComparer.Ordinal),new(StringComparer.Ordinal));
  internal static ProjectIdentityHints From(DeskProject[] projects){
   var valid=projects.Where(p=>p!=null&&p.Name!=null&&!string.IsNullOrWhiteSpace(p.Id)).ToArray();
   var names=valid.GroupBy(p=>p.Name,StringComparer.Ordinal).Where(g=>g.Select(p=>p.Id).Distinct(StringComparer.Ordinal).Skip(1).Any()).SelectMany(g=>g).Select(p=>p.Id).ToHashSet(StringComparer.Ordinal);
   var ambiguous=valid.GroupBy(p=>(p.Name,p.Revision,p.RowCount)).Where(g=>g.Select(p=>p.Id).Distinct(StringComparer.Ordinal).Skip(1).Any()).SelectMany(g=>g).Select(p=>p.Id).ToHashSet(StringComparer.Ordinal);
   return new(names,ambiguous);
  }
 }
 public sealed class ProjectIdentityConverter:IMultiValueConverter{
  public object Convert(object[] values,Type targetType,object parameter,System.Globalization.CultureInfo culture){
   var project=values[0] as DeskProject;var hints=values[1] as ProjectIdentityHints;var mode=parameter as string;
   bool show=project!=null&&hints!=null&&(hints.ExactIdSearch||hints.AmbiguousIds.Contains(project.Id));
   if(mode=="IdentityVisibility")return show?Visibility.Visible:Visibility.Collapsed;
   if(mode=="OriginalVisibility")return show?Visibility.Collapsed:Visibility.Visible;
   if(mode=="FullTitleVisibility")return project?.Name is {} title&&(title.Length>40||CompactTextPreview.Fold(title)!=title)?Visibility.Visible:Visibility.Collapsed;
   if(project==null)return "";
   if(mode=="IdText")return UiText.Get("CollisionId")+": "+project.Id;
   if(mode=="PreviewText")return CompactTextPreview.Fold(project.Name);
   var name=project.Name??"";
   if(show||hints?.DuplicateNames.Contains(project.Id)==true)name+=$" · R{project.Revision} · {project.RowCount}";
   return show?name+" · "+UiText.Get("CollisionId")+": "+project.Id:name;
  }
  public object[] ConvertBack(object value,Type[] targetTypes,object parameter,System.Globalization.CultureInfo culture)=>throw new NotSupportedException();
 }
