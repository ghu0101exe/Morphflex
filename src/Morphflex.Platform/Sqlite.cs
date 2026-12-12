using System.Runtime.InteropServices;
using Morphflex.Core;

namespace Morphflex.Platform;

internal sealed class Sqlite : IDisposable
{
    private const string Dll = "winsqlite3.dll";
    private const int Row = 100;
    private const int Done = 101;
    private IntPtr db;

    public Sqlite(string file)
    {
        int result = sqlite3_open_v2(file, out db, 2 | 4, IntPtr.Zero);
        try
        {
            Check(result);
            Check(sqlite3_busy_timeout(db, 5000));
            Script("PRAGMA foreign_keys=ON; PRAGMA trusted_schema=OFF;");
        }
        catch { Dispose(); throw; }
    }

    public void Script(string sql) => Check(sqlite3_exec(db, sql, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero));

    public IReadOnlyList<string> Query(string sql, params string?[] parameters) => Statement(sql, parameters, collect: true);
    public void Execute(string sql, params string?[] parameters) => Statement(sql, parameters, collect: false);

    private List<string> Statement(string sql, string?[] parameters, bool collect)
    {
        Check(sqlite3_prepare_v2(db, sql, -1, out var stmt, IntPtr.Zero));
        try
        {
            for (int i = 0; i < parameters.Length; i++)
            {
                var value = parameters[i];
                Check(value is null ? sqlite3_bind_null(stmt, i + 1) :
                    sqlite3_bind_text(stmt, i + 1, value, -1, new IntPtr(-1)));
            }
            var values = new List<string>();
            int result;
            while ((result = sqlite3_step(stmt)) == Row)
                if (collect) values.Add(Marshal.PtrToStringUTF8(sqlite3_column_text(stmt, 0)) ?? "");
            if (result != Done) Check(result);
            return values;
        }
        finally { sqlite3_finalize(stmt); }
    }

    public T Transaction<T>(Func<T> action)
    {
        Script("BEGIN IMMEDIATE;");
        try
        {
            var result = action();
            Script("COMMIT;");
            return result;
        }
        catch
        {
            try { Script("ROLLBACK;"); }
            catch (InputException) { }
            throw;
        }
    }

    private static void Check(int result)
    {
        if (result == 0) return;
        throw new InputException((result & 255) switch
        {
            5 or 6 => "The registry is busy. Try again.",
            19 => "The operation conflicts with an existing registry entry.",
            _ => $"The local registry reported SQLite error {result}."
        });
    }

    public void Dispose()
    {
        if (db == IntPtr.Zero) return;
        sqlite3_close_v2(db);
        db = IntPtr.Zero;
    }

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string file, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_busy_timeout(IntPtr db, int ms);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_exec(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, IntPtr callback, IntPtr data, IntPtr error);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_prepare_v2(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, int size, out IntPtr stmt, IntPtr tail);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_bind_text(IntPtr stmt, int index, [MarshalAs(UnmanagedType.LPUTF8Str)] string value, int size, IntPtr destroy);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_bind_null(IntPtr stmt, int index);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr sqlite3_column_text(IntPtr stmt, int column);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_close_v2(IntPtr db);
}
