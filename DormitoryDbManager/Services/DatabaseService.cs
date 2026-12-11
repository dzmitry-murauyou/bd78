using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DormitoryDbManager.Models;
using Npgsql;

namespace DormitoryDbManager.Services;

public sealed class NewColumnDefinition
{
    public string Name { get; set; } = string.Empty;
    public string SqlType { get; set; } = "VARCHAR(100)";
    public bool IsPrimaryKey { get; set; }
    public bool IsIdentity { get; set; }
    public bool IsNotNull { get; set; }
    public bool IsUnique { get; set; }
    public string? DefaultExpression { get; set; }
    public string? ForeignTable { get; set; }
    public string? ForeignColumn { get; set; }
}

public sealed class QueryExecutionResult
{
    public DataTable? Table { get; set; }
    public int RecordsAffected { get; set; }
    public TimeSpan Elapsed { get; set; }
    public bool HasResultSet => Table is not null;
}

public sealed class DatabaseService
{
    public ConnectionSettings Settings { get; private set; }

    public DatabaseService(ConnectionSettings settings)
    {
        Settings = settings.Clone();
    }

    public void UpdateSettings(ConnectionSettings settings)
    {
        Settings = settings.Clone();
    }

    public NpgsqlConnection CreateConnection(ConnectionSettings? overrideSettings = null)
    {
        var s = overrideSettings ?? Settings;
        return new NpgsqlConnection(s.BuildConnectionString());
    }

    public static string QuoteIdent(string identifier)
    {
        return "\"" + identifier.Replace("\"", "\"\"") + "\"";
    }

    public static string QualifiedName(string schema, string table)
    {
        return $"{QuoteIdent(schema)}.{QuoteIdent(table)}";
    }

    public async Task<string> TestConnectionAsync(ConnectionSettings settings)
    {
        await using var conn = CreateConnection(settings);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("SELECT version();", conn);
        var ver = Convert.ToString(await cmd.ExecuteScalarAsync()) ?? "PostgreSQL";
        return ver;
    }

