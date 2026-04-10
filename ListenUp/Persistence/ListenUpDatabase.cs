using System.IO;
using Microsoft.Data.Sqlite;

namespace ListenUp.Persistence;

public static class ListenUpDatabase
{
    public static void Initialize()
    {
        Directory.CreateDirectory(AppDataPaths.DataDirectory);
        using var conn = OpenConnection();
        EnsureSchema(conn);
    }

    public static SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection($"Data Source={AppDataPaths.DatabasePath}");
        conn.Open();
        using (var pragma = conn.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = ON;";
            pragma.ExecuteNonQuery();
        }

        return conn;
    }

    private static void EnsureSchema(SqliteConnection conn)
    {
        Exec(conn,
            """
            CREATE TABLE IF NOT EXISTS recent_media (
              path TEXT NOT NULL PRIMARY KEY,
              last_opened_at TEXT NOT NULL
            );
            """);

        using (var v = conn.CreateCommand())
        {
            v.CommandText = "PRAGMA user_version;";
            var current = Convert.ToInt64(v.ExecuteScalar() ?? 0L);
            if (current < 1)
            {
                using var up = conn.CreateCommand();
                up.CommandText = "PRAGMA user_version = 1;";
                up.ExecuteNonQuery();
            }
        }
    }

    private static void Exec(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
