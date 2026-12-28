namespace ProjectWall.Core.Media;

public enum WallpaperKind
{
    Static,
    Video,
    AnimatedImage,
    Interactive,
    DynamicScene,
    Web
}

public enum GameDifficulty
{
    Easy = 0,
    Normal = 1,
    Hard = 2
}

public sealed record InteractivePreset(
    string Id,
    string Name,
    string Description,
    string ShaderKey,
    float DefaultSpeed,
    float DefaultIntensity,
    string DefaultAccentHex);

public sealed record EffectParamsUpdate(
    double? Speed = null,
    double? Intensity = null,
    string? AccentHex = null,
    bool? CursorReactive = null,
    GameDifficulty? Difficulty = null,
    int? StyleIndex = null);

public static class InteractivePresets
{
    public static IReadOnlyList<InteractivePreset> All { get; } =
    [
        new InteractivePreset(
            Id: "constellation_pulse",
            Name: "Constellation Pulse",
            Description: "Interactive starfield where every star blooms and connects to your cursor.",
            ShaderKey: "constellation_pulse",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#2563EB"),
        new InteractivePreset(
            Id: "liquid_aurora",
            Name: "Liquid Aurora",
            Description: "6 selectable fluid styles, color palettes, and surface textures on deep OLED black with cursor swirl.",
            ShaderKey: "liquid_aurora",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#38BDF8"),
        new InteractivePreset(
            Id: "cyber_horizon",
            Name: "Toward the Horizon",
            Description: "Ship-bow POV sailing toward a golden sunset with passing islands, leaping dolphins, and coral reefs.",
            ShaderKey: "cyber_horizon",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#FACC15"),
        new InteractivePreset(
            Id: "minimal_clock_grid",
            Name: "Samurai Horizon Clock",
            Description: "Monochrome misty alpine mountains, lone samurai silhouette, drifting snow, and large day/date/time display.",
            ShaderKey: "minimal_clock_grid",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#2563EB"),
        new InteractivePreset(
            Id: "white_dragon",
            Name: "Blue Lightning Dragon",
            Description: "Flying electric dragon with flapping wings, crackling sparks, and periodic lightning bolts following your cursor.",
            ShaderKey: "white_dragon",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#38BDF8")
    ];

    public static InteractivePreset? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        return All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
    }
}
