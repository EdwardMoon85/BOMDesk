using System.Windows;using System.Windows.Controls;
namespace CertDesk.Client;
// No endpoint, current project, row selection, permission source or write command enters this button.
public sealed class LocalBomCompareButton:Button {
 readonly Func<DiffWindow> create;
 public LocalBomCompareButton():this(()=>new DiffWindow()){}
 internal LocalBomCompareButton(Func<DiffWindow> windowFactory){create=windowFactory;Content=global::CertDesk.Client.UiText.Get("Linked.110");ToolTip=global::CertDesk.Client.UiText.Get("Linked.103");System.Windows.Automation.AutomationProperties.SetName(this,"로컬 BOM 파일 비교 (읽기 전용)");Click+=(_,_)=>{if(Window.GetWindow(this) is Window owner)Open(owner);};}
 void Open(Window owner){var existing=owner.OwnedWindows.OfType<DiffWindow>().FirstOrDefault();if(existing!=null){if(existing.WindowState==WindowState.Minimized)existing.WindowState=WindowState.Normal;existing.Activate();return;}var w=create();w.Owner=owner;w.WindowStartupLocation=WindowStartupLocation.CenterOwner;w.Show();}
}