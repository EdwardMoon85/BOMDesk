using System.IO;using System.Net.Http;using System.Security.Cryptography;using System.Windows;using System.Windows.Controls;using Microsoft.Win32;
namespace CertDesk.Client;
public partial class CompanyLoginWindow:Window{
 string? certificatePath;bool busy,error;string noticeKey="LoginReady";internal (HttpClient Api,DeskSession Session)? Connection{get;private set;}internal Task Last{get;private set;}=Task.CompletedTask;
 public CompanyLoginWindow(){UiText.EnsureInitializedForSession();BomTheme.EnsureInitializedForSession();InitializeComponent();Refresh();Loaded+=(_,_)=>AddressBox.Focus();Closing+=(_,e)=>{if(busy)e.Cancel=true;else KeyBox.Clear();};}
 void Highlight(Button b,bool active){b.SetResourceReference(Control.BackgroundProperty,active?"tone.Accent":"tone.Header");b.SetResourceReference(Control.ForegroundProperty,active?"tone.AccentInk":"tone.Ink");b.SetResourceReference(Control.BorderBrushProperty,active?"tone.AccentBorder":"tone.Line");}
 void Refresh(){Highlight(KoreanBtn,UiText.Code=="ko");Highlight(EnglishBtn,UiText.Code=="en");Highlight(LightBtn,BomTheme.Current=="light");Highlight(DarkBtn,BomTheme.Current=="dark");CertValue.Text=certificatePath==null?UiText.Get("LoginSystemTrust"):Path.GetFileName(certificatePath);ClearBtn.IsEnabled=!busy&&certificatePath!=null;Notice.Text=UiText.Get(noticeKey);NoticePanel.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty,error?"tone.DangerBg":"tone.Status");Notice.SetResourceReference(TextBlock.ForegroundProperty,error?"tone.DangerInk":"tone.Muted");Title="BOMDesk · "+UiText.Get("CompanyConnect");}
 void SetNotice(string id,bool bad=false){noticeKey=id;error=bad;Refresh();}
 // A successful matching retry clears only this login window's corresponding preference failure.
 void PreferenceSaveNotice(bool saved,string failedKey,string savedKey){if(!saved)SetNotice(failedKey,true);else if(noticeKey==failedKey)SetNotice(savedKey);else Refresh();}
 void LanguageClick(object s,RoutedEventArgs e){if(busy)return;PreferenceSaveNotice(UiText.Apply((string)((Button)s).Tag,true),"ErrLang","LanguagePreferenceSaved");}
 void ThemeClick(object s,RoutedEventArgs e){if(busy)return;PreferenceSaveNotice(BomTheme.Apply((string)((Button)s).Tag,true),"ErrTheme","ThemePreferenceSaved");}
 internal void SelectPublicCertificate(string? path){certificatePath=string.IsNullOrWhiteSpace(path)?null:Path.GetFullPath(path);SetNotice("LoginReady");}
 void ChooseCertificate(object s,RoutedEventArgs e){if(busy)return;var o=new OpenFileDialog{Title=UiText.Get("CompanyBrowse"),Filter="X.509 (*.cer;*.crt;*.pem)|*.cer;*.crt;*.pem",CheckFileExists=true,Multiselect=false};if(o.ShowDialog(this)==true)SelectPublicCertificate(o.FileName);}
 void ClearCertificate(object s,RoutedEventArgs e){if(!busy)SelectPublicCertificate(null);}
 void SetBusy(bool value){busy=value;foreach(var x in new Control[]{AddressBox,KeyBox,KoreanBtn,EnglishBtn,LightBtn,DarkBtn,ChooseBtn,CancelBtn,ConnectBtn})x.IsEnabled=!value;Refresh();}
 void ConnectClick(object s,RoutedEventArgs e){if(!busy)Last=ConnectAsync();}
 async Task ConnectAsync(){
  string address=AddressBox.Text,key=KeyBox.Password;
  if(string.IsNullOrWhiteSpace(address)||!Uri.TryCreate(address,UriKind.Absolute,out var uri)||uri.Scheme!="https"||key.Length!=64||!System.Text.RegularExpressions.Regex.IsMatch(key,@"\A[0-9A-Fa-f]{64}\z")){KeyBox.Clear();SetNotice("LoginBadFields",true);return;}
  SetBusy(true);SetNotice("CompanyConnecting");HttpClient? api=null;
  try{api=CompanyHttp.Connect(address,key,certificatePath);KeyBox.Clear();var info=await CompanyHttp.Verify(api);Connection=(api,info);api=null;SetBusy(false);DialogResult=true;}
  catch(Exception ex)when(ex is IOException or HttpRequestException or TaskCanceledException or ArgumentException or CryptographicException or System.Text.Json.JsonException){SetNotice(ex is DeskAccessException?"CompanyDenied":"LoginVerifyFailed",true);}
  finally{KeyBox.Clear();api?.Dispose();if(Connection==null)SetBusy(false);}
 }
}
