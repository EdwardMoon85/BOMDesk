using System.Net;using System.Security.Cryptography;using System.Security.Cryptography.X509Certificates;using System.Security.Authentication;using System.Security.AccessControl;using System.Security.Principal;using System.Text.RegularExpressions;using System.Text.Json;using System.Runtime.Versioning;
internal sealed record CompanyUser(string Id,bool CanCreate);
internal static class CompanyAccess{
 internal static bool IsCompany(Db db)=>StorageAccess.IsCompany(db);
 internal static void Init(Db db){db.Exec("CREATE TABLE bd_company_v1(id INTEGER PRIMARY KEY CHECK(id=1),version INTEGER NOT NULL)");db.Exec("INSERT INTO bd_company_v1 VALUES(1,1)");db.Exec("CREATE TABLE bd_accounts(id TEXT PRIMARY KEY,token_hash TEXT UNIQUE NOT NULL,can_create INTEGER NOT NULL CHECK(can_create IN(0,1)),active INTEGER NOT NULL CHECK(active IN(0,1)))");db.Exec("CREATE TABLE bd_grants(account TEXT NOT NULL REFERENCES bd_accounts(id),family TEXT NOT NULL REFERENCES projects(id),role TEXT NOT NULL CHECK(role IN('reader','editor')),PRIMARY KEY(account,family))");db.Exec("CREATE TABLE bd_audit(id INTEGER PRIMARY KEY,at TEXT NOT NULL,actor TEXT NOT NULL,action TEXT NOT NULL,family TEXT NOT NULL)");}
 internal static void Require(Db db){
 if(!IsCompany(db)||db.Query("SELECT version FROM bd_company_v1 WHERE id=1",r=>r.Integer(0)).Single()!=1||db.Query("SELECT count(*) FROM sqlite_schema WHERE type='table' AND name IN('bd_company_v1','bd_accounts','bd_grants','bd_audit')",r=>r.Integer(0)).Single()!=4)throw new InvalidOperationException("Not a dedicated BOM service database.");
 void Columns(string table,params string[] fields){var actual=db.Query("SELECT name FROM pragma_table_info(?) ORDER BY cid",r=>r.Text(0),table);if(!actual.SequenceEqual(fields))throw new IOException("Company authorization schema mismatch.");}
 Columns("bd_company_v1","id","version");Columns("bd_accounts","id","token_hash","can_create","active");Columns("bd_grants","account","family","role");Columns("bd_audit","id","at","actor","action","family");
 if(db.Query("SELECT token_hash FROM bd_accounts",r=>r.Text(0)).Any(h=>!Regex.IsMatch(h,@"\A[0-9A-F]{64}\z"))||db.Query("SELECT 1 FROM bd_accounts WHERE active NOT IN(0,1) OR can_create NOT IN(0,1)",r=>r.Integer(0)).Count!=0||db.Query("SELECT 1 FROM bd_grants WHERE role NOT IN('reader','editor')",r=>r.Integer(0)).Count!=0||db.Query("PRAGMA foreign_key_check",r=>r.Integer(0)).Count!=0)throw new IOException("Company authorization records invalid.");
 }
 internal static string Hash(string token)=>Convert.ToHexString(SHA256.HashData(Convert.FromHexString(token)));
 internal static string? TokenHash(HttpContext c){if(!c.Items.TryGetValue("bd-auth-hash",out var h))return null;return h as string;}
 internal static CompanyUser? User(Db db,HttpContext c){var h=TokenHash(c);return h==null?null:db.Query("SELECT id,can_create FROM bd_accounts WHERE token_hash=? AND active=1",r=>new CompanyUser(r.Text(0),r.Integer(1)==1),h).SingleOrDefault();}
 internal static string? Role(Db db,string id,string family)=>StorageAccess.Role(db,id,family);
 internal static string? Family(Db db,string project)=>StorageAccess.Family(db,project);
 internal static void Audit(Db db,string actor,string action,string family)=>StorageAccess.Audit(db,actor,action,family);
 internal static IResult Denied(int code)=>Results.Json(new{code=code==401?"AUTH_REQUIRED":"ACCESS_DENIED"},statusCode:code);
 internal static IResult Read(string file,HttpContext c,bool secure,Func<Db,CompanyUser?,IResult> op){using var db=new Db(file);db.Exec("BEGIN");try{CompanyUser? u=secure?User(db,c):null;var result=secure&&u==null?Denied(401):op(db,u);db.Exec("COMMIT");return result;}catch{db.Exec("ROLLBACK");throw;}}
 internal static async Task Authenticate(HttpContext c,RequestDelegate next,string file,string host){
  c.Response.Headers.CacheControl="no-store";c.Response.Headers.Pragma="no-cache";
  if(!c.Request.IsHttps||!String.Equals(c.Request.Host.Host,host,StringComparison.OrdinalIgnoreCase)||c.Request.Headers.ContainsKey("Origin")||c.Request.Headers.ContainsKey("Cookie")){c.Response.StatusCode=400;return;}
  var a=c.Request.Headers.Authorization;if(a.Count!=1||a[0] is not string raw||!raw.StartsWith("Bearer ",StringComparison.Ordinal)||raw.Length!=71||!Regex.IsMatch(raw[7..],"\\A[0-9A-Fa-f]{64}\\z")){c.Response.StatusCode=401;return;}
  c.Items["bd-auth-hash"]=Hash(raw[7..]);
  using(var db=new Db(file)){if(User(db,c)==null){c.Response.StatusCode=401;return;}}
  BomImportRoute.ApplyLimit(c);BomWorkspace.Limit(c);await next(c);
 }
}
[SupportedOSPlatform("windows")]
internal static class CompanyService{
 static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow};
 sealed record Settings(string Bind,int Port,string Host);
 static HashSet<string> Trusted()=>new(StringComparer.OrdinalIgnoreCase){WindowsIdentity.GetCurrent().User!.Value,"S-1-5-18","S-1-5-32-544"};
 static string NormalRoot(string value){if(!Path.IsPathFullyQualified(value)||value.StartsWith(@"\\")||value.StartsWith("//"))throw new IOException("Use an explicit absolute, local, dedicated directory.");var p=Path.GetFullPath(value);for(var q=p;q!=null;q=Path.GetDirectoryName(q))if((Directory.Exists(q)||File.Exists(q))&&(File.GetAttributes(q)&FileAttributes.ReparsePoint)!=0)throw new IOException("Reparse points are not allowed.");return p;}
 static void Access(FileSystemSecurity acl){var ok=Trusted();if(acl.GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner||!ok.Contains(owner.Value))throw new IOException("Service path owner is not approved.");foreach(FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier)))if(rule.AccessControlType==AccessControlType.Allow&&!ok.Contains(rule.IdentityReference.Value))throw new IOException("Service data or TLS key permits other users. Create a new restricted service site.");}
 static string FileIn(string root,string name,bool require=true){var f=Path.Combine(root,name);if(!File.Exists(f)){if(require)throw new IOException("Required service file missing: "+name);return f;}if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)throw new IOException("Unsafe service file.");Access(new FileInfo(f).GetAccessControl());return f;}
 static string Site(string root){var r=NormalRoot(root);if(!Directory.Exists(r))throw new IOException("Initialize a dedicated service site first.");Access(new DirectoryInfo(r).GetAccessControl());var marker=FileIn(r,"site-v1");if(File.ReadAllText(marker)!="BOMDesk company service v1")throw new IOException("Wrong site marker.");return r;}
 static void VerifyIdentity(string id){if(!Regex.IsMatch(id,@"\A[A-Za-z0-9][A-Za-z0-9._-]{0,63}\z"))throw new ArgumentException("Use a stable account ID (1–64 letters/digits/dot/dash/underscore).");}
 static void Initialize(string target,string? backup=null){string r=NormalRoot(target);if(Directory.Exists(r)||File.Exists(r)||!Directory.Exists(Path.GetDirectoryName(r)))throw new IOException("Initialize requires a NEW site directory with an existing parent.");var acl=new DirectorySecurity();acl.SetAccessRuleProtection(true,false);acl.SetOwner(WindowsIdentity.GetCurrent().User!);foreach(var id in Trusted())acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(id),FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));new DirectoryInfo(r).Create(acl);Access(new DirectoryInfo(r).GetAccessControl());File.WriteAllText(Path.Combine(r,"site-v1"),"BOMDesk company service v1");string destination=Path.Combine(r,"bom.sqlite");if(backup==null)DatabaseSnapshot.InitializeLocal(destination,db=>{LocalSchema.Init(db);CompanyAccess.Init(db);});
  else {DatabaseSnapshot.Write(backup,destination);using var restored=new Db(destination,false,false);CompanyAccess.Require(restored);restored.Transaction(()=>{restored.Exec("UPDATE bd_accounts SET active=0");CompanyAccess.Audit(restored,"local-admin","restore-all-keys-revoked","");});}File.WriteAllText(Path.Combine(r,"service.json"),JsonSerializer.Serialize(new Settings("127.0.0.1",51940,"localhost"),new JsonSerializerOptions(Json){WriteIndented=true}));Console.WriteLine("INITIALIZED "); }
 internal static int Admin(string target,string[] args){try{
  if(args.SequenceEqual(["init"])){Initialize(target);return 0;}
  string r=Site(target),dbpath=FileIn(r,"bom.sqlite");using var db=new Db(dbpath,false,false);CompanyAccess.Require(db);
  var action=args.FirstOrDefault();
  if(action is "backup" or "check-backup" or "restore-new"){
   if(args.Length!=(action=="restore-new"?3:2)||!Regex.IsMatch(args[1],@"\Abackup-[A-Za-z0-9_-]{1,64}\.sqlite\z"))throw new ArgumentException("Use a dedicated backup-<name>.sqlite filename in the service site.");
   var path=FileIn(r,args[1],action!="backup");if(action=="backup"){DatabaseSnapshot.Write(dbpath,path);Access(new FileInfo(path).GetAccessControl());}else{DatabaseSnapshot.Verify(path);using(var check=new Db(path,true,false)){CompanyAccess.Require(check);}if(action=="restore-new")Initialize(args[2],path);}
   Console.WriteLine("COMPANY BACKUP CHECK OK");return 0;
  }if(action=="list"&&args.Length==1){Console.WriteLine(JsonSerializer.Serialize(new{accounts=db.Query("SELECT id,can_create,active FROM bd_accounts ORDER BY id",x=>new{id=x.Text(0),canCreate=x.Integer(1)==1,active=x.Integer(2)==1}),projects=db.Query("SELECT id,name FROM projects WHERE id NOT IN(SELECT project_id FROM bom_revision_links) ORDER BY name",x=>new{id=x.Text(0),name=x.Text(1)}),grants=db.Query("SELECT account,family,role FROM bd_grants ORDER BY account,family",x=>new{account=x.Text(0),family=x.Text(1),role=x.Text(2)})}));return 0;}
  if(args.Length<2)throw new ArgumentException("Commands: init, list, account <id> create|nocreate, rotate <id>, revoke <id>, grant <id> <family> reader|editor|none, creation <id> create|nocreate.");
  string who=args[1];VerifyIdentity(who);string? token=null;
  db.Transaction(()=>{
   switch(action){
    case "account" when args.Length==3&&args[2] is "create" or "nocreate":
     token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));db.Exec("INSERT INTO bd_accounts VALUES(?,?,?,1)",who,CompanyAccess.Hash(token),args[2]=="create"?1:0);break;
    case "rotate" when args.Length==2:
     token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));if(db.Exec("UPDATE bd_accounts SET token_hash=?,active=1 WHERE id=?",CompanyAccess.Hash(token),who)!=1)throw new ArgumentException("Unknown account.");break;
    case "revoke" when args.Length==2:
     if(db.Exec("UPDATE bd_accounts SET active=0 WHERE id=?",who)!=1)throw new ArgumentException("Unknown account.");break;
    case "creation" when args.Length==3&&args[2] is "create" or "nocreate":
     if(db.Exec("UPDATE bd_accounts SET can_create=? WHERE id=?",args[2]=="create"?1:0,who)!=1)throw new ArgumentException("Unknown account.");break;
    case "grant" when args.Length==4&&args[3] is "reader" or "editor" or "none":
     if(CompanyAccess.Family(db,args[2])!=args[2])throw new ArgumentException("Grant applies to existing root BOM family ID.");if(db.Query("SELECT id FROM bd_accounts WHERE id=?",x=>x.Text(0),who).Count!=1)throw new ArgumentException("Unknown account.");
     if(args[3]=="none")db.Exec("DELETE FROM bd_grants WHERE account=? AND family=?",who,args[2]);else db.Exec("INSERT INTO bd_grants VALUES(?,?,?) ON CONFLICT(account,family) DO UPDATE SET role=excluded.role",who,args[2],args[3]);break;
    default:throw new ArgumentException("Unsupported administrator command.");
   }
   CompanyAccess.Audit(db,"local-admin",action+":"+who,args.Length==4?args[2]:"");
  });if(token!=null)Console.WriteLine(JsonSerializer.Serialize(new{id=who,accessKey=token}));else Console.WriteLine("OK");return 0;
 }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or JsonException or CryptographicException){Console.Error.WriteLine(ex.Message);return 12;}}
 internal static int Serve(string target){try{
  string r=Site(target),file=FileIn(r,"bom.sqlite");using(var db=new Db(file,true,false)){CompanyAccess.Require(db);}var cfg=JsonSerializer.Deserialize<Settings>(File.ReadAllBytes(FileIn(r,"service.json")),Json)??throw new IOException("Missing settings.");
  if(!IPAddress.TryParse(cfg.Bind,out var address)||address.Equals(IPAddress.Any)||address.Equals(IPAddress.IPv6Any)||cfg.Port is <1024 or >65535||cfg.Host.Length>253||Uri.CheckHostName(cfg.Host)==UriHostNameType.Unknown)throw new IOException("Explicit host/IP and port required, not wildcard.");
  string certPath=FileIn(r,"server.crt"),keyPath=FileIn(r,"server.key");using var loaded=X509Certificate2.CreateFromPemFile(certPath,keyPath);using var cert=X509CertificateLoader.LoadPkcs12(loaded.Export(X509ContentType.Pkcs12),null,X509KeyStorageFlags.UserKeySet);
  if(!cert.HasPrivateKey||cert.NotBefore.ToUniversalTime()>DateTime.UtcNow||cert.NotAfter.ToUniversalTime()<=DateTime.UtcNow)throw new IOException("Invalid or expired TLS server certificate.");
  var b=WebApplication.CreateSlimBuilder(new WebApplicationOptions{Args=[]});b.Logging.ClearProviders();b.WebHost.ConfigureKestrel(k=>{k.Configure(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(),reloadOnChange:false);k.Listen(address,cfg.Port,ep=>ep.UseHttps(h=>{h.ServerCertificate=cert;h.SslProtocols=SslProtocols.Tls12|SslProtocols.Tls13;}));k.Limits.MaxRequestBodySize=524288;k.AddServerHeader=false;});var app=b.Build();
  app.Use((c,next)=>CompanyAccess.Authenticate(c,next,file,cfg.Host));
  app.MapGet("/api/bom-workspace/session",(HttpContext c)=>CompanyAccess.Read(file,c,true,(db,u)=>Results.Ok(new{scope="bom-company-v1",account=u!.Id,canCreate=u.CanCreate})));
  BomWorkspace.Map(app,file,true);BomImportRoute.Map(app,file,true);app.Run();return 0;
 }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or JsonException or CryptographicException){Console.Error.WriteLine(ex.Message);return 12;}}
}
