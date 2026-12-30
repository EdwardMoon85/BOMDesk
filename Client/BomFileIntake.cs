using System.IO;
using System.Text;
using CertDesk;
namespace CertDesk.Client;
internal static class BomFileIntake {
 internal static async Task<string> ReadAsync(FileInfo f,CancellationToken ct=default){
 using var stream=f.Open(FileMode.Open,FileAccess.Read,FileShare.Read);string text;
 if(f.Extension.Equals(".xlsx",StringComparison.OrdinalIgnoreCase))text=await Task.Run(()=>XlsxBom.ReadForImport(stream),ct);
 else if(f.Extension.Equals(".csv",StringComparison.OrdinalIgnoreCase)){
   if(stream.Length>BomImportLimits.MaxCsvBytes)throw new InvalidDataException("CSV 파일 크기 한도를 넘었습니다.");
   var bytes=new byte[checked((int)stream.Length)];await stream.ReadExactlyAsync(bytes,ct);
   text=new UTF8Encoding(false,true).GetString(bytes).TrimStart('\uFEFF');
 }else throw new InvalidDataException("UTF-8 CSV 또는 매크로 없는 XLSX를 선택하세요.");
 if (text.Length>BomImportLimits.MaxTextChars)throw new InvalidDataException($"BOM 텍스트는 최대 {BomImportLimits.Format(BomImportLimits.MaxTextChars)}자입니다.");
 return text;
 }
}