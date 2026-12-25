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
    bool? CursorReactive = null);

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
            Description: "Water-like ripples, opaque aurora silk ribbons, and neon star cursor glow.",
            ShaderKey: "liquid_aurora",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#38BDF8"),
        new InteractivePreset(
            Id: "cyber_horizon",
            Name: "Cyber Horizon",
            Description: "Synthwave sun above a Neo-Brutalist perspective grid with cursor parallax.",
            ShaderKey: "cyber_horizon",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#FACC15"),
        new InteractivePreset(
            Id: "minimal_clock_grid",
            Name: "Minimal Clock Grid",
            Description: "Crisp digital clock with a clean minimalist dot-matrix background.",
            ShaderKey: "minimal_clock_grid",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#2563EB"),
        new InteractivePreset(
            Id: "infinity_runner",
            Name: "Infinity Runner",
            Description: "3D neon green wireframe slope track with a rolling sphere and cursor steering.",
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
            Description: "Articulated white serpentine dragon on pure black that glides smoothly after your cursor.",
            ShaderKey: "white_dragon",
            DefaultSpeed: 1.0f,
            DefaultIntensity: 1.0f,
            DefaultAccentHex: "#E2E8F0"),
        new InteractivePreset(
            Id: "quantum_vortex",
            Name: "Quantum Vortex",
            Description: "Swirling logarithmic plasma vortex attracted to your cursor with click shockwaves.",
            ShaderKey: "quantum_vortex",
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
