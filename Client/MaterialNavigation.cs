using System.Net.Http;using System.Windows;using CertDesk.Integration;
namespace CertDesk.Integration.Client;
internal sealed class MaterialNavigation{
 MaterialOwner? selected;object? selectionStamp;internal MaterialPanel? Current{get;private set;}
 internal void Select(MaterialOwner? row,object? stamp=null){if(selected==row&&Equals(selectionStamp,stamp))return;selected=row;selectionStamp=stamp;var old=Current;Current=null;old?.Close();}
 internal MaterialPanel? Show(Window owner,HttpClient session,MaterialOwner row){if(row!=selected)return null;if(Current!=null){Current.Activate();return Current;}var panel=new MaterialPanel(session,row){Owner=owner};Current=panel;panel.Closed+=(_,_)=>{if(ReferenceEquals(Current,panel))Current=null;};panel.Show();return panel;}}
