using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace CertDesk.Client;
internal sealed class LocalDrawingAccess:IDisposable {
 const uint ReadAttributes=0x80,GenericRead=0x80000000,FileShareRead=1,FileShareWrite=2,OpenExisting=3,
  OpenNoRecall=0x00100000,OpenReparsePoint=0x00200000,BackupSemantics=0x02000000,DirectoryAttr=0x10,DeviceAttr=0x40,ReparseAttr=0x400,
  OfflineAttr=0x1000,RecallOnOpenAttr=0x40000,RecallOnDataAccessAttr=0x400000,OpenWithExec=4,FileIdInfo=18,DiskType=1;
 // V1 only accepts known ordinary local attributes. Sparse, virtual, temporary, cloud-pinned/unpinned or unknown attributes stay outside this gate.
 const uint OrdinaryMask=0x1|0x2|0x4|DirectoryAttr|0x20|0x80|0x800|0x2000|0x4000|0x8000|0x20000;
 [StructLayout(LayoutKind.Sequential)]
 struct FileInfoNative { public uint Attributes; public System.Runtime.InteropServices.ComTypes.FILETIME Creation,Access,Write; public uint Volume,HighSize,LowSize,NumberOfLinks,IndexHigh,IndexLow; }
 [StructLayout(LayoutKind.Sequential)]
 struct FileIdNative {public ulong Volume,IndexLow,IndexHigh;}
 // FILE_ID_DESCRIPTOR: DWORD size, FILE_ID_TYPE, 16-byte union. NTFS uses FileIdType (64-bit); ReFS uses ExtendedFileIdType.
 [StructLayout(LayoutKind.Sequential)]
 struct FileIdDescriptor {public uint Size,Type;public ulong Low,High;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct FindDataNative {
  public uint Attributes;public System.Runtime.InteropServices.ComTypes.FILETIME Creation,Access,Write;
  public uint HighSize,LowSize,Reserved0,Reserved1;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string Name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=14)]public string AlternateName;
 }
 readonly record struct FileProof(ulong Volume,ulong IndexLow,ulong IndexHigh,uint LegacyVolume,uint LegacyIndexLow,uint LegacyIndexHigh,uint Attributes,ulong Size);
 sealed record HeldPath(string Path,bool Directory,SafeFileHandle Handle,FileProof Proof);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct OpenAsInfo {
  [MarshalAs(UnmanagedType.LPWStr)]public string File;
  [MarshalAs(UnmanagedType.LPWStr)]public string? Class;
  public uint Flags;
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
 static extern SafeFileHandle CreateFileW(string name,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
 static extern IntPtr FindFirstFileW(string name,out FindDataNative data);
 [DllImport("kernel32.dll",SetLastError=true,ExactSpelling=true)]
 [return:MarshalAs(UnmanagedType.Bool)]static extern bool FindClose(IntPtr find);
 [DllImport("kernel32.dll",SetLastError=true,ExactSpelling=true)]
 static extern SafeFileHandle OpenFileById(SafeFileHandle volumeHint,ref FileIdDescriptor id,uint access,uint share,IntPtr security,uint flags);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
 [return:MarshalAs(UnmanagedType.Bool)]static extern bool GetVolumeInformationByHandleW(SafeFileHandle h,IntPtr name,uint capacity,out uint serial,out uint maxComponent,out uint flags,StringBuilder fileSystem,uint fileSystemCapacity);
 [DllImport("kernel32.dll",SetLastError=true,ExactSpelling=true)]
 static extern uint GetFileType(SafeFileHandle h);
 [DllImport("kernel32.dll",SetLastError=true,ExactSpelling=true)]
 [return:MarshalAs(UnmanagedType.Bool)]static extern bool GetFileInformationByHandle(SafeFileHandle h,out FileInfoNative info);
 [DllImport("kernel32.dll",SetLastError=true,ExactSpelling=true)]
 [return:MarshalAs(UnmanagedType.Bool)]static extern bool GetFileInformationByHandleEx(SafeFileHandle h,uint infoClass,out FileIdNative info,uint bytes);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
 static extern uint GetFinalPathNameByHandleW(SafeFileHandle h,StringBuilder name,uint size,uint flags);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int SHOpenWithDialog(IntPtr hwnd,ref OpenAsInfo info);
 readonly List<HeldPath> ancestors;
 readonly FileStream stream;
 readonly FileProof proof;
 bool disposed;
 internal LocalDrawingFile Meta{get;}
 internal DrawingImageSize ImageSize{get;}
 internal Stream Content{get{Revalidate();return stream;}}
 LocalDrawingAccess(List<HeldPath> parents,FileStream source,FileProof original,LocalDrawingFile meta,DrawingImageSize dimensions){ancestors=parents;stream=source;proof=original;Meta=meta;ImageSize=dimensions;}
 internal static bool OrdinaryAttributes(uint attributes,bool directory)=>attributes!=0&&(attributes&~OrdinaryMask)==0&&
  (attributes&(DeviceAttr|ReparseAttr|OfflineAttr|RecallOnOpenAttr|RecallOnDataAccessAttr))==0&&((attributes&DirectoryAttr)!=0)==directory&&
  ((attributes&0x80)==0||attributes==0x80);
 // RECALL_ON_OPEN is documented only in directory enumeration classes (its numeric value also denotes EA in other contexts).
 // Check the exact non-root name in its directory before metadata open; the same bit from a handle is conservatively rejected.
 internal sealed class InitialPathMissing:IOException{}
 static void CheckEntry(string path,bool directory,bool initialLookup=false){
  if(path.Length==3&&directory)return; // volume root has no parent directory entry; its metadata handle is still checked.
  var find=FindFirstFileW(path,out var info);int error=Marshal.GetLastPInvokeError();
  if(find==new IntPtr(-1)||find==IntPtr.Zero){
   // Only the first metadata lookup may report absence. A later changed/inaccessible entry remains a generic safety failure.
   if(initialLookup&&error is 2 or 3)throw new InitialPathMissing();
   throw new IOException("Drawing directory entry is inaccessible.");
  }
  try{
   if(!OrdinaryAttributes(info.Attributes,directory)||!String.Equals(info.Name,Path.GetFileName(path),StringComparison.OrdinalIgnoreCase))
    throw new IOException("Drawing directory entry is not ordinary local data.");
  }finally{if(!FindClose(find))throw new IOException("Drawing directory lookup could not be closed.");}
 }
 static FileProof CheckHandle(SafeFileHandle h,string expected,bool directory){
  if(h.IsInvalid||h.IsClosed||GetFileType(h)!=DiskType||!GetFileInformationByHandle(h,out var info)||!OrdinaryAttributes(info.Attributes,directory)||(!directory&&info.NumberOfLinks!=1)||
   !GetFileInformationByHandleEx(h,FileIdInfo,out var id,(uint)Marshal.SizeOf<FileIdNative>())||(id.IndexLow==0&&id.IndexHigh==0))throw new IOException("Unsafe local drawing handle.");
  var b=new StringBuilder(LocalDrawingPolicy.MaxPath+32);uint n=GetFinalPathNameByHandleW(h,b,(uint)b.Capacity,0);
  if(n==0||n>=b.Capacity)throw new IOException("Drawing path could not be verified.");
  var path=b.ToString();if(!path.StartsWith(@"\\?\",StringComparison.Ordinal)||!String.Equals(path[4..].TrimEnd('\\'),expected.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))throw new IOException("Drawing path resolved elsewhere.");
  CheckEntry(expected,directory);
  return new(id.Volume,id.IndexLow,id.IndexHigh,info.Volume,info.IndexLow,info.IndexHigh,info.Attributes,((ulong)info.HighSize<<32)|info.LowSize);
 }
 static SafeFileHandle OpenMetadata(string path,bool directory,out FileProof proof){
  CheckEntry(path,directory,initialLookup:true);
  var h=CreateFileW(path,ReadAttributes,directory?FileShareRead|FileShareWrite:FileShareRead,IntPtr.Zero,OpenExisting,OpenNoRecall|OpenReparsePoint|(directory?BackupSemantics:0),IntPtr.Zero);
  try{proof=CheckHandle(h,path,directory);return h;}catch{h.Dispose();throw;}
 }
 static SafeFileHandle OpenVerifiedData(SafeFileHandle metadata,FileProof proof){
  var fs=new StringBuilder(32);
  if(!GetVolumeInformationByHandleW(metadata,IntPtr.Zero,0,out _,out _,out _,fs,(uint)fs.Capacity))
   throw new IOException("Drawing filesystem could not be verified.");
  uint type;
  if(String.Equals(fs.ToString(),"NTFS",StringComparison.OrdinalIgnoreCase)){
   var legacy=((ulong)proof.LegacyIndexHigh<<32)|proof.LegacyIndexLow;
   if(legacy==0||proof.IndexHigh!=0||proof.IndexLow!=legacy)throw new IOException("Drawing file ID mismatch.");
   type=0;
  }else if(String.Equals(fs.ToString(),"ReFS",StringComparison.OrdinalIgnoreCase)){type=2;}
  else throw new IOException("Unsupported local drawing filesystem.");
  var id=new FileIdDescriptor{Size=(uint)Marshal.SizeOf<FileIdDescriptor>(),Type=type,Low=proof.IndexLow,High=proof.IndexHigh};
  // metadata is both the volume hint and a retained share-read pin on the verified object. Never reopen the pathname.
  var h=OpenFileById(metadata,ref id,GenericRead,FileShareRead,IntPtr.Zero,OpenNoRecall|OpenReparsePoint);
  int error=Marshal.GetLastPInvokeError();
  if(!h.IsInvalid)return h;
  h.Dispose();throw new IOException($"Drawing file-ID open failed (Win32 {error}).");
 }
 static void VerifyHeld(List<HeldPath> held){
  foreach(var p in held)if(CheckHandle(p.Handle,p.Path,p.Directory)!=p.Proof)throw new IOException("Drawing metadata changed.");
 }
 void Revalidate(){
  if(disposed)throw new ObjectDisposedException(nameof(LocalDrawingAccess));
  VerifyHeld(ancestors);
  if(CheckHandle(stream.SafeFileHandle,Meta.Path,false)!=proof||stream.Length!=Meta.Bytes)throw new IOException("Drawing identity changed.");
 }
 // OPEN_NO_RECALL is a request to the storage layer, not an absolute guarantee about arbitrary filters/providers.
 // Metadata and retained file identity must both pass before payload access. No name-based data-open fallback.
 internal static LocalDrawingAccess Acquire(string input,CancellationToken ct){
  if(!OperatingSystem.IsWindows()||LocalDrawingPolicy.TryKind(input) is not {} kind)throw new InvalidDataException("Unsupported drawing path.");
  string full=Path.GetFullPath(input),root=Path.GetPathRoot(full)??"";
  if(!String.Equals(input,full,StringComparison.OrdinalIgnoreCase)||root.Length!=3||new DriveInfo(root).DriveType!=DriveType.Fixed)throw new IOException("Use a regular fixed local drawing path.");
  var directories=new Stack<string>();for(string? p=Path.GetDirectoryName(full);p!=null;p=Path.GetDirectoryName(p))directories.Push(p);
  var held=new List<HeldPath>();SafeFileHandle? leaf=null;FileStream? read=null;
  try{
   while(directories.Count>0){ct.ThrowIfCancellationRequested();var path=directories.Pop();var parent=OpenMetadata(path,true,out var parentProof);held.Add(new(path,true,parent,parentProof));}
   ct.ThrowIfCancellationRequested();
   var metadata=OpenMetadata(full,false,out var proof);held.Add(new(full,false,metadata,proof));
   if(proof.Size<1||proof.Size>(ulong)LocalDrawingPolicy.MaxBytes(kind))throw new InvalidDataException("Drawing file size.");
   VerifyHeld(held);
   ct.ThrowIfCancellationRequested();
   // The selected object is pinned; independently compare every identity/path/attribute field on the data handle before reading.
   leaf=OpenVerifiedData(metadata,proof);
   if(CheckHandle(leaf,full,false)!=proof)throw new IOException("Drawing identity changed before reading.");
   VerifyHeld(held);
   ct.ThrowIfCancellationRequested();
   read=new FileStream(leaf,FileAccess.Read);leaf=null;
   long size=read.Length;if(size!=(long)proof.Size)throw new IOException("Drawing size changed.");
   var dimensions=LocalDrawingPolicy.ReadHeader(read,kind);
   using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);var buf=new byte[128*1024];long got=0;int count;
   while((count=read.Read(buf,0,buf.Length))>0){ct.ThrowIfCancellationRequested();got+=count;if(got>size)throw new IOException("Drawing changed during read.");sha.AppendData(buf,0,count);}
   ct.ThrowIfCancellationRequested();if(got!=size||read.Length!=size)throw new IOException("Drawing changed during read.");
   read.Position=0;VerifyHeld(held);if(CheckHandle(read.SafeFileHandle,full,false)!=proof)throw new IOException("Drawing identity changed during read.");
   var meta=new LocalDrawingFile(full,kind,Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant(),size);
   if(!LocalDrawingPolicy.ValidMeta(meta))throw new InvalidDataException("Drawing metadata.");
   var result=new LocalDrawingAccess(held,read,proof,meta,dimensions);read=null;return result;
  }catch{
   read?.Dispose();leaf?.Dispose();for(int i=held.Count-1;i>=0;i--)held[i].Handle.Dispose();throw;
  }
 }
 internal bool Matches(LocalDrawingFile expected)=>!disposed&&Meta.Bytes==expected.Bytes&&Meta.Kind==expected.Kind&&String.Equals(Meta.Path,expected.Path,StringComparison.OrdinalIgnoreCase)&&String.Equals(Meta.Sha256,expected.Sha256,StringComparison.Ordinal);
 internal int OpenWith(IntPtr owner){
  if(disposed||LocalDrawingPolicy.IsPreview(Meta.Kind))throw new InvalidOperationException("Not an external drawing.");
  Revalidate();
  // Open With is an explicit Windows chooser. BOMDesk does not specify a default app, a viewer executable, a command line or an installer.
  var info=new OpenAsInfo{File=Meta.Path,Class=null,Flags=OpenWithExec};return SHOpenWithDialog(owner,ref info);
 }
 public void Dispose(){if(disposed)return;disposed=true;try{stream.Dispose();}finally{for(int i=ancestors.Count-1;i>=0;i--)ancestors[i].Handle.Dispose();}}
}
