using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using CertDesk.Client;

internal static class Program
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Assembly Product = typeof(BomDeskWindow).Assembly;
    private static int passed;
    private static Type T(string name) => Product.GetType(name, true)!;
    private static object? Call(Type type, object? instance, string name, params object?[] arguments)
    {
        try { return type.GetMethod(name, All)!.Invoke(instance, arguments); }
        catch (TargetInvocationException e) when (e.InnerException != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }

    private static object? Prop(object v, string name) => v.GetType().GetProperty(name, All)!.GetValue(v);
    private static void Check(bool result, string name)
    {
        if (!result) throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
        passed++;
    }

    // Self-contained synthetic vector PDF. Alternate between a red and a blue filled page.
    // No downloaded documents or existing files are read.
    private static void WritePdf(string file, int count)
    {
        using var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        var offsets = new List<long> { 0 };
        void Write(string text) => stream.Write(Encoding.ASCII.GetBytes(text));
        void Obj(string value) { int i = offsets.Count; offsets.Add(stream.Position); Write($"{i} 0 obj\n{value}\nendobj\n"); }
        Write("%PDF-1.4\n");
        Obj("<< /Type /Catalog /Pages 2 0 R >>");
        Obj($"<< /Type /Pages /Count {count} /Kids [{string.Join(" ", Enumerable.Range(0, count).Select(i => $"{5+i} 0 R"))}] >>");
        foreach (string command in new[] { "1 0 0 rg 0 0 64 48 re f\n", "0 0 1 rg 0 0 64 48 re f\n" })
            Obj($"<< /Length {command.Length} >>\nstream\n{command}endstream");
        for (int i = 0; i < count; i++) Obj($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 64 48] /Resources <<>> /Contents {3+i%2} 0 R >>");
        long xref = stream.Position;
        Write($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1)) Write(offset.ToString("0000000000", CultureInfo.InvariantCulture) + " 00000 n \n");
        Write($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }

    private static void Test(string folder)
    {
        var access = T("CertDesk.Client.LocalDrawingAccess");
        var renderer = T("CertDesk.Integration.Client.NativePdfPage");
        var dialog = T("CertDesk.Client.LocalDrawingWindow");
        var store = T("LocalDrawingStore");
        var dbType = T("Db");
        string two = Path.Combine(folder, "two-pages.pdf"), tooMany = Path.Combine(folder, "limit-plus-one.pdf");
        WritePdf(two, 2);
        WritePdf(tooMany, 1001);
        IDisposable Open(string path) => (IDisposable)Call(access, null, "Acquire", path, CancellationToken.None)!;
        object Meta(IDisposable a) => Prop(a, "Meta")!;
        string Hash(string p) { using var f = File.OpenRead(p); return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant(); }
        object Render(IDisposable a, int page) => Call(renderer, null, "RenderDrawing", Prop(a, "Content"), Prop(Meta(a), "Bytes"), Prop(Meta(a), "Sha256"), page, CancellationToken.None)!;
        bool Expected(Exception e) => (bool)Call(dialog, null, "ExpectedFileError", e)!;
        object initialMeta;
        string expected = Hash(two);
        using (var verified = Open(two))
        {
            initialMeta = Meta(verified);
            var stream = (Stream)Prop(verified, "Content")!;
            Check(stream.CanRead && !stream.CanWrite && (string)Prop(initialMeta, "Sha256")! == expected, "identity-checked input is read-only and matches the source digest");
            object first = Render(verified, 0), last = Render(verified, 1);
            Check((int)Prop(first, "Pages")! == 2 && (int)Prop(last, "Selected")! == 1, "WinRT opens two pages and can select the second");
            var a = (byte[])Prop(first, "Bytes")!; var b = (byte[])Prop(last, "Bytes")!;
            Check(!a.SequenceEqual(b), "red and blue pages have different rendered pixels");
            var bitmap = (System.Windows.Media.Imaging.BitmapSource)Prop(Call(renderer, null, "Decode", last)!, "Bitmap")!;
            Check(bitmap.IsFrozen && bitmap.PixelWidth == 1280 && bitmap.PixelHeight == 960, "decoded WPF preview has bounded dimensions");
        }
        Check(Hash(two) == expected, "rendering leaves the source digest unchanged");
        using (var longPdf = Open(tooMany))
        {
            try { Render(longPdf, 0); throw new Exception("Expected page limit rejection"); }
            catch (InvalidDataException ex) { Check(ex.Message == "Drawing PDF page limit." && Expected(ex), "over-limit PDF is rejected and routed to the dialog's recoverable file error"); }
        }
        var bad = Path.Combine(folder, "not-a-pdf.pdf");
        File.WriteAllText(bad, "This is only synthetic test data.");
        try { using var ignored = Open(bad); throw new Exception("Expected invalid header"); }
        catch (InvalidDataException ex) { Check(Expected(ex), "mislabeled file is rejected and routed to a recoverable UI error"); }

        string dbFile = Path.Combine(folder, "drawing-test.sqlite");
        object NewStore() => Activator.CreateInstance(T("EmbeddedDatabase"), All, null, new object[] { dbFile }, CultureInfo.InvariantCulture)!;
        _ = NewStore();
        using (var db = (IDisposable)Activator.CreateInstance(dbType, All, null, new object[] { dbFile, false, false }, CultureInfo.InvariantCulture)!)
        {
            void Sql(string sql, params object[] binds) => Call(dbType, db, "Exec", sql, binds);
            string now = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            foreach (var project in new[] { "r1", "r2" })
            {
                Sql("INSERT INTO projects(id,name,created) VALUES(?,?,?)", project, "Example " + project, now);
                Sql("INSERT INTO parts(id,project_id,number,name,vendor,model,kind,revision,drawing) VALUES(?,?,?,?,?,?,?,?,?)", "part-"+project,project,"TEST-01","Bracket","","","Part","","");
            }
        }
        object State(string p) => Call(store, null, "Read", dbFile, p, "part-"+p)!;
        bool Link(string p,string token) => (bool)Call(store, null, "Attach", dbFile,p,"part-"+p,1L,token,initialMeta)!;
        Check(Prop(State("r1"),"Link")==null && Link("r1",""), "saved local BOM row accepts first explicit link");
        string token = (string)Prop(State("r1"),"CurrentToken")!;
        Check((bool)Prop(State("r1"),"CanUse")! && !Link("r1",""), "empty stale link token cannot replace the stored link");
        Check(!(bool)Call(store,null,"Unlink",dbFile,"r1","part-r1",1L,new string('0',32))!, "stale unlink token cannot remove a link");
        using (var db = (IDisposable)Activator.CreateInstance(dbType, All, null, new object[] { dbFile, false, false }, CultureInfo.InvariantCulture)!)
            Call(dbType, db, "Exec", "INSERT INTO bom_revision_links(project_id,family_id,parent_id,rev,reason,at) VALUES(?,?,?,?,?,?)",
                new object[] {"r2","r1","r1",2,"synthetic",DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture)});
        Check((bool)Prop(State("r1"),"Archived")! && !Link("r1",token) && !(bool)Call(store,null,"Unlink",dbFile,"r1","part-r1",1L,token)!, "archived revision cannot replace or remove its link");
        Check(Prop(State("r2"),"Link")==null && Link("r2",""), "new revision has no inherited link; explicit linking succeeds");
        Check((bool)Call(store,null,"Unlink",dbFile,"r2","part-r2",1L,Prop(State("r2"),"CurrentToken"))! && Prop(State("r2"),"Link")==null && File.Exists(two),"unlink leaves the original drawing in place");
        _ = NewStore();
        Check((string)Prop(State("r1"),"CurrentToken")! == token, "link persists when the standalone database is reopened");
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows() || !Environment.Is64BitProcess || args.Length != 2 || args[0] != "--empty-dir" ||
            !Path.IsPathFullyQualified(args[1]) || !Directory.Exists(args[1]) || Directory.EnumerateFileSystemEntries(args[1]).Any()) return 2;
        try { Task.Run(() => {Test(args[1]);SchemaGuardQa.Run(args[1],Check);}).GetAwaiter().GetResult(); Console.WriteLine($"{passed} generated-fixture checks passed."); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
