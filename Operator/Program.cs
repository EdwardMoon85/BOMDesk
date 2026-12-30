using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

internal static class Program {
 const string Prev="512e39ac6c807b486c6a9fbec21d638d00f0bd5ebf620085dad372f8932ea83b",Current="c42297b1e96403ed6390ea1210fedc68e1eba1f7600f3ea0f99f2015cfbc0f41";
 static readonly string[] Files=["CertDesk.Local.exe","Client/CertDesk.Client.deps.json","Client/CertDesk.Client.dll","Client/CertDesk.Client.exe","Client/CertDesk.Client.runtimeconfig.json","Server/Server.deps.json","Server/Server.dll","Server/Server.exe","Server/Server.runtimeconfig.json","Server/Server.staticwebassets.endpoints.json"];
 static readonly string Kit=Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
 static string Safe(string p){p=Path.GetFullPath(p);if(p.StartsWith(@"\\",StringComparison.Ordinal))throw new IOException("로컬 디스크에서만 실행하세요."); for(string? q=p;q!=null;q=Path.GetDirectoryName(q)){if((File.Exists(q)||Directory.Exists(q)) && (File.GetAttributes(q)&FileAttributes.ReparsePoint)!=0)throw new IOException("연결된 디렉터리는 쓸 수 없습니다.");}return p;}
 static string Join(string p,string f)=>Safe(Path.Combine(p,f));
 static string Sha(Stream s)=>Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
 static string Sha(string path){using var s=File.OpenRead(path);return Sha(s);}
 static string Archive(string h)=>Join(Kit,h switch {Prev=>"previous-x64.zip",Current=>"candidate-x64.zip",_=> throw new IOException("알 수 없는 버전입니다.")});
 static string Active(string root){var v=File.ReadAllText(Join(root,"active.sha256")).Trim();_ = Archive(v);return v;}
 static void VerifyArchive(string hash,string? installed=null,string? fresh=null){
  string zip=Archive(hash);using var fs= new FileStream(zip,FileMode.Open,FileAccess.Read,FileShare.Read);
  if(Sha(fs)!=hash)throw new IOException("원본 ZIP 해시가 다릅니다. 설치하지 않았습니다.");fs.Position=0;
  using var z=new ZipArchive(fs,ZipArchiveMode.Read);var entries=z.Entries.Where(e=>e.Name.Length>0).ToArray();
  if(!entries.Select(e=>e.FullName).Order().SequenceEqual(Files.Order(),StringComparer.Ordinal))throw new IOException("프로그램 파일 목록이 다릅니다.");
  if(installed!=null){var actual=new HashSet<string>(StringComparer.Ordinal);
   foreach(var dir in new[]{"","Client","Server"}){
    var path=dir==""?Safe(installed):Join(installed,dir);
    foreach(var entry in Directory.EnumerateFileSystemEntries(path)){Safe(entry);string rel=Path.GetRelativePath(installed,entry).Replace('\\','/');
     if(Directory.Exists(entry)){if(rel!="Client"&&rel!="Server")throw new IOException("프로그램 폴더에 알 수 없는 경로가 있습니다.");}
     else actual.Add(rel);}
   }
   if(!actual.SetEquals(Files))throw new IOException("설치된 버전의 파일 수가 다릅니다. 수정·삭제하지 않았습니다.");
  }
  foreach(var e in entries){using var stream=e.Open();if(fresh!=null){var path=Join(fresh,e.FullName);Directory.CreateDirectory(Path.GetDirectoryName(path)!);using var dest=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);stream.CopyTo(dest);dest.Flush(true);}
   else if(installed!=null&&Sha(stream)!=Sha(Join(installed,e.FullName)))throw new IOException("설치된 파일 해시가 다릅니다: "+e.FullName);}
 }
 static void SetActive(string root,string hash){string tmp=Join(root,"activate-"+Guid.NewGuid().ToString("N")+".tmp");try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(Encoding.ASCII.GetBytes(hash));f.Flush(true);}File.Move(tmp,Join(root,"active.sha256"),true);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
 static void Stage(string r,string h,bool rollback){
  string store=Join(r,"versions");Directory.CreateDirectory(store);var dst=Join(store,h);VerifyArchive(h);
  if(!Directory.Exists(dst)){if(rollback)throw new IOException("검증한 이전판이 없습니다. 먼저 ‘이전판 설치’를 실행하세요.");var fresh=Join(store,"stage-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(fresh);
   VerifyArchive(h,fresh:fresh);VerifyArchive(h,fresh);Directory.Move(fresh,dst);}
  VerifyArchive(h,dst);SetActive(r,h);Console.WriteLine("ACTIVE "+h);
 }
 static void Uninstall(string r){string store=Join(r,"versions");var have=new List<string>();foreach(var h in new[]{Prev,Current}){var p=Join(store,h);if(Directory.Exists(p)){VerifyArchive(h,p);have.Add(p);}}
  foreach(var p in have){foreach(var f in Files)File.Delete(Join(p,f));foreach(var f in new[]{"Client","Server"})Directory.Delete(Join(p,f),false);Directory.Delete(p,false);}
  File.Delete(Join(r,"active.sha256"));Console.WriteLine("UNINSTALLED: 프로그램만 제거. data 및 기타 파일 보존.");}
 static void Launch(string r,string active){
  if(active!=Current)throw new IOException("The previous package uses a legacy local HTTP service. Install the current standalone build for offline use.");
  var dst=Join(Join(r,"versions"),active);VerifyArchive(active,dst);
  var db=Join(Join(r,"data"),"local-review.sqlite");var exe=Join(dst,"Client/CertDesk.Client.exe");
  var psi=new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe)!,UseShellExecute=false,CreateNoWindow=true};
  foreach(var k in psi.Environment.Keys.Where(k=>k.StartsWith("CERTDESK_",StringComparison.OrdinalIgnoreCase)||k=="BOMDESK_LOCAL_PATH").ToArray())psi.Environment.Remove(k);
  psi.Environment["BOMDESK_REVIEW_SETTINGS"]=Join(r,"settings");psi.Environment["BOMDESK_LOCAL_PATH"]=db;
  psi.ArgumentList.Add("--bom-local");psi.ArgumentList.Add(db);
  using var client=Process.Start(psi)??throw new IOException("Could not open standalone BOMDesk.");client.WaitForExit();if(client.ExitCode!=0)throw new IOException("Standalone client exited "+client.ExitCode);
 }
 static void DbCommand(string exe,string src,string op,string dest){
  var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(exe)!};
  psi.ArgumentList.Add(op=="--backup"?"--bom-local-backup":"--bom-local-check");if(op=="--backup")psi.ArgumentList.Add(src);psi.ArgumentList.Add(dest);
  using var proc=Process.Start(psi)??throw new IOException("Could not verify local SQLite.");var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();if(!proc.WaitForExit(60000)){proc.Kill();throw new IOException("Local DB verification timed out.");}Task.WaitAll(stdout,stderr);if(proc.ExitCode!=0)throw new IOException("Local DB verification failed; existing data was not overwritten.");
 }

 static string Backup(string root){var hash=Active(root);if(hash!=Current)throw new IOException("Install current standalone package for local SQLite operations.");var dest=Join(Join(root,"versions"),hash);VerifyArchive(hash,dest);var data=Join(Join(root,"data"),"local-review.sqlite");if(!File.Exists(data))throw new IOException("검수 데이터가 없습니다.");var folder=Join(root,"backups");Directory.CreateDirectory(folder);var outFile=Join(folder,DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffffZ")+"-"+Guid.NewGuid().ToString("N")[..8]+".sqlite");var server=Join(dest,"Client/CertDesk.Client.exe");DbCommand(server,data,"--backup",outFile);DbCommand(server,data,"--check-db",outFile);Console.WriteLine("BACKUP "+Path.GetFileName(outFile));return outFile;}
 static void RestoreNew(string root){var hash=Active(root);if(hash!=Current)throw new IOException("Install current standalone package for local SQLite operations.");var dest=Join(Join(root,"versions"),hash);VerifyArchive(hash,dest);var folder=Join(root,"backups");if(!Directory.Exists(folder))throw new IOException("먼저 전용 백업을 생성하세요.");var back=Directory.EnumerateFiles(folder,"*.sqlite",SearchOption.TopDirectoryOnly).Where(f=>Regex.IsMatch(Path.GetFileName(f),@"\A[0-9]{8}T[0-9]{13}Z-[0-9a-f]{8}\.sqlite\z")).OrderByDescending(Path.GetFileName,StringComparer.Ordinal).FirstOrDefault()??throw new IOException("확인할 백업이 없습니다.");Safe(back);
  string server=Join(dest,"Client/CertDesk.Client.exe");DbCommand(server,back,"--check-db",back);string site="Restored-"+Guid.NewGuid().ToString("N")[..12];if(Run("install",site)!=0)throw new IOException("복구 폴더 설치 실패.");var other=Join(Join(Kit,"review-sites"),site);using var guard=new FileStream(Join(other,".review.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);var toDir=Join(other,"data");Directory.CreateDirectory(toDir);var tmp=Join(toDir,"verified.tmp.sqlite");File.Copy(back,tmp,false);DbCommand(server,tmp,"--check-db",tmp);if(Sha(back)!=Sha(tmp))throw new IOException("복원본이 원본 백업과 일치하지 않습니다.");File.Move(tmp,Join(toDir,"local-review.sqlite"));Console.WriteLine("RESTORED_NEW "+site);}
 static void RunCompany(string r,string active,string op,string[] extra){
  if(active!=Current)throw new IOException("Use this current company capacity build. The previous 1,000-row package is preserved for a separately verified pre-upgrade backup; never use it to write a 10,000-row company DB.");
  var dest=Join(Join(r,"versions"),active);VerifyArchive(active,dest);
  bool client=op=="company";if(!client&&(extra.Length<1||!Path.IsPathFullyQualified(extra[0])))throw new ArgumentException("Provide an explicit absolute dedicated service site.");
  if(client&&extra.Length!=0)throw new ArgumentException("Client connection credentials are entered only inside the WPF dialog.");
  var exe=Join(dest,client?"Client/CertDesk.Client.exe":"Server/Server.exe");var psi=new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)!};
  foreach(var k in psi.Environment.Keys.Where(k=>k.StartsWith("CERTDESK_",StringComparison.OrdinalIgnoreCase)).ToArray())psi.Environment.Remove(k);
  psi.ArgumentList.Add(client?"--bom-company":op=="company-admin"?"--bom-admin":"--bom-service");if(client){psi.Environment["BOMDESK_REVIEW_SETTINGS"]=Join(r,"settings");psi.Environment["BOMDESK_LOCAL_PATH"]=Join(Join(r,"data"),"local-review.sqlite");}else foreach(var arg in extra)psi.ArgumentList.Add(arg);
  using var proc=Process.Start(psi)??throw new IOException("Cannot start the isolated company command.");proc.WaitForExit();if(proc.ExitCode!=0)throw new IOException("BOMDesk company command exited "+proc.ExitCode);
 }
 static int Run(string op,string site,string[]? extra=null){if(!Regex.IsMatch(site,@"\A[A-Za-z0-9][A-Za-z0-9_-]{0,39}\z"))throw new ArgumentException("검수 폴더 이름은 영문·숫자 1~40자로 입력하세요.");
  if(op is not ("company" or "company-admin" or "company-serve" or "start" or "install" or "install-previous" or "verify" or "rollback" or "uninstall" or "backup" or "restore-new"))throw new ArgumentException("지원하지 않는 작업입니다.");
  var root=Join(Join(Kit,"review-sites"),site);var tag=Join(root,".certdesk-review-site-v1");const string Mark="CertDesk private local review site v1 (native)";
  if(!Directory.Exists(root)){if(op is not ("company" or "company-admin" or "company-serve" or "start" or "install" or "install-previous"))throw new IOException("설치한 검수 폴더가 없습니다.");Directory.CreateDirectory(root);using var w=new StreamWriter(new FileStream(tag,FileMode.CreateNew,FileAccess.Write,FileShare.None));w.Write(Mark);}
  if(!File.Exists(tag)||File.ReadAllText(tag)!=Mark)throw new IOException("이 도구가 만든 검수 폴더가 아니므로 변경하지 않았습니다.");
  string lockPath=Join(root,".review.lock");
  if(op is "start" or "company"){
   if(!File.Exists(lockPath)){using var create=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.ReadWrite);}
   if(!File.Exists(Join(root,"active.sha256"))){using var initial=new FileStream(lockPath,FileMode.Open,FileAccess.ReadWrite,FileShare.None);if(!File.Exists(Join(root,"active.sha256")))Stage(root,Current,false);}
   using var reader=new FileStream(lockPath,FileMode.Open,FileAccess.Read,FileShare.Read);
   string active=Active(root);if(op=="start")Launch(root,active);else RunCompany(root,active,op,extra??[]);return 0;
  }
  using var locked=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
  switch(op){case "company-admin":case "company-serve":if(!File.Exists(Join(root,"active.sha256")))Stage(root,Current,false);RunCompany(root,Active(root),op,extra??[]);break;case "install-previous":Stage(root,Prev,false);break; case "install":Stage(root,Current,false);break;case "verify":string h=Active(root);VerifyArchive(h,Join(Join(root,"versions"),h));Console.WriteLine("VERIFIED "+h+" 10 files");break;case "rollback":Stage(root,Prev,true);break;case "backup":Backup(root);break;case "restore-new":RestoreNew(root);break;case "uninstall":Uninstall(root);break;}return 0;
 }
 static int Main(string[] args){Console.OutputEncoding=new UTF8Encoding(false);
  try{return Run(args.Length>0?args[0]:Path.GetFileNameWithoutExtension(Environment.ProcessPath)=="BOMDesk.Connect"?"company":"start",args.Length>1?args[1]:"Review01",args.Skip(2).ToArray());}
  catch(Exception e){Console.Error.WriteLine("BOMDesk: "+e.Message);if(args.Length==0 && Environment.UserInteractive && !Console.IsInputRedirected){Console.WriteLine("Enter로 닫기");Console.ReadLine();}return 1;}
 }
}

