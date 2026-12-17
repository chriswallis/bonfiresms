using System.Globalization;
using BonfireSms.Core.Models;
using Microsoft.Data.Sqlite;

namespace BonfireSms.Sync;

public sealed class SyncStateStore
{
    private readonly string _connectionString;

    public SyncStateStore(string dbPath)
    {
        var fullPath = Path.GetFullPath(dbPath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath
        }.ToString();
    }

    public void EnsureCreated()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS CadetSyncHistory (
                CadetKey TEXT PRIMARY KEY,
                LastSyncedUtc TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }

    public Dictionary<string, DateTimeOffset> GetLastSyncedMap()
    {
        var map = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT CadetKey, LastSyncedUtc FROM CadetSyncHistory;";

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var key = reader.GetString(0);
            var rawTimestamp = reader.GetString(1);

            if (DateTimeOffset.TryParse(
                rawTimestamp,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var timestamp))
            {
                map[key] = timestamp;
            }
        }

        return map;
    }

    public void RecordSyncSuccess(Cadet cadet, DateTimeOffset syncedAtUtc)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO CadetSyncHistory (CadetKey, LastSyncedUtc)
            VALUES ($key, $ts)
            ON CONFLICT(CadetKey) DO UPDATE SET LastSyncedUtc = excluded.LastSyncedUtc;
            """;
        command.Parameters.AddWithValue("$key", GetCadetKey(cadet));
        command.Parameters.AddWithValue("$ts", syncedAtUtc.ToUniversalTime().ToString("O"));
        command.ExecuteNonQuery();
    }

    public static string GetCadetKey(Cadet cadet)
    {
        if (!string.IsNullOrWhiteSpace(cadet.CIN))
        {
            return $"CIN:{cadet.CIN.Trim()}";
        }

        return $"NAME:{cadet.Firstname.Trim()}|{cadet.Surname.Trim()}|{cadet.Birthday?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? ""}";
    }
}
