using ProjectWall.Core.Storage;

namespace ProjectWall.Core.Media;

public sealed record BuiltInWebPreset(
    string Id,
    string Name,
    string Description,
    string FolderKey);

public static class BuiltInWebPresets
{
    public static IReadOnlyList<BuiltInWebPreset> All { get; } =
    [
        new("preset_cyber_deck", "CyberDeck Tactical Case", "RE4-style interactive inventory grid: drag, drop, and rotate sci-fi modules with tactile audio.", "cyber_deck"),
        new("preset_fluid_ink", "Fluid Ink Studio", "Interactive swirling neon ink and particle currents driven by cursor velocity and click bursts.", "fluid_ink"),
        new("preset_zen_pond", "Zen Koi Pond", "Swimming koi fish that chase or scatter from cursor water ripples with gentle chime audio.", "zen_pond"),
        new("preset_synth_pad", "Neon Synth Matrix", "Interactive 8x4 musical pad grid on your desktop with real-time WebAudio synth tones.", "synth_pad"),
        new("preset_gravity_sand", "Gravity Sand Sandbox", "Draw falling sand, water, fire, and stone directly on your desktop with live cellular physics.", "gravity_sand"),
        new("preset_orbital_garden", "Orbital Gravity Garden", "Click anywhere to launch orbiting planets and glowing comet trails around a central star.", "orbital_garden"),
        new("preset_origami_mesh", "Origami Crystal Mesh", "Interactive low-poly crystal tessellation that ripples and catches light from your cursor.", "origami_mesh"),
        new("preset_arcade_pinball", "Neon Brick Breaker", "Interactive cursor-controlled paddle bouncing neon energy balls through glowing bricks.", "arcade_pinball")
    ];

    public static WebWallpaperEntry? ResolveEntry(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        var preset = All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
        if (preset is null)
            return null;

        var rootDir = Path.Combine(AppContext.BaseDirectory, "WebPresets", preset.FolderKey);
        var entryFile = Path.Combine(rootDir, "index.html");
        if (!File.Exists(entryFile))
            return null;

        return new WebWallpaperEntry(
            Id: preset.Id,
            Name: preset.Name,
            RootDir: rootDir,
            EntryFile: "index.html",
            PreviewImagePath: null,
            TotalSizeBytes: new FileInfo(entryFile).Length,
            FileCount: 1,
            ImportedAtUtc: DateTimeOffset.UtcNow,
            ScanOutcome: AvScanOutcome.Clean,
            ScanNote: preset.Description);
    }
}
