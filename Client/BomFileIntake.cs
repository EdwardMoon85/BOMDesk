using System.IO;
using System.Text;
using CertDesk;
namespace CertDesk.Client;
internal static class BomFileIntake {
 internal enum Issue { Utf8, FormulaHeader, WorksheetCoordinates }
 // Only explicitly recognized file-intake failures select an actionable UI notice.
 static readonly object IssueTag=new();
 internal static InvalidDataException Tag(InvalidDataException error,Issue issue){error.Data[IssueTag]=issue;return error;}
 internal static bool TryNotice(InvalidDataException error,out string key){
  key=error.Data[IssueTag] switch { Issue.Utf8=>"ImportUtf8Required",Issue.FormulaHeader=>"ImportFormulaHeader",Issue.WorksheetCoordinates=>"ImportWorksheetCoordinates",_=>"" };
  return key.Length>0;
 }
 internal static string ComparisonNotice(InvalidDataException error)=>error.Data[IssueTag] switch { Issue.Utf8=>"ComparisonFileUtf8Required",Issue.FormulaHeader=>"ComparisonFileFormulaHeader",Issue.WorksheetCoordinates=>"ComparisonFileWorksheetCoordinates",_=>"ComparisonFileInvalid" };
 internal static async Task<string> ReadAsync(FileInfo f,CancellationToken ct=default){
 using var stream=f.Open(FileMode.Open,FileAccess.Read,FileShare.Read);string text;
 if(f.Extension.Equals(".xlsx",StringComparison.OrdinalIgnoreCase))text=await Task.Run(()=>XlsxBom.ReadForImport(stream),ct);
 else if(f.Extension.Equals(".csv",StringComparison.OrdinalIgnoreCase)){
   if(stream.Length>BomImportLimits.MaxCsvBytes)throw new InvalidDataException("CSV 파일 크기 한도를 넘었습니다.");
   var bytes=new byte[checked((int)stream.Length)];await stream.ReadExactlyAsync(bytes,ct);
   try{text=new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');}
   catch(DecoderFallbackException ex){throw Tag(new InvalidDataException("유효한 UTF-8 CSV가 아닙니다. UTF-8로 저장해 주세요.",ex),Issue.Utf8);}
 }else throw new InvalidDataException("UTF-8 CSV 또는 매크로 없는 XLSX를 선택하세요.");
 if (text.Length>BomImportLimits.MaxTextChars)throw new InvalidDataException($"BOM 텍스트는 최대 {BomImportLimits.Format(BomImportLimits.MaxTextChars)}자입니다.");
 return text;
 }
}