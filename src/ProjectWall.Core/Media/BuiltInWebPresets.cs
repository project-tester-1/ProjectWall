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
        new("preset_fluid_ink", "Chromatic Ink Flow", "Interactive swirling neon ink ribbons and particle currents driven by cursor velocity and click bursts.", "fluid_ink"),
        new("preset_zen_pond", "Tranquil Koi Garden", "Articulated koi swimming beneath veined lily pads, lotus blooms, caustics, water ripples, and pentatonic chimes.", "zen_pond"),
        new("preset_grand_piano", "Studio Concert Grand", "Interactive multi-octave studio grand piano with polyphonic synthesis, sustain pedal, glissando, and demo pieces.", "grand_piano"),
        new("preset_gravity_sand", "Elemental Sand Forge", "12-element cellular physics sandbox with sand, water, fire, lava, acid, plants, gunpowder, and thermal reactions.", "gravity_sand"),
        new("preset_arcade_pinball", "Prism Core Breaker", "Multi-tier brick breaker with power-ups, bombs, AI auto-pilot or mouse play, and Easy/Normal/Hard modes.", "arcade_pinball"),
        new("preset_reactor_core", "RX-2100 Propulsion Reactor", "Photorealistic 3D experimental aerospace reactor with multi-stage turbines, magnetic containment core, cutaway view, 5 cameras, and telemetry HUD.", "reactor_core"),
        new("preset_holi_burst", "Prismatic Powder Burst", "Vibrant billowing powder plumes on pure black with cursor follow, idle bursts, and color/size controls.", "holi_burst"),
        new("preset_winged_dragon", "Winged Serpentine Dragon", "40-segment articulated silver-gray finned dragon gliding smoothly after your cursor on pure black.", "winged_dragon"),
        new("preset_fire_dragon", "Celestial Solar Dragon", "36-segment braided flame-scale solar wyrm with sweeping fire ribbons, orbital solar core, and blazing click flame bursts.", "fire_dragon"),
        new("preset_reptile_cursor", "Armored Centipede", "Realistic 22-segment armored centipede with 4 biological species, coiling idle AI, fast pursuit, and 12s LCD screen-crack impacts.", "reptile_cursor"),
        new("preset_silk_studio", "Symmetry Light Loom", "Offline additive generative light ribbons with 1-6x rotational symmetry, mirror, spiral, and color blending.", "silk_studio"),
        new("preset_swarm_bugs", "Cyber Beetle Swarm", "10-segment neon trail beetles that wander in cyan, repel in red, and swarm in green toward a held cursor.", "swarm_bugs"),
        new("preset_void_invaders", "Nebula Star Squadron", "Autonomous AI & playable retro arcade shooter with mothership disintegration beam, chiptune, CRT, and difficulty modes.", "void_invaders"),
        new("preset_domino_run", "Domino Cascade", "Large 3D-beveled domino chain reactions on a studio tabletop with Obsidian/Ivory/Cyber looks, custom trail arrangement, and clack SFX.", "domino_run"),
        new("preset_one_line", "Circuit Trace", "Midnight-indigo one-line Hamiltonian path puzzle with Easy/Normal/Hard grids, random obstacle/corridor generators, and solver hints.", "one_line"),
        new("preset_snake_arcade", "Emerald Serpent", "Bright 2D animated snake game on a teal checkerboard arena with Auto AI, dedicated Keyboard (WASD/Arrows), and Cursor control modes.", "snake_arcade"),
        new("preset_rink_hockey", "Arctic Rink Clash", "2D animated frosted ice hockey rink with red & royal strikers, ice-spray impacts, smart AI or mouse play, and Easy/Normal/Hard modes.", "rink_hockey"),
        new("preset_bottle_toss", "Studio Bottle Toss", "Photorealistic bottle flip physics on a sunlit oak studio desk with sloshing water dynamics, cast shadows, and swipe/auto toss.", "bottle_toss"),
        new("preset_table_rally", "Tabletop Rally", "2D animated tournament table tennis with 2.5D ball bounce arc shadows, spin physics, flared paddles, smart AI or mouse play.", "table_rally"),
        new("preset_rubik_cube", "Rubik's Cube 3D", "Interactive 3D chamfered-crystal twist cube with 2x2, 3x3, 4x4, and 5x5 sizes, slice dragging, auto-solve, and studio finishes.", "rubik_cube"),
        new("preset_cozy_cats", "Cozy Cat Room", "Interactive cat chasing a laser dot across 3 themed rooms (Sunlit Loft, Kyoto Rain, Star Attic) with 3 cat breeds, climbing, and naps.", "cozy_cats"),
        new("preset_pixel_mosaic", "Pixel Mosaic Studio", "Interactive beveled-tile pixel art board with 16x16, 24x24, and 32x32 grids, symmetry mirror, fill bucket, starter scenes, and Display Mode.", "pixel_mosaic"),
        new("preset_fetch_pup", "Fetch Pup Meadow", "Interactive puppy playing fetch across 3 scenic presets (Golden Meadow, Coastal Boardwalk, Lantern Park) with 3 pup breeds, ball physics, and naps.", "fetch_pup"),
        new("preset_star_atlas", "Celestial Star Atlas", "Interactive 3D night sky sphere with 24 real constellations, spectral stars, hover reveals, camera fly-in, astrolabe grid, and 4 sky lenses.", "star_atlas"),
        new("preset_hamster_wheel", "Hamster Wheel", "Interactive cozy hamster running in a spinning wheel inside a detailed wire cage room with snacks, water sips, naps, and 3 room themes.", "hamster_wheel"),
        new("preset_obsidian_kinetic", "Obsidian Kinetic", "2.5D WebGL obsidian guardian before a carved basalt temple with kinetic armor ripples, visor glow, wall light sweep, shockwave discharge, and liquid-glass clock.", "obsidian_kinetic")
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
