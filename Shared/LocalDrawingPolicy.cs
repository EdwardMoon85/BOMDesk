using System.Buffers.Binary;
using System.IO;
using System.Text;

internal sealed record LocalDrawingFile(string Path,string Kind,string Sha256,long Bytes);
internal sealed record LocalDrawingLink(string Token,long RowVersion,LocalDrawingFile File,string LinkedAt);
internal sealed record LocalDrawingState(long RowVersion,bool Archived,LocalDrawingLink? Link) {
 internal bool CanUse=>Link is {} l&&l.RowVersion==RowVersion&&LocalDrawingPolicy.ValidToken(l.Token)&&LocalDrawingPolicy.ValidMeta(l.File);
 internal string CurrentToken=>Link?.Token??"";
}
internal readonly record struct DrawingImageSize(int Width,int Height);
internal static class LocalDrawingPolicy {
 internal const long MaxPreviewBytes=64L*1024*1024,MaxCadBytes=256L*1024*1024,MaxPixels=32_000_000;
 internal const int MaxSide=16_000,MaxPath=1024;
 const string InvalidPathChars="<>:\"|?*/";
 static bool IsReserved(string segment){
  var stem=segment.Split('.')[0].TrimEnd().ToUpperInvariant();
  return stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$"||
   (stem.Length==4&&(stem.StartsWith("COM",StringComparison.Ordinal)||stem.StartsWith("LPT",StringComparison.Ordinal))&&"123456789¹²³".Contains(stem[3]));
 }
 internal static bool ValidPath(string? path){
  if(path==null||path.Length<4||path.Length>MaxPath||!char.IsAsciiLetter(path[0])||path[1]!=':'||path[2]!='\\')return false;
  foreach(var s in path[3..].Split('\\')){
   if(s.Length==0||s is "." or ".."||s.EndsWith(' ')||s.EndsWith('.')||IsReserved(s)||s.Any(c=>char.IsControl(c)||InvalidPathChars.Contains(c)))return false;
  }
  return true;
 }
 internal static string? TryKind(string path){
  if(!ValidPath(path))return null;var name=path[(path.LastIndexOf('\\')+1)..];int dot=name.LastIndexOf('.');if(dot<1)return null;
  return name[dot..].ToLowerInvariant() switch {
   ".pdf"=>"pdf",".png"=>"png",".jpg" or ".jpeg"=>"jpeg",
   ".sldprt" or ".sldasm" or ".slddrw" or ".eprt" or ".easm" or ".edrw"=>"cad",
   ".step" or ".stp"=>"step",".dxf" or ".dwg"=>"drawing2d",_=>null
  };
 }
 internal static bool IsPreview(string kind)=>kind is "pdf" or "png" or "jpeg";
 internal static long MaxBytes(string kind)=>IsPreview(kind)?MaxPreviewBytes:MaxCadBytes;
 static bool Hex(string? value,int n)=>value!=null&&value.Length==n&&value.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
 internal static bool ValidToken(string? token)=>Hex(token,32);
 internal static bool ValidExpectedToken(string? token)=>token==""||ValidToken(token);
 internal static bool ValidMeta(LocalDrawingFile? f)=>f!=null&&TryKind(f.Path) is {} kind&&kind==f.Kind&&Hex(f.Sha256,64)&&f.Bytes>0&&f.Bytes<=MaxBytes(f.Kind);
 static DrawingImageSize Size(uint w,uint h){
  if(w<1||h<1||w>MaxSide||h>MaxSide||(long)w*h>MaxPixels)throw new InvalidDataException("Drawing image dimensions outside limit.");
  return new((int)w,(int)h);
 }
 // Header probes are bounded guards, not a full PDF/CAD parser or a CAD authenticity assertion.
 internal static DrawingImageSize ReadHeader(Stream source,string kind){
  if(!source.CanSeek||source.Length<3||source.Length>MaxBytes(kind))throw new InvalidDataException("Drawing file size.");
  source.Position=0;
  try{
   Span<byte> h=stackalloc byte[32];int len=(int)Math.Min(h.Length,source.Length);source.ReadExactly(h[..len]);var p=h[..len];
   if(kind=="pdf"){if(!p.StartsWith("%PDF-"u8))throw new InvalidDataException("Not a PDF header.");return default;}
   if(kind=="png"){
    if(len<24||!p[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||BinaryPrimitives.ReadUInt32BigEndian(p[8..12])!=13||!p[12..16].SequenceEqual("IHDR"u8))throw new InvalidDataException("Not a PNG header.");
    return Size(BinaryPrimitives.ReadUInt32BigEndian(p[16..20]),BinaryPrimitives.ReadUInt32BigEndian(p[20..24]));
   }
   if(kind=="jpeg"){source.Position=0;return JpegSize(source);}
   if(kind=="step"){
    if(!Encoding.UTF8.GetString(p).TrimStart('\uFEFF',' ','\r','\n','\t').StartsWith("ISO-10303-21;",StringComparison.Ordinal))throw new InvalidDataException("Not a STEP text header.");return default;
   }
   if(kind is not ("cad" or "drawing2d")||p.StartsWith("MZ"u8)||p.StartsWith(new byte[]{0x7f,69,76,70}))throw new InvalidDataException("Unsupported external drawing file.");
   return default;
  }finally{source.Position=0;}
 }
 static DrawingImageSize JpegSize(Stream s){
  if(s.ReadByte()!=0xff||s.ReadByte()!=0xd8)throw new InvalidDataException("Not a JPEG header.");
  const long headerLimit=1024*1024;
  int B(){if(s.Position>=headerLimit)throw new InvalidDataException("JPEG header limit.");int b=s.ReadByte();if(b<0)throw new EndOfStreamException();return b;}
  int N()=>B()*256+B();
  while(s.Position<Math.Min(s.Length,headerLimit)){
   if(B()!=0xff)throw new InvalidDataException("Invalid JPEG marker.");int mark;do mark=B();while(mark==0xff);
   if(mark is 0 or 0xd8 or 0xd9 or 0xda or 1||mark is >=0xd0 and <=0xd7)break;
   int n=N();if(n<2||s.Position+n-2>Math.Min(s.Length,headerLimit))throw new InvalidDataException("Invalid JPEG segment.");
   if(mark is 0xc0 or 0xc1 or 0xc2){
    if(n<8||B()!=8)throw new InvalidDataException("Unsupported JPEG frame.");int height=N(),width=N();return Size((uint)width,(uint)height);
   }
   s.Position+=n-2;
  }
  throw new InvalidDataException("JPEG frame not found within header limit.");
 }
}
