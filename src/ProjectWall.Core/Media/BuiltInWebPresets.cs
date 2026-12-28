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
        new("preset_project_wall", "PROJECT WALL", "3D particle singularity morphing between a shimmering orb, curl-folded starlight waves, and PROJECT WALL in capital letters.", "project_wall"),
        new("preset_cyber_deck", "CyberDeck Tactical Case", "3D tilted tactical attaché case: drag, rotate, swap, and combine gear with difficulty modes and ambient synth.", "cyber_deck"),
        new("preset_fluid_ink", "Fluid Ink Studio", "Interactive swirling neon ink ribbons and particle currents driven by cursor velocity and click bursts.", "fluid_ink"),
        new("preset_zen_pond", "Zen Koi Pond", "Articulated koi swimming beneath veined lily pads, lotus blooms, caustics, water ripples, and pentatonic chimes.", "zen_pond"),
        new("preset_grand_piano", "Acoustic Grand Piano", "Interactive multi-octave studio grand piano with polyphonic synthesis, sustain pedal, glissando, and demo pieces.", "grand_piano"),
        new("preset_gravity_sand", "Gravity Sand Sandbox", "12-element cellular physics sandbox with sand, water, fire, lava, acid, plants, gunpowder, and thermal reactions.", "gravity_sand"),
        new("preset_arcade_pinball", "Neon Brick Breaker", "Multi-tier brick breaker with power-ups, bombs, AI auto-pilot or mouse play, and Easy/Normal/Hard modes.", "arcade_pinball"),
        new("preset_reactor_core", "RX-2100 Propulsion Reactor", "Photorealistic 3D experimental aerospace reactor with multi-stage turbines, magnetic containment core, cutaway view, 5 cameras, and telemetry HUD.", "reactor_core"),
        new("preset_holi_burst", "Holi Color Burst", "Vibrant billowing powder plumes on pure black with cursor follow, idle bursts, and color/size controls.", "holi_burst"),
        new("preset_winged_dragon", "Winged Serpentine Dragon", "40-segment articulated silver-gray finned dragon gliding smoothly after your cursor on pure black.", "winged_dragon"),
        new("preset_reptile_cursor", "Wireframe Reptile Cursor", "10-legged procedural IK skeletal reptile crawling toward your cursor and patrolling when idle.", "reptile_cursor"),
        new("preset_silk_studio", "Silk Ribbon Studio", "Offline additive generative silk ribbons with 1-6x rotational symmetry, mirror, spiral, and color blending.", "silk_studio"),
        new("preset_swarm_bugs", "Autonomous Swarm Bugs", "10-segment neon trail bugs that wander in cyan, repel in red, and swarm in green toward a held cursor.", "swarm_bugs"),
        new("preset_void_invaders", "Void Squadron Invaders", "Autonomous AI & playable retro arcade shooter with mothership disintegration beam, chiptune, CRT, and difficulty modes.", "void_invaders")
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
