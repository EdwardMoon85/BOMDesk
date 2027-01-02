namespace CertDesk.Client;
// Display-only compact projection. Preserve raw original text for persistence, identity, tooltip and accessibility.
internal static class CompactTextPreview{
 internal static string Fold(string? raw)=>(raw??"").Replace("\r\n"," ↵ ").Replace("\r"," ↵ ").Replace("\n"," ↵ ").Replace("\u0085"," ↵ ").Replace("\u2028"," ↵ ").Replace("\u2029"," ↵ ").Replace("\v"," ↵ ").Replace("\f"," ↵ ");
}
