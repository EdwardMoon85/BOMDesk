using System.Globalization;using System.IO;using System.Reflection;using System.Text.Json;using System.Windows;
namespace CertDesk.Client;
internal static class UiText{
 static readonly Dictionary<string,string[]> Values=Load();static Dictionary<string,string[]> Load(){using var s=typeof(UiText).Assembly.GetManifestResourceStream("BOMDesk.Strings.json")??throw new InvalidOperationException("BOMDesk string resources missing");return JsonSerializer.Deserialize<Dictionary<string,string[]>>(s)!;}
 internal const string DefaultLanguage="en";
 internal static string Code{get;private set;}=DefaultLanguage;internal static string Get(string k)=>Values.TryGetValue(k,out var v)?v[Code=="en"?1:0]:k;
 internal static string F(string k,params object[] args)=>string.Format(CultureInfo.CurrentCulture,Get(k),args);
 internal static string SettingsDirectory(){string? qa=Environment.GetEnvironmentVariable("BOMDESK_REVIEW_SETTINGS");string root=String.IsNullOrEmpty(qa)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BOMDesk"):Path.GetFullPath(qa);if(root.StartsWith(@"\\")||((Directory.Exists(root))&&(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0))throw new IOException();return root;}
 static string FileName()=>Path.Combine(SettingsDirectory(),"language-v1.json");
 internal static void Init(){string code=DefaultLanguage;try{string file=FileName();if(File.Exists(file)&&new FileInfo(file).Length<1024){using var d=JsonDocument.Parse(File.ReadAllBytes(file));if(d.RootElement.ValueKind==JsonValueKind.Object&&d.RootElement.TryGetProperty("language",out var selected)&&selected.ValueKind==JsonValueKind.String){string? v=selected.GetString();if(v is "ko" or "en")code=v;}}}catch(Exception e)when(e is IOException or JsonException or UnauthorizedAccessException or KeyNotFoundException){}Apply(code,false);}
 internal static bool Apply(string code,bool save){if(code!="ko"&&code!="en")return false;Code=code;if(Application.Current!=null)foreach(var key in Values.Keys)Application.Current.Resources["ui."+key]=Get(key);
 if(!save)return true;try{string f=FileName(),d=Path.GetDirectoryName(f)!;Directory.CreateDirectory(d);string tmp=Path.Combine(d,"lang-"+Guid.NewGuid().ToString("N")+".tmp");try{File.WriteAllText(tmp,JsonSerializer.Serialize(new{language=code}));File.Move(tmp,f,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}return true;}catch(Exception e)when(e is IOException or UnauthorizedAccessException){return false;}}
}
