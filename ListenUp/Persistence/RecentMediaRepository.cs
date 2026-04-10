using System.IO;
using Microsoft.Data.Sqlite;

namespace ListenUp.Persistence;

public sealed class RecentMediaRepository
{
    public const int MaxEntries = 10;

    public IReadOnlyList<string> LoadRecentPaths()
    {
        using var conn = ListenUpDatabase.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText =
            """
            SELECT path FROM recent_media
            ORDER BY datetime(last_opened_at) DESC
            LIMIT $lim;
            """;
        cmd.Parameters.AddWithValue("$lim", MaxEntries);
        var list = new List<string>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(r.GetString(0));
        return list;
    }

    public void Touch(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        var full = Path.GetFullPath(path);
        using var conn = ListenUpDatabase.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText =
            """
            INSERT INTO recent_media (path, last_opened_at) VALUES ($p, $t)
            ON CONFLICT(path) DO UPDATE SET last_opened_at = excluded.last_opened_at;
            """;
        cmd.Parameters.AddWithValue("$p", full);
        cmd.Parameters.AddWithValue("$t", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
        Trim(conn);
    }

    public void Remove(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        var full = Path.GetFullPath(path);
        using var conn = ListenUpDatabase.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM recent_media WHERE path = $p;";
        cmd.Parameters.AddWithValue("$p", full);
        cmd.ExecuteNonQuery();
    }

    private static void Trim(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText =
            """
            DELETE FROM recent_media
            WHERE path NOT IN (
              SELECT path FROM recent_media
              ORDER BY datetime(last_opened_at) DESC
              LIMIT $lim
            );
            """;
        cmd.Parameters.AddWithValue("$lim", MaxEntries);
        cmd.ExecuteNonQuery();
    }
}
