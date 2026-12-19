using Microsoft.Data.Sqlite;

namespace SonicFlow.Web;

/// <summary>SQLite storage: songs, playlists, playlist order, play counts, favourites, history.</summary>
public class Db
{
    private readonly string cs;

    public Db(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        cs = "Data Source=" + path;
        Run(@"CREATE TABLE IF NOT EXISTS songs(
                id INTEGER PRIMARY KEY AUTOINCREMENT, title TEXT, artist TEXT, album TEXT,
                duration INTEGER, file_path TEXT, play_count INTEGER DEFAULT 0, is_favourite INTEGER DEFAULT 0);
              CREATE TABLE IF NOT EXISTS playlists(id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT);
              CREATE TABLE IF NOT EXISTS playlist_songs(
                playlist_id INTEGER, song_id INTEGER, position INTEGER, PRIMARY KEY(playlist_id, song_id));
              CREATE TABLE IF NOT EXISTS history(id INTEGER PRIMARY KEY AUTOINCREMENT, song_id INTEGER);
              CREATE TABLE IF NOT EXISTS users(id INTEGER PRIMARY KEY AUTOINCREMENT, username TEXT UNIQUE COLLATE NOCASE, salt TEXT, hash TEXT);
              CREATE TABLE IF NOT EXISTS favourites(user_id INTEGER, song_id INTEGER, PRIMARY KEY(user_id, song_id));
              CREATE TABLE IF NOT EXISTS play_counts(user_id INTEGER, song_id INTEGER, count INTEGER, PRIMARY KEY(user_id, song_id));");
        // Upgrade older databases: songs, playlists and history now belong to users.
        AddColumn("songs", "owner_id");
        AddColumn("playlists", "user_id");
        AddColumn("history", "user_id");
    }

    private void AddColumn(string table, string column)
    {
        var cols = Query("PRAGMA table_info(" + table + ")", r => r.GetString(1));
        if (!cols.Contains(column)) Run("ALTER TABLE " + table + " ADD COLUMN " + column + " INTEGER");
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(cs);
        c.Open();
        return c;
    }

    private static void Bind(SqliteCommand cmd, (string, object?)[] p)
    {
        foreach (var (k, v) in p) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
    }

    public void Run(string sql, params (string, object?)[] p)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        Bind(cmd, p);
        cmd.ExecuteNonQuery();
    }

    public int Insert(string sql, params (string, object?)[] p)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql + "; SELECT last_insert_rowid();";
        Bind(cmd, p);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params (string, object?)[] p)
    {
        var list = new List<T>();
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        Bind(cmd, p);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(map(r));
        return list;
    }
}
