using System.Collections.ObjectModel;using System.Collections.Specialized;using System.ComponentModel;
namespace CertDesk.Client;
// One Reset notification on a snapshot swap. Individual edits retain collection notifications.
internal sealed class DraftRows:ObservableCollection<DraftPart>{
 internal void Replace(IReadOnlyList<DraftPart> values){CheckReentrancy();Items.Clear();foreach(var v in values)Items.Add(v);OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));}
}
