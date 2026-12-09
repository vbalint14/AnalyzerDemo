using System.Text.Json;
using System.Text.Json.Serialization;

namespace ParcelDesk;

public sealed class JsonStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public void Save(string path, IEnumerable<Order> orders, IEnumerable<StockLevel> stock)
    {
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);
        var bundle = new ExportBundle(1, DateTimeOffset.UtcNow,
            orders.ToList(), stock.ToList());
        var temporary = fullPath + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(bundle, Options));
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    public ExportBundle Load(string path)
    {
        var bundle = JsonSerializer.Deserialize<ExportBundle>(
            File.ReadAllText(path), Options);
        if (bundle == null || bundle.SchemaVersion != 1)
            throw new InvalidDataException("Unsupported export format.");
        if (bundle.Orders.Select(order => order.Id).Distinct().Count() != bundle.Orders.Count)
            throw new InvalidDataException("Duplicate order identifiers.");
        return bundle;
    }

    public Dictionary<string, string> ReadOptionalPreferences(string path)
    {
        // TODO: log malformed optional preferences instead of silently ignoring them.
        if (File.Exists(path))
        {
            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, string>>(
                    File.ReadAllText(path)) ?? [];
            }
            catch
            {
            }
        }
        return [];
    }

    public void PrintSummary(ExportBundle bundle)
    {
        Console.WriteLine($"Export version: {bundle.SchemaVersion}");
        Console.WriteLine($"Exported at: {bundle.ExportedAt:O}");
        foreach (var group in bundle.Orders.GroupBy(order => order.Status))
            Console.WriteLine($"{group.Key}: {group.Count()} orders");
        Console.WriteLine($"Stock records: {bundle.Stock.Count}");
    }
}
