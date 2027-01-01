using System.IO;using System.Windows;using System.Windows.Controls;using System.Windows.Data;using System.Windows.Media;using Microsoft.Win32;
namespace CertDesk.Client;
internal static class DeskDialogs{
 static Window Shell(Window owner,string key,double w,double h){var window=new Window{Owner=owner,Title="BOMDesk · "+UiText.Get(key),Width=w,Height=h,MinWidth=Math.Min(w,430),MinHeight=Math.Min(h,210),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brushes.White,FontFamily=new FontFamily("Segoe UI, Malgun Gothic"),FontSize=13};BomTheme.Surface(window);return window;}
 static Button Btn(string key)=>new(){Content=UiText.Get(key),Padding=new Thickness(13,5,13,5),Margin=new Thickness(3),MinHeight=31};
 static TextBlock Label(string s)=>new(){Text=s,Margin=new Thickness(2,4,2,8),TextWrapping=TextWrapping.Wrap};
 internal static string? Prompt(Window owner,string key,string hint){var w=Shell(owner,key,472,225);var b=new StackPanel{Margin=new Thickness(17)};b.Children.Add(Label(UiText.Get(key)));bool keyHint=hint=="ReasonHint";var box=new TextBox{Text=keyHint?"":hint,MaxLength=key=="Reason"?160:120,Padding=new Thickness(6),MinHeight=32};b.Children.Add(box);if(keyHint)b.Children.Add(Label(UiText.Get(hint)));var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};var ok=Btn("Ok");ok.IsDefault=true;ok.Click+=(_,_)=>{if(box.Text.Trim().Length>0)w.DialogResult=true;};var no=Btn("Back");no.IsCancel=true;buttons.Children.Add(no);buttons.Children.Add(ok);b.Children.Add(buttons);w.Content=b;w.Loaded+=(_,_)=>{box.Focus();box.SelectAll();};return w.ShowDialog()==true?box.Text.Trim():null;}
 internal static ImportDecision? Collision(Window owner,string name,ImportCollision c,bool keepDraft=false){
  var w=Shell(owner,"CollisionTitle",505,380);w.MinHeight=340;
  var p=new DockPanel{Margin=new Thickness(14)};
  var label=Label(UiText.Get(keepDraft?"DuplicateDraftHint":"CollisionChooseExisting"));DockPanel.SetDock(label,Dock.Top);p.Children.Add(label);
  if(c.More){var more=Label(UiText.Get("CollisionMore"));DockPanel.SetDock(more,Dock.Top);p.Children.Add(more);}
  var list=CollisionList(c,keepDraft);
  var footer=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(footer,Dock.Bottom);p.Children.Add(footer);
  ImportDecision? decision=null;var open=Btn("Open");open.IsEnabled=!keepDraft&&list.SelectedItem is ExistingBom;
  list.SelectionChanged+=(_,_)=>open.IsEnabled=!keepDraft&&list.SelectedItem is ExistingBom;
  open.Click+=(_,_)=>{if(!keepDraft&&list.SelectedItem is ExistingBom b){decision=new(b.Id,null);w.DialogResult=true;}};
  var other=Btn("NewName");other.Click+=(_,_)=>{string? n=Prompt(w,"NamePrompt",name);if(n!=null&&n!=name){decision=new(null,n);w.DialogResult=true;}};
  var close=Btn("Back");close.IsCancel=true;if(!keepDraft)footer.Children.Add(open);footer.Children.Add(other);footer.Children.Add(close);p.Children.Add(list);w.Content=p;w.ShowDialog();return decision;
 }
 // Existing identity metadata is shown independently; no inferred family or revision.
 static ListBox CollisionList(ImportCollision c,bool keepDraft){
  var list=new ListBox{ItemsSource=c.Projects,HorizontalContentAlignment=HorizontalAlignment.Stretch,SelectedIndex=!keepDraft&&!c.More&&c.Projects.Length==1?0:-1};
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.PaddingProperty,new Thickness(6,4,4,4));border.SetValue(Border.BorderThicknessProperty,new Thickness(0,0,0,1));border.SetResourceReference(Border.BorderBrushProperty,"tone.Line");
  var fields=new FrameworkElementFactory(typeof(StackPanel));border.AppendChild(fields);
  fields.AppendChild(CatalogField("Name","CollisionName",null,true));
  fields.AppendChild(CatalogField("Created","CollisionCreated"));
  fields.AppendChild(CatalogField("Id","CollisionId"));
  list.ItemTemplate=new DataTemplate{VisualTree=border};return list;
 }
 // The sample cache already contains latest visible family heads; choose one exact current ID without importing.
 internal static string? ChooseSample(Window owner,DeskProject[] matches){
  var w=Shell(owner,"CollisionTitle",505,380);w.MinHeight=340;
  var p=new DockPanel{Margin=new Thickness(14)};
  var hint=Label(UiText.Get("SampleChooseExisting"));DockPanel.SetDock(hint,Dock.Top);p.Children.Add(hint);
  var list=new ListBox{ItemsSource=matches,HorizontalContentAlignment=HorizontalAlignment.Stretch,SelectedIndex=-1};
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.PaddingProperty,new Thickness(6,4,4,4));border.SetValue(Border.BorderThicknessProperty,new Thickness(0,0,0,1));border.SetResourceReference(Border.BorderBrushProperty,"tone.Line");
  var fields=new FrameworkElementFactory(typeof(StackPanel));border.AppendChild(fields);
  fields.AppendChild(CatalogField("Name","CollisionName",null,true));
  var meta=new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.UniformGrid));meta.SetValue(System.Windows.Controls.Primitives.UniformGrid.ColumnsProperty,2);
  meta.AppendChild(CatalogField("Revision","CollisionBomRevision"));meta.AppendChild(CatalogField("RowCount","CollisionRowCount"));fields.AppendChild(meta);
  fields.AppendChild(CatalogField("Id","CollisionId"));list.ItemTemplate=new DataTemplate{VisualTree=border};
  var footer=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(footer,Dock.Bottom);p.Children.Add(footer);
  string? selected=null;var open=Btn("Open");open.IsEnabled=false;
  list.SelectionChanged+=(_,_)=>open.IsEnabled=list.SelectedItem is DeskProject;
  open.Click+=(_,_)=>{if(list.SelectedItem is DeskProject item){selected=item.Id;w.DialogResult=true;}};
  var close=Btn("Back");close.IsCancel=true;footer.Children.Add(open);footer.Children.Add(close);
  p.Children.Add(list);w.Content=p;return w.ShowDialog()==true?selected:null;
 }
 // Keep the seven values independently identifiable; the selected item is still the original CatalogRow.
 sealed class CatalogFieldDisplay(string key,bool tooltip=false,bool singleLine=false):IValueConverter{
  public object Convert(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture){
   string raw=value?.ToString()??"";
   string shown=key=="Kind"?raw switch{"구매품"=>UiText.Get("Bought"),"제작품"=>UiText.Get("Made"),_=>raw}:raw;
   // Only the compact visual preview folds hard line breaks. Accessibility and full tooltip retain original text.
   if(singleLine)shown=shown.Replace("\r\n"," ↵ ").Replace("\r"," ↵ ").Replace("\n"," ↵ ").Replace("\u0085"," ↵ ").Replace("\u2028"," ↵ ").Replace("\u2029"," ↵ ").Replace("\v"," ↵ ").Replace("\f"," ↵ ");
   string text=UiText.Get(key)+": "+shown;
   if(!tooltip)return text;
   var detail=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap};
   detail.SetResourceReference(TextBlock.ForegroundProperty,"tone.Ink");
   var scroll=new ScrollViewer{Content=detail,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxWidth=520,MaxHeight=250};
   var tip=new ToolTip{Content=scroll,MaxWidth=560,MaxHeight=300,Padding=new Thickness(8),FontFamily=new FontFamily("Segoe UI, Malgun Gothic"),FontSize=13};
   tip.SetResourceReference(Control.BackgroundProperty,"tone.Surface");tip.SetResourceReference(Control.ForegroundProperty,"tone.Ink");tip.SetResourceReference(Control.BorderBrushProperty,"tone.Line");
   return tip;
  }
  public object ConvertBack(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>Binding.DoNothing;
 }
 static FrameworkElementFactory CatalogField(string property,string key,double? width=null,bool primary=false){
  var field=new FrameworkElementFactory(typeof(TextBlock));field.SetValue(FrameworkElement.MarginProperty,new Thickness(2,1,8,1));field.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
  if(width is double w)field.SetValue(FrameworkElement.WidthProperty,w);
  if(primary)field.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
  field.SetBinding(TextBlock.TextProperty,new Binding(property){Mode=BindingMode.OneWay,Converter=new CatalogFieldDisplay(key,singleLine:true)});
  field.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty,new Binding(property){Mode=BindingMode.OneWay,Converter=new CatalogFieldDisplay(key)});
  field.SetBinding(FrameworkElement.ToolTipProperty,new Binding(property){Mode=BindingMode.OneWay,Converter=new CatalogFieldDisplay(key,true)});
  return field;
 }
 static ListBox CatalogList(){
  var list=new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch};ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
  var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.PaddingProperty,new Thickness(6,4,4,4));border.SetValue(Border.BorderThicknessProperty,new Thickness(0,0,0,1));border.SetResourceReference(Border.BorderBrushProperty,"tone.Line");
  var rows=new FrameworkElementFactory(typeof(StackPanel));border.AppendChild(rows);
  var title=new FrameworkElementFactory(typeof(DockPanel));title.AppendChild(CatalogField("Number","RowNo",138,true));title.AppendChild(CatalogField("Name","Name",null,true));rows.AppendChild(title);
  var identity=new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.UniformGrid));identity.SetValue(System.Windows.Controls.Primitives.UniformGrid.ColumnsProperty,3);identity.AppendChild(CatalogField("Vendor","Maker"));identity.AppendChild(CatalogField("Model","Model"));identity.AppendChild(CatalogField("Revision","Rev"));rows.AppendChild(identity);
  var drawing=new FrameworkElementFactory(typeof(DockPanel));drawing.AppendChild(CatalogField("Kind","Kind",138));drawing.AppendChild(CatalogField("Drawing","Drawing"));rows.AppendChild(drawing);
  list.ItemTemplate=new DataTemplate{VisualTree=border};return list;
 }
 internal static CatalogRow? Catalog(Window owner,IDeskRepository service,bool canUse=true,string initial=""){var w=Shell(owner,canUse?"CatalogTitle":"BrowseCatalog",740,470);w.MinHeight=340;var p=new DockPanel{Margin=new Thickness(15)};var intro=Label(UiText.Get(canUse?"CatalogHint":"BrowseHint"));DockPanel.SetDock(intro,Dock.Top);p.Children.Add(intro);var top=new DockPanel{Margin=new Thickness(0,2,0,8)};DockPanel.SetDock(top,Dock.Top);p.Children.Add(top);var find=Btn("Find");DockPanel.SetDock(find,Dock.Right);top.Children.Add(find);var text=new TextBox{Padding=new Thickness(5),MaxLength=120};top.Children.Add(text);var list=CatalogList();CatalogRow? selected=null;var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(footer,Dock.Bottom);p.Children.Add(footer);var use=Btn("Use");use.Visibility=canUse?Visibility.Visible:Visibility.Collapsed;use.IsEnabled=false;var close=Btn("Back");close.IsCancel=true;footer.Children.Add(close);footer.Children.Add(use);p.Children.Add(list);w.Content=p;int ticket=0;async Task Search(){var q=text.Text.Trim();if(q=="")return;int my=++ticket;try{var result=await service.Catalog(q);if(w.IsVisible&&my==ticket){list.ItemsSource=result;intro.Text=UiText.Get(result.Length==0?"NoMatches":canUse?"CatalogHint":"BrowseHint");}}catch(SourceIntegrityException){if(w.IsVisible&&my==ticket){list.ItemsSource=null;list.SelectedItem=null;selected=null;use.IsEnabled=false;intro.Text=UiText.Get("CatalogSourceIntegrityInvalid");}}catch{if(w.IsVisible&&my==ticket)intro.Text=UiText.Get("ServerFail");}}find.Click+=async(_,_)=>await Search();text.TextChanged+=(_,_)=>{ticket++;list.ItemsSource=null;};text.KeyDown+=async(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)await Search();};list.SelectionChanged+=(_,_)=>use.IsEnabled=list.SelectedItem!=null;use.Click+=(_,_)=>{selected=list.SelectedItem as CatalogRow;if(selected!=null)w.DialogResult=true;};w.Loaded+=async(_,_)=>{text.Focus();if(initial!=""){text.Text=initial;await Search();}};w.ShowDialog();return selected;}
 internal static void Compare(Window owner,Change[] changes,string pair,DeskSnapshot? before=null,DeskSnapshot? after=null)=>RevisionComparisonWindow.Show(owner,changes,pair,before,after);
}