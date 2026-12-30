using System.Net.Http;
using System.Windows;
namespace CertDesk.Integration.Client;
// UI evidence of selection, not a security token. Only the server can authorize a request.
internal readonly record struct ReviewSubject(string Project,string Part,string Number,string Maker,string Model,long Version){
 internal MaterialOwner Material()=>new(Project,Part,Number,Maker,Model);
}
internal readonly record struct ReviewTicket(ReviewSelectionSession Session,long Epoch);
internal sealed class ReviewSelectionSession(string project) {
 long epoch;bool mayEdit;internal ReviewSubject? Current{get;private set;}
 internal ReviewTicket Ticket=>new(this,epoch);
 internal void Observe(ReviewItem? item,bool editable){
     ReviewSubject? next=item==null?null:new(project,item.Id,item.Number,item.Vendor,item.Model,item.Version);
     bool nextEdit=editable&&next.HasValue;
     if(Current==next&&mayEdit==nextEdit)return;
     Current=next;mayEdit=nextEdit;++epoch;
 }
 internal bool CanStart(bool write)=>Current.HasValue&&(!write||mayEdit);
 internal bool IsCurrent(ReviewTicket ticket)=>ticket==Ticket&&Current.HasValue;
}
// Only UI ownership: this object does not grant any project or write privilege.
internal sealed class ReviewNavigation {
 string? selected;HttpClient? sessionOwner; readonly List<(string? Initial,ReviewPanel Pane)> open=new();
 internal void Select(string? project) {
   if(string.Equals(selected,project,StringComparison.Ordinal)) return;
   selected=project;sessionOwner=null;ClearPanes();
 }
 void ClearPanes(){
   var previous=open.Select(x=>x.Pane).ToArray();open.Clear();
   foreach(var pane in previous) pane.CloseForContext();
 }
 internal ReviewPanel? Show(Window owner,HttpClient session,string project,string? row,string? projectName=null,long? minimumRowVersion=null) {
   if(!string.Equals(selected,project,StringComparison.Ordinal))return null;
   if(sessionOwner!=null&&!ReferenceEquals(sessionOwner,session))ClearPanes();
   sessionOwner=session;
   // A review window is navigable. Its creation key is not its current part.
   // Keep other panes and drafts intact; never activate B when the caller asked for A.
   var current=row==null
       ?open.LastOrDefault(x=>x.Initial==null).Pane
       :open.LastOrDefault(x=>x.Pane.Selected?.Id==row).Pane
          ??open.LastOrDefault(x=>x.Pane.IsBlockedEntry(row)).Pane
          ??open.LastOrDefault(x=>x.Initial==row&&!x.Pane.InitialNavigationReadFinished).Pane;
   if(current!=null){current.ExpectEntryVersion(row,minimumRowVersion);current.Activate();return current;}
   var win=new ReviewPanel(session,project,row,projectName){Owner=owner};
   win.ExpectEntryVersion(row,minimumRowVersion);open.Add((row,win));
   win.Closed+=(_,_)=>open.RemoveAll(x=>ReferenceEquals(x.Pane,win));
   try {win.Show();return win;}catch{open.RemoveAll(x=>ReferenceEquals(x.Pane,win));throw;}
 }
}
