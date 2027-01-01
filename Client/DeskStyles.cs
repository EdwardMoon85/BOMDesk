using System.Windows;using System.Windows.Controls;using System.Windows.Data;namespace CertDesk.Client;internal static class DeskStyles{internal static Style CellText(string path){var s=new Style(typeof(TextBlock));s.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(8,0,8,0)));s.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center));s.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));s.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding(path)));if(path=="Quantity")s.Setters.Add(new Setter(TextBlock.TextAlignmentProperty,TextAlignment.Right));return s;}
 // Identity text can exceed the visible dialog. Preserve it and bound only its scrollable viewport.
 internal static ScrollViewer BoundedIdentityHeader(TextBlock identity){
  var scroll=new ScrollViewer{Content=identity,MaxHeight=48,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=true};
  System.Windows.Automation.AutomationProperties.SetName(scroll,UiText.Get("Detail"));return scroll;
 }
}