using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;

internal static class Program
{
 static readonly BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
 static readonly List<string> Passed=[];
 static void Check(bool yes,string name){if(!yes)throw new InvalidOperationException(name);Passed.Add(name);Console.WriteLine("PASS "+name);}
 static object? Call(Type t,string name,params object?[] args)=>t.GetMethod(name,F)!.Invoke(null,args);
 static object? Property(object? o,string name)=>o?.GetType().GetProperty(name,F)?.GetValue(o);
 static string Value(object? o,string name)=>Property(o,name)?.ToString()??"";
 static void Reject(Action action,string name){try{action();}catch(TargetInvocationException e) when(e.InnerException is InvalidDataException or FormatException){Check(true,name);return;}throw new InvalidOperationException("Expected rejection: "+name);}
 static readonly string[] Ko=["부품번호","품명","제조사","모델명","구분","리비전","도면","수량","단위"];
 static readonly string[] En=["Part number","Part name","Manufacturer","Model","Type","Revision","Drawing","Quantity","Unit"];
 static readonly string[][] Canonical=[
   ["000101","Example bracket","Maker A","000M","제작품","01","drawing.dxf","2.5","EA"],
   ["1234567890123456","Example sensor","Maker B","Z-001","구매품","A","","1","EA"]];
 static readonly string[][] English=Canonical.Select(r=>r.Take(4).Concat([r[4]=="구매품"?"Purchased":"Manufactured"]).Concat(r.Skip(5)).ToArray()).ToArray();

