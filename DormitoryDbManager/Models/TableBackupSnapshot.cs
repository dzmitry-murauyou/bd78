namespace DormitoryDbManager.Models;

public sealed class DatabaseBackupSnapshot
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string DatabaseName { get; set; } = string.Empty;
    public string SchemaName { get; set; } = string.Empty;
    public List<TableBackupSnapshot> Tables { get; set; } = new();
}

public sealed class TableBackupSnapshot
{
    public string TableName { get; set; } = string.Empty;
    public List<ColumnMetadata> Columns { get; set; } = new();
    public List<string> PrimaryKeys { get; set; } = new();
    public List<Dictionary<string, object?>> Rows { get; set; } = new();
}
