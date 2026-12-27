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
    GameDifficulty? Difficulty = null);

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
            Description: "Glossy flowing neon liquid ribbons on deep OLED black with cursor swirl and click pulse.",
            ShaderKey: "liquid_aurora",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#38BDF8"),
        new InteractivePreset(
            Id: "cyber_horizon",
            Name: "Cyber Horizon",
            Description: "Golden sunset over a forward-flowing sea of glowing clouds, sun rays, and dark mountain ridges.",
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
            Id: "infinity_runner",
            Name: "Infinity Runner",
            Description: "3D neon wireframe slope track with 10 regenerating obstacle zones, progressive speed ramping, and mouse steering.",
            ShaderKey: "infinity_runner",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#22C55E"),
        new InteractivePreset(
            Id: "retro_arcade",
            Name: "Retro Arcade",
            Description: "Playable pixel-art space shooter with progressive levels, alien formations, lasers, and live 1UP score.",
            ShaderKey: "retro_arcade",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#F43F5E"),
        new InteractivePreset(
            Id: "white_dragon",
            Name: "White Dragon",
            Description: "Luminous skeletal serpentine dragon with feathered wing rays that undulates smoothly toward your cursor.",
            ShaderKey: "white_dragon",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#E2E8F0")
    ];

    public static InteractivePreset? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        return All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
    }
}
