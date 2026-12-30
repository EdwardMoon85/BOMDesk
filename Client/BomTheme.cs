using System.IO;using System.Text.Json;using System.Windows;using System.Windows.Controls;using System.Windows.Media;
namespace CertDesk.Client;
internal static class BomTheme{
 static readonly Dictionary<string,string[]> Roles=Load();static Dictionary<string,string[]> Load(){using var s=typeof(BomTheme).Assembly.GetManifestResourceStream("BOMDesk.Themes.json")!;return JsonSerializer.Deserialize<Dictionary<string,string[]>>(s)!;}
 internal static string Current{get;private set;}="dark";static string Filename()=>Path.Combine(UiText.SettingsDirectory(),"theme-v1.json");
 internal static void Init(){string v="dark";try{var f=Filename();if(File.Exists(f)&&new FileInfo(f).Length<1024){using var j=JsonDocument.Parse(File.ReadAllBytes(f));if(j.RootElement.ValueKind==JsonValueKind.Object&&j.RootElement.TryGetProperty("theme",out var saved)&&saved.ValueKind==JsonValueKind.String&&saved.GetString() is ("light" or "dark"))v=saved.GetString()!;}}catch(Exception e)when(e is IOException or JsonException or KeyNotFoundException or UnauthorizedAccessException){}Apply(v,false);}
 internal static bool Apply(string theme,bool save){if(theme is not ("light" or "dark"))return false;Current=theme;var app=Application.Current;if(app!=null){foreach(var (k,v) in Roles){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(v[theme=="dark"?1:0]));b.Freeze();app.Resources["tone."+k]=b;}
  foreach(var (key,role) in new(object,string)[]{(SystemColors.WindowBrushKey,"Surface"),(SystemColors.WindowTextBrushKey,"Ink"),(SystemColors.ControlBrushKey,"Base"),(SystemColors.ControlTextBrushKey,"Ink"),(SystemColors.HighlightBrushKey,"Selection"),(SystemColors.HighlightTextBrushKey,"Ink"),(SystemColors.InactiveSelectionHighlightBrushKey,"Selection"),(SystemColors.InactiveSelectionHighlightTextBrushKey,"Ink"),(SystemColors.GrayTextBrushKey,"DisabledInk"),(SystemColors.MenuBrushKey,"Surface"),(SystemColors.MenuTextBrushKey,"Ink"),(SystemColors.ControlLightBrushKey,"Base"),(SystemColors.ControlDarkBrushKey,"Line")})app.Resources[key]=app.Resources["tone."+role];}
 if(!save)return true;try{var f=Filename();var d=Path.GetDirectoryName(f)!;Directory.CreateDirectory(d);var tmp=Path.Combine(d,"theme-"+Guid.NewGuid().ToString("N")+".tmp");try{File.WriteAllText(tmp,JsonSerializer.Serialize(new{theme}));File.Move(tmp,f,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}return true;}catch(Exception e)when(e is IOException or UnauthorizedAccessException){return false;}}
 internal static void Surface(Window w){w.SetResourceReference(Control.BackgroundProperty,"tone.Surface");w.SetResourceReference(Control.ForegroundProperty,"tone.Ink");if(w.Owner is BomDeskWindow b){
 foreach(var type in new[]{typeof(Button),typeof(System.Windows.Controls.Primitives.ScrollBar),typeof(TextBox),typeof(ComboBox),typeof(System.Windows.Controls.Primitives.DataGridColumnHeader),typeof(DataGridCell),typeof(ListBox)}){if(b.TryFindResource(type) is Style st)w.Resources[type]=st;}
 }}

}

