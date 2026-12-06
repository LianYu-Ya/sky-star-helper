using System.IO;
using System.Text.Json;

namespace SkyBadge.Services;

public sealed class BadgeGroup
{
    public string Id { get; set; } = Guid.NewGuid().ToString("D");
    public string Name { get; set; } = string.Empty;
    public List<string> BadgeIds { get; set; } = [];
}

public sealed class BadgeGroupStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static string Path => System.IO.Path.Combine(AppPaths.UserDataDir, "groups.json");

    public List<BadgeGroup> Load()
    {
        try
        {
            if (!File.Exists(Path)) return [];
            var loaded = JsonSerializer.Deserialize<List<BadgeGroup>>(BadgeCipher.Open(File.ReadAllText(Path)), JsonOptions);
            return loaded?.Where(group => !string.IsNullOrWhiteSpace(group.Id) && !string.IsNullOrWhiteSpace(group.Name)).ToList()
                   ?? [];
        }
        catch (Exception)
        {
            return [];
        }
    }

    public void Save(IEnumerable<BadgeGroup> groups)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.UserDataDir);
            File.WriteAllText(Path, BadgeCipher.Protect(JsonSerializer.Serialize(groups, JsonOptions)));
        }
        catch (Exception)
        {
        }
    }
}
