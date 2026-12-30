using Microsoft.Extensions.DependencyInjection;
using System.Globalization;
namespace CertDesk.Integration.Server;
internal sealed record SetupService(string Key,string Contract,string State);
internal sealed record SetupReport(string Overall,bool DatabaseAccessed,bool ContactsExternalSystems,bool GrantsAccess,string Host,string Port,string Database,string ClientBackup,string RequestAuthorization,string StoreAccess,SetupService[] Services){
 // Registration is not live company authority and publication is not delivery.
 public string FullBundleBoundary {get;init;}="missing";
 public string FullBundleCreate {get;init;}="blocked-missing-local-contracts";
 public string StaffDownload {get;init;}="blocked-missing-recipient-authority";
 }
internal static class OperatorPreflight{
 // Both CLI inspection and the normal host use this registration site. There are NO installed company adapters in this candidate.
 internal static void AddInstalled(IServiceCollection services){ArgumentNullException.ThrowIfNull(services);}
 internal static SetupReport Read(IServiceCollection descriptors,string? db,string? port){
  (string key,Type type)[] required=[("project-access",typeof(IProjectCatalog)),("certificate-review-history",typeof(IReviewPort)),("certificate-policy-original",typeof(IPolicyPort)),("part-original-revisions",typeof(IPartMaterialSource)),("submission-package",typeof(IPackagePort))];
  var rows=required.Select(x=>new SetupService(x.key,x.type.Name,descriptors.Any(d=>!d.IsKeyedService&&d.ServiceType==x.type)?"registered-not-verified":"missing")).ToArray();
  var p=port==null?"default-51873":!int.TryParse(port,NumberStyles.Integer,CultureInfo.CurrentCulture,out int v)||v<1024||v>65535?"invalid":v==51873?"explicit-51873":"custom-port-client-mismatch";
  string data;if(db==null)data="default-local-demo";else if(string.IsNullOrWhiteSpace(db))data="invalid-empty";else{
    if(db.StartsWith(@"\\",StringComparison.Ordinal)||db.StartsWith("//",StringComparison.Ordinal))data="network-or-device-path-not-accepted";else if(!(db.Length>=4&&char.IsAsciiLetter(db[0])&&db[1]==':'&&(db[2]=='\\'||db[2]=='/')))data="require-absolute-local-file";else try{var full=Path.GetFullPath(db);var name=Path.GetFileName(full);data=name.Length==0||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||db.IndexOf('\0')>=0||db.AsSpan(2).Contains(':')?"invalid-local-file":"explicit-local-path-not-opened";}catch(Exception e)when(e is ArgumentException or NotSupportedException or IOException){data="invalid-local-file";}
  }
  bool configOk=(p=="default-51873"||p=="explicit-51873")&&data=="explicit-local-path-not-opened";
  var overall=!configOk||rows.Any(r=>r.State=="missing")?"blocked":"operator-acceptance-required";
  bool Registered(Type t)=>descriptors.Any(d=>!d.IsKeyedService&&d.ServiceType==t);
  bool boundary=Registered(typeof(IBundleBoundary));
  bool create=boundary&&Registered(typeof(IPackagePort))&&Registered(typeof(IPolicyPort))&&Registered(typeof(IPartMaterialSource));
  return new(overall,false,false,false,"loopback-only",p,data,"client-IBackupOperator-separate-not-probed","not-tested","not-tested",rows){
     FullBundleBoundary=boundary?"registered-not-verified":"missing",
     StaffDownload=Registered(typeof(IStaffDeliveryBoundary))?"registered-not-verified":"blocked-missing-recipient-authority",FullBundleCreate=create?"contracts-registered-not-verified":"blocked-missing-local-contracts"
  };}
 internal static int Print(IServiceCollection descriptors,string? db,string? port){
  var r=Read(descriptors,db,port);Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(r,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));return r.Overall=="blocked"?2:3;}
}