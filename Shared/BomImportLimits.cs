using System.Globalization;
namespace CertDesk;
// Capacity budget applies to one BOM revision and its re-importable CSV representation. All byte ceilings are checked.
internal static class BomImportLimits
{
 internal const int MaxRows=10_000,MaxCellChars=1_000,MaxTextChars=4_000_000,MaxProjectNameChars=120;
 internal const int MaxCsvBytes=3*MaxTextChars+3,MaxRequestBytes=6*MaxTextChars+4096;
 // Full draft JSON carries row IDs, versions and field names in addition to canonical CSV values.
 internal const int MaxDraftRequestBytes=6*MaxTextChars+MaxRows*512+4096;
 internal const int MaxXlsxFileBytes=16*1024*1024,MaxXlsxPartBytes=32*1024*1024,MaxXlsxExpandedBytes=64*1024*1024;
 internal const int MaxPhysicalRows=MaxRows+1000,MaxCellsPerPhysicalRow=256,MaxXmlElements=450_000,MaxXmlDepth=48;
 internal const int CanonicalHeaderBudget=128;
 // Quoted UTF-16 CSV with escaped quotes and worst-case CRLF. Counting in long avoids overflow.
 internal static long CanonicalRowChars(IEnumerable<string?> values){long chars=2;foreach(string? v in values){var text=v??"";chars+=text.Length+text.Count(ch=>ch=='"')+3;}return chars;}
 internal static bool Fits(long chars)=>chars<=MaxTextChars;
 internal static string Format(int limit)=>limit.ToString("N0",CultureInfo.InvariantCulture);
}
