using System.IO;using System.Text;using System.Windows;using System.Windows.Controls;using Microsoft.Win32;
namespace CertDesk.Client;
public static class DiffResultFile{
 public static readonly string[] Header=["비교상태","그룹 품번","차이 사유","원본 구분","원본 데이터 행","원본 미포함 열",..BomDifference.Fields,"CSV 문자보호 열"];
 public static IEnumerable<string[]> Lines(IReadOnlyList<Change> groups){foreach(var g in groups){foreach(var pair in new[]{("기준",g.Left),("비교",g.Right)})foreach(var row in pair.Item2){yield return [g.Label,g.Num,g.Reason,pair.Item1,row.Pos.ToString(System.Globalization.CultureInfo.InvariantCulture),string.Join("|",BomDifference.Fields.Where((_,i)=>row.Fields[i]==null)),..row.Fields.Select(x=>x??""),""];}}}
 static bool Mask(string s){if(s.Length==0)return false;var v=s.AsSpan().TrimStart();if(v.Length==0)return false;if(s[0] is '\r' or '\n' or '\t')return true;return v[0] is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠'||v.Length>1&&v[0]=='0'&&char.IsAsciiDigit(v[1]);}
 static readonly string[] EnglishFields=BomExchange.EnglishHeaders();
 static readonly string[] EnglishHeader=["Comparison status","Group part number","Difference reason","Source side","Source data row","Missing source columns",..EnglishFields,"CSV text-protected columns"];
 static string EnglishStatus(Difference kind)=>kind switch{Difference.Added=>"Added",Difference.Removed=>"Removed",Difference.Changed=>"Changed",Difference.Ambiguous=>"Review",_=>"Unchanged"};
 // Render generated comparison metadata, not user-supplied BOM values or the comparison decision.
 static string EnglishReason(Change g){
  var differences=g.Left.Length==1&&g.Right.Length==1?Enumerable.Range(0,EnglishFields.Length).Where(i=>!string.Equals(g.Left[0].Fields[i],g.Right[0].Fields[i],StringComparison.Ordinal)).ToArray():Array.Empty<int>();
  string fields=string.Join(", ",differences.Select(i=>EnglishFields[i]));
  if(g.Kind==Difference.Added)return "Only in compared source";
  if(g.Kind==Difference.Removed)return "Only in base source; not deleted";
  if(g.Kind==Difference.Unchanged)return "Compared values match";
  if(g.Kind==Difference.Changed)return fields+(differences.Any(i=>i is 2 or 3)?"; identity changed, review certification":"; attribute changed");
  if(g.Num.Length==0)return "Part number missing; no confirmed match";
  if(g.Left.Length>1||g.Right.Length>1)return FormattableString.Invariant($"Duplicate part number (base {g.Left.Length} / compared {g.Right.Length}); no confirmed match");
  if(g.Left.Length==1&&g.Right.Length==1&&new[]{g.Left[0],g.Right[0]}.Any(x=>x.Maker.Length==0||x.Model.Length==0))return "Manufacturer/model missing; identity unverified"+(fields.Length>0?"; differences: "+fields:"");
  return "Review required; no confirmed match";
 }
 static IEnumerable<string[]> EnglishLines(IReadOnlyList<Change> groups){
  foreach(var g in groups){var reason=EnglishReason(g);foreach(var pair in new[]{("Base",g.Left),("Compared",g.Right)})foreach(var row in pair.Item2){
   yield return [EnglishStatus(g.Kind),g.Num,reason,pair.Item1,row.Pos.ToString(System.Globalization.CultureInfo.InvariantCulture),string.Join("|",EnglishFields.Where((_,i)=>row.Fields[i]==null)),..row.Fields.Select(x=>x??""),""];
  }}
 }
 public static void Write(string path,bool excel,IReadOnlyList<Change> items,CancellationToken token=default)=>WriteLocalized(path,excel,items,false,token);
 public static void WriteLocalized(string path,bool excel,IReadOnlyList<Change> items,bool english,CancellationToken token=default){if(items.Count==0)throw new InvalidDataException("표시할 항목이 없습니다.");path=Path.GetFullPath(path);if(!string.Equals(Path.GetExtension(path),excel?".xlsx":".csv",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("선택한 형식과 확장자가 일치하지 않습니다.");if(path.StartsWith(@"\\")||new DriveInfo(Path.GetPathRoot(path)!).DriveType!=DriveType.Fixed)throw new InvalidDataException("검수 결과는 로컬 고정 디스크에만 저장합니다.");for(var d=new DirectoryInfo(Path.GetDirectoryName(path)!);d!=null;d=d.Parent)if(d.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException("연결 폴더가 아닌 새 경로를 선택하세요.");if(File.Exists(path))throw new IOException("기존 파일과 두 BOM 원본은 덮어쓰지 않습니다. 새 이름을 선택하세요.");var tmp=Path.Combine(Path.GetDirectoryName(path)!,".certdesk-diff-"+Guid.NewGuid().ToString("N")+".tmp");bool own=false;
 try{using(var s=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){own=true;WritePayload(s,excel,items,english,token);}token.ThrowIfCancellationRequested();File.Move(tmp,path,false);own=false;}finally{if(own&&File.Exists(tmp))File.Delete(tmp);}}
 internal static void WritePayload(Stream s,bool excel,IReadOnlyList<Change> items,bool english,CancellationToken token){
  var header=english?EnglishHeader:Header;
  IEnumerable<string[]> Checked(){foreach(var r in english?EnglishLines(items):Lines(items)){token.ThrowIfCancellationRequested();yield return r;}}
  if(excel){if(english)DiffXlsx.WriteTable(s,header,Checked(),"BOM Comparison");else DiffXlsx.Write(s,Checked());}
  else{using var w=new StreamWriter(s,new UTF8Encoding(true),8192,true);string Quote(string t)=>"\""+t.Replace("\"","\"\"")+"\"";void Emit(string[] line)=>w.WriteLine(string.Join(",",line.Select(Quote)));Emit(header);foreach(var r in Checked()){var cols=new List<string>();for(int i=0;i<r.Length-1;i++)if(Mask(r[i])){cols.Add(header[i]);r[i]="'"+r[i];}r[^1]=string.Join("|",cols);Emit(r);}}
 }

}
public sealed partial class DiffWindow{
 public TextBox FindBox{get;}=new(){MinWidth=118,ToolTip="품번·제조사·모델·도면 및 원본 속성 찾기"};public ComboBox KindPick{get;}=new(){ItemsSource=new[]{"모든 상태","추가","제외","변경","직접 대조","동일"},SelectedIndex=0};public ComboBox OrderPick{get;}=new(){ItemsSource=new[]{"원본 순서","품번 오름차순","품번 내림차순","상태 → 품번"},SelectedIndex=0};
 public Button CsvOut{get;}=new(){Content="표시 결과 CSV",IsEnabled=false};public Button ExcelOut{get;}=new(){Content="표시 결과 XLSX",IsEnabled=false};public TextBlock Foot{get;}=new(){TextWrapping=TextWrapping.Wrap};internal Func<bool,string?>? ChooseOutputForReview{get;set;}public Task LastExport{get;private set;}=Task.CompletedTask;CancellationTokenSource? writing;
 FrameworkElement Controls(){var root=new StackPanel();var bar=new WrapPanel();root.Children.Add(bar);root.Children.Add(Foot);void Add(FrameworkElement e){e.Margin=new Thickness(0,3,7,3);bar.Children.Add(e);}Add(new TextBlock{Text="찾기"});Add(FindBox);Add(KindPick);Add(OrderPick);Add(CsvOut);Add(ExcelOut);FindBox.TextChanged+=(_,_)=>Bind();OrderPick.SelectionChanged+=(_,_)=>Bind();KindPick.SelectionChanged+=(_,_)=>{HideSame.IsEnabled=KindPick.SelectedIndex!=5;Bind();};CsvOut.Click+=(_,_)=>LastExport=ExportCurrent(false);ExcelOut.Click+=(_,_)=>LastExport=ExportCurrent(true);Closed+=(_,_)=>writing?.Cancel();return root;}
 Change[] Visible(){var q=FindBox.Text.Trim();IEnumerable<Change> v=Items;if(KindPick.SelectedIndex>0){var k=(Difference)(KindPick.SelectedIndex-1);v=v.Where(x=>x.Kind==k);}if(KindPick.SelectedIndex!=5&&HideSame.IsChecked==true)v=v.Where(x=>x.Kind!=Difference.Unchanged);
 if(q!="")v=v.Where(x=>x.Num.Contains(q,StringComparison.OrdinalIgnoreCase)||x.Reason.Contains(q,StringComparison.OrdinalIgnoreCase)||x.Left.Concat(x.Right).Any(r=>r.Fields.Any(s=>s!=null&&s.Contains(q,StringComparison.OrdinalIgnoreCase))));return (OrderPick.SelectedIndex switch{1=>v.OrderBy(x=>x.Num,StringComparer.Ordinal),2=>v.OrderByDescending(x=>x.Num,StringComparer.Ordinal),3=>v.OrderBy(x=>x.Kind).ThenBy(x=>x.Num,StringComparer.Ordinal),_=>v}).ToArray();}
 void Draw(){var rows=Visible();Rows.ItemsSource=rows;CsvOut.IsEnabled=ExcelOut.IsEnabled=rows.Length!=0&&writing==null&&!pendingPair;int count=rows.Sum(x=>x.Left.Length+x.Right.Length);Foot.Text=$"표시 {rows.Length}그룹 / 원본 행 {count}개만 내보냅니다. 전체는 검색 해제 · 모든 상태 · 동일 숨기기 해제.";Detail.Clear();}
 string? SavePath(bool excel){if(ChooseOutputForReview!=null)return ChooseOutputForReview(excel);var d=new SaveFileDialog{Title="현재 화면의 비교 검토표 · 새 파일에 저장",Filter=excel?"Excel 통합문서|*.xlsx":"UTF-8 CSV|*.csv",DefaultExt=excel?".xlsx":".csv",FileName="BOM-비교표",AddExtension=true};return d.ShowDialog(this)==true?d.FileName:null;}
 async Task ExportCurrent(bool excel){if(writing!=null||pendingPair)return;int exportGeneration=generation;var rows=Rows.Items.Cast<Change>().ToArray();if(rows.Length==0)return;var dst=SavePath(excel);if(dst==null)return;using var c=new CancellationTokenSource();writing=c;CsvOut.IsEnabled=ExcelOut.IsEnabled=false;try{await Task.Run(()=>DiffResultFile.Write(dst,excel,rows,c.Token),c.Token);if(IsLoaded&&generation==exportGeneration)Status.Text=$"저장 당시 표시된 {rows.Length}그룹 내보냄: {Path.GetFileName(dst)}";}catch(OperationCanceledException){}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException){if(IsLoaded&&generation==exportGeneration)Status.Text="내보내지 못했습니다: "+ex.Message;}finally{writing=null;if(IsLoaded)GateOutput();}}
}