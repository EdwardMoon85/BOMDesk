using CertDesk;
using System.Net;
using Microsoft.VisualBasic.FileIO;

const string QueryPart="SELECT id,number,name,vendor,model,kind,revision,evidence,drawing,state,version FROM parts";
if(args.Length>=3&&args[0]=="--bom-admin")return OperatingSystem.IsWindows()?CompanyService.Admin(args[1],args.Skip(2).ToArray()):12;
if(args.Length==2&&args[0]=="--bom-service")return OperatingSystem.IsWindows()?CompanyService.Serve(args[1]):12;
if(args.Length==1&&args[0]=="--check-setup"){
 var services=new Microsoft.Extensions.DependencyInjection.ServiceCollection();CertDesk.Integration.Server.OperatorPreflight.AddInstalled(services);
 return CertDesk.Integration.Server.OperatorPreflight.Print(services,Environment.GetEnvironmentVariable("CERTDESK_DB"),Environment.GetEnvironmentVariable("CERTDESK_PORT"));
}
// Historical HTTP review requires an explicit database; never silently redirect old data.
 string? legacyDb=Environment.GetEnvironmentVariable("CERTDESK_DB");
 if(string.IsNullOrWhiteSpace(legacyDb)){
     if(args.Length==2&&args[0]=="--check-db")legacyDb=args[1];
     else{Console.Error.WriteLine("Legacy local review requires an explicit CERTDESK_DB path. For ordinary use, start BOMDesk's desktop application.");return 12;}
 }
 var file=Path.GetFullPath(legacyDb);
if(args.Length>0){
    try {
        if(args.Length!=2)throw new ArgumentException("Use --backup <new-local-file> or --check-db <local-file>");
        var target=Path.GetFullPath(args[1]);
        if(target.StartsWith(@"\\")||file.StartsWith(@"\\"))throw new ArgumentException("Use a local database path.");
        switch(args[0]){
            case "--check-db":
                VerifyDb(target);
                Console.WriteLine("DB CHECK OK");
                return 0;
            case "--backup":
                DatabaseSnapshot.Write(file,target);Console.WriteLine("BACKUP CHECK OK");
                return 0;
            default:throw new ArgumentException("Unknown option.");
        }
    } catch(Exception e) when(e is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException) {
        Console.Error.WriteLine(e.Message);return 1;
    }
}
var b=WebApplication.CreateBuilder(args); CertDesk.Integration.Server.OperatorPreflight.AddInstalled(b.Services);
var portText=Environment.GetEnvironmentVariable("CERTDESK_PORT");
int port=portText is null?51873:int.TryParse(portText,out var x)&&x is >=1024 and <=65535?x:throw new InvalidOperationException("Invalid loopback port");
b.WebHost.ConfigureKestrel(k=>{k.Listen(IPAddress.Loopback,port);k.Limits.MaxRequestBodySize=524288;});
try{
 DatabaseSnapshot.InitializeLocal(file,db=>{
    if(CompanyAccess.IsCompany(db))throw new InvalidOperationException("Company database cannot be opened by local review mode.");
    LocalSchema.Init(db);
 });
}catch(Exception e)when(e is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException){Console.Error.WriteLine("CERTDESK_DB_PREPARE_FAILED: "+e.Message);return 12;}
var app=b.Build();
CertDesk.Integration.Server.StaffDownload.Map(app);
app.Use(async (ctx,next)=>{
    if(ctx.Request.Host.Host is not ("127.0.0.1" or "localhost") || ctx.Request.Headers.ContainsKey("Origin"))
    {ctx.Response.StatusCode=400;return;}
    BomImportRoute.ApplyLimit(ctx);BomWorkspace.Limit(ctx);
    await next();
});
app.MapGet("/health",()=>Results.Ok(new { status="ok", scope="local-demo" }));
CertDesk.Integration.Server.EntryCatalog.Map(app,()=>{
    using var db=new Db(file);
    return Results.Ok(db.Query("SELECT id,name FROM projects ORDER BY created DESC,id",r=>new Project(r.Text(0),r.Text(1))));
});
CertDesk.Integration.Server.ConfiguredCatalog.Map(app,Environment.GetEnvironmentVariable("CERTDESK_SERVER_INSTANCE_ID"),id=>{using var db=new Db(file);return !Exists(db,id)?Results.NotFound():Results.Ok(db.Query(QueryPart+" WHERE project_id=? ORDER BY rowid",ReadPart,id));});
CertDesk.Integration.Server.CentralWorkContract.Map(app,Environment.GetEnvironmentVariable("CERTDESK_SERVER_INSTANCE_ID"));
BomImportRoute.Map(app,file);BomWorkspace.Map(app,file);
app.MapGet("/api/projects/{id}/parts",(string id)=>{
    using var db=new Db(file);
    if(!Exists(db,id))return Results.NotFound(new {message="장비를 찾을 수 없습니다."});
    return Results.Ok(db.Query(QueryPart+" WHERE project_id=? ORDER BY rowid",ReadPart,id));
});
app.MapPut("/api/projects/{projectId}/parts/{partId}",(string projectId,string partId,Update input)=>BomWorkspace.Http(PartEvidenceCore.Save(file,projectId,partId,input)));

CertDesk.Integration.Server.ReviewRoutes.MapReviewPort(app); CertDesk.Integration.Server.PolicyRoutes.MapPolicy(app);CertDesk.Integration.Server.PartMaterialRoutes.Map(app);CertDesk.Integration.Server.PackageRoutes.Map(app);
app.Run();
return 0;

static void VerifyDb(string path)=>DatabaseSnapshot.Verify(path);

static bool Exists(Db db,string id)=>db.Query("SELECT 1 FROM projects WHERE id=?",r=>r.Integer(0),id).Count>0;
static Part ReadPart(Db.Statement r)=>new(r.Text(0),r.Text(1),r.Text(2),r.Text(3),r.Text(4),r.Text(5),r.Text(6),r.Text(7),r.Text(8),r.Text(9),r.Integer(10));
