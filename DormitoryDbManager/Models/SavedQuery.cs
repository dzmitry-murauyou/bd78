namespace DormitoryDbManager.Models;

public sealed class SavedQuery
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Category { get; set; } = "Пользовательские запросы";
    public int Number { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Sql { get; set; } = string.Empty;
    public bool IsBuiltIn { get; set; }

    public string DisplayName =>
        Number > 0 ? $"[{Category}] №{Number}: {Title}" : $"[{Category}] {Title}";
}
