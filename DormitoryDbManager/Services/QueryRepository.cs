using System.Text.Encodings.Web;
using System.Text.Json;
using DormitoryDbManager.Models;

namespace DormitoryDbManager.Services;

public sealed class QueryRepository
{
    private readonly string _filePath;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public QueryRepository(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(AppContext.BaseDirectory, "queries.json");
    }

    public List<SavedQuery> LoadAll()
    {
        if (!File.Exists(_filePath))
            return new List<SavedQuery>();

        var json = File.ReadAllText(_filePath);
        return JsonSerializer.Deserialize<List<SavedQuery>>(json, _jsonOptions) ?? new List<SavedQuery>();
    }

    public void SaveAll(IEnumerable<SavedQuery> queries)
    {
        var list = queries.ToList();
        var json = JsonSerializer.Serialize(list, _jsonOptions);
        File.WriteAllText(_filePath, json);
    }

    public SavedQuery AddUserQuery(string title, string description, string sql, string category = "Пользовательские запросы")
    {
        var all = LoadAll();
        var nextNum = all.Where(q => !q.IsBuiltIn).Select(q => q.Number).DefaultIfEmpty(0).Max() + 1;
        var item = new SavedQuery
        {
            Id = "user_" + Guid.NewGuid().ToString("N")[..8],
            Category = category,
            Number = nextNum,
            Title = title.Trim(),
            Description = description.Trim(),
            Sql = sql.Trim(),
            IsBuiltIn = false
        };
        all.Add(item);
        SaveAll(all);
        return item;
    }

    public bool DeleteUserQuery(string id)
    {
        var all = LoadAll();
        var target = all.FirstOrDefault(q => q.Id == id && !q.IsBuiltIn);
        if (target is null)
            return false;

        all.Remove(target);
        SaveAll(all);
        return true;
    }

    public void ExportQueryToJson(SavedQuery query, string targetPath)
    {
        var json = JsonSerializer.Serialize(query, _jsonOptions);
        File.WriteAllText(targetPath, json);
    }

    public void ExportQueryToSql(SavedQuery query, string targetPath)
    {
        var content =
            $"-- {query.DisplayName}\n" +
            $"-- {query.Description}\n\n" +
            $"{query.Sql.Trim()}\n";
        File.WriteAllText(targetPath, content);
    }
}
