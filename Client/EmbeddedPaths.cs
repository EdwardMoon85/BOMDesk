namespace CertDesk.Client;
internal static class EmbeddedPaths{
 internal static string? Current;
 internal static string Preferred()=>Current??Environment.GetEnvironmentVariable("BOMDESK_LOCAL_PATH")??EmbeddedDatabase.DefaultPath();
}
