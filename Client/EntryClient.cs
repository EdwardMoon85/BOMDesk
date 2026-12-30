using System.Net.Http;using System.Net.Http.Json;using System.Net.Http.Headers;
namespace CertDesk.Client;
public sealed record Project(string Id,string Name);
internal sealed class SyntheticEntryProfile{
 internal readonly Uri Address;readonly string token;
 internal SyntheticEntryProfile(Uri address,string scopedFixtureToken){
 if(!address.IsAbsoluteUri||address.Scheme!="http"||address.Host!="127.0.0.1"||address.Port is <1024 or 51873||address.AbsolutePath!="/"||address.Query!=""||address.Fragment!=""||address.UserInfo!=""||!Guid.TryParseExact(scopedFixtureToken,"N",out _))throw new ArgumentException("Explicit, independent synthetic loopback session is required.");
 Address=address;token=scopedFixtureToken;}
 internal HttpClient Create(){var client=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){BaseAddress=Address,Timeout=TimeSpan.FromSeconds(90)};client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",token);return client;}}
internal static class EntryClient{
 internal static async Task<List<Project>> Projects(HttpClient api){using var r=await api.GetAsync("/api/projects");r.EnsureSuccessStatusCode();return await r.Content.ReadFromJsonAsync<List<Project>>()??throw new System.IO.InvalidDataException("Missing project list");}}
