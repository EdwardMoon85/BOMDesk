using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
namespace CertDesk.Integration.Client;
// Windows.Data.Pdf, IAsyncInfo and IStream are Windows SDK ABIs. No alternate viewer process or internet.
internal static partial class NativePdfPage {
 [DllImport("combase.dll")]static extern int RoInitialize(uint mode);
 [DllImport("combase.dll")]static extern void RoUninitialize();
 [DllImport("combase.dll",CharSet=CharSet.Unicode)]static extern int WindowsCreateString(string s,uint length,out IntPtr value);
 [DllImport("combase.dll")]static extern int WindowsDeleteString(IntPtr s);
 [DllImport("combase.dll")]static extern int RoGetActivationFactory(IntPtr s,ref Guid iid,out IntPtr result);
 [DllImport("combase.dll")]static extern int RoActivateInstance(IntPtr s,out IntPtr result);
 [DllImport("shcore.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int CreateRandomAccessStreamOnFile(string file,uint access,ref Guid iid,out IntPtr stream);
 [DllImport("shcore.dll")]static extern int CreateRandomAccessStreamOverStream(IntPtr stm,uint options,ref Guid iid,out IntPtr stream);
 [DllImport("ole32.dll")]static extern int CreateStreamOnHGlobal(IntPtr memory,[MarshalAs(UnmanagedType.Bool)]bool free,out IntPtr stm);
 delegate int Obj(IntPtr self,out IntPtr value);delegate int IntInObj(IntPtr self,uint i,out IntPtr v);delegate int From(IntPtr self,IntPtr input,out IntPtr v);
 delegate int With(IntPtr self,IntPtr dest,IntPtr options,out IntPtr op);delegate int Number(IntPtr self,out uint v);delegate int SetN(IntPtr self,uint i);
 delegate int Empty(IntPtr self);delegate int Seek(IntPtr self,long off,uint origin,out ulong at);delegate int Read(IntPtr self,IntPtr buffer,uint n,out uint got);
 [StructLayout(LayoutKind.Sequential)]struct SizeF{public float Width,Height;} delegate int SizeOut(IntPtr self,out SizeF value);
 static T Fn<T>(IntPtr p,int ix) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(p),ix*IntPtr.Size));
 static void Ok(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
 sealed class Rc(IntPtr p,int close=0):IDisposable{public readonly IntPtr P=p;public void Dispose(){if(P==IntPtr.Zero)return;try{if(close!=0){Guid iid=close==1?new("30d5a829-7fa4-4026-83bb-d75bae4ea99e"):new("00000036-0000-0000-c000-000000000046");if(Marshal.QueryInterface(P,in iid,out var q)>=0)try{if(close==1)Fn<Empty>(q,6)(q);else if(Fn<Number>(q,7)(q,out var st)>=0&&st!=0)Fn<Empty>(q,10)(q);}finally{Marshal.Release(q);}}}finally{Marshal.Release(P);}}}
 static Rc Factory(string name,string id,bool activation=false){Ok(WindowsCreateString(name,(uint)name.Length,out var hs));try{Guid g=new(id);if(!activation){Ok(RoGetActivationFactory(hs,ref g,out var o));return new(o);}Ok(RoActivateInstance(hs,out var obj));using var a=new Rc(obj);Ok(Marshal.QueryInterface(obj,in g,out var got));return new(got);}finally{WindowsDeleteString(hs);}}
 static void Wait(IntPtr op,CancellationToken ct){Guid asyncInfo=new("00000036-0000-0000-c000-000000000046");Ok(Marshal.QueryInterface(op,in asyncInfo,out var ip));using var i=new Rc(ip);var sw=System.Diagnostics.Stopwatch.StartNew();while(true){Ok(Fn<Number>(ip,7)(ip,out var status));if(status==1)return;if(status==2)throw new OperationCanceledException();if(status==3){Ok(Fn<Number>(ip,8)(ip,out var err));Ok(unchecked((int)err));throw new InvalidDataException("PDF operation failed");}if(ct.IsCancellationRequested||sw.Elapsed>TimeSpan.FromSeconds(20)){Fn<Empty>(ip,9)(ip);ct.ThrowIfCancellationRequested();throw new IOException("PDF render timeout");}Thread.Sleep(10);}}
 internal sealed record Result(BitmapSource Bitmap,int Pages,int Selected);
 internal sealed record Raster(byte[] Bytes,int Pages,int Selected);
 internal static Result Decode(Raster r){using var ms=new MemoryStream(r.Bytes,false);var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=ms;image.EndInit();image.Freeze();return new(image,r.Pages,r.Selected);}
 internal static Raster Render(string file,int index,CancellationToken ct){ct.ThrowIfCancellationRequested();int init=RoInitialize(1);if(init!=unchecked((int)0x80010106))Ok(init);
 try{Guid random=new("905a0fe1-bc53-11df-8c49-001e4fc686da");
 using var fac=Factory("Windows.Data.Pdf.PdfDocument","433a0b5f-c007-4788-90f2-08143d922599");Ok(CreateRandomAccessStreamOnFile(file,0,ref random,out var raw));using var source=new Rc(raw,1);
 Ok(Fn<From>(fac.P,8)(fac.P,source.P,out var o));using var load=new Rc(o,2);Wait(o,ct);Ok(Fn<Obj>(o,8)(o,out var pdf));using var document=new Rc(pdf);
 Ok(Fn<Number>(pdf,7)(pdf,out var pages));if(index<0||index>=pages||pages>100000)throw new InvalidDataException("PDF page range");Ok(Fn<IntInObj>(pdf,6)(pdf,(uint)index,out var page));using var pg=new Rc(page,1);Ok(Fn<SizeOut>(page,10)(page,out var sz));if(!float.IsFinite(sz.Width)||!float.IsFinite(sz.Height)||sz.Width<=0||sz.Height<=0)throw new InvalidDataException("Invalid PDF size");
 using var opts=Factory("Windows.Data.Pdf.PdfPageRenderOptions","3c98056f-b7cf-4c29-9a04-52d90267f425",true);float scale=Math.Min(1280f/sz.Width,1600f/sz.Height);Ok(Fn<SetN>(opts.P,9)(opts.P,(uint)Math.Max(1,Math.Round(sz.Width*scale))));Ok(Fn<SetN>(opts.P,11)(opts.P,(uint)Math.Max(1,Math.Round(sz.Height*scale))));
 Ok(CreateStreamOnHGlobal(IntPtr.Zero,true,out var mem));using var stream=new Rc(mem);Ok(CreateRandomAccessStreamOverStream(mem,0,ref random,out var ras));using var output=new Rc(ras,1);
 Ok(Fn<With>(page,7)(page,ras,opts.P,out var act));using var render=new Rc(act,2);Wait(act,ct);Ok(Fn<Empty>(act,8)(act));ct.ThrowIfCancellationRequested();
 Ok(Fn<Seek>(mem,5)(mem,0,2,out var bytes));if(bytes<32||bytes>24*1024*1024)throw new InvalidDataException("PDF raster size");Ok(Fn<Seek>(mem,5)(mem,0,0,out _));IntPtr b=Marshal.AllocHGlobal((int)bytes);try{Ok(Fn<Read>(mem,3)(mem,b,(uint)bytes,out var got));if(got!=bytes)throw new EndOfStreamException();byte[] data=new byte[got];Marshal.Copy(b,data,0,data.Length);return new(data,(int)pages,index);}finally{Marshal.FreeHGlobal(b);}
 }finally{if(init>=0)RoUninitialize();}}
}