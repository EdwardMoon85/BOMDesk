using Microsoft.VisualBasic.FileIO;
using System.IO;
namespace CertDesk.Client;
public enum Difference { Added,Removed,Changed,Ambiguous,Unchanged }
public sealed record Row(int Pos,string[] Fields){ public string Num=>Fields[0]; public string Maker=>Fields[2];public string Model=>Fields[3];}
public sealed record Change(Difference Kind,string Num,Row[] Left,Row[] Right,string Reason){
 public string Label=>Kind switch{Difference.Added=>"추가",Difference.Removed=>"제외",Difference.Changed=>"변경",Difference.Ambiguous=>"직접 대조",_=>"동일"};
 public string L=>Describe(Left);public string R=>Describe(Right);static string Describe(Row[] g)=>g.Length==0?"—":g.Length>1?$"{g.Length}행 (개별 확인)":$"{g[0].Maker} / {g[0].Model}";
}
public static class BomDifference {
 public static readonly string[] Fields={"부품번호","품명","제조사","모델명","구분","리비전","도면","수량","단위"};static readonly StringComparer Ord=StringComparer.Ordinal;
 internal static FileInfo LocalFile(string path){
  var fi=new FileInfo(path);var root=Path.GetPathRoot(fi.FullName);if(string.IsNullOrEmpty(root)||fi.FullName.StartsWith(@"\\")||new DriveInfo(root).DriveType!=DriveType.Fixed) throw new InvalidDataException("이 검수는 로컬 고정 디스크의 파일만 읽습니다.");
  if((fi.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("연결 파일을 직접 선택하지 마세요.");for(var d=fi.Directory;d!=null;d=d.Parent)if(d.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException("연결 폴더가 아닌 로컬 파일을 선택하세요.");
  return fi;}
 public static async Task<Row[]> FromFile(string path,CancellationToken ct){var fi=LocalFile(path);
  string data=await BomFileIntake.ReadAsync(fi,ct).ConfigureAwait(false);return await Task.Run(()=>Read(data,ct),ct).ConfigureAwait(false);
 }
 static string[] ReadCsvFields(TextFieldParser parser){try{return parser.ReadFields()??[];}catch(MalformedLineException ex){throw new InvalidDataException("Malformed CSV quoting or row format.",ex);}}
 static Row[] Read(string data,CancellationToken ct){using var p=new TextFieldParser(new StringReader(data)){HasFieldsEnclosedInQuotes=true,TrimWhiteSpace=true};p.SetDelimiters(",");var h=ReadCsvFields(p).Select(BomExchange.NormalizeHeader).ToArray();if(h.GroupBy(x=>x,Ord).Any(g=>g.Count()!=1)||Fields.Take(7).Any(k=>!h.Contains(k,Ord))||h.Any(x=>!Fields.Contains(x,Ord)))throw new InvalidDataException("필수 열 또는 중복 열을 확인하세요.");
 var cols=Fields.Select(k=>Array.IndexOf(h,k)).ToArray();var rows=new List<Row>();while(!p.EndOfData){ct.ThrowIfCancellationRequested();var vals=ReadCsvFields(p);if(rows.Count>=BomImportLimits.MaxRows||vals.Length!=h.Length||vals.Any(v=>v.Length>BomImportLimits.MaxCellChars||v.Contains('\0')))throw new InvalidDataException("최대 10,000행 또는 열 형식을 확인하세요.");
 var f=cols.Select(i=>i<0?null:vals[i].Trim()).ToArray();f[4]=BomExchange.NormalizeKind(f[4]!);if(f[1]?.Length==0||f[4] is not ("구매품" or "제작품"))throw new InvalidDataException("품명·구분을 확인하세요.");rows.Add(new Row(rows.Count+1,f!));}
 if(rows.Count==0)throw new InvalidDataException("부품 행이 없습니다.");return rows.ToArray();}
 public static Change[] Compare(Row[] left,Row[] right){var a=left.ToLookup(r=>r.Num,Ord);var b=right.ToLookup(r=>r.Num,Ord);return left.Concat(right).Select(x=>x.Num).Distinct(Ord).Select(key=>{var l=a[key].ToArray();var r=b[key].ToArray();
 if(key.Length==0||l.Length>1||r.Length>1)return new Change(Difference.Ambiguous,key,l,r,key.Length==0?"품번 없음 · 짝 미확정":$"품번 중복 (기준 {l.Length} / 비교 {r.Length}) · 짝 미확정");
 if(l.Length==0)return new Change(Difference.Added,key,l,r,"비교 파일에만 있음");if(r.Length==0)return new Change(Difference.Removed,key,l,r,"기준 파일에만 있음 · 삭제 안 함");
 var diff=Enumerable.Range(0,Fields.Length).Where(i=>!Ord.Equals(l[0].Fields[i],r[0].Fields[i])).Select(i=>Fields[i]).ToArray();
 if(new[]{l[0],r[0]}.Any(x=>x.Maker.Length==0||x.Model.Length==0))return new Change(Difference.Ambiguous,key,l,r,"제조사/모델 누락 · 동일 식별 불가"+(diff.Length==0?"":" · 차이: "+string.Join(", ",diff)));
 return new Change(diff.Length==0?Difference.Unchanged:Difference.Changed,key,l,r,(diff.Length==0?"파일의 비교값 일치":string.Join(", ",diff)+(diff.Any(x=>x is "제조사" or "모델명")?" · 식별 변경, 인증 재검토":" · 속성 변경")));}).ToArray();}
}
