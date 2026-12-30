using System.Runtime.InteropServices;
using System.Text;

sealed class Db : IDisposable
{
    private const string Native="winsqlite3.dll";
    private const int Ok=0, Row=100, Done=101;
    private IntPtr handle;
    public Db(string path,bool readOnly=false,bool createIfMissing=true)
    {
        int code=Open(path,out handle,readOnly?0x10001:createIfMissing?0x10006:0x10002,IntPtr.Zero); // READWRITE | CREATE | FULLMUTEX
        if(code!=Ok){var failure=Error(code); Dispose(); throw failure;}
        Check(Timeout(handle,4000));
        Exec("PRAGMA foreign_keys=ON");
    }
    public int Exec(string sql,params object[] args)
    {
        using var s=Prepare(sql,args);
        var rc=Step(s.Ptr); if(rc!=Done) throw Error(rc);
        return Changes(handle);
    }
    public List<T> Query<T>(string sql,Func<Statement,T> read,params object[] args)
    {
        using var s=Prepare(sql,args);
        var rows=new List<T>();
        for(;;){int rc=Step(s.Ptr); if(rc==Done)return rows; if(rc!=Row)throw Error(rc); rows.Add(read(s));}
    }
    public void Transaction(Action action)
    {
        Exec("BEGIN IMMEDIATE");
        try { action(); Exec("COMMIT"); }
        catch { try {Exec("ROLLBACK");} catch(InvalidOperationException){} throw; }
    }
    private Statement Prepare(string sql,object[] args)
    {
        var rc=PrepareNative(handle,sql,-1,out var p,IntPtr.Zero);
        if(rc!=Ok)throw Error(rc);
        var s=new Statement(p);
        try {
            for(int i=0;i<args.Length;i++)
                Check(args[i] is long n? BindInt(p,i+1,n) :
                      args[i] is int m? BindInt(p,i+1,m) :
                      BindText(p,i+1,(string)args[i],Encoding.UTF8.GetByteCount((string)args[i]),new IntPtr(-1)));
            return s;
        } catch {s.Dispose();throw;}
    }
    private void Check(int code){if(code!=Ok)throw Error(code);}
    private InvalidOperationException Error(int code)=>new($"SQLite {code}: {Marshal.PtrToStringUTF8(Err(handle))}");
    public void Dispose(){if(handle!=IntPtr.Zero){Close(handle);handle=IntPtr.Zero;}}
    public sealed class Statement(IntPtr ptr):IDisposable
    {
        internal IntPtr Ptr {get;private set;}=ptr;
        public string Text(int i)=>Marshal.PtrToStringUTF8(Column(Ptr,i))??"";
        public long Integer(int i)=>ColumnInt(Ptr,i);
        public void Dispose(){if(Ptr!=IntPtr.Zero){FinalizeStatement(Ptr);Ptr=IntPtr.Zero;}}
    }
    [DllImport(Native,EntryPoint="sqlite3_open_v2",CallingConvention=CallingConvention.Cdecl)]
    private static extern int Open([MarshalAs(UnmanagedType.LPUTF8Str)] string path,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Native,EntryPoint="sqlite3_close_v2",CallingConvention=CallingConvention.Cdecl)]
    private static extern int Close(IntPtr db);
    [DllImport(Native,EntryPoint="sqlite3_busy_timeout",CallingConvention=CallingConvention.Cdecl)]
    private static extern int Timeout(IntPtr db,int ms);
    [DllImport(Native,EntryPoint="sqlite3_errmsg",CallingConvention=CallingConvention.Cdecl)]
    private static extern IntPtr Err(IntPtr db);
    [DllImport(Native,EntryPoint="sqlite3_prepare_v2",CallingConvention=CallingConvention.Cdecl)]
    private static extern int PrepareNative(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)] string sql,int length,out IntPtr stmt,IntPtr tail);
    [DllImport(Native,EntryPoint="sqlite3_step",CallingConvention=CallingConvention.Cdecl)]
    private static extern int Step(IntPtr stmt);
    [DllImport(Native,EntryPoint="sqlite3_finalize",CallingConvention=CallingConvention.Cdecl)]
    private static extern int FinalizeStatement(IntPtr stmt);
    [DllImport(Native,EntryPoint="sqlite3_bind_text",CallingConvention=CallingConvention.Cdecl)]
    private static extern int BindText(IntPtr stmt,int i,[MarshalAs(UnmanagedType.LPUTF8Str)] string value,int length,IntPtr free);
    [DllImport(Native,EntryPoint="sqlite3_bind_int64",CallingConvention=CallingConvention.Cdecl)]
    private static extern int BindInt(IntPtr stmt,int i,long value);
    [DllImport(Native,EntryPoint="sqlite3_column_text",CallingConvention=CallingConvention.Cdecl)]
    private static extern IntPtr Column(IntPtr stmt,int index);
    [DllImport(Native,EntryPoint="sqlite3_column_int64",CallingConvention=CallingConvention.Cdecl)]
    private static extern long ColumnInt(IntPtr stmt,int index);
    [DllImport(Native,EntryPoint="sqlite3_changes",CallingConvention=CallingConvention.Cdecl)]
    private static extern int Changes(IntPtr db);
}
