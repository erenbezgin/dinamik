using System.Runtime.InteropServices;

namespace Dinamik;

/// <summary>
/// Finds the ids of new toasts in Windows' own notification store, using the SQLite that ships with Windows.
/// Only ids are read here; content always comes from the official, permission-checked listener API.
/// The store is undocumented, so every failure returns null and the caller falls back to the slow listing.
/// </summary>
static class NotificationIds
{
    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications");

    public static List<uint>? NewerThan(uint last) => Query($"SELECT Id FROM Notification WHERE Type='toast' AND Id>{last} ORDER BY Id");

    public static uint? Latest() => Query("SELECT IFNULL(MAX(Id),0) FROM Notification")?.FirstOrDefault();

    static List<uint>? Query(string sql)
    {
        const int Ok = 0, Row = 100, Done = 101, ReadOnly = 1;
        nint db = 0, statement = 0;
        try
        {
            if (sqlite3_open_v2(Path.Combine(Folder, "wpndatabase.db"), out db, ReadOnly, 0) != Ok) return null;
            sqlite3_busy_timeout(db, 300);
            if (sqlite3_prepare_v2(db, sql, -1, out statement, 0) != Ok) return null;
            var ids = new List<uint>();
            int step;
            while ((step = sqlite3_step(statement)) == Row) ids.Add((uint)sqlite3_column_int64(statement, 0));
            return step == Done ? ids : null;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return null; }
        finally
        {
            if (statement != 0) sqlite3_finalize(statement);
            if (db != 0) sqlite3_close(db);
        }
    }

    [DllImport("winsqlite3")] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out nint db, int flags, nint vfs);
    [DllImport("winsqlite3")] static extern int sqlite3_busy_timeout(nint db, int ms);
    [DllImport("winsqlite3")] static extern int sqlite3_prepare_v2(nint db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, int bytes, out nint statement, nint tail);
    [DllImport("winsqlite3")] static extern int sqlite3_step(nint statement);
    [DllImport("winsqlite3")] static extern long sqlite3_column_int64(nint statement, int column);
    [DllImport("winsqlite3")] static extern int sqlite3_finalize(nint statement);
    [DllImport("winsqlite3")] static extern int sqlite3_close(nint db);
}
