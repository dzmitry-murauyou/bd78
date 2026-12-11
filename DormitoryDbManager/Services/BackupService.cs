using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using DormitoryDbManager.Models;
using Npgsql;

namespace DormitoryDbManager.Services;

public sealed class BackupService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string? DetectPgBinDirectory(string? preferredPath = null)
    {
        if (!string.IsNullOrWhiteSpace(preferredPath) &&
            File.Exists(Path.Combine(preferredPath, "pg_dump.exe")))
        {
            return preferredPath;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                if (File.Exists(Path.Combine(dir.Trim(), "pg_dump.exe")))
                    return dir.Trim();
            }
            catch
            {
                // Ignore invalid PATH segments
            }
        }

        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        };

        foreach (var root in roots.Where(r => !string.IsNullOrWhiteSpace(r)))
        {
            var pgRoot = Path.Combine(root, "PostgreSQL");
            if (!Directory.Exists(pgRoot))
                continue;

            var bins = Directory.GetDirectories(pgRoot)
                .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
                .Select(d => Path.Combine(d, "bin"))
                .Where(b => File.Exists(Path.Combine(b, "pg_dump.exe")));

            var match = bins.FirstOrDefault();
            if (match is not null)
                return match;
        }

        return null;
    }

    private static string ResolveToolPath(string toolExeName, string? preferredBinDir)
    {
        var binDir = DetectPgBinDirectory(preferredBinDir);
        if (binDir is not null)
        {
            var full = Path.Combine(binDir, toolExeName);
            if (File.Exists(full))
                return full;
        }
        throw new FileNotFoundException(
            $"Не найдена утилита {toolExeName}. Укажите путь к папке bin PostgreSQL в настройках подключения (например: C:\\Program Files\\PostgreSQL\\16\\bin).");
    }

    public async Task CreatePgDumpBackupAsync(ConnectionSettings settings, string outputPath, bool plainSql = false)
    {
        var pgDump = ResolveToolPath("pg_dump.exe", settings.PgBinPath);
        var args = new List<string>
        {
            "-h", settings.Host,
            "-p", settings.Port.ToString(CultureInfo.InvariantCulture),
            "-U", settings.Username,
            "-F", plainSql ? "p" : "c",
            "-f", outputPath,
            settings.Database
        };

        await RunProcessAsync(pgDump, args, settings.Password);
    }

    public async Task RestoreFullPgBackupAsync(ConnectionSettings settings, string backupPath)
    {
        if (!File.Exists(backupPath))
            throw new FileNotFoundException("Файл резервной копии не найден.", backupPath);

        if (backupPath.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
        {
            var psql = ResolveToolPath("psql.exe", settings.PgBinPath);
            var sqlArgs = new List<string>
            {
                "-h", settings.Host,
                "-p", settings.Port.ToString(CultureInfo.InvariantCulture),
                "-U", settings.Username,
                "-d", settings.Database,
                "-v", "ON_ERROR_STOP=1",
                "-f", backupPath
            };
            await RunProcessAsync(psql, sqlArgs, settings.Password);
            return;
        }

        var pgRestore = ResolveToolPath("pg_restore.exe", settings.PgBinPath);
        var args = new List<string>
        {
            "-h", settings.Host,
            "-p", settings.Port.ToString(CultureInfo.InvariantCulture),
            "-U", settings.Username,
            "-d", settings.Database,
            "--clean",
            "--if-exists",
            "--no-owner",
            "--no-privileges",
            backupPath
        };

        await RunProcessAsync(pgRestore, args, settings.Password);
    }

    public async Task RestoreTablePgBackupAsync(
        ConnectionSettings settings,
        string backupPath,
        string schema,
        string tableName,
        bool dataOnly)
    {
        if (!File.Exists(backupPath))
            throw new FileNotFoundException("Файл резервной копии не найден.", backupPath);

        var pgRestore = ResolveToolPath("pg_restore.exe", settings.PgBinPath);
        var args = new List<string>
        {
            "-h", settings.Host,
            "-p", settings.Port.ToString(CultureInfo.InvariantCulture),
            "-U", settings.Username,
            "-d", settings.Database,
            "--no-owner",
            "--no-privileges",
            "-n", schema,
            "-t", tableName
        };

        if (dataOnly)
        {
            args.Add("-a");
        }
        else
        {
            args.Add("--clean");
            args.Add("--if-exists");
        }

        args.Add(backupPath);
        await RunProcessAsync(pgRestore, args, settings.Password);
    }

    private static async Task RunProcessAsync(string exePath, IEnumerable<string> args, string password)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        if (!string.IsNullOrEmpty(password))
            psi.Environment["PGPASSWORD"] = password;

        using var proc = new Process { StartInfo = psi };
        proc.Start();

        var stdoutTask = proc.StandardOutput.ReadToEndAsync();
        var stderrTask = proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        if (proc.ExitCode != 0)
        {
            var msg = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
            throw new InvalidOperationException($"Ошибка утилиты {Path.GetFileName(exePath)} (код {proc.ExitCode}):\n{msg}");
        }
    }

    public async Task<DatabaseBackupSnapshot> CreateSnapshotAsync(DatabaseService db, string filePath)
    {
        var schema = db.Settings.Schema;
        var tables = await db.GetTablesAsync(schema);

        var snapshot = new DatabaseBackupSnapshot
        {
            CreatedAtUtc = DateTime.UtcNow,
            DatabaseName = db.Settings.Database,
            SchemaName = schema
        };

        foreach (var table in tables)
        {
            var cols = await db.GetColumnsAsync(schema, table);
            var dt = await db.LoadTableDataAsync(schema, table, cols, limit: 0);

            var rows = new List<Dictionary<string, object?>>(dt.Rows.Count);
            foreach (DataRow dr in dt.Rows)
            {
                var rowDict = new Dictionary<string, object?>();
                foreach (DataColumn dc in dt.Columns)
                {
                    var val = dr[dc];
                    rowDict[dc.ColumnName] = val == DBNull.Value ? null : NormalizeForJson(val);
                }
                rows.Add(rowDict);
            }

            snapshot.Tables.Add(new TableBackupSnapshot
            {
                TableName = table,
                Columns = cols,
                PrimaryKeys = cols.Where(c => c.IsPrimaryKey).Select(c => c.Name).ToList(),
                Rows = rows
            });
        }

        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        await File.WriteAllTextAsync(filePath, json, Encoding.UTF8);
        return snapshot;
    }

    public static DatabaseBackupSnapshot LoadSnapshot(string filePath)
    {
        var json = File.ReadAllText(filePath, Encoding.UTF8);
        return JsonSerializer.Deserialize<DatabaseBackupSnapshot>(json, JsonOptions)
            ?? throw new InvalidOperationException("Не удалось прочитать файл снимка резервной копии.");
    }

    public async Task<int> RestoreTableFromSnapshotAsync(
        DatabaseService db,
        TableBackupSnapshot tableSnap,
        string targetSchema,
        bool recreateTable)
    {
        await using var conn = db.CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            var qualified = DatabaseService.QualifiedName(targetSchema, tableSnap.TableName);

            if (recreateTable)
            {
                await using var dropCmd = new NpgsqlCommand($"DROP TABLE IF EXISTS {qualified} CASCADE;", conn, tx);
                await dropCmd.ExecuteNonQueryAsync();
            }

            var existingTables = await GetTablesInTransactionAsync(conn, tx, targetSchema);
            if (!existingTables.Contains(tableSnap.TableName, StringComparer.OrdinalIgnoreCase))
            {
                var createSql = BuildCreateTableSql(targetSchema, tableSnap, existingTables);
                await using var createCmd = new NpgsqlCommand(createSql, conn, tx);
                await createCmd.ExecuteNonQueryAsync();
            }

            int inserted = await InsertSnapshotRowsAsync(conn, tx, targetSchema, tableSnap, tableSnap.Rows);
            await ResetIdentitySequencesAsync(conn, tx, targetSchema, tableSnap);
            await tx.CommitAsync();
            return inserted;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<int> RestoreRowsFromSnapshotAsync(
        DatabaseService db,
        TableBackupSnapshot tableSnap,
        string targetSchema,
        IReadOnlyList<Dictionary<string, object?>> rowsToRestore)
    {
        if (rowsToRestore.Count == 0)
            return 0;

        await using var conn = db.CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            int inserted = await InsertSnapshotRowsAsync(conn, tx, targetSchema, tableSnap, rowsToRestore);
            await ResetIdentitySequencesAsync(conn, tx, targetSchema, tableSnap);
            await tx.CommitAsync();
            return inserted;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<int> RestoreAllFromSnapshotAsync(
        DatabaseService db,
        DatabaseBackupSnapshot snapshot,
        string targetSchema)
    {
        var ordered = OrderTablesByDependencies(snapshot.Tables);

        await using var conn = db.CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            await using (var ensureSchema = new NpgsqlCommand(
                $"CREATE SCHEMA IF NOT EXISTS {DatabaseService.QuoteIdent(targetSchema)};", conn, tx))
            {
                await ensureSchema.ExecuteNonQueryAsync();
            }

            foreach (var tbl in ordered.AsEnumerable().Reverse())
            {
                var qualified = DatabaseService.QualifiedName(targetSchema, tbl.TableName);
                await using var dropCmd = new NpgsqlCommand($"DROP TABLE IF EXISTS {qualified} CASCADE;", conn, tx);
                await dropCmd.ExecuteNonQueryAsync();
            }

            var createdTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int totalRows = 0;

            foreach (var tbl in ordered)
            {
                var createSql = BuildCreateTableSql(targetSchema, tbl, createdTables);
                await using var createCmd = new NpgsqlCommand(createSql, conn, tx);
                await createCmd.ExecuteNonQueryAsync();
                createdTables.Add(tbl.TableName);
            }

            foreach (var tbl in ordered)
            {
                totalRows += await InsertSnapshotRowsAsync(conn, tx, targetSchema, tbl, tbl.Rows);
                await ResetIdentitySequencesAsync(conn, tx, targetSchema, tbl);
            }

            await tx.CommitAsync();
            return totalRows;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    private static async Task<HashSet<string>> GetTablesInTransactionAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction tx,
        string schema)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        const string sql = """
            SELECT table_name
            FROM information_schema.tables
            WHERE table_schema = @schema AND table_type = 'BASE TABLE';
            """;
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        cmd.Parameters.AddWithValue("schema", schema);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            set.Add(r.GetString(0));
        return set;
    }

    private static string BuildCreateTableSql(
        string schema,
        TableBackupSnapshot tableSnap,
        HashSet<string> availableTables)
    {
        var colLines = new List<string>();
        var fkLines = new List<string>();

        foreach (var col in tableSnap.Columns.OrderBy(c => c.OrdinalPosition))
        {
            var sb = new StringBuilder();
            sb.Append(DatabaseService.QuoteIdent(col.Name)).Append(' ');

            if (col.IsIdentity)
            {
                var baseType = col.UdtName.Equals("int8", StringComparison.OrdinalIgnoreCase) ? "BIGINT" : "INTEGER";
                sb.Append($"{baseType} GENERATED BY DEFAULT AS IDENTITY");
            }
            else if (!string.IsNullOrWhiteSpace(col.ColumnDefault) &&
                     col.ColumnDefault.Contains("nextval(", StringComparison.OrdinalIgnoreCase))
            {
                var serialType = col.UdtName.Equals("int8", StringComparison.OrdinalIgnoreCase) ? "BIGSERIAL" : "SERIAL";
                sb.Append(serialType);
            }
            else
            {
                sb.Append(col.FullSqlType);
                if (!col.IsNullable)
                    sb.Append(" NOT NULL");
                if (!string.IsNullOrWhiteSpace(col.ColumnDefault))
                    sb.Append($" DEFAULT {col.ColumnDefault}");
            }

            colLines.Add(sb.ToString());

            if (col.IsForeignKey &&
                !string.IsNullOrWhiteSpace(col.ForeignTable) &&
                !string.IsNullOrWhiteSpace(col.ForeignColumn) &&
                availableTables.Contains(col.ForeignTable))
            {
                fkLines.Add(
                    $"FOREIGN KEY ({DatabaseService.QuoteIdent(col.Name)}) REFERENCES {DatabaseService.QualifiedName(schema, col.ForeignTable)} ({DatabaseService.QuoteIdent(col.ForeignColumn)})");
            }
        }

        if (tableSnap.PrimaryKeys.Count > 0)
        {
            colLines.Add($"PRIMARY KEY ({string.Join(", ", tableSnap.PrimaryKeys.Select(DatabaseService.QuoteIdent))})");
        }

        colLines.AddRange(fkLines);
        return $"CREATE TABLE IF NOT EXISTS {DatabaseService.QualifiedName(schema, tableSnap.TableName)} (\n    {string.Join(",\n    ", colLines)}\n);";
    }

    private static async Task<int> InsertSnapshotRowsAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction tx,
        string schema,
        TableBackupSnapshot tableSnap,
        IReadOnlyList<Dictionary<string, object?>> rows)
    {
        if (rows.Count == 0 || tableSnap.Columns.Count == 0)
            return 0;

        var cols = tableSnap.Columns.OrderBy(c => c.OrdinalPosition).ToList();
        var colNamesSql = string.Join(", ", cols.Select(c => DatabaseService.QuoteIdent(c.Name)));
        var paramPlaceholders = string.Join(", ", cols.Select((_, i) => $"@p{i}"));

        var conflictClause = tableSnap.PrimaryKeys.Count > 0
            ? $" ON CONFLICT ({string.Join(", ", tableSnap.PrimaryKeys.Select(DatabaseService.QuoteIdent))}) DO NOTHING"
            : string.Empty;

        var sql = $"INSERT INTO {DatabaseService.QualifiedName(schema, tableSnap.TableName)} ({colNamesSql}) OVERRIDING SYSTEM VALUE VALUES ({paramPlaceholders}){conflictClause};";
        if (!cols.Any(c => c.IsIdentity))
            sql = $"INSERT INTO {DatabaseService.QualifiedName(schema, tableSnap.TableName)} ({colNamesSql}) VALUES ({paramPlaceholders}){conflictClause};";

        int inserted = 0;
        foreach (var row in rows)
        {
            await using var cmd = new NpgsqlCommand(sql, conn, tx);
            for (int i = 0; i < cols.Count; i++)
            {
                var col = cols[i];
                row.TryGetValue(col.Name, out var rawVal);
                var converted = ConvertSnapshotValue(rawVal, col);
                cmd.Parameters.AddWithValue($"p{i}", converted ?? DBNull.Value);
            }
            inserted += await cmd.ExecuteNonQueryAsync();
        }
        return inserted;
    }

    private static async Task ResetIdentitySequencesAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction tx,
        string schema,
        TableBackupSnapshot tableSnap)
    {
        foreach (var col in tableSnap.Columns.Where(c => c.IsAutoGenerated))
        {
            var qualified = DatabaseService.QualifiedName(schema, tableSnap.TableName);
            var qCol = DatabaseService.QuoteIdent(col.Name);
            var sql = $"""
                SELECT setval(
                    pg_get_serial_sequence(@tbl, @col),
                    COALESCE((SELECT MAX({qCol}) FROM {qualified}), 1),
                    (SELECT COUNT(*) > 0 FROM {qualified})
                )
                WHERE pg_get_serial_sequence(@tbl, @col) IS NOT NULL;
                """;
            await using var cmd = new NpgsqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("tbl", $"{schema}.{tableSnap.TableName}");
            cmd.Parameters.AddWithValue("col", col.Name);
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private static List<TableBackupSnapshot> OrderTablesByDependencies(List<TableBackupSnapshot> tables)
    {
        var byName = tables.ToDictionary(t => t.TableName, StringComparer.OrdinalIgnoreCase);
        var result = new List<TableBackupSnapshot>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visiting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Visit(TableBackupSnapshot tbl)
        {
            if (visited.Contains(tbl.TableName))
                return;
            if (!visiting.Add(tbl.TableName))
                return;

            foreach (var fkTable in tbl.Columns
                .Where(c => c.IsForeignKey && !string.IsNullOrWhiteSpace(c.ForeignTable))
                .Select(c => c.ForeignTable!)
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!fkTable.Equals(tbl.TableName, StringComparison.OrdinalIgnoreCase) &&
                    byName.TryGetValue(fkTable, out var parent))
                {
                    Visit(parent);
                }
            }

            visiting.Remove(tbl.TableName);
            if (visited.Add(tbl.TableName))
                result.Add(tbl);
        }

        foreach (var tbl in tables)
            Visit(tbl);

        return result;
    }

    private static object? NormalizeForJson(object value)
    {
        return value switch
        {
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TimeOnly t => t.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
            DateTime dt => dt.ToString("O", CultureInfo.InvariantCulture),
            DateTimeOffset dto => dto.ToString("O", CultureInfo.InvariantCulture),
            byte[] bytes => Convert.ToBase64String(bytes),
            _ => value
        };
    }

    public static object? ConvertSnapshotValue(object? rawValue, ColumnMetadata col)
    {
        if (rawValue is null || rawValue == DBNull.Value)
            return null;

        if (rawValue is JsonElement je)
        {
            if (je.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                return null;

            var text = je.ValueKind == JsonValueKind.String ? je.GetString() : je.GetRawText();
            if (col.UdtName.Equals("bytea", StringComparison.OrdinalIgnoreCase) && text is not null)
                return Convert.FromBase64String(text);

            return DatabaseService.ConvertInputToClrValue(text, col);
        }

        return DatabaseService.ConvertInputToClrValue(
            Convert.ToString(rawValue, CultureInfo.InvariantCulture), col);
    }
}
