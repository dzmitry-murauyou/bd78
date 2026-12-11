using System.Text.Json;

namespace DormitoryDbManager.Models;

public sealed class ConnectionSettings
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5432;
    public string Database { get; set; } = "dormitory";
    public string Schema { get; set; } = "dormitory";
    public string Username { get; set; } = "postgres";
    public string Password { get; set; } = string.Empty;
    public bool RememberPassword { get; set; }
    public string PgBinPath { get; set; } = string.Empty;

    private static string SettingsFilePath =>
        Path.Combine(AppContext.BaseDirectory, "connection_settings.json");

    public string BuildConnectionString()
    {
        var sb = new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = Host.Trim(),
            Port = Port,
            Database = Database.Trim(),
            Username = Username.Trim(),
            Password = Password,
            Timeout = 15,
            CommandTimeout = 60
        };
        if (!string.IsNullOrWhiteSpace(Schema))
        {
            var s = Schema.Trim();
            sb.SearchPath = s.Equals("public", StringComparison.OrdinalIgnoreCase) ? "public" : $"{s}, public";
        }
        return sb.ConnectionString;
    }

    public ConnectionSettings Clone() => new()
    {
        Host = Host,
        Port = Port,
        Database = Database,
        Schema = Schema,
        Username = Username,
        Password = Password,
        RememberPassword = RememberPassword,
        PgBinPath = PgBinPath
    };

    public static ConnectionSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                var json = File.ReadAllText(SettingsFilePath);
                var loaded = JsonSerializer.Deserialize<ConnectionSettings>(json);
                if (loaded is not null)
                {
                    if (!loaded.RememberPassword)
                        loaded.Password = string.Empty;
                    return loaded;
                }
            }
        }
        catch
        {
            // Ignore malformed settings and fall back to defaults
        }
        return new ConnectionSettings();
    }

    public void Save()
    {
        var copy = Clone();
        if (!copy.RememberPassword)
            copy.Password = string.Empty;

        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(SettingsFilePath, JsonSerializer.Serialize(copy, options));
    }
}
