using ProjectWall.Core.Storage;

namespace ProjectWall.Core.Media;

public static class WallpaperMetadataHelper
{
    public static readonly string[] BuiltInCategories =
    [
        "All",
        "Favorites",
        "Static",
        "Video",
        "Live",
        "Gaming"
    ];

    public static readonly string[] SmartTags =
    [
        "Anime",
        "Nature",
        "Minimal",
        "Abstract",
        "Movies",
        "Gaming"
    ];

    public static string FormatAspectRatio(int width, int height)
    {
        if (width <= 0 || height <= 0)
            return string.Empty;

        var gcd = Gcd(width, height);
        var rw = width / gcd;
        var rh = height / gcd;
        if (rw <= 32 && rh <= 32)
            return $"{rw}:{rh}";

        var ratio = (double)width / height;
        if (Math.Abs(ratio - 16.0 / 9.0) < 0.05) return "16:9";
        if (Math.Abs(ratio - 21.0 / 9.0) < 0.08) return "21:9";
        if (Math.Abs(ratio - 32.0 / 9.0) < 0.12) return "32:9";
        if (Math.Abs(ratio - 16.0 / 10.0) < 0.05) return "16:10";
        if (Math.Abs(ratio - 4.0 / 3.0) < 0.05) return "4:3";
        if (Math.Abs(ratio - 1.0) < 0.05) return "1:1";
        return $"{ratio:0.##}:1";
    }

    public static string FormatQualityBadge(int width, int height)
    {
        var maxDim = Math.Max(width, height);
        if (maxDim >= 7680) return "8K";
        if (maxDim >= 5120) return "5K";
        if (maxDim >= 3840) return "4K";
        if (maxDim >= 2560) return "QHD";
        if (maxDim >= 1920) return "HD";
        return string.Empty;
    }

    public static IReadOnlyList<string> GetDefaultTagsForItem(string itemId, string displayName, WallpaperKind kind)
    {
        var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var key = itemId.ToLowerInvariant();
        var name = displayName.ToLowerInvariant();

        if (key.Contains("arcade") || key.Contains("void_invaders") || key.Contains("gravity_sand") || key.Contains("dragon") || key.Contains("domino") || key.Contains("one_line") || key.Contains("snake") || key.Contains("rink_hockey") || key.Contains("bottle_toss") || key.Contains("table_rally") || key.Contains("rubik") || key.Contains("cozy_cats") || key.Contains("fetch_pup") || key.Contains("hamster") || key.Contains("obsidian_kinetic") || name.Contains("game"))
            tags.Add("Gaming");
        if (key.Contains("samurai") || key.Contains("minimal") || key.Contains("clock") || key.Contains("pixel_mosaic") || name.Contains("minimal"))
            tags.Add("Minimal");
        if (key.Contains("zen_pond") || key.Contains("horizon") || name.Contains("nature") || name.Contains("pond") || name.Contains("forest"))
            tags.Add("Nature");
        if (key.Contains("fluid") || key.Contains("silk") || key.Contains("holi") || key.Contains("aurora") || key.Contains("constellation") || key.Contains("project_wall") || key.Contains("swarm") || key.Contains("star_atlas"))
            tags.Add("Abstract");
        if (key.Contains("reactor") || key.Contains("cyber_deck") || name.Contains("anime"))
            tags.Add(name.Contains("anime") ? "Anime" : "Gaming");
        if (name.Contains("movie") || name.Contains("cinema"))
            tags.Add("Movies");

        if (tags.Count == 0 && kind is WallpaperKind.Interactive or WallpaperKind.Web or WallpaperKind.DynamicScene)
            tags.Add("Abstract");

        return tags.ToList();
    }

    public static WallpaperItemMetadata GetOrCreateMetadata(AppSettings settings, string itemId)
    {
        if (!settings.ItemMetadata.TryGetValue(itemId, out var meta))
        {
            meta = new WallpaperItemMetadata();
            settings.ItemMetadata[itemId] = meta;
        }
        meta.Tags ??= [];
        meta.Collections ??= [];
        return meta;
    }

    private static int Gcd(int a, int b)
    {
        while (b != 0)
        {
            var t = a % b;
            a = b;
            b = t;
        }
        return Math.Max(1, a);
    }
}