 static string Csv(string[] h,IEnumerable<string[]> data)=>string.Join("\n",new[]{h}.Concat(data).Select(r=>string.Join(",",r.Select(v=>"\""+v.Replace("\"","\"\"")+"\""))))+"\n";
 static string[][] ReadRows(Type t,string csv)=>((IEnumerable)Call(t,"Read",csv)!).Cast<object>().Select(row=>{
   var part=Property(row,"Part");var qty=Property(row,"Quantity");
   return new[]{Value(part,"Number"),Value(part,"Name"),Value(part,"Vendor"),Value(part,"Model"),Value(part,"Kind"),Value(part,"Revision"),Value(part,"Drawing"),Value(qty,"Quantity"),Value(qty,"Unit")};
 }).ToArray();
 static bool Same(IEnumerable<string[]> a,IEnumerable<string[]> b)=>a.Select(x=>string.Join("\0",x)).SequenceEqual(b.Select(x=>string.Join("\0",x)));
 static MemoryStream Book(Type writer,string[] h,string[][] rows){var s=new MemoryStream();Call(writer,"WriteTable",s,h,rows,"BOM");s.Position=0;return s;}
 static string[][] BookCells(string path){using var z=ZipFile.OpenRead(path);using var s=z.GetEntry("xl/worksheets/sheet1.xml")!.Open();var x=XDocument.Load(s);XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";return x.Root!.Element(ns+"sheetData")!.Elements(ns+"row").Select(r=>r.Elements(ns+"c").Select(c=>{if((string?)c.Attribute("t")!="inlineStr")throw new InvalidDataException("Expected text cell");return c.Element(ns+"is")!.Element(ns+"t")!.Value;}).ToArray()).ToArray();}
 static async Task<object> TaskResult(object task){await (Task)task;return task.GetType().GetProperty("Result")!.GetValue(task)!;}
 static async Task W(Window w){if(Property(w,"Last") is Task t)await t;await w.Dispatcher.InvokeAsync(()=>w.UpdateLayout(),DispatcherPriority.ApplicationIdle);}
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct Bounds{public int L,T,R,B;}
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Bounds rc);
 static void Snap(Window w,string path){w.UpdateLayout();var h=new System.Windows.Interop.WindowInteropHelper(w).Handle;if(!GetClientRect(h,out var r))throw new IOException("client bounds");var dpi=VisualTreeHelper.GetDpi(w);var b=new RenderTargetBitmap(r.R-r.L,r.B-r.T,96*dpi.DpiScaleX,96*dpi.DpiScaleY,PixelFormats.Pbgra32);b.Render(w);var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(b));using var f=File.Open(path,FileMode.CreateNew);e.Save(f);}
 static double Lum(Color c){static double L(double d){d/=255;return d<=.04045?d/12.92:Math.Pow((d+.055)/1.055,2.4);}return .2126*L(c.R)+.7152*L(c.G)+.0722*L(c.B);}
 static async Task Run(string dll,string root)
 {
   var asm=Assembly.LoadFrom(dll);
   Type T(string n)=>asm.GetType(n,true)!;
   var ui=T("CertDesk.Client.UiText");var theme=T("CertDesk.Client.BomTheme");
   var quant=T("BomQuantities");var writer=T("CertDesk.Client.DiffXlsx");var xlsx=T("CertDesk.Client.XlsxBom");var diff=T("CertDesk.Client.BomDifference");
   var fields=T("CertDesk.Client.DeskFields");var files=T("CertDesk.Client.DeskFiles");
   string Lang()=>ui.GetProperty("Code",F)!.GetValue(null)!.ToString()!;
   string prefs=Path.Combine(root,"prefs");Directory.CreateDirectory(prefs);
   Environment.SetEnvironmentVariable("BOMDESK_REVIEW_SETTINGS",prefs);
   string pref=Path.Combine(prefs,"language-v1.json");
   Call(ui,"Init");Check(Lang()=="en"&&!File.Exists(pref),"fresh preferences default English without writing");
   foreach(var (n,s,expected) in new[]{("saved Korean","{\"language\":\"ko\"}","ko"),("saved English","{\"language\":\"en\"}","en"),("unknown","{\"language\":\"fr\"}","en"),("wrong type","{\"language\":123}","en"),("null","{\"language\":null}","en"),("array","[]","en"),("missing field","{}","en"),("broken JSON","{","en"),("oversized",new string(' ',1024),"en")})
   {File.WriteAllText(pref,s);Call(ui,"Init");Check(Lang()==expected&&File.ReadAllText(pref)==s,n+" preserved or safe EN fallback");}
   Check((bool)Call(ui,"Apply","ko",true)!,"switch to Korean succeeds");Call(ui,"Init");Check(Lang()=="ko","Korean preference survives fresh Init");
   Check((bool)Call(ui,"Apply","en",true)!,"switch to English succeeds");Call(ui,"Init");Check(Lang()=="en","English preference survives fresh Init");
   Check(!(bool)Call(ui,"Apply","unexpected",true)!&&Lang()=="en","unsupported selection refused");
   Check(Same(ReadRows(quant,Csv(Ko,Canonical)),Canonical),"actual Korean CSV parser baseline rows");
   Check(Same(ReadRows(quant,Csv(En,English)),Canonical),"actual English CSV parser canonical rows");
   var mixed=new[]{"pArt No.","품명","Maker","Model name","Part type","리비전","Drawing ref.","Qty","단위"};
   var ordered=Enumerable.Range(0,9).Reverse().ToArray();
   Check(Same(ReadRows(quant,Csv(ordered.Select(i=>mixed[i]).ToArray(),English.Select(r=>ordered.Select(i=>r[i]).ToArray()))),Canonical),"mixed/reordered and case-insensitive aliases");
   var shortHeaders=En.Take(7).ToArray();
   var shortRows=English.Select(r=>r.Take(7).ToArray()).ToArray();
   Check(Same(ReadRows(quant,Csv(shortHeaders,shortRows)),Canonical.Select(r=>r.Take(7).Concat(["",""]).ToArray())),"seven-column English CSV has unchanged missing quantity semantics");
   string[] dupe=En.Concat(["부품번호"]).ToArray();string[][] dupeRows=English.Select(r=>r.Concat([r[0]]).ToArray()).ToArray();
   Reject(()=>ReadRows(quant,Csv(dupe,dupeRows)),"CSV mixed-language duplicate rejected");
   var unknown=(string[])En.Clone();unknown[0]="Unsupported";Reject(()=>ReadRows(quant,Csv(unknown,English)),"CSV unknown header rejected");
   var wrongType=English.Select(r=>(string[])r.Clone()).ToArray();wrongType[1][4]="unknown";
   Reject(()=>ReadRows(quant,Csv(En,wrongType)),"CSV unsupported Type rejected");
   using(var b=Book(writer,En,English))Check(Same(ReadRows(quant,(string)Call(xlsx,"ReadForImport",b)!),Canonical),"actual English XLSX importer passes canonical rows");
   using(var b=Book(writer,Ko,Canonical))Check(Same(ReadRows(quant,(string)Call(xlsx,"ReadForImport",b)!),Canonical),"actual Korean XLSX importer passes same rows");
   using(var b=Book(writer,dupe,dupeRows))Reject(()=>Call(xlsx,"ReadForImport",b),"XLSX duplicate alias rejected");
   using(var b=Book(writer,En,wrongType))Reject(()=>Call(xlsx,"ReadForImport",b),"XLSX unsupported Type rejected");
   var rows=Array.CreateInstance(fields,Canonical.Length);
   for(int i=0;i<Canonical.Length;i++)rows.SetValue(Activator.CreateInstance(fields,F,null,Canonical[i].Cast<object>().ToArray(),null),i);
   string[] formats=["ko","en"];var emitted=new List<string>();
   foreach(var la in formats)
   {
      bool en=la=="en";var expected=en?Canonical.Select(r=>r.Take(4).Concat([r[4]=="구매품"?"Buy":"Fab"]).Concat(r.Skip(5)).ToArray()).ToArray():Canonical;
      string c=Path.Combine(root,"export-"+la+".csv"), x=Path.Combine(root,"export-"+la+".xlsx");
      Call(files,"ExportLocalized",c,false,rows,en);Call(files,"ExportLocalized",x,true,rows,en);
      string csv=File.ReadAllText(c);
      Check(csv.StartsWith(Csv(en?En:Ko,Array.Empty<string[]>()).TrimEnd('\n'),StringComparison.Ordinal),"actual "+la+" CSV header matches locale");
      Check(Same(BookCells(x),new[]{en?En:Ko}.Concat(expected)),"actual "+la+" XLSX all values and inline text cells exact");
      Check(Same(ReadRows(quant,csv),Canonical),"actual "+la+" CSV export reimports to same canonical rows");
      using(var b=File.OpenRead(x))Check(Same(ReadRows(quant,(string)Call(xlsx,"ReadForImport",b)!),Canonical),"actual "+la+" XLSX export reimports to same canonical rows");
      emitted.AddRange([c,x]);
   }
   var from=diff.GetMethod("FromFile",F)!;
   object read=await TaskResult(from.Invoke(null,[emitted[0],CancellationToken.None])!);
   foreach(var path in emitted.Skip(1)){var other=await TaskResult(from.Invoke(null,[path,CancellationToken.None])!);var result=(IEnumerable)Call(diff,"Compare",read,other)!;Check(result.Cast<object>().Select(x=>Value(x,"Kind")).SequenceEqual(["Unchanged","Unchanged"]),"native compare same canonical fields: "+Path.GetFileName(path));}
   // Modern comparison reports localize generated metadata only; the legacy writer remains Korean.
   var report=T("CertDesk.Client.DiffResultFile");var reportRows=Call(diff,"Compare",read,read)!;
   string[] reportEn=["Comparison status","Group part number","Difference reason","Source side","Source data row","Missing source columns",..En,"CSV text-protected columns"];
   string[] reportKo=["비교상태","그룹 품번","차이 사유","원본 구분","원본 데이터 행","원본 미포함 열",..Ko,"CSV 문자보호 열"];
   var expectedSourceRows=Canonical.SelectMany(r=>new[]{r,r}).ToArray();
   foreach(bool english in new[]{false,true})
   {
      string la=english?"en":"ko",reportFile=Path.Combine(root,"review-report-"+la+".xlsx"),reportCsv=Path.Combine(root,"review-report-"+la+".csv");
      Call(report,"WriteLocalized",reportFile,true,reportRows,english,CancellationToken.None);
      Call(report,"WriteLocalized",reportCsv,false,reportRows,english,CancellationToken.None);
      string[] header=english?reportEn:reportKo;var actual=BookCells(reportFile);
      Check(actual.Length==5&&actual.All(r=>r.Length==16)&&actual[0].SequenceEqual(header),"comparison "+la+" XLSX generated report headings");
      Check(Same(actual.Skip(1).Select(r=>r.Skip(6).Take(9).ToArray()),expectedSourceRows),"comparison "+la+" original nine source values exact");
      Check(actual.Skip(1).All(r=>r[0]==(english?"Unchanged":"동일"))&&actual.Skip(1).Select(r=>r[3]).SequenceEqual(english?new[]{"Base","Compared","Base","Compared"}:new[]{"기준","비교","기준","비교"}),"comparison "+la+" generated status and source side");
      Check(File.ReadAllText(reportCsv).Split('\n')[0].TrimEnd('\r')==Csv(header,Array.Empty<string[]>()).TrimEnd('\n'),"comparison "+la+" CSV generated report headings");
      if(!english)foreach(var (legacy,modern,excel) in new[]{(Path.Combine(root,"legacy-report.xlsx"),reportFile,true),(Path.Combine(root,"legacy-report.csv"),reportCsv,false)}){
          Call(report,"Write",legacy,excel,reportRows,CancellationToken.None);
          Check(File.ReadAllBytes(legacy).SequenceEqual(File.ReadAllBytes(modern)),"legacy Korean comparison bytes unchanged on same host "+excel);
      }
   }
   // The actual comparison-file path must normalize malformed CSV quoting to
   // a validation failure, rather than letting the async UI operation fault.
   const string compareHeader="Part number,Part name,Manufacturer,Model,Type,Revision,Drawing,Quantity,Unit\n";
   const string compareValid="001,Fictional bracket,QA,Model,Buy,R1,D1,1,EA\n";
   var comparisonFiles=new[]{
      ("quoted-valid",compareHeader+"001,\"Fictional, bracket\",QA,Model,Buy,R1,D1,1,EA\n",false),
      ("header-openquote","\""+compareHeader+compareValid,true),
      ("row-openquote",compareHeader+"001,\"Fictional bracket,QA,Model,Buy,R1,D1,1,EA\n",true),
      ("afterquote",compareHeader+"001,\"Fictional\"X,QA,Model,Buy,R1,D1,1,EA\n",true),
      ("later-openquote",compareHeader+compareValid+"002,\"Broken,QA,Model,Buy,R1,D1,1,EA\n",true)};
   foreach(var (id,contents,invalidQuote) in comparisonFiles){
      string path=Path.Combine(root,"compare-quote-"+id+".csv");
      byte[] bytes=new System.Text.UTF8Encoding(false).GetBytes(contents);
      using(var stream=File.Open(path,FileMode.CreateNew,FileAccess.Write))stream.Write(bytes);
      if(invalidQuote){
         bool controlled=false;
         try{await TaskResult(from.Invoke(null,[path,CancellationToken.None])!);}
         catch(InvalidDataException ex){controlled=ex.InnerException?.GetType().FullName=="Microsoft.VisualBasic.FileIO.MalformedLineException";}
         Check(controlled,"actual local compare rejects malformed CSV quotes: "+id);
      }else{
         var parsed=((IEnumerable)await TaskResult(from.Invoke(null,[path,CancellationToken.None])!)).Cast<object>().ToArray();
         Check(parsed.Length==1&&Property(parsed[0],"Fields") is string[] values&&values[0]=="001"&&values[1]=="Fictional, bracket"&&values[4]=="구매품","actual local compare preserves a valid quoted comma");
      }
      Check(File.ReadAllBytes(path).SequenceEqual(bytes),"actual comparison CSV remains byte-identical: "+id);
   }
   // Existing native XLSX adversarial suite remains authoritative for malformed files and limits.
   Console.WriteLine(Call(T("CertDesk.Client.XlsxBomTests"),"Check"));Check(true,"existing actual XLSX suite returned normally");
   // Actual WPF local window on a fresh synthetic database, not a mock or existing user profile.
   string db=Path.Combine(root,"fresh.sqlite");var database=Activator.CreateInstance(T("EmbeddedDatabase"),F,null,[db],null)!;
   var w=(Window)Activator.CreateInstance(T("CertDesk.Client.BomDeskWindow"),F,null,[database],null)!;
   w.ShowActivated=false;w.ShowInTaskbar=false;w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-25000;w.Top=-25000;w.Width=1280;w.Height=790;
   try{
      w.Show();await W(w);
      var lang=(ComboBox)w.FindName("Lang");var themes=(ComboBox)w.FindName("ThemePick");var credit=(TextBlock)w.FindName("AuthorCredit");var grid=(DataGrid)w.FindName("Sheet");
      Check((lang.SelectedItem as ComboBoxItem)?.Tag?.ToString()=="en"&&grid.Columns[0].Header.ToString()=="Part no.","actual WPF preferred English loaded");
      Check(((Button)w.FindName("CompanyModeBtn")).Visibility==Visibility.Visible&&((TextBlock)w.FindName("ScopeStatus")).Text.Contains("Local PC")&&File.Exists(db),"actual direct embedded local UI and explicit optional company entry");
      string input=Path.Combine(root,"input-en.csv");File.WriteAllText(input,Csv(En,English));
      w.GetType().GetProperty("QaPrompt",F)!.SetValue(w,(Func<string,string,string?>)((_,_)=>"Synthetic English BOM"));
      w.GetType().GetProperty("QaFile",F)!.SetValue(w,(Func<bool,string?>)(_=>input));
      ((Button)w.FindName("ImportBtn")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await W(w);
      Check(grid.Items.Count==2&&Value(grid.Items[0],"Number")=="000101"&&Value(grid.Items[0],"Kind")=="제작품","actual UI English file imported in local DB without translating stored type");
      foreach(var (la,th) in new[]{("en","light"),("en","dark"),("ko","light"),("ko","dark")})
      {
         lang.SelectedIndex=la=="en"?1:0;themes.SelectedIndex=th=="dark"?1:0;await W(w);
         Check(Lang()==la&&Value(grid.Items[0],"Number")=="000101"&&Value(grid.Items[0],"Kind")=="제작품","UI language/theme preserves stored data "+la+"-"+th);
         var host=(FrameworkElement)w.Content;var b=credit.TransformToAncestor(host).TransformBounds(new Rect(0,0,credit.ActualWidth,credit.ActualHeight));var measure=new FormattedText(credit.Text,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(credit.FontFamily,credit.FontStyle,credit.FontWeight,credit.FontStretch),credit.FontSize,Brushes.Black,VisualTreeHelper.GetDpi(credit).PixelsPerDip);
         double a=Lum(((SolidColorBrush)credit.Foreground).Color),z=Lum(((SolidColorBrush)Application.Current.FindResource("tone.Status")).Color);
         Check(credit.Text=="by Edwardmoon85"&&credit.IsVisible&&credit.ActualWidth>=measure.Width-1&&b.Left>=0&&b.Right<=host.ActualWidth+1&&b.Bottom<=host.ActualHeight+1&&(Math.Max(a,z)+.05)/(Math.Min(a,z)+.05)>=4.5,"actual footer visible and high contrast "+la+"-"+th);
         Snap(w,Path.Combine(root,"actual-wpf-"+la+"-"+th+".png"));
      }
      w.Width=980;w.Height=635;await W(w);var compact=(FrameworkElement)w.Content;
      var r=credit.TransformToAncestor(compact).TransformBounds(new Rect(0,0,credit.ActualWidth,credit.ActualHeight));Check(r.Left>=0&&r.Right<=compact.ActualWidth+1&&credit.IsVisible,"credit visible at minimum main window size");
      lang.SelectedIndex=1;await W(w);Check(File.ReadAllText(pref).Contains("\"en\""),"actual UI English preference saved");
   }finally{w.Close();}
   // Actual company login entry uses same preference, but this test never contacts a service.
   var login=(Window)Activator.CreateInstance(T("CertDesk.Client.CompanyLoginWindow"))!;
   login.ShowActivated=false;login.ShowInTaskbar=false;login.WindowStartupLocation=WindowStartupLocation.Manual;login.Left=-25000;login.Top=-25000;
   try{login.Show();await W(login);Check(Lang()=="en"&&((TextBox)login.FindName("AddressBox")).Text==""&&((PasswordBox)login.FindName("KeyBox")).Password=="","explicit company login uses English, no credential or connection");}finally{login.Close();}
   VerifyThemeResourceContrast(theme,prefs);
 }
 // Resource-level regression only; realized text, screenshots and physical display are separate tests.
 static void VerifyThemeResourceContrast(Type theme,string prefs)
 {
   var current=theme.GetProperty("Current",F)!.GetValue(null) as string??throw new InvalidOperationException("Current theme missing");
   if(current is not ("light" or "dark"))throw new InvalidOperationException("Unsupported current theme");
   string preference=Path.Combine(prefs,"theme-v1.json");
   byte[]? originalPreference=File.Exists(preference)?File.ReadAllBytes(preference):null;
   string[] roles=["Subtle","Base","Surface","Selection"];
   ThemeRgb Read(string role)
   {
     if(Application.Current.FindResource("tone."+role) is not SolidColorBrush brush||brush.Color.A!=255||brush.Opacity!=1.0)
       throw new InvalidOperationException("Expected an opaque solid theme brush: "+role);
     var c=brush.Color;return new(c.R,c.G,c.B);
   }
   var original=roles.Select(Read).ToArray();var failures=new List<string>();
   void Record(bool yes,string label){if(yes)Check(true,label);else{failures.Add(label);Console.WriteLine("FAIL "+label);}}
   try
   {
     foreach(string mode in new[]{"light","dark"})
     {
       if(!(bool)Call(theme,"Apply",mode,false)!||!Equals(theme.GetProperty("Current",F)!.GetValue(null),mode))
         throw new InvalidOperationException("Could not apply exact resource theme: "+mode);
       var rgb=roles.Select(Read).ToArray();
       foreach(var result in ThemeResourceContrast.Measure(mode,rgb[0],rgb[1],rgb[2],rgb[3]))
       {
         Console.WriteLine("THEME_RESOURCE "+result.Name+" measured="+result.Ratio.ToString("F6",System.Globalization.CultureInfo.InvariantCulture));
         Record(result.Passed,result.Name);
       }
     }
   }
   finally
   {
     if(!(bool)Call(theme,"Apply",current,false)!)throw new InvalidOperationException("Could not restore original resource theme");
   }
   Record(Equals(theme.GetProperty("Current",F)!.GetValue(null),current)&&roles.Select(Read).SequenceEqual(original),"resource contrast QA restores original theme and brush colors");
   Record(originalPreference==null?!File.Exists(preference):File.Exists(preference)&&File.ReadAllBytes(preference).SequenceEqual(originalPreference),"resource contrast QA does not change generated theme preference");
   if(failures.Count>0)throw new InvalidOperationException("Theme resource contrast failures "+failures.Count);
 }
 [STAThread] static int Main(string[] args)
 {
    if(args.Length!=2)return 2;
    string dll=Path.GetFullPath(args[0]),root=Path.GetFullPath(args[1]);
    if(!File.Exists(dll)||Directory.Exists(root)||File.Exists(root)||root.StartsWith(@"\\")||new DriveInfo(Path.GetPathRoot(root)!).DriveType!=DriveType.Fixed)return 2;
    Directory.CreateDirectory(root);
    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};int result=1;
    app.Startup+=async(_,_)=>{try{await Run(dll,root);result=0;}catch(Exception e){Console.Error.WriteLine(e);}finally{File.WriteAllText(Path.Combine(root,"language-qa-result.json"),JsonSerializer.Serialize(new{passed=Passed,result,actualWpf=true,actualCompanyNetwork=false},new JsonSerializerOptions{WriteIndented=true}));app.Shutdown();}};
    app.Run();return result;
 }
}
