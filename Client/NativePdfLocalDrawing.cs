using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
namespace CertDesk.Integration.Client;
// Drawing-only verified-stream source and early page cap. Legacy certificate Render(string,...) remains unchanged.
internal static partial class NativePdfPage {
 delegate int Write(IntPtr self,IntPtr buffer,uint n,out uint written);
 delegate int SetLength(IntPtr self,ulong bytes);
 internal static Raster RenderDrawing(Stream source,long expectedSize,string expectedSha256,int index,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  if(!source.CanRead||!source.CanSeek||source.Length!=expectedSize||expectedSize<1||expectedSize>LocalDrawingPolicy.MaxPreviewBytes||index<0)
   throw new InvalidDataException("Drawing PDF source bounds.");
  source.Position=0;
  int init=RoInitialize(1);if(init!=unchecked((int)0x80010106))Ok(init);
  try{
   Guid random=new("905a0fe1-bc53-11df-8c49-001e4fc686da");
   // No filename is reopened. Copy only the bytes from the verified held stream into a bounded COM memory stream.
   Ok(CreateStreamOnHGlobal(IntPtr.Zero,true,out var inputMem));using var heldInput=new Rc(inputMem);
   Ok(Fn<SetLength>(inputMem,6)(inputMem,(ulong)expectedSize));
   using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
   var buffer=new byte[128*1024];IntPtr native=Marshal.AllocHGlobal(buffer.Length);
   try{
    long remaining=expectedSize;
    while(remaining>0){
     ct.ThrowIfCancellationRequested();int count=source.Read(buffer,0,(int)Math.Min(buffer.Length,remaining));if(count<1)throw new EndOfStreamException();
     Marshal.Copy(buffer,0,native,count);Ok(Fn<Write>(inputMem,4)(inputMem,native,(uint)count,out var written));
     if(written!=count)throw new IOException("Drawing PDF input stream was not copied.");
     digest.AppendData(buffer,0,count);remaining-=count;
    }
   }finally{Marshal.FreeHGlobal(native);}
   ct.ThrowIfCancellationRequested();
   if(source.Length!=expectedSize||source.Position!=expectedSize||!String.Equals(Convert.ToHexString(digest.GetHashAndReset()).ToLowerInvariant(),expectedSha256,StringComparison.Ordinal))throw new IOException("Drawing PDF source changed.");
   Ok(Fn<Seek>(inputMem,5)(inputMem,0,0,out _));
   Ok(CreateRandomAccessStreamOverStream(inputMem,0,ref random,out var inputRaw));using var input=new Rc(inputRaw,1);
   using var fac=Factory("Windows.Data.Pdf.PdfDocument","433a0b5f-c007-4788-90f2-08143d922599");
   Ok(Fn<From>(fac.P,8)(fac.P,input.P,out var o));using var load=new Rc(o,2);Wait(o,ct);Ok(Fn<Obj>(o,8)(o,out var pdf));using var document=new Rc(pdf);
   Ok(Fn<Number>(pdf,7)(pdf,out var pages));
   if(pages<1||pages>1000||index>=pages)throw new InvalidDataException("Drawing PDF page limit.");
   ct.ThrowIfCancellationRequested();
   Ok(Fn<IntInObj>(pdf,6)(pdf,(uint)index,out var page));using var pg=new Rc(page,1);
   Ok(Fn<SizeOut>(page,10)(page,out var sz));if(!float.IsFinite(sz.Width)||!float.IsFinite(sz.Height)||sz.Width<=0||sz.Height<=0)throw new InvalidDataException("Invalid PDF size");
   using var opts=Factory("Windows.Data.Pdf.PdfPageRenderOptions","3c98056f-b7cf-4c29-9a04-52d90267f425",true);
   float scale=Math.Min(1280f/sz.Width,1600f/sz.Height);
   Ok(Fn<SetN>(opts.P,9)(opts.P,(uint)Math.Max(1,Math.Round(sz.Width*scale))));
   Ok(Fn<SetN>(opts.P,11)(opts.P,(uint)Math.Max(1,Math.Round(sz.Height*scale))));
   Ok(CreateStreamOnHGlobal(IntPtr.Zero,true,out var mem));using var stream=new Rc(mem);
   Ok(CreateRandomAccessStreamOverStream(mem,0,ref random,out var ras));using var output=new Rc(ras,1);
   Ok(Fn<With>(page,7)(page,ras,opts.P,out var act));using var render=new Rc(act,2);Wait(act,ct);Ok(Fn<Empty>(act,8)(act));ct.ThrowIfCancellationRequested();
   Ok(Fn<Seek>(mem,5)(mem,0,2,out var bytes));if(bytes<32||bytes>24*1024*1024)throw new InvalidDataException("PDF raster size");
   Ok(Fn<Seek>(mem,5)(mem,0,0,out _));IntPtr b=Marshal.AllocHGlobal((int)bytes);
   try{Ok(Fn<Read>(mem,3)(mem,b,(uint)bytes,out var got));if(got!=bytes)throw new EndOfStreamException();byte[] data=new byte[got];Marshal.Copy(b,data,0,data.Length);return new(data,(int)pages,index);}finally{Marshal.FreeHGlobal(b);}
  }finally{if(init>=0)RoUninitialize();}
 }
}
