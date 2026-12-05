using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SkyBadge.Services;

public sealed class BadgeIcon
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required string FilePath { get; init; }
    public ImageSource? Image { get; init; }
    public bool IsCustom { get; init; }
}

public static class BadgeIconLibrary
{
    private static readonly Dictionary<string, ImageSource> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static IReadOnlyList<BadgeIcon>? _catalog;

    public static string Folder => Path.Combine(AppPaths.AppDir, "Assets", "BadgeIcons");
    public static string CustomFolder => Path.Combine(AppPaths.UserDataDir, "badge-icons");

    public static IReadOnlyList<BadgeIcon> Catalog => _catalog ??= LoadCatalog();

    public static ImageSource? Resolve(string url, string? choice)
    {
        if (!string.IsNullOrWhiteSpace(choice))
        {
            if (choice.StartsWith("file:", StringComparison.Ordinal))
                return LoadImage(Path.Combine(CustomFolder, choice["file:".Length..]));
            if (choice.StartsWith("sku:", StringComparison.Ordinal))
                return LoadImage(FileForSku(choice["sku:".Length..]));
            if (choice == "star") return null;
        }

        var sku = BadgeCatalog.TrySku(url);
        return sku is null ? null : LoadImage(FileForSku(sku));
    }

    public static IReadOnlyList<BadgeIcon> CustomIcons()
    {
        if (!Directory.Exists(CustomFolder)) return [];
        var list = new List<BadgeIcon>();
        foreach (var file in Directory.EnumerateFiles(CustomFolder))
        {
            var ext = Path.GetExtension(file);
            if (!IsImage(ext)) continue;
            list.Add(new BadgeIcon
            {
                Key = "file:" + Path.GetFileName(file),
                Name = "自定义图片",
                FilePath = file,
                Image = LoadImage(file),
                IsCustom = true,
            });
        }
        return list;
    }

    public static string? Import(string sourcePath)
    {
        Directory.CreateDirectory(CustomFolder);
        var ext = Path.GetExtension(sourcePath);
        if (!IsImage(ext)) ext = ".png";
        var name = Guid.NewGuid().ToString("N") + ext;
        var dest = Path.Combine(CustomFolder, name);
        File.Copy(sourcePath, dest, true);
        return "file:" + name;
    }

    private static List<BadgeIcon> LoadCatalog()
    {
        var list = new List<BadgeIcon>();
        var mapPath = Path.Combine(Folder, "icons.json");
        if (!File.Exists(mapPath)) return list;
        try
        {
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(mapPath));
            if (map is null) return list;
            foreach (var pair in map.OrderBy(p => BadgeCatalog.TryName(p.Key) ?? p.Key, StringComparer.CurrentCulture))
            {
                var path = Path.Combine(Folder, pair.Value);
                if (!File.Exists(path)) continue;
                list.Add(new BadgeIcon
                {
                    Key = pair.Key,
                    Name = BadgeCatalog.TryName(pair.Key) ?? pair.Key,
                    FilePath = path,
                    Image = LoadImage(path),
                });
            }
        }
        catch (Exception)
        {
        }
        return list;
    }

    private static string? FileForSku(string sku)
    {
        foreach (var icon in Catalog)
            if (string.Equals(icon.Key, sku, StringComparison.OrdinalIgnoreCase))
                return icon.FilePath;
        return null;
    }

    private static ImageSource? LoadImage(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        if (Cache.TryGetValue(path, out var cached)) return cached;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 128;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            Cache[path] = image;
            return image;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static bool IsImage(string ext)
        => ext.Equals(".png", StringComparison.OrdinalIgnoreCase)
           || ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
           || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
           || ext.Equals(".webp", StringComparison.OrdinalIgnoreCase);
}