    public async Task<bool> SchemaExistsAsync(string schema)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "SELECT EXISTS(SELECT 1 FROM information_schema.schemata WHERE schema_name = @s);", conn);
        cmd.Parameters.AddWithValue("s", schema);
        var res = await cmd.ExecuteScalarAsync();
        return res is bool b && b;
    }

    public async Task<List<string>> GetSchemasAsync()
    {
        var result = new List<string>();
        await using var conn = CreateConnection();
        await conn.OpenAsync();
        const string sql = """
            SELECT schema_name
            FROM information_schema.schemata
            WHERE schema_name NOT LIKE 'pg_%'
              AND schema_name <> 'information_schema'
            ORDER BY CASE WHEN schema_name = 'dormitory' THEN 0 ELSE 1 END, schema_name;
            """;
        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(reader.GetString(0));
        }
        return result;
    }

    public async Task<List<string>> GetTablesAsync(string? schema = null)
    {
        var targetSchema = string.IsNullOrWhiteSpace(schema) ? Settings.Schema : schema;
        var tables = new List<string>();
        await using var conn = CreateConnection();
        await conn.OpenAsync();
        const string sql = """
            SELECT table_name
            FROM information_schema.tables
            WHERE table_schema = @schema
              AND table_type = 'BASE TABLE'
            ORDER BY table_name;
            """;
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("schema", targetSchema);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }
        return tables;
    }

    public async Task<List<ColumnMetadata>> GetColumnsAsync(string schema, string table)
    {
        var columns = new List<ColumnMetadata>();
        await using var conn = CreateConnection();
        await conn.OpenAsync();

        const string colSql = """
            SELECT
                c.ordinal_position,
                c.column_name,
                c.data_type,
                c.udt_name,
                c.is_nullable,
                c.column_default,
                c.is_identity,
                c.character_maximum_length,
                c.numeric_precision,
                c.numeric_scale
            FROM information_schema.columns c
            WHERE c.table_schema = @schema
              AND c.table_name = @table
            ORDER BY c.ordinal_position;
            """;

        await using (var cmd = new NpgsqlCommand(colSql, conn))
        {
            cmd.Parameters.AddWithValue("schema", schema);
            cmd.Parameters.AddWithValue("table", table);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var dataType = reader.GetString(2);
                var udtName = reader.GetString(3);
                int? charMaxLen = reader.IsDBNull(7) ? null : reader.GetInt32(7);
                int? numPrec = reader.IsDBNull(8) ? null : reader.GetInt32(8);
                int? numScale = reader.IsDBNull(9) ? null : reader.GetInt32(9);

                columns.Add(new ColumnMetadata
                {
                    OrdinalPosition = reader.GetInt32(0),
                    Name = reader.GetString(1),
                    DataType = dataType,
                    UdtName = udtName,
                    FullSqlType = FormatSqlType(dataType, udtName, charMaxLen, numPrec, numScale),
                    IsNullable = string.Equals(reader.GetString(4), "YES", StringComparison.OrdinalIgnoreCase),
                    ColumnDefault = reader.IsDBNull(5) ? null : reader.GetString(5),
                    IsIdentity = string.Equals(reader.GetString(6), "YES", StringComparison.OrdinalIgnoreCase),
                    CharacterMaxLength = charMaxLen,
                    NumericPrecision = numPrec,
                    NumericScale = numScale
                });
            }
        }

        const string pkSql = """
            SELECT kcu.column_name
            FROM information_schema.table_constraints tc
            JOIN information_schema.key_column_usage kcu
              ON tc.constraint_name = kcu.constraint_name
             AND tc.table_schema = kcu.table_schema
            WHERE tc.table_schema = @schema
              AND tc.table_name = @table
              AND tc.constraint_type = 'PRIMARY KEY';
            """;

        var pkSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new NpgsqlCommand(pkSql, conn))
        {
            cmd.Parameters.AddWithValue("schema", schema);
            cmd.Parameters.AddWithValue("table", table);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                pkSet.Add(reader.GetString(0));
            }
        }

        const string fkSql = """
            SELECT
                a.attname AS column_name,
                nf.nspname AS foreign_schema,
                clf.relname AS foreign_table,
                af.attname AS foreign_column
            FROM pg_constraint con
            JOIN pg_class cl ON cl.oid = con.conrelid
            JOIN pg_namespace n ON n.oid = cl.relnamespace
            JOIN pg_attribute a ON a.attrelid = con.conrelid AND a.attnum = con.conkey[1]
            JOIN pg_class clf ON clf.oid = con.confrelid
            JOIN pg_namespace nf ON nf.oid = clf.relnamespace
            JOIN pg_attribute af ON af.attrelid = con.confrelid AND af.attnum = con.confkey[1]
            WHERE con.contype = 'f'
              AND n.nspname = @schema
              AND cl.relname = @table
              AND array_length(con.conkey, 1) = 1;
            """;

        var fkMap = new Dictionary<string, (string FSchema, string FTable, string FCol)>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new NpgsqlCommand(fkSql, conn))
        {
            cmd.Parameters.AddWithValue("schema", schema);
            cmd.Parameters.AddWithValue("table", table);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                fkMap[reader.GetString(0)] = (reader.GetString(1), reader.GetString(2), reader.GetString(3));
            }
        }

        foreach (var col in columns)
        {
            col.IsPrimaryKey = pkSet.Contains(col.Name);
            if (fkMap.TryGetValue(col.Name, out var fk))
            {
                col.IsForeignKey = true;
                col.ForeignSchema = fk.FSchema;
                col.ForeignTable = fk.FTable;
                col.ForeignColumn = fk.FCol;
            }
        }

        return columns;
    }

    public async Task<Dictionary<string, List<ColumnMetadata>>> GetAllTablesWithColumnsAsync(string schema)
    {
        var result = new Dictionary<string, List<ColumnMetadata>>(StringComparer.OrdinalIgnoreCase);
        var tables = await GetTablesAsync(schema);
        foreach (var table in tables)
        {
            result[table] = await GetColumnsAsync(schema, table);
        }
        return result;
    }

    public async Task<DataTable> LoadTableDataAsync(
        string schema,
        string table,
        List<ColumnMetadata> columns,
        string? filterColumn = null,
        string? filterOperator = null,
        string? filterValue = null,
        string? sortColumn = null,
        bool sortDescending = false,
        int limit = 1000)
    {
        var colList = columns.Count > 0
            ? string.Join(", ", columns.Select(c => QuoteIdent(c.Name)))
            : "*";

        var sb = new StringBuilder();
        sb.Append($"SELECT {colList} FROM {QualifiedName(schema, table)}");

        var parameters = new Dictionary<string, object?>();
        if (!string.IsNullOrWhiteSpace(filterColumn) && !string.IsNullOrWhiteSpace(filterOperator))
        {
            var qCol = QuoteIdent(filterColumn);
            switch (filterOperator)
            {
                case "Содержит":
                    if (!string.IsNullOrEmpty(filterValue))
                    {
                        sb.Append($" WHERE CAST({qCol} AS TEXT) ILIKE @filterVal");
                        parameters["filterVal"] = $"%{filterValue}%";
                    }
                    break;
                case "Равно":
                    sb.Append($" WHERE CAST({qCol} AS TEXT) = @filterVal");
                    parameters["filterVal"] = filterValue ?? string.Empty;
                    break;
                case "Не равно":
                    sb.Append($" WHERE CAST({qCol} AS TEXT) <> @filterVal");
                    parameters["filterVal"] = filterValue ?? string.Empty;
                    break;
                case "Начинается с":
                    sb.Append($" WHERE CAST({qCol} AS TEXT) ILIKE @filterVal");
                    parameters["filterVal"] = $"{filterValue}%";
                    break;
                case "Больше (>)":
                    if (!string.IsNullOrWhiteSpace(filterValue))
                    {
                        var meta = columns.FirstOrDefault(c => c.Name == filterColumn);
                        sb.Append($" WHERE {qCol} > @filterVal");
                        parameters["filterVal"] = meta is not null
                            ? ConvertInputToClrValue(filterValue, meta) ?? filterValue
                            : filterValue;
                    }
                    break;
                case "Меньше (<)":
                    if (!string.IsNullOrWhiteSpace(filterValue))
                    {
                        var meta = columns.FirstOrDefault(c => c.Name == filterColumn);
                        sb.Append($" WHERE {qCol} < @filterVal");
                        parameters["filterVal"] = meta is not null
                            ? ConvertInputToClrValue(filterValue, meta) ?? filterValue
                            : filterValue;
                    }
                    break;
                case "IS NULL":
                    sb.Append($" WHERE {qCol} IS NULL");
                    break;
                case "IS NOT NULL":
                    sb.Append($" WHERE {qCol} IS NOT NULL");
                    break;
            }
        }

        if (!string.IsNullOrWhiteSpace(sortColumn))
        {
            sb.Append($" ORDER BY {QuoteIdent(sortColumn)} {(sortDescending ? "DESC" : "ASC")}");
        }
        else
        {
            var pks = columns.Where(c => c.IsPrimaryKey).Select(c => QuoteIdent(c.Name)).ToList();
            if (pks.Count > 0)
                sb.Append($" ORDER BY {string.Join(", ", pks)} ASC");
        }

        if (limit > 0)
            sb.Append($" LIMIT {limit}");

        var res = await ExecuteQueryAsync(sb.ToString(), parameters, useTransaction: false);
        return res.Table ?? new DataTable();
    }

    public async Task InsertRowAsync(
        string schema,
        string table,
        IReadOnlyList<ColumnMetadata> columns,
        Dictionary<string, object?> values)
    {
        var colsToInsert = new List<string>();
        var paramNames = new List<string>();
        var parameters = new Dictionary<string, object?>();

        int idx = 0;
        foreach (var col in columns)
        {
            if (!values.TryGetValue(col.Name, out var val))
                continue;

            if (val is null && col.IsAutoGenerated)
                continue;

            colsToInsert.Add(QuoteIdent(col.Name));
            var pName = $"p{idx++}";
            paramNames.Add("@" + pName);
            parameters[pName] = val;
        }

        string sql = colsToInsert.Count == 0
            ? $"INSERT INTO {QualifiedName(schema, table)} DEFAULT VALUES;"
            : $"INSERT INTO {QualifiedName(schema, table)} ({string.Join(", ", colsToInsert)}) VALUES ({string.Join(", ", paramNames)});";

        await ExecuteNonQueryInTransactionAsync(sql, parameters);
    }

    public async Task UpdateRowAsync(
        string schema,
        string table,
        Dictionary<string, object?> newValues,
        Dictionary<string, object?> pkValues)
    {
        if (pkValues.Count == 0)
            throw new InvalidOperationException("Таблица не имеет первичного ключа; обновление строки невозможно.");
        if (newValues.Count == 0)
            return;

        var setClauses = new List<string>();
        var whereClauses = new List<string>();
        var parameters = new Dictionary<string, object?>();
        int idx = 0;

        foreach (var (colName, val) in newValues)
        {
            var pName = $"v{idx++}";
            setClauses.Add($"{QuoteIdent(colName)} = @{pName}");
            parameters[pName] = val;
        }

        foreach (var (pkName, pkVal) in pkValues)
        {
            var pName = $"k{idx++}";
            whereClauses.Add($"{QuoteIdent(pkName)} = @{pName}");
            parameters[pName] = pkVal;
        }

        var sql = $"UPDATE {QualifiedName(schema, table)} SET {string.Join(", ", setClauses)} WHERE {string.Join(" AND ", whereClauses)};";
        var affected = await ExecuteNonQueryInTransactionAsync(sql, parameters);
        if (affected == 0)
            throw new InvalidOperationException("Запись с указанным первичным ключом не найдена.");
    }

    public async Task<int> DeleteRowsAsync(
        string schema,
        string table,
        IReadOnlyList<Dictionary<string, object?>> pkRows)
    {
        if (pkRows.Count == 0)
            return 0;

        await using var conn = CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            int totalDeleted = 0;
            foreach (var pkRow in pkRows)
            {
                if (pkRow.Count == 0)
                    continue;

                var whereClauses = new List<string>();
                await using var cmd = new NpgsqlCommand { Connection = conn, Transaction = tx };
                int idx = 0;
                foreach (var (col, val) in pkRow)
                {
                    if (val is null || val == DBNull.Value)
                    {
                        whereClauses.Add($"{QuoteIdent(col)} IS NULL");
                    }
                    else
                    {
                        var pName = $"pk{idx++}";
                        whereClauses.Add($"{QuoteIdent(col)} = @{pName}");
                        cmd.Parameters.AddWithValue(pName, val);
                    }
                }

                cmd.CommandText = $"DELETE FROM {QualifiedName(schema, table)} WHERE {string.Join(" AND ", whereClauses)};";
                totalDeleted += await cmd.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
            return totalDeleted;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task CreateTableAsync(string schema, string tableName, IReadOnlyList<NewColumnDefinition> columns)
    {
        if (string.IsNullOrWhiteSpace(tableName))
            throw new ArgumentException("Укажите имя таблицы.");
        if (columns.Count == 0)
            throw new ArgumentException("Добавьте хотя бы один столбец.");

        var colDefs = new List<string>();
        var pkCols = columns.Where(c => c.IsPrimaryKey).Select(c => QuoteIdent(c.Name)).ToList();
        var fkDefs = new List<string>();

        foreach (var col in columns)
        {
            if (string.IsNullOrWhiteSpace(col.Name))
                throw new ArgumentException("Имя столбца не может быть пустым.");

            var sb = new StringBuilder();
            sb.Append(QuoteIdent(col.Name.Trim())).Append(' ');

            if (col.IsIdentity)
            {
                if (col.SqlType.Contains("BIGINT", StringComparison.OrdinalIgnoreCase))
                    sb.Append("BIGINT GENERATED BY DEFAULT AS IDENTITY");
                else
                    sb.Append("INTEGER GENERATED BY DEFAULT AS IDENTITY");
            }
            else
            {
                sb.Append(col.SqlType);
            }

            if (col.IsNotNull || col.IsPrimaryKey)
                sb.Append(" NOT NULL");
            if (col.IsUnique && !col.IsPrimaryKey)
                sb.Append(" UNIQUE");
            if (!string.IsNullOrWhiteSpace(col.DefaultExpression) && !col.IsIdentity)
                sb.Append($" DEFAULT {col.DefaultExpression.Trim()}");

            colDefs.Add(sb.ToString());

            if (!string.IsNullOrWhiteSpace(col.ForeignTable) && !string.IsNullOrWhiteSpace(col.ForeignColumn))
            {
                fkDefs.Add(
                    $"FOREIGN KEY ({QuoteIdent(col.Name.Trim())}) REFERENCES {QualifiedName(schema, col.ForeignTable.Trim())} ({QuoteIdent(col.ForeignColumn.Trim())})");
            }
        }

        if (pkCols.Count > 0)
            colDefs.Add($"PRIMARY KEY ({string.Join(", ", pkCols)})");

        colDefs.AddRange(fkDefs);

        var sql = $"CREATE TABLE {QualifiedName(schema, tableName.Trim())} (\n    {string.Join(",\n    ", colDefs)}\n);";
        await ExecuteNonQueryInTransactionAsync(sql);
    }

    public async Task DropTableAsync(string schema, string tableName, bool cascade)
    {
        var sql = $"DROP TABLE {QualifiedName(schema, tableName)}{(cascade ? " CASCADE" : "")};";
        await ExecuteNonQueryInTransactionAsync(sql);
    }

    public async Task AddColumnAsync(string schema, string tableName, NewColumnDefinition col)
    {
        var sb = new StringBuilder();
        sb.Append($"ALTER TABLE {QualifiedName(schema, tableName)} ADD COLUMN {QuoteIdent(col.Name.Trim())} ");
        if (col.IsIdentity)
            sb.Append("INTEGER GENERATED BY DEFAULT AS IDENTITY");
        else
            sb.Append(col.SqlType);

        if (col.IsNotNull)
            sb.Append(" NOT NULL");
        if (col.IsUnique)
            sb.Append(" UNIQUE");
        if (!string.IsNullOrWhiteSpace(col.DefaultExpression) && !col.IsIdentity)
            sb.Append($" DEFAULT {col.DefaultExpression.Trim()}");

        sb.Append(';');
        await ExecuteNonQueryInTransactionAsync(sb.ToString());
    }

    public async Task AlterColumnAsync(
        string schema,
        string tableName,
        ColumnMetadata currentCol,
        string newName,
        string newSqlType,
        bool isNullable,
        string? defaultExpr)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            var qualified = QualifiedName(schema, tableName);
            var workingName = currentCol.Name;

            if (!string.Equals(currentCol.Name, newName, StringComparison.Ordinal))
            {
                var renameSql = $"ALTER TABLE {qualified} RENAME COLUMN {QuoteIdent(currentCol.Name)} TO {QuoteIdent(newName)};";
                await using var cmdRename = new NpgsqlCommand(renameSql, conn, tx);
                await cmdRename.ExecuteNonQueryAsync();
                workingName = newName;
            }

            if (!string.IsNullOrWhiteSpace(newSqlType) &&
                !string.Equals(currentCol.FullSqlType.Trim(), newSqlType.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                var typeSql = $"ALTER TABLE {qualified} ALTER COLUMN {QuoteIdent(workingName)} TYPE {newSqlType} USING {QuoteIdent(workingName)}::{newSqlType};";
                await using var cmdType = new NpgsqlCommand(typeSql, conn, tx);
                await cmdType.ExecuteNonQueryAsync();
            }

            if (currentCol.IsNullable != isNullable)
            {
                var nullSql = isNullable
                    ? $"ALTER TABLE {qualified} ALTER COLUMN {QuoteIdent(workingName)} DROP NOT NULL;"
                    : $"ALTER TABLE {qualified} ALTER COLUMN {QuoteIdent(workingName)} SET NOT NULL;";
                await using var cmdNull = new NpgsqlCommand(nullSql, conn, tx);
                await cmdNull.ExecuteNonQueryAsync();
            }

            var prevDef = (currentCol.ColumnDefault ?? string.Empty).Trim();
            var nextDef = (defaultExpr ?? string.Empty).Trim();
            if (!string.Equals(prevDef, nextDef, StringComparison.Ordinal))
            {
                var defSql = string.IsNullOrWhiteSpace(nextDef)
                    ? $"ALTER TABLE {qualified} ALTER COLUMN {QuoteIdent(workingName)} DROP DEFAULT;"
                    : $"ALTER TABLE {qualified} ALTER COLUMN {QuoteIdent(workingName)} SET DEFAULT {nextDef};";
                await using var cmdDef = new NpgsqlCommand(defSql, conn, tx);
                await cmdDef.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task DropColumnAsync(string schema, string tableName, string columnName, bool cascade)
    {
        var sql = $"ALTER TABLE {QualifiedName(schema, tableName)} DROP COLUMN {QuoteIdent(columnName)}{(cascade ? " CASCADE" : "")};";
        await ExecuteNonQueryInTransactionAsync(sql);
    }

    public async Task<string> ResolveSqlForActiveSchemaAsync(string sql)
    {
        if (string.Equals(Settings.Schema, "dormitory", StringComparison.OrdinalIgnoreCase))
            return sql;

        if (await SchemaExistsAsync("dormitory"))
            return sql;

        return Regex.Replace(
            sql,
            @"\bdormitory\.",
            $"{QuoteIdent(Settings.Schema)}.",
            RegexOptions.IgnoreCase);
    }

    public async Task<QueryExecutionResult> ExecuteQueryAsync(
        string sql,
        Dictionary<string, object?>? parameters = null,
        bool useTransaction = true)
    {
        var sw = Stopwatch.StartNew();
        await using var conn = CreateConnection();
        await conn.OpenAsync();

        NpgsqlTransaction? tx = useTransaction ? await conn.BeginTransactionAsync() : null;
        try
        {
            await using var cmd = new NpgsqlCommand(sql, conn, tx);
            if (parameters is not null)
            {
                foreach (var (k, v) in parameters)
                {
                    cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
                }
            }

            await using var reader = await cmd.ExecuteReaderAsync();
            DataTable? table = null;

            if (reader.FieldCount > 0)
            {
                table = ReadReaderToDataTable(reader);
            }

            int affected = reader.RecordsAffected;
            await reader.CloseAsync();

            if (tx is not null)
                await tx.CommitAsync();

            sw.Stop();
            return new QueryExecutionResult
            {
                Table = table,
                RecordsAffected = affected,
                Elapsed = sw.Elapsed
            };
        }
        catch
        {
            if (tx is not null)
            {
                try { await tx.RollbackAsync(); } catch { }
            }
            throw;
        }
        finally
        {
            if (tx is not null)
                await tx.DisposeAsync();
        }
    }

    private async Task<int> ExecuteNonQueryInTransactionAsync(string sql, Dictionary<string, object?>? parameters = null)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();
        try
        {
            await using var cmd = new NpgsqlCommand(sql, conn, tx);
            if (parameters is not null)
            {
                foreach (var (k, v) in parameters)
                {
                    cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
                }
            }

            int affected = await cmd.ExecuteNonQueryAsync();
            await tx.CommitAsync();
            return affected;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    private static DataTable ReadReaderToDataTable(NpgsqlDataReader reader)
    {
        var dt = new DataTable();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < reader.FieldCount; i++)
        {
            var baseName = reader.GetName(i);
            if (string.IsNullOrWhiteSpace(baseName))
                baseName = $"column_{i + 1}";

            var colName = baseName;
            int suffix = 2;
            while (usedNames.Contains(colName))
                colName = $"{baseName}_{suffix++}";

            usedNames.Add(colName);
            dt.Columns.Add(colName, typeof(object));
        }

        while (reader.Read())
        {
            var row = dt.NewRow();
            for (int i = 0; i < reader.FieldCount; i++)
            {
                row[i] = reader.IsDBNull(i) ? DBNull.Value : reader.GetValue(i);
            }
            dt.Rows.Add(row);
        }

        return dt;
    }

    public static object? ConvertInputToClrValue(string? rawInput, ColumnMetadata col)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
            return null;

        var text = rawInput.Trim();
        var udt = col.UdtName.ToLowerInvariant();
        var dt = col.DataType.ToLowerInvariant();

        if (udt is "int2" or "smallint")
            return short.Parse(text, CultureInfo.InvariantCulture);
        if (udt is "int4" or "integer" or "serial")
            return int.Parse(text, CultureInfo.InvariantCulture);
        if (udt is "int8" or "bigint" or "bigserial")
            return long.Parse(text, CultureInfo.InvariantCulture);
        if (udt is "numeric" or "decimal" or "money")
            return decimal.Parse(text.Replace(',', '.'), CultureInfo.InvariantCulture);
        if (udt is "float4" or "real")
            return float.Parse(text.Replace(',', '.'), CultureInfo.InvariantCulture);
        if (udt is "float8" or "double precision")
            return double.Parse(text.Replace(',', '.'), CultureInfo.InvariantCulture);
        if (udt is "bool" or "boolean")
        {
            if (text is "1" or "да" or "Да" or "ДА") return true;
            if (text is "0" or "нет" or "Нет" or "НЕТ") return false;
            return bool.Parse(text);
        }
        if (udt == "date")
            return DateOnly.Parse(text, CultureInfo.InvariantCulture);
        if (udt is "time" or "timetz")
            return TimeOnly.Parse(text, CultureInfo.InvariantCulture);
        if (dt.Contains("timestamp") || udt is "timestamp" or "timestamptz")
            return DateTime.Parse(text, CultureInfo.InvariantCulture);
        if (udt == "uuid")
            return Guid.Parse(text);

        return rawInput;
    }

    private static string FormatSqlType(
        string dataType,
        string udtName,
        int? charMaxLen,
        int? numPrec,
        int? numScale)
    {
        if (dataType.Equals("character varying", StringComparison.OrdinalIgnoreCase))
            return charMaxLen.HasValue ? $"VARCHAR({charMaxLen.Value})" : "VARCHAR";
        if (dataType.Equals("character", StringComparison.OrdinalIgnoreCase))
            return charMaxLen.HasValue ? $"CHAR({charMaxLen.Value})" : "CHAR";
        if (dataType.Equals("numeric", StringComparison.OrdinalIgnoreCase))
        {
            if (numPrec.HasValue && numScale.HasValue)
                return $"NUMERIC({numPrec.Value},{numScale.Value})";
            if (numPrec.HasValue)
                return $"NUMERIC({numPrec.Value})";
            return "NUMERIC";
        }
        if (dataType.Equals("USER-DEFINED", StringComparison.OrdinalIgnoreCase))
            return udtName;

        return dataType.ToUpperInvariant();
    }
}
